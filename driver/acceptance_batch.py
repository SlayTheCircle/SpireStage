#!/usr/bin/env python3
"""Launch isolated hosts, check character mechanics and ordinary play, retain reports."""
import argparse
from datetime import datetime
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import time
import traceback

from acceptance_host import Host, HarnessPatchError, ROOT, configuration
from acceptance_report import classify, write_report
from character_mechanics import CHECKS
from run_configuration import add_run_arguments, requested_run


def inventory(executable):
    packages = []
    for directory in sorted((executable.parent / 'mods').iterdir()):
        if not directory.is_dir():
            continue
        manifests = list(directory.glob('*.json'))
        hashes = {}
        for path in sorted(directory.rglob('*')):
            if path.suffix in ('.dll', '.pck'):
                with path.open('rb') as source:
                    hashes[str(path.relative_to(directory))] = hashlib.file_digest(source, 'sha256').hexdigest()
        packages.append({'directory': directory.name,
                         'manifests': {p.name: json.loads(p.read_text()) for p in manifests},
                         'sha256': hashes})
    return packages


def run_phase(name, character, directory, port, timeout, seed, run=None):
    directory.mkdir()
    if name == 'mechanics':
        command = [sys.executable, str(ROOT / 'driver/acceptance_character.py'), '--character', character,
                   '--port', str(port), '--output', str(directory)]
    else:
        command = [sys.executable, str(ROOT / 'driver/full_run.py'), '--character', character, '--port', str(port),
                   '--seed', seed, '--log', str(directory / 'protocol.jsonl')]
        if run is not None:
            command += ['--mode', run['mode'], '--ascension', str(run['ascension'])]
    (directory / 'command.json').write_text(json.dumps(command, indent=2) + '\n')
    started = time.monotonic()
    with (directory / 'driver.log').open('w') as log:
        try:
            result = subprocess.run(command, cwd=ROOT, stdout=log, stderr=subprocess.STDOUT, timeout=timeout)
            return result.returncode, False, round(time.monotonic() - started, 1)
        except subprocess.TimeoutExpired:
            return None, True, round(time.monotonic() - started, 1)


def run_character(character, config, directory, args):
    directory.mkdir()
    result = {'character': character, 'category': 'environment_error', 'phases': {}}
    host = Host(config, directory, args.port)
    try:
        result['ping'] = host.start(args.startup_timeout)
        for phase, timeout in (('mechanics', args.fixture_timeout), ('ordinary', args.play_timeout)):
            print(f'  {character}: {phase}', flush=True)
            code, timed_out, elapsed = run_phase(phase, character, directory / phase, args.port, timeout,
                                                args.seed + '-' + character, args.run)
            expected = args.run if phase == 'ordinary' else None
            details = classify(phase, directory / phase, code, timed_out, host.process.poll(), expected_run=expected)
            details['elapsed_s'] = elapsed
            details['timed_out'] = timed_out
            result['phases'][phase] = details
            if not details['passed']:
                result['category'] = details['category']
                break
        else:
            result['category'] = 'pass'
    except Exception as error:
        result['error'] = str(error)
        result['traceback'] = traceback.format_exc()
        if host.process is not None and host.process.poll() not in (None, 0):
            result['category'] = 'host_crash'
        elif isinstance(error, HarnessPatchError):
            result['category'] = 'harness_error'
        elif isinstance(error, TimeoutError):
            result['category'] = 'timeout'
    finally:
        result['host'] = host.stop()
    if result['category'] == 'pass' and result['host']['exit_code'] != 0:
        result['category'] = 'host_crash'
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--characters', choices=CHECKS, nargs='+', default=list(CHECKS))
    parser.add_argument('--output', type=Path, default=ROOT / 'local_dev/acceptance' / datetime.now().strftime('characters-%Y%m%d-%H%M%S'))
    parser.add_argument('--port', type=int, default=9873)
    parser.add_argument('--startup-timeout', type=float, default=180)
    parser.add_argument('--fixture-timeout', type=float, default=180)
    parser.add_argument('--play-timeout', type=float, default=600)
    parser.add_argument('--seed', default='characters-0.113')
    add_run_arguments(parser)
    args = parser.parse_args()
    args.run = requested_run(parser, args)
    args.output = args.output.resolve()
    args.output.mkdir(parents=True, exist_ok=False)
    report = {'status': 'running', 'characters': [], 'requested_characters': args.characters,
              'ordinary_run': args.run, 'mechanics_run': {'mode': 'standard', 'ascension': 0},
              'seed_prefix': args.seed, 'limits_s': {'startup': args.startup_timeout, 'mechanics': args.fixture_timeout,
                                                   'ordinary': args.play_timeout}}
    write_report(args.output, report)
    try:
        config = configuration()
        report['packages'] = inventory(config[1])
        for character in args.characters:
            print(f'BEGIN {character}', flush=True)
            result = run_character(character, config, args.output / character, args)
            report['characters'].append(result)
            write_report(args.output, report)
            print(f"END {character}: {result['category']}", flush=True)
        report['status'] = 'passed' if all(x['category'] == 'pass' for x in report['characters']) else 'failed'
    except KeyboardInterrupt:
        report['status'] = 'interrupted'
    except Exception:
        report['status'] = 'failed'
        report['error'] = traceback.format_exc()
    finally:
        write_report(args.output, report)
    print(f"{report['status']}: {args.output / 'report.md'}", flush=True)
    return 0 if report['status'] == 'passed' else 1


if __name__ == '__main__':
    raise SystemExit(main())
