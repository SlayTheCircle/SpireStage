"""Native act/boss/reload and character integration checks with explicit debug setup."""
import time
from character_fixture import CharacterFixture
from character_mechanics import CHECKS


def characters(client):
    for character in CHECKS:
        client.rpc('start_run', {'character': character, 'mode': 'dread', 'seed': 'dread-role-' + character, 'lang': 'zhs'})
        fixture = CharacterFixture(client, character)
        fixture.opening()
        state = client.rpc('get_state')
        assert state['run']['mode'] == 'dread' and state['run']['ascension'] == 10, state
        assert sum(c['id'] == 'CARD.ASCENDERS_BANE' for c in client.rpc('get_deck')['cards']) == 1
        mapping = client.rpc('get_map')
        point = next(p for p in mapping['travelable'] if p['type'] == 'Monster')
        client.rpc('travel', {'col': point['col'], 'row': point['row']})
        before = fixture.combat()
        assert before['dominion']['active_in_combat'], before['dominion']
        playable = next((c for c in before['hand'] if c['can_play']), None)
        if playable:
            fixture.play(playable)
            fixture.combat()
        client.rpc('end_turn')
        after = fixture.combat()
        assert after['turn'] > before['turn'], (before, after)
        client.rpc('abandon')
        yield character + ' Dread opening/native travel/play/turn'


def bosses(f):
    f.configure('THE_KIN')
    mapping = f.client.rpc('get_map')
    node = next(p for p in mapping['nodes'] if p['type'] == 'Boss')
    f.client.rpc('debug_travel', {'col': node['col'], 'row': node['row']})
    combat = f.combat()
    assert len(combat['enemies']) == 4 and not combat['dominion']['active_in_combat'], combat
    assert f.power(combat, 'WEAK_POWER') == f.power(combat, 'FRAIL_POWER') == 0
    yield 'THE_KIN native Dread scene has four enemies and no Dominion'
    f.configure('CEREMONIAL_BEAST')
    assert f.bane_count() == 1
    for act in (1, 2):
        mapping = f.client.rpc('get_map')
        boss = next(p for p in mapping['nodes'] if p['type'] == 'Boss')
        f.client.rpc('debug_travel', {'col': boss['col'], 'row': boss['row']})
        combat = f.combat()
        assert not combat['dominion']['active_in_combat'], combat['dominion']
        if act == 1 and mapping['boss']['id'] == 'ENCOUNTER.CEREMONIAL_BEAST_BOSS':
            assert combat['enemies'][0]['max_hp'] == 292
            assert f.power(combat, 'RITUAL_POWER', enemy=True) == 0, 'boss must not inherit Ritual 1 Dominion'
            f.end_turn()  # native Stamp grants Plow; its damage threshold starts phase two
            f.debug('damage 140 1')
            assert f.power(f.combat(), 'RITUAL_POWER', enemy=True) == 2
        f.finish_boss()
        state = f.client.wait('get_state', lambda r: r['act'] == act + 1)
        if state['loading']:
            assert state['status'] == 'waiting' and not state['can_travel'], state
            path = f.directory / ('incomplete-act-' + str(act + 1) + '.json')
            assert f.client.rpc('save_checkpoint', {'path': str(path)}, allow_error=True)['type'] == 'error'
            assert not path.exists(), 'loading checkpoint was written'
        state = f.client.wait('get_state', lambda r: r['act'] == act + 1 and not r['loading'])
        assert not state.get('game_over'), state
        assert f.bane_count() == act + 1
        f.checkpoint('act-' + str(act + 1))
        assert f.bane_count() == act + 1, 'load added a duplicate curse'
        yield 'native act transition and checkpoint to act ' + str(act + 1)
    mapping = f.client.rpc('get_map')
    nodes = sorted((p for p in mapping['nodes'] if p['type'] == 'Boss'), key=lambda p: p['row'])
    assert len(nodes) == 2
    assert mapping['dominion']['source_boss'] == mapping['second_boss']
    first, second = nodes
    f.client.rpc('debug_travel', {'col': first['col'], 'row': first['row']})
    assert not f.combat()['dominion']['active_in_combat']
    f.finish_boss()
    state = f.client.wait('get_state', lambda r: r['status'] == 'map')
    assert state['act'] == 3 and not state.get('game_over')
    f.checkpoint('first-boss-complete')
    state = f.client.rpc('get_state')
    assert not state['combat_in_progress'], 'completed boss was restarted by restore'
    if state.get('rewards_screen'):
        f.client.rpc('skip_rewards')
    mapping = f.client.rpc('get_map')
    assert any(p['col'] == second['col'] and p['row'] == second['row'] for p in mapping['travelable']), mapping
    f.client.rpc('travel', {'col': second['col'], 'row': second['row']})
    assert not f.combat()['dominion']['active_in_combat']
    f.finish_boss()
    state = f.client.wait('get_state', lambda r: r.get('event', {}).get('id') == 'EVENT.THE_ARCHITECT')
    assert not state.get('game_over') and f.bane_count() == 3
    yield 'both configured bosses required before native Architect event'
    deadline = time.monotonic() + 45
    while time.monotonic() < deadline:
        state = f.client.rpc('get_state')
        if state.get('game_over'):
            assert state['game_over']['victory'] and state['run']['mode'] == 'dread', state
            yield 'native Architect choice reaches Dread victory screen (debug fixture)'
            return
        options = [o for o in state.get('event', {}).get('options', []) if o['enabled']]
        if options:
            f.client.rpc('choose_event', {'option_index': options[0]['index']})
        else:
            time.sleep(.05)
    raise TimeoutError('Architect did not reach native victory screen')
