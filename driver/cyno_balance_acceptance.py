#!/usr/bin/env python3
"""Run the Cyno balance pass in an isolated real-game host."""
import argparse
import json
from pathlib import Path
import traceback

from acceptance_host import Host, configuration
from character_fixture import CharacterFixture
from client import Client
from cyno_balance import run


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--port', type=int, default=9889)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    args.output = args.output.resolve()
    args.output.mkdir(parents=True, exist_ok=False)
    result = {'character': 'cyno', 'passed': False, 'checks': []}
    host = Host(configuration(), args.output, args.port)
    client = None
    try:
        result['ping'] = host.start(120)
        client = Client(args.port, str(args.output / 'protocol.jsonl'))
        client.rpc('start_run', {'character': 'cyno', 'seed': 'cyno-balance-20261117', 'lang': 'zhs'})
        fixture = CharacterFixture(client, 'cyno')
        fixture.opening()
        result['checks'].extend(run(fixture))
        client.rpc('abandon')
        result['passed'] = True
    except Exception as error:
        result['error'] = str(error) or type(error).__name__
        result['traceback'] = traceback.format_exc()
        traceback.print_exc()
    finally:
        if client:
            client.close()
        result['host'] = host.stop()
        (args.output / 'result.json').write_text(json.dumps(result, ensure_ascii=False, indent=2) + '\n')
    print(json.dumps(result, ensure_ascii=False), flush=True)
    return 0 if result['passed'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
