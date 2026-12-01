"""Native Dominion assertions; all state preparation is explicitly a recovery fixture."""
import time


def knowledge(f, hold_seconds):
    for model in ('AMNESIA', 'SLOTH'):
        f.configure('KNOWLEDGE_DEMON')
        f.debug('fight SHRINKER_BEETLE_WEAK')
        state = f.client.wait('get_state', lambda r: bool(r.get('card_select')))
        choice = state['card_select']
        assert choice['min'] == choice['max'] == 1 and not choice['cancelable'], choice
        assert f.client.rpc('select_cards', {'cards': []}, allow_error=True)['type'] == 'error'
        assert f.client.rpc('cancel_selection', allow_error=True)['type'] == 'error'
        if model == 'AMNESIA':
            deadline = time.monotonic() + hold_seconds
            while time.monotonic() < deadline:
                assert f.client.rpc('get_state')['card_select'] == choice
                time.sleep(min(1, max(0, deadline - time.monotonic())))
        card = next(c for c in choice['options'] if c['id'] == 'CARD.' + model)
        f.client.rpc('select_cards', {'cards': [card['uid']]})
        combat = f.combat()
        assert f.power(combat, model + '_POWER') > 0, combat
        if model == 'AMNESIA':
            assert combat['energy'] == combat['max_energy'] - 1 and len(combat['hand']) == 3, combat
        else:
            f.debug('energy 20')
            cards = [f.card('DEFEND_IRONCLAD') for _ in range(4)]
            for card in cards[:3]:
                f.play(card)
            fourth = next(c for c in f.combat()['hand'] if c['uid'] == cards[3]['uid'])
            assert not fourth['can_play'] and fourth['prevented_by'] == 'POWER.SLOTH_POWER', fourth
            assert f.client.rpc('play_card', {'card': fourth['uid']}, allow_error=True)['type'] == 'error'
            assert f.power(f.end_turn(), 'SLOTH_POWER', display=True) == 0


def read_invariance(f):
    before = f.save('before-reads')
    for _ in range(3):
        for command in ('get_state', 'get_map', 'get_deck'):
            f.client.rpc(command)
    after = f.save('after-reads')
    for key in ('players', 'rng', 'odds', 'acts', 'game_mode', 'ascension', 'visited_map_coords'):
        assert before[key] == after[key], ('read changed', key)
    f.checkpoint('room-boundary')


def dominions(f, hold_seconds):
    simple = [('CEREMONIAL_BEAST', 'RITUAL_POWER', 1, True), ('THE_KIN', 'WEAK_POWER', 2, False),
              ('KAISER_CRAB', 'PLATING_POWER', 7, True), ('TEST_SUBJECT', 'STRENGTH_POWER', 3, True)]
    for boss, power, amount, enemy in simple:
        combat = f.fight(boss)
        assert combat['dominion']['active_in_combat'], combat['dominion']
        assert f.power(combat, power, enemy=enemy) == amount, combat
        if boss == 'THE_KIN':
            assert f.power(combat, 'FRAIL_POWER') == 2
        yield boss
    combat = f.fight('VANTOM')
    assert f.power(combat, 'SLIPPERY_POWER', enemy=True) == 1
    card = f.card('STRIKE_IRONCLAD')
    before = f.combat()
    f.play(card)
    after = f.combat()
    assert before['enemies'][0]['hp'] - after['enemies'][0]['hp'] == 1
    assert f.power(after, 'SLIPPERY_POWER', enemy=True) == 0
    yield 'VANTOM limit applies to actual damage'
    combat = f.fight('WATERFALL_GIANT')
    assert f.power(combat, 'EXPLOSIVE_POWER', enemy=True) == 4
    # Isolate death damage from Burning Blood's subsequent victory heal.
    f.debug('relic remove BURNING_BLOOD')
    f.debug('kill all')
    state = f.client.wait('get_state', lambda r: bool(r.get('rewards_screen')))
    assert combat['hp'] - state['player']['hp'] == 4
    yield 'WATERFALL_GIANT explosion settles before rewards'
    f.fight('SOUL_FYSH')
    assert sum(c['id'] == 'CARD.BECKON' for c in f.cards()) == 1
    yield 'SOUL_FYSH generated card is publicly readable'
    f.fight('LAGAVULIN_MATRIARCH')
    combat = f.end_turn()
    assert f.power(combat, 'STRENGTH_POWER') == f.power(combat, 'DEXTERITY_POWER') == -1
    assert f.power(combat, 'LAGAVULIN_MATRIARCH_DOMINION_POWER') == 0
    yield 'LAGAVULIN_MATRIARCH first-turn trigger'
    combat = f.fight('THE_INSATIABLE')
    f.debug('power STRENGTH_POWER -100 1')
    for damage in (3, 4):
        combat = f.combat()
        assert f.power(combat, 'INSATIABLE_DOMINION_POWER', display=True) == damage
        after = f.end_turn()
        assert combat['hp'] - after['hp'] == damage, (combat, after)
    yield 'INSATIABLE dynamic counter and native damage'
    combat = f.fight('QUEEN')
    assert f.power(combat, 'YOU_ARE_MINE_POWER') == 3
    combat = f.end_turn()
    assert all(f.power(combat, p + '_POWER') == 3 for p in ('WEAK', 'VULNERABLE', 'FRAIL'))
    assert f.power(combat, 'YOU_ARE_MINE_POWER') == 0
    yield 'QUEEN second-turn trigger'
    f.fight('AEONGLASS')
    assert sum(c['id'] == 'CARD.WITHER' for c in f.cards()) == 1
    f.end_turn()
    assert sum(c['id'] == 'CARD.WITHER' for c in f.cards()) == 2
    yield 'AEONGLASS native draw-time generation'
    knowledge(f, hold_seconds)
    yield 'KNOWLEDGE_DEMON both mandatory choices and Sloth limits'
