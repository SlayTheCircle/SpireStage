"""Stage a private game installation for a single session."""
import json
import os
from pathlib import Path
import shutil
import socket
import subprocess
import tempfile

TARGETS = {"0.111.1": "stable", "0.114.0": "beta"}


def inspect(game):
    version = json.loads((game / "release_info.json").read_text())["version"].lstrip("v")
    executable = "SlayTheSpire2.exe" if os.name == "nt" else "SlayTheSpire2"
    if version not in TARGETS:
        raise ValueError(f"Unsupported game {version}; expected {', '.join(TARGETS)}")
    for name in (executable, "SlayTheSpire2.pck"):
        if not (game / name).is_file():
            raise FileNotFoundError(game / name)
    return version, executable


def launch(args):
    game = args.game.resolve()
    version, executable = inspect(game)
    host = args.host.resolve()
    if json.loads((host / "Sts2Harness.json").read_text())["min_game_version"] != version:
        raise ValueError("Select the host package matching the game version")
    with socket.socket() as probe:
        probe.bind(("127.0.0.1", args.port))
    parent = args.sessions.resolve()
    if parent.is_relative_to(game):
        raise ValueError("Choose a sessions directory outside the game installation")
    parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="SpireStage-", dir=parent) as staging:
        return _run_session(args, game, version, executable, host, Path(staging))


def _run_session(args, game, version, executable, host, session):
    runtime = session / "game"
    runtime.mkdir()
    for source in game.iterdir():
        if source.is_dir() and source.name.startswith("data_sts2_"):
            shutil.copytree(source, runtime / source.name)
        elif source.is_file() and (source.name in (executable, "SlayTheSpire2.pck", "release_info.json") or
                                   source.suffix.lower() == ".dll" or ".so" in source.name):
            shutil.copy2(source, runtime)
    mods = runtime / "mods"
    for source in args.mod:
        shutil.copytree(source, mods / source.name)
    dest = mods / "Sts2Harness"
    dest.mkdir(parents=True)
    for name in ("Sts2Harness.json", "Sts2Harness.dll"):
        shutil.copy2(host / name, dest)
    (runtime / "override.cfg").write_text('[application]\nconfig/use_custom_user_dir=true\n'
                                          f'config/custom_user_dir_name="{session.name}"\n')
    env = os.environ.copy()
    if os.name == "nt":
        data = Path(env["APPDATA"]) / session.name
    else:
        env["XDG_DATA_HOME"] = str(session / "userdata")
        data = Path(env["XDG_DATA_HOME"]) / session.name
    # On Windows Godot uses a separate directory under Roaming. Claim it
    # exclusively, then release it only after the child process has exited.
    data.parent.mkdir(parents=True, exist_ok=True)
    data.mkdir()
    try:
        settings = data / "default/1/settings.save"
        settings.parent.mkdir(parents=True, exist_ok=True)
        settings.write_text(json.dumps({"seen_ea_disclaimer": True, "skip_intro_logo": True,
                                        "mod_settings": {"mods_enabled": True}}))
        cmd = [str(runtime / executable)]
        if args.renderer == "opengl":
            cmd.extend(("--rendering-method", "gl_compatibility"))
        if args.mode == "test":
            cmd.append("--headless")
        cmd += ["--force-steam=off", "--log-file", str(session / "game.log"), "--",
                f"--spirestage-mode={args.mode}", f"--harness-port={args.port}"]
        print(f"{version} | {args.mode} | {args.port} | mods: {[p.name for p in mods.iterdir()]} | saves: {data}", flush=True)
        return subprocess.run(cmd, cwd=runtime, env=env).returncode
    finally:
        shutil.rmtree(data)
