#!/usr/bin/env python3
"""Dread native-host regression fixtures. Debug/load setup is not ordinary-run evidence."""
import argparse
import json
from pathlib import Path
import traceback

from acceptance_host import Host, configuration
from client import Client
from dread_fixture import DreadFixture
from dread_mechanics import dominions, read_invariance
from dread_progression import bosses, characters


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--port', type=int, default=9893)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--attach', action='store_true', help='use an already-running dedicated test host')
    parser.add_argument('--hold-seconds', type=float, default=121, help='mandatory-choice wait regression')
    parser.add_argument('--sections', choices=('rules', 'characters', 'progression'), nargs='+',
                        default=['rules', 'characters', 'progression'])
    args = parser.parse_args()
    args.output = args.output.resolve()
    args.output.mkdir(parents=True, exist_ok=False)
    result = {'passed': False, 'fixture': True, 'checks': [], 'hold_seconds': args.hold_seconds,
              'sections': args.sections}
    host = None if args.attach else Host(configuration(), args.output, args.port)
    client = None
    try:
        if host:
            result['ping'] = host.start(180)
        client = Client(args.port, args.output / 'protocol.jsonl')
        result['ping'] = client.rpc('ping')
        assert result['ping']['game_version'] == 'v0.113.1' and result['ping']['patches_applied'], result['ping']
        if 'rules' in args.sections:
            fixture = DreadFixture(client, args.output)
            read_invariance(fixture)
            result['checks'].append('native rules/map reads and checkpoint preserve state/RNG')
            for check in dominions(fixture, args.hold_seconds):
                result['checks'].append(check)
                print('PASS', check, flush=True)
            client.rpc('abandon')
        if 'characters' in args.sections:
            for check in characters(client):
                result['checks'].append(check)
                print('PASS', check, flush=True)
        if 'progression' in args.sections:
            progression = args.output / 'progression'
            progression.mkdir()
            fixture = DreadFixture(client, progression)
            for check in bosses(fixture):
                result['checks'].append(check)
                print('PASS', check, flush=True)
            client.rpc('abandon')
            state = client.rpc('start_run', {'character': 'ironclad'})
            assert state['run']['mode'] == 'standard' and state['run']['ascension'] == 0
            assert state['dominion'] is None
            client.rpc('abandon')
            result['checks'].append('terminal cleanup permits next default Standard A0 run')
        result['passed'] = True
    except Exception as error:
        result['error'] = str(error) or type(error).__name__
        result['traceback'] = traceback.format_exc()
        traceback.print_exc()
    finally:
        if client:
            client.close()
        if host:
            result['host'] = host.stop()
            if result['host']['exit_code'] != 0:
                result['passed'] = False
        (args.output / 'result.json').write_text(json.dumps(result, ensure_ascii=False, indent=2) + '\n')
    print(json.dumps(result, ensure_ascii=False), flush=True)
    return 0 if result['passed'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
