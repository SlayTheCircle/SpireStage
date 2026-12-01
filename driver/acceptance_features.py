#!/usr/bin/env python3
"""Real-host checks for readable instances and previously missing player choices.

Debug console creates fixtures. These checks are not a legitimate run completion.
Usage: python3 driver/acceptance_features.py LOG.jsonl CHECKPOINT_DIR [ONLY_CHARACTER]
"""
import collections
import json
import pathlib
import sys
import time
from client import Client

c = Client(log_path=sys.argv[1])
checkpoints = pathlib.Path(sys.argv[2]).resolve()
checkpoints.mkdir(parents=True, exist_ok=True)


def debug(command):
    return c.rpc('debug_console', {'command': command})


def settle_event():
    deadline = time.monotonic() + 40
    while time.monotonic() < deadline:
        r = c.rpc('get_state')
        if r.get('card_select'):
            cs = r['card_select']
            c.rpc('select_cards', {'cards': [x['uid'] for x in cs['options'][:cs['min']]]})
        elif r.get('bundle_select'):
            c.rpc('select_bundle', {'index': 0})
        elif r.get('card_reward'):
            cr = r['card_reward']
            c.rpc('pick_reward_card', {'card': cr['cards'][0]['uid']})
        elif r.get('rewards_screen'):
            c.rpc('skip_rewards')
        elif r.get('event'):
            ev = r['event']
            if ev['finished']:
                return
            if (ev.get('dialogue') or {}).get('has_more'):
                c.rpc('advance_dialogue')
            else:
                option = next((x for x in ev['options'] if x.get('enabled',not x['locked'])),None)
                if option is None:
                    time.sleep(.05)
                    continue
                c.rpc('choose_event', {'option_index': option['index']})
        else:
            return
    raise TimeoutError('event did not settle')


def start(character='ironclad'):
    c.rpc('start_run', {'character': character, 'seed': 'features-' + character, 'lang': 'zhs'})
    settle_event()
    c.rpc('leave')


def combat():
    return c.wait('get_combat', lambda r: r.get('phase') == 'Play')


def card_reward():
    debug('kill all')
    r = c.wait('get_state', lambda r: bool(r.get('rewards_screen')))
    return next(x for x in r['rewards_screen']['rewards'] if x['type'] == 'CardReward')


