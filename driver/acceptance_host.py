"""Own one isolated acceptance host and its process lifetime."""
import json
import os
from pathlib import Path
import signal
import socket
import subprocess
import time

from client import Client

ROOT = Path(__file__).resolve().parents[1]


class HarnessPatchError(RuntimeError):
    pass


def configuration():
    env = os.environ.copy()
    helper = Path(__file__).resolve().parents[1] / 'scripts/local-env.sh'
    if any((ROOT / name).is_file() for name in ('.local-dev.env', 'local_dev/runtime.env')):
        result = subprocess.run(['bash', '-ec', 'set -a; source "$1"; env -0', 'runtime-config', str(helper)],
                                cwd=ROOT, capture_output=True, check=True)
        env.update(item.split('=', 1) for item in result.stdout.decode().split('\0') if '=' in item)
    # runtime.env uses repository-relative paths, regardless of the caller's cwd.
    runtime = (ROOT / env.get('STS2_RUNTIME_DIR', 'local_dev/runtime')).resolve()
    executable = (ROOT / env.get('STS2_EXECUTABLE', str(runtime / 'Godot_v4.5.1-stable_mono_linux.x86_64'))).resolve()
    project = (ROOT / env.get('STS2_PROJECT_DIR', str(runtime))).resolve()
    if env.get('STS2_USERDATA_DIR'):
        env['STS2_USERDATA_DIR'] = str((ROOT / env['STS2_USERDATA_DIR']).resolve())
    if not executable.is_file() or not any((project / p).is_file() for p in ('project.godot', 'SlayTheSpire2.pck')):
        raise ValueError('configure STS2_EXECUTABLE and STS2_PROJECT_DIR/STS2_RUNTIME_DIR in .local-dev.env')
    return env, executable, project


class Host:
    def __init__(self, config, directory, port):
        self.env, executable, project = config
        self.executable = Path(executable).resolve()
        self.project = Path(project).resolve()
        # Godot ignores a relative XDG_DATA_HOME. Normalize here so direct Host
        # callers get the same isolation guarantee as the batch entry points.
        self.directory = Path(directory).resolve()
        self.port = port
        self.process = None
        self.log = None

    def start(self, timeout):
        # Refuse occupied ports before launching, so we never command another host.
        with socket.socket() as probe:
            probe.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
            probe.bind(('127.0.0.1', self.port))
        userdata = self.directory / 'userdata'
        settings = {}
        source_root = self.env.get('STS2_USERDATA_DIR')
        source = Path(source_root) / 'SlayTheSpire2/default/1/settings.save' if source_root else None
        if source is not None and source.is_file():
            settings = json.loads(source.read_text())
        settings.update(skip_intro_logo=True, seen_ea_disclaimer=True)
        settings.setdefault('mod_settings', {})['mods_enabled'] = True
        target = userdata / 'SlayTheSpire2/default/1/settings.save'
        target.parent.mkdir(parents=True)
        target.write_text(json.dumps(settings))
        env = {**self.env, 'XDG_DATA_HOME': str(userdata)}
        self.log = (self.directory / 'host.log').open('w')
        self.process = subprocess.Popen([str(self.executable), '--headless', '--path', str(self.project),
                                         '--force-steam=off', '--', '--spirestage-mode=test', f'--harness-port={self.port}'],
                                        cwd=ROOT, env=env, stdout=self.log, stderr=subprocess.STDOUT,
                                        start_new_session=True)
        deadline = time.monotonic() + timeout
        while time.monotonic() < deadline:
            if self.process.poll() is not None:
                raise RuntimeError(f'host exited during startup: {self.process.returncode}')
            try:
                c = Client(self.port, connect_timeout=0)
            except ConnectionRefusedError:
                time.sleep(.25)
                continue
            try:
                # The listener starts before the main thread finishes loading mods.
                ping = c.rpc('ping', timeout=max(.1, deadline - time.monotonic()))
                if not ping['patches_applied']:
                    raise HarnessPatchError('Harness patches_applied=false')
                return ping
            finally:
                c.close()
        raise TimeoutError('host listener startup timed out')

    def stop(self):
        termination = 'already_exited'
        if self.process is not None and self.process.poll() is None:
            termination = 'quit'
            try:
                c = Client(self.port, connect_timeout=0)
                try:
                    c.rpc('quit', timeout=3)
                finally:
                    c.close()
                self.process.wait(timeout=10)
            except (OSError, RuntimeError, ValueError, subprocess.TimeoutExpired):
                termination = 'terminated'
                if self.process.poll() is None:
                    try:
                        os.killpg(self.process.pid, signal.SIGTERM)
                    except ProcessLookupError:
                        pass  # exited between poll and signal
                    try:
                        self.process.wait(timeout=5)
                    except subprocess.TimeoutExpired:
                        termination = 'killed'
                        try:
                            os.killpg(self.process.pid, signal.SIGKILL)
                        except ProcessLookupError:
                            pass
                        self.process.wait()
        if self.log is not None:
            self.log.close()
        return {'exit_code': self.process.returncode if self.process else None, 'termination': termination}
