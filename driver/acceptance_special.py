#!/usr/bin/env python3
"""Real-host checks for crystal grid, shop/fake merchant and optional treasure pickup.

Usage: python3 driver/acceptance_special.py LOG.jsonl
Debug fixtures are explicitly separate from ordinary play acceptance.
"""
import sys
import time
from client import Client

c = Client(log_path=sys.argv[1])


def debug(command):
    return c.rpc('debug_console', {'command': command})


def claim_rewards():
    deadline = time.monotonic() + 45
    while time.monotonic() < deadline:
        r = c.rpc('get_state')
        if r.get('card_reward'):
            c.rpc('pick_reward_card', {'card': r['card_reward']['cards'][0]['uid']})
        elif r.get('card_select'):
            cs = r['card_select']
            c.rpc('select_cards', {'cards': [x['uid'] for x in cs['options'][:cs['min']]]})
        elif r.get('rewards_screen'):
            rewards = r['rewards_screen']['rewards']
            choices = [x for x in rewards if x.get('enabled') and not x.get('skipped') and x.get('can_take', True)]
            if not choices:
                c.rpc('skip_rewards')
                continue
            reward = choices[0]
            if reward['type'] == 'CardReward':
                c.rpc('pick_reward_card', {'card': reward['cards'][0]['uid'], 'reward_index': reward['index']})
            c.rpc('take_reward', {'index': reward['index']})
        else:
            return r
    raise TimeoutError('reward decisions did not settle')


try:
    c.rpc('start_run', {'character': 'ironclad', 'seed': 'special-surfaces', 'lang': 'zhs'})
    debug('gold 2000')
    debug('act 2')
    debug('event crystal_sphere')
    r = c.wait('get_state',lambda r: bool(r.get('event')) and any(x.get('enabled') for x in r['event']['options']))
    assert r['event']['description'] and r['event']['name']
    c.rpc('choose_event', {'option_index': 0})
    r = c.wait('get_state', lambda r: bool(r.get('crystal_sphere')))
    grid = r['crystal_sphere']
    assert all(x.get('item_type') is None for x in grid['cells'] if x['hidden'])
    assert c.rpc('get_state')['crystal_sphere'] == grid, 'grid read mutated state'
    assert c.rpc('crystal_proceed', allow_error=True)['type'] == 'error'
    c.rpc('crystal_set_tool', {'tool': 'Small'})
    cell = next(x for x in grid['cells'] if x['hidden'])
    before = sum(not x['hidden'] for x in grid['cells'])
    c.rpc('crystal_click', {'x': cell['x'], 'y': cell['y']})
    r = c.rpc('get_state')
    assert sum(not x['hidden'] for x in r['crystal_sphere']['cells']) == before + 1
    assert c.rpc('crystal_click', {'x': cell['x'], 'y': cell['y']}, allow_error=True)['type'] == 'error'
    c.rpc('crystal_set_tool', {'tool': 'Big'})
    while True:
        r = c.rpc('get_state')
        grid = r['crystal_sphere']
        if grid['remaining'] == 0:
            break
        cell = min((x for x in grid['cells'] if x['hidden']), key=lambda x: abs(x['x'] - 5) + abs(x['y'] - 5))
        c.rpc('crystal_click', {'x': cell['x'], 'y': cell['y']})
    claim_rewards()
    c.wait('get_state', lambda r: r.get('crystal_sphere', {}).get('can_proceed'))
    c.rpc('crystal_proceed')
    assert c.rpc('get_state')['status'] == 'map'
    print('PASS crystal tools/grid/rewards/proceed with hidden cells protected', flush=True)

    debug('room shop')
    r = c.rpc('get_state')
    shop = r['shop']
    assert shop['cards'] and all(x['description'] and 'card_cost' in x for x in shop['cards'])
    assert all(x['description'] and x['hover_tips'] for x in shop['relics'] + shop['potions'])
    pick = shop['cards'][0]
    before = r['player']['gold']
    size = r['player']['deck_size']
    c.rpc('buy_card', {'card': pick['id']})
    r = c.rpc('get_state')
    assert r['player']['gold'] == before - pick['cost'] and r['player']['deck_size'] == size + 1
    assert not r['shop']['cards'][pick['index']]['stocked']
    c.rpc('inspect_card', {'card': c.rpc('get_deck')['cards'][0]['uid']})
    assert c.rpc('buy_card', {'index': pick['index']}, allow_error=True)['type'] == 'error'
    # Actual slots (including holes) must survive reads and purchases, not compact indices.
    while any(p.get('empty') for p in c.rpc('get_state')['player']['potions']):
        debug('potion fire_potion')
    r = c.rpc('get_state')
    before = r['player']['gold']
    assert c.rpc('buy_potion', {'index': 0}, allow_error=True)['type'] == 'error'
    assert c.rpc('get_state')['player']['gold'] == before
    c.rpc('discard_potion', {'potion_index': 0})
    assert c.rpc('get_state')['player']['potions'][0].get('empty')
    potion = c.rpc('get_state')['shop']['potions'][0]
    c.rpc('buy_potion', {'index': 0})
    r = c.rpc('get_state')
    assert r['player']['gold'] == before - potion['cost']
    assert not r['player']['potions'][0].get('empty')
    assert not r['shop']['potions'][0]['stocked']
    c.rpc('leave')
    debug('event fake_merchant')
    r = c.rpc('get_state')
    assert r['shop']['relics'] and r['event']['id'] == 'EVENT.FAKE_MERCHANT'
    pick = r['shop']['relics'][0]
    before = r['player']['gold']
    c.rpc('buy_relic', {'relic': pick['id']})
    r = c.rpc('get_state')
    assert r['player']['gold'] == before - pick['cost']
    assert any(x['id'] == pick['id'] for x in r['player']['relics'])
    c.rpc('leave')
    print('PASS shop detail/purchase and fake merchant inventory', flush=True)

    debug('room treasure')
    r = c.rpc('get_state')
    before = [x['id'] for x in r['player']['relics']]
    assert not r['treasure']['opened'] and not r['treasure']['relics']
    assert c.rpc('treasure_claim_relic', {'index': 0}, allow_error=True)['type'] == 'error'
    c.rpc('treasure_open')
    r = c.wait('get_state', lambda r: r.get('treasure', {}).get('opened') and r['treasure']['relics'])
    assert len(r['treasure']['relics']) == 1, 'inactive holder layouts leaked into singleplayer rewards'
    assert c.rpc('get_state')['treasure'] == r['treasure'], 'treasure read changed the available rewards'
    assert c.rpc('treasure_open', allow_error=True)['type'] == 'error'
    assert [x['id'] for x in r['player']['relics']] == before
    c.rpc('proceed')
    r = c.wait('get_state', lambda r: r['status'] == 'map')
    assert [x['id'] for x in r['player']['relics']] == before, 'declining treasure obtained a relic'
    debug('room treasure')
    c.rpc('treasure_open')
    r = c.wait('get_state', lambda r: r.get('treasure', {}).get('relics'))
    pick = r['treasure']['relics'][0]
    c.rpc('treasure_claim_relic', {'index': pick['index']})
    r = c.wait('get_state', lambda r: len(r['player']['relics']) == len(before) + 1)
    assert any(x['id'] == pick['id'] for x in r['player']['relics'])
    print('PASS chest open does not auto-pick; decline and explicit pickup', flush=True)
    c.rpc('abandon')
    c.rpc('quit')
finally:
    try:
        c.rpc('quit', allow_error=True)
    except (OSError, RuntimeError):
        pass
    c.close()
