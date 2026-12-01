#!/usr/bin/env python3
"""Real-host preview/save invariants and a decision held beyond the former 120s auto-pick.

Usage: python3 driver/acceptance_invariants.py LOG.jsonl CHECKPOINT_DIR
Fixtures use explicit debug commands; no legitimate victory is claimed.
"""
import json
from pathlib import Path
import sys
import time
from client import Client
from full_run import choose_pending

c = Client(log_path=sys.argv[1])
directory = Path(sys.argv[2]).resolve()
directory.mkdir(parents=True, exist_ok=True)


def debug(command):
    return c.rpc('debug_console', {'command': command})


def save(name):
    path = directory / (name + '.json')
    c.rpc('save_checkpoint', {'path': str(path)})
    data = json.loads(path.read_text())
    # These two clocks advance even when the player performs no action.
    data.pop('save_time', None)
    data.pop('run_time', None)
    return data


def settle():
    deadline = time.monotonic() + 45
    while time.monotonic() < deadline:
        r = c.rpc('get_state')
        if choose_pending(c, r):
            continue
        if r.get('rewards_screen'):
            c.rpc('skip_rewards')
        elif r.get('event'):
            ev = r['event']
            if ev['finished']:
                c.rpc('leave')
                return
            if (ev.get('dialogue') or {}).get('has_more'):
                c.rpc('advance_dialogue')
            else:
                options = [o for o in ev['options'] if o['enabled']]
                if options:
                    c.rpc('choose_event', {'option_index': options[0]['index']})
                else:
                    time.sleep(.05)
        else:
            return
    raise TimeoutError('event did not settle')


try:
    assert c.rpc('start_run', {'ascension': 11}, allow_error=True)['type'] == 'error'
    c.rpc('start_run', {'character': 'ironclad', 'seed': 'invariant-20261006', 'lang': 'zhs'})
    settle()
    time.sleep(2)  # allow native reward-flight discovery bookkeeping to finish before the baseline
    before = save('before-reads')
    deck = c.rpc('get_deck')
    for _ in range(3):
        c.rpc('get_state')
        c.rpc('get_map')
        c.rpc('get_codex')
        for card in deck['cards']:
            if card['can_upgrade']:
                c.rpc('inspect_card', {'card': card['uid'], 'preview': 'upgrade'})
    assert c.rpc('get_deck') == deck
    assert save('after-reads') == before, 'read or preview changed saved state/RNG'
    c.rpc('load_checkpoint', {'path': str(directory / 'before-reads.json')})
    after = save('after-load')
    for key in before:
        if key in ('players', 'rng', 'odds', 'current_act_index', 'visited_map_coords') or 'rng' in key:
            assert after[key] == before[key], f'save/load changed {key}'
    print('PASS saved state/RNG invariant across reads/previews; native load preserves player/RNG', flush=True)

    debug('relic add punch_dagger')
    r = c.wait('get_state', lambda r: bool(r.get('card_select')))
    choice = r['card_select']
    assert choice['kind'] == 'enchant' and not choice['cancelable']
    assert c.rpc('cancel_selection', allow_error=True)['type'] == 'error'
    assert c.rpc('select_cards', {'cards': []}, allow_error=True)['type'] == 'error'
    card = choice['options'][0]
    assert c.rpc('select_cards', {'cards': [card['uid'], card['uid']]}, allow_error=True)['type'] == 'error'
    deck = c.rpc('get_deck')
    before = save('before-enchant-preview')
    preview = c.rpc('inspect_card', {'card': card['uid'], 'preview': 'enchant'})['enchanted']
    assert preview['enchantment']
    assert c.rpc('get_deck') == deck and save('after-enchant-preview') == before
    print('Holding required enchantment decision for 121 seconds...', flush=True)
    until = time.monotonic() + 121
    while time.monotonic() < until:
        time.sleep(min(10, until - time.monotonic()))
        assert c.rpc('get_state')['card_select'] == choice, 'pending choice auto-resolved'
        assert c.rpc('get_deck') == deck
    c.rpc('select_cards', {'cards': [card['uid']]})
    r = c.wait('get_deck', lambda r: any(x['uid'] == card['uid'] and x.get('enchantment') for x in r['cards']))
    actual = next(x for x in r['cards'] if x['uid'] == card['uid'])
    assert actual['enchantment'] == preview['enchantment']
    print('PASS required/illegal choices, enchant preview/actual effect, no 120s auto-pick', flush=True)

    debug('relic add claws')
    r = c.wait('get_state', lambda r: bool(r.get('card_select')))
    card = r['card_select']['options'][0]
    before = save('before-transform-preview')
    result = c.rpc('inspect_card', {'card': card['uid'], 'preview': 'transform'})['transformation']
    assert result['replacement']['id'] == 'CARD.MAUL' and not result['random']
    assert save('after-transform-preview') == before, 'transform preview consumed RNG or registered a card'
    c.rpc('select_cards', {'cards': []})
    debug('relic add astrolabe')
    r = c.wait('get_state', lambda r: bool(r.get('card_select')))
    card = r['card_select']['options'][0]
    before = save('before-random-preview')
    result = c.rpc('inspect_card', {'card': card['uid'], 'preview': 'transform'})['transformation']
    assert result['random'] and result['replacement'] is None
    assert save('after-random-preview') == before
    c.rpc('select_cards', {'cards': [x['uid'] for x in r['card_select']['options'][:r['card_select']['min']]]})
    print('PASS fixed/random transformation previews preserve RNG and native choice bounds', flush=True)
    c.rpc('abandon')
    c.rpc('quit')
finally:
    try:
        c.rpc('quit', allow_error=True)
    except (OSError, RuntimeError):
        pass
    c.close()