try:
    assert c.rpc('ping')['patches_applied']
    if len(sys.argv) < 4:
        start()
        deck = c.rpc('get_deck')
        assert deck['cards'] and all('upgrade_level' in x and 'hover_tips' in x for x in deck['cards'])
        pick = next(x for x in deck['cards'] if x['can_upgrade'])
        inspection = c.rpc('inspect_card', {'card': pick['uid'], 'preview': 'upgrade'})
        assert inspection['upgraded']['upgrade_level'] == pick['upgrade_level'] + 1
        assert c.rpc('get_deck') == deck, 'upgrade preview mutated the deck or UID allocation'
        state = c.rpc('get_state')
        assert len(state['player']['potions']) == state['player']['potion_slots']
        assert c.rpc('get_map')['boss']['name']
        assert c.rpc('inspect_model', {'id': 'CARD.BASH'})['model']['upgraded']
        assert c.rpc('inspect_model', {'id': 'RELIC.KUNAI'})['model']['hover_tips']
        print('PASS deck, upgrade preview, slots, Boss and shared glossary', flush=True)

        debug('room restsite')
        r = c.rpc('get_state')
        smith = next(x for x in r['rest_site']['options'] if x['id'] == 'SMITH')
        c.rpc('rest_option', {'index': smith['index']})
        r = c.wait('get_state', lambda r: bool(r.get('card_select')))
        assert r['card_select']['cancelable'] and r['card_select']['kind'] == 'upgrade'
        c.rpc('cancel_selection')
        assert c.rpc('get_deck') == deck, 'cancelled smith upgraded a card'
        c.rpc('rest_option', {'index': smith['index']})
        r = c.wait('get_state', lambda r: bool(r.get('card_select')))
        selected = r['card_select']['options'][0]
        c.rpc('select_cards', {'cards': [selected['uid']]})
        c.wait('get_deck', lambda r: any(x['uid'] == selected['uid'] and x['upgrade_level'] == selected['upgrade_level'] + 1 for x in r['cards']))
        c.rpc('leave')
        print('PASS smith cancel and subsequent upgrade', flush=True)

        debug('relic add scroll_boxes')
        r = c.wait('get_state', lambda r: bool(r.get('bundle_select')))
        bundles = r['bundle_select']['bundles']
        chosen = bundles[-1]
        before = collections.Counter(x['id'] for x in c.rpc('get_deck')['cards'])
        c.rpc('select_bundle', {'index': chosen['index']})
        expected = before + collections.Counter(x['id'] for x in chosen['cards'])
        c.wait('get_deck', lambda r: collections.Counter(x['id'] for x in r['cards']) == expected)
        print('PASS explicit non-first card bundle', flush=True)

        debug('relic add gambling_chip')
        debug('fight shrinker_beetle_weak')
        r = c.wait('get_state', lambda r: bool(r.get('card_select')))
        assert r['card_select']['min'] == 0
        before = r['card_select']['options']
        c.rpc('select_cards', {'cards': []})
        r = combat()
        assert collections.Counter(x['uid'] for x in r['hand']) == collections.Counter(x['uid'] for x in before)
        for pile in ('draw', 'discard', 'exhaust'):
            assert c.rpc('get_pile', {'pile': pile})['type'] == 'pile'
        draw = c.rpc('get_pile', {'pile': 'draw'})['cards']
        assert [x['id'] for x in draw] == [x['id'] for x in c.rpc('get_pile', {'pile': 'draw'})['cards']]
        debug('potion gamblers_brew')
        potion = next(x for x in c.rpc('get_combat')['potions'] if 'GAMBLERS_BREW' in x['id'])
        assert potion['description'] and potion['can_use']
        c.rpc('use_potion', {'potion': potion['uid']})
        c.wait('get_state', lambda r: bool(r.get('card_select')))
        c.rpc('select_cards', {'cards': []})
        combat()
        print('PASS zero-card chip/potion decisions and pile reads', flush=True)

        reward = card_reward()
        debug('relic add driftwood')
        # Driftwood modifies generation, so start the next fixture with it already owned.
        c.rpc('skip_rewards')
        debug('fight shrinker_beetle_weak')
        r = c.wait('get_state', lambda r: bool(r.get('card_select')))
        c.rpc('select_cards', {'cards': []})
        combat()
        reward = card_reward()
        assert reward['can_reroll']
        size = c.rpc('get_state')['player']['deck_size']
        c.rpc('pick_reward_card', {'alternative': 'REROLL', 'reward_index': reward['index']})
        c.rpc('take_reward', {'index': reward['index']})
        r = c.wait('get_state', lambda r: bool(r.get('card_reward')))
        assert r['player']['deck_size'] == size and not r['card_reward']['can_reroll']
        c.rpc('pick_reward_card', {'card': r['card_reward']['cards'][0]['uid']})
        c.wait('get_state', lambda r: r['player']['deck_size'] == size + 1)
        c.rpc('skip_rewards')
        print('PASS reroll pauses without silently taking card zero', flush=True)
        debug('relic remove driftwood')
        debug('relic add paels_wing')
        debug('fight shrinker_beetle_weak')
        c.wait('get_state', lambda r: bool(r.get('card_select')))
        c.rpc('select_cards', {'cards': []})
        combat()
        reward = card_reward()
        size = c.rpc('get_state')['player']['deck_size']
        c.rpc('pick_reward_card', {'alternative': 'SACRIFICE', 'reward_index': reward['index']})
        c.rpc('take_reward', {'index': reward['index']})
        r = c.wait('get_state', lambda r: any(x['id'] == 'RELIC.PAELS_WING' and x['counter'] == 1 for x in r['player']['relics']))
        assert r['player']['deck_size'] == size
        c.rpc('skip_rewards')
        print('PASS native sacrifice counter and no card obtained', flush=True)
        c.rpc('abandon')

    characters = (sys.argv[3],) if len(sys.argv) > 3 else ('regent', 'defect', 'necrobinder', 'dehya', 'navia')
    for character in characters:
        start(character)
        codex = c.rpc('get_codex')
        assert codex['cards'] and all('hover_tips' in x and 'upgraded' in x or not x['can_upgrade'] for x in codex['cards'])
        if character == 'regent':
            assert any('★' in x['description'] for x in codex['cards'])
        debug('fight shrinker_beetle_weak')
        r = combat()
        if character == 'regent': assert 'stars' in r
        if character == 'defect': assert 'orb_slots' in r and all(x['hover_tips'] for x in r['orbs'])
        if character == 'necrobinder': assert r['osty']
        assert not r.get('mechanic_export_error')
        assert all(p['description'] for p in r['player_powers'] or [])
        if character == 'navia':
            assert any('NAVIA' in x['id'] for x in codex['cards'])
            # This is a mechanic fixture: seed changes must not require both
            # test cards to happen to appear in the opening five.
            for suffix in ('QUICK_RELOAD', 'VOLLEY_FIRE'):
                if not any(x['id'].endswith(suffix) for x in r['hand']):
                    model = next(x for x in codex['cards'] if x['id'].endswith(suffix))
                    debug('card ' + model['id'].removeprefix('CARD.'))
                    r = combat()
            reload_card = next(x for x in r['hand'] if x['id'].endswith('QUICK_RELOAD'))
            c.rpc('play_card', {'card': reload_card['uid']})
            r = combat()
            load = next(x for x in r['player_powers'] if x['id'].endswith('LOAD_POWER'))
            assert load['amount'] >= 2 and str(load['amount']) in load['description'] and load['hover_tips']
            volley = next(x for x in r['hand'] if x['id'].endswith('VOLLEY_FIRE'))
            assert volley['stats']['damage'] > 7
            c.rpc('play_card', {'card': volley['uid'], 'target': next(e['uid'] for e in r['enemies'] if e['alive'])})
            r = combat()
            assert not any(x['id'] == load['id'] and x['amount'] > 0 for x in r['player_powers'])
        for x in r['hand']:
            if x['can_play']:
                args = {'card': x['uid']}
                if x['target_type'] == 'AnyEnemy': args['target'] = next(e['uid'] for e in r['enemies'] if e['alive'])
                c.rpc('play_card', args)
                break
        c.rpc('abandon')
        print('PASS role export/manual play: ' + character, flush=True)
    c.rpc('quit')
finally:
    try:
        c.rpc('quit', allow_error=True)
    except (OSError, RuntimeError):
        pass
    c.close()
