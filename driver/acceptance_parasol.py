#!/usr/bin/env python3
"""Real-host regression for accelerated purchases racing merchant relic flashes.

Usage: python3 driver/acceptance_parasol.py LOG.jsonl
Uses explicit debug fixtures, not ordinary run acceptance. Requires a fresh host.
"""
import sys
import time

from client import Client


def debug(client, command):
    return client.rpc('debug_console', {'command': command})


def check_parasol(client):
    debug(client, 'relic lords_parasol')
    while any(x.get('empty') for x in client.rpc('get_state')['player']['potions']):
        debug(client, 'potion fire_potion')
    before = client.rpc('get_state')['player']
    debug(client, 'room shop')
    # This seed also supplies a relic with an enchantment choice. Resolve its
    # actual choices explicitly, stopping at the mandatory free removal.
    while True:
        state = client.wait('get_state', lambda r: bool(r.get('card_select')))
        selection = state['card_select']
        if selection['kind'] == 'remove':
            break
        assert selection['kind'] == 'enchant', selection
        count = max(1, selection['min'])
        client.rpc('select_cards', {'cards': [x['uid'] for x in selection['options'][:count]]})

    assert selection['min'] == selection['max'] == 1
    assert not selection['cancelable']
    # The original DoRelicFlash dereferences a sold entry after 0.4s. Deliberately
    # wait beyond that timer before choosing; survival catches the real defect.
    time.sleep(1)
    state = client.rpc('get_state')
    assert state['card_select']
    assert client.rpc('cancel_selection', allow_error=True)['type'] == 'error'
    assert client.rpc('select_cards', {'cards': []}, allow_error=True)['type'] == 'error'
    shop = state['shop']
    assert all(not x['stocked'] for x in shop['cards'] + shop['relics'])
    assert state['player']['deck_size'] == before['deck_size'] + len(shop['cards'])
    assert len(state['player']['relics']) == len(before['relics']) + len(shop['relics'])
    client.rpc('select_cards', {'cards': [state['card_select']['options'][0]['uid']]})
    state = client.wait('get_state', lambda r: r.get('can_travel') and not r.get('card_select'))
    assert not state['shop']['card_removal']['stocked']
    assert state['player']['gold'] == before['gold']
    assert state['player']['deck_size'] == before['deck_size'] + len(shop['cards']) - 1
    assert all(not x.get('empty') for x in state['player']['potions'])
    # Full slots must preserve the existing potions and the unsold stock.
    assert state['player']['potions'] == before['potions']
    assert all(x['stocked'] for x in state['shop']['potions'])
    client.rpc('leave')
    print('PASS parasol forced goods, relic choice, mandatory free removal, full potions, leave', flush=True)


def check_normal_shop(client):
    debug(client, 'gold 2000')
    debug(client, 'room shop')
    state = client.rpc('get_state')
    # Check an actually modified card, not just an unrelated unmodified purchase.
    card = next(x for x in state['shop']['cards'] if x['type'] == 'Attack')
    assert card['upgrade_level'] > 0
    before = state['player']
    client.rpc('buy_card', {'index': card['index']})
    time.sleep(1)
    state = client.rpc('get_state')
    assert state['player']['gold'] == before['gold'] - card['cost']
    assert state['player']['deck_size'] == before['deck_size'] + 1
    assert not state['shop']['cards'][card['index']]['stocked']
    assert any(x['stocked'] for x in state['shop']['cards'])
    client.rpc('leave')
    print('PASS ordinary modified-card purchase retains price and stock semantics', flush=True)


def main():
    client = Client(log_path=sys.argv[1])
    try:
        assert client.rpc('ping')['patches_applied']
        client.rpc('start_run', {'character': 'ironclad', 'seed': 'parasol-repro', 'lang': 'zhs'})
        debug(client, 'relic molten_egg')
        check_parasol(client)
        client.rpc('abandon')
        client.rpc('start_run', {'character': 'ironclad', 'seed': 'parasol-normal-shop', 'lang': 'zhs'})
        debug(client, 'relic molten_egg')
        check_normal_shop(client)
        client.rpc('abandon')
        client.rpc('quit')
    finally:
        client.close()


if __name__ == '__main__':
    main()
