#!/usr/bin/env python3
"""One character's debug mechanism/checkpoint fixture; ordinary play is separate."""
import argparse
import json
from pathlib import Path
import traceback

from character_fixture import CharacterFixture
from character_mechanics import CHECKS
from client import Client


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--character', choices=CHECKS, required=True)
    parser.add_argument('--port', type=int, required=True)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    result = {'character': args.character, 'passed': False, 'checks': []}
    c = Client(args.port, str(args.output / 'protocol.jsonl'))
    try:
        assert c.rpc('ping')['patches_applied']
        c.rpc('start_run', {'character': args.character, 'seed': 'mechanics-0.113-' + args.character, 'lang': 'zhs'})
        fixture = CharacterFixture(c, args.character)
        assert fixture.codex['cards'] and fixture.codex['character'].lower().endswith(args.character)
        fixture.opening()
        fixture.checkpoint(args.output)
        result['checks'].append('native room-boundary checkpoint preserves players/RNG')
        fixture.debug('fight shrinker_beetle_weak')
        fixture.combat()
        result['checks'].extend(CHECKS[args.character](fixture))
        c.rpc('abandon')
        result['passed'] = True
    except Exception as error:
        result['error'] = str(error) or type(error).__name__
        result['traceback'] = traceback.format_exc()
        traceback.print_exc()
    finally:
        c.close()
        (args.output / 'result.json').write_text(json.dumps(result, ensure_ascii=False, indent=2) + '\n')
    print(json.dumps(result, ensure_ascii=False), flush=True)
    return 0 if result['passed'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
