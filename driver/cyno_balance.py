"""Cyno balance-pass assertions on real cards and native combat commands."""
from collections import Counter


def fresh(f):
    f.debug('fight THE_INSATIABLE_BOSS')
    return f.combat()


def spawn(f, suffix, upgraded=False):
    card = f.spawn(suffix, upgraded=upgraded)
    assert card['upgrade_level'] == int(upgraded), card
    return card


def play(f, card):
    f.play(card)
    return f.combat()


def attack(f, card):
    before = f.combat()
    after = play(f, card)
    return before['enemies'][0]['hp'] - after['enemies'][0]['hp'], after


def set_power(f, suffix, amount):
    current = f.power(f.combat(), suffix)
    if current != amount:
        model_id = 'STS2_CYNO_POWER_' + suffix if suffix in ('TIMING_POWER', 'POSSESSION_POWER') else suffix
        f.debug(f'power {model_id} {amount - current} 0')


def pile(f, name):
    return f.client.rpc('get_pile', {'pile': name})['cards']


def in_pile(f, name, card):
    return any(x['uid'] == card['uid'] for x in pile(f, name))


def stats(card, **expected):
    for key, value in expected.items():
        assert card['stats_base'].get(key) == value, (key, value, card)


def select_after_play(f, card, count):
    f.play(card)
    state = f.client.wait('get_state', lambda x: bool(x.get('card_select')), seconds=20)
    choice = state['card_select']
    assert choice['max'] == count, choice
    selected = choice['options'][-count:]
    f.client.rpc('select_cards', {'cards': [x['uid'] for x in selected]})
    return selected, f.combat()


def simple_exhaust_card(f, suffix, cost, possession, extra_stats=None):
    for upgraded in (False, True):
        fresh(f)
        card = spawn(f, suffix, upgraded)
        assert card['cost'] == cost and 'Exhaust' in card['keywords'], card
        if extra_stats:
            stats(card, **extra_stats(upgraded))
        after = play(f, card)
        assert f.power(after, 'POSSESSION_POWER') == possession(upgraded), after
        assert in_pile(f, 'exhaust', card), card


def judge(f):
    for upgraded in (False, True):
        for timing, expected_damage in ((3, 8 if upgraded else 6), (1, 20 if upgraded else 12)):
            fresh(f)
            set_power(f, 'TIMING_POWER', timing)
            card = spawn(f, 'JUDGE_CIRCUMSTANCES', upgraded)
            stats(card, damage=4 if upgraded else 3, extrahits=3 if upgraded else 2)
            dealt, after = attack(f, card)
            assert dealt == expected_damage, (dealt, expected_damage, after)
            assert f.power(after, 'POSSESSION_POWER') == 1, after


def quiet(f):
    for upgraded in (False, True):
        fresh(f)
        set_power(f, 'TIMING_POWER', 4)
        card = spawn(f, 'QUIET_AUTHORITY', upgraded)
        assert card['cost'] == 0 and 'Retain' in card['keywords'], card
        f.debug('damage 20 0')
        before = f.combat()
        after = play(f, card)
        assert after['hp'] == before['hp'] + 3, (before, after)
        assert f.power(after, 'TIMING_POWER') == 2, after
        assert f.power(after, 'STRENGTH_POWER') == (2 if upgraded else 1), after


def covert(f):
    for upgraded in (False, True):
        fresh(f)
        card = spawn(f, 'COVERT_INVESTIGATION', upgraded)
        assert card['cost'] == (1 if upgraded else 2), card
        stats(card, every=2 if upgraded else 3, gain=1)
        play(f, card)
        f.debug('energy 10')
        set_power(f, 'TIMING_POWER', 2)
        for _ in range(2 if upgraded else 3):
            justice = spawn(f, 'SUMMARY_JUSTICE')
            f.play(justice)
            f.combat()
        after = f.combat()
        assert f.power(after, 'POSSESSION_POWER') == 2, after


def temporary_card(f, suffix, power_suffix, amount, damage=None):
    for upgraded in (False, True):
        fresh(f)
        if suffix == 'THUNDER_ROAR':
            set_power(f, 'TIMING_POWER', 2)
        elif suffix == 'LIGHTNING_EFFICIENCY':
            card = spawn(f, suffix, upgraded)
            play(f, card)
            card = spawn(f, 'SEIZE_THE_MOMENT')
            set_power(f, 'TIMING_POWER', 1)
        else:
            card = spawn(f, suffix, upgraded)
        if suffix == 'THUNDER_ROAR':
            card = spawn(f, suffix, upgraded)
        if suffix == 'LIGHTNING_RUSH':
            stats(card, damage=9 if upgraded else 8, stats=2 if upgraded else 1)
        elif suffix == 'THUNDER_ROAR':
            stats(card, damage=15 if upgraded else 12, strength=3 if upgraded else 2)
        dealt, after = attack(f, card)
        assert dealt == damage(upgraded), (dealt, damage(upgraded), after)
        assert f.power(after, power_suffix) == amount(upgraded), after
        f.client.rpc('end_turn')
        after = f.combat()
        assert f.power(after, power_suffix) == 0, after
        if power_suffix.endswith('STRENGTH_POWER'):
            assert f.power(after, 'STRENGTH_POWER') == 0, after
        else:
            assert f.power(after, 'DEXTERITY_POWER') == 0, after


def case_brief(f):
    for upgraded in (False, True):
        fresh(f)
        card = spawn(f, 'CASE_BRIEF', upgraded)
        stats(card, cards=1, returncards=1 if upgraded else 2)
        spawn(f, 'CYNO_DEFEND')
        spawn(f, 'CYNO_STRIKE')
        count = 1 if upgraded else 2
        f.play(card)
        choice = f.client.wait('get_state', lambda x: bool(x.get('card_select')))['card_select']
        assert choice['max'] == count, choice
        selected = choice['options'][-count:]
        # Draw pile reads are UI-sorted, and movement can change instance IDs.
        # Compare model multiplicities at the decision boundary, not hidden order.
        before = Counter(c['id'] for c in pile(f, 'draw'))
        f.client.rpc('select_cards', {'cards': [c['uid'] for c in selected]})
        after = f.combat()
        assert Counter(c['id'] for c in pile(f, 'draw')) == before + Counter(c['id'] for c in selected)
        assert f.power(after, 'POSSESSION_POWER') == 2, after


def complete_preparation(f):
    for upgraded in (False, True):
        fresh(f)
        card = spawn(f, 'COMPLETE_PREPARATION', upgraded)
        assert card['cost'] == 0 and 'Exhaust' in card['keywords'], card
        stats(card, perpossession=2 if upgraded else 3, maxcards=4 if upgraded else 3)
        for _ in range(6):
            f.spawn('CYNO_STRIKE', pile='draw')
        count = 4 if upgraded else 3
        selected, after = select_after_play(f, card, count)
        assert len(selected) == count
        assert f.power(after, 'POSSESSION_POWER') == (3 if upgraded else 2), after
        assert in_pile(f, 'exhaust', card)


def run(f):
    simple_exhaust_card(f, 'SAGES_WISDOM', 2, lambda up: 4 if up else 3,
                        lambda up: {'possession': 3 if up else 2})
    judge(f)
    simple_exhaust_card(f, 'DISCIPLINARY_NOTICE', 1, lambda up: 2,
                        lambda up: {'cards': 3 if up else 1})
    for upgraded in (False, True):
        fresh(f)
        set_power(f, 'TIMING_POWER', 1)
        card = spawn(f, 'WEIGH_SINS', upgraded)
        stats(card, damage=20 if upgraded else 15, extrapossession=2 if upgraded else 1)
        dealt, after = attack(f, card)
        assert dealt == (20 if upgraded else 15), after
        assert f.power(after, 'POSSESSION_POWER') == (4 if upgraded else 3), after
        assert in_pile(f, 'exhaust', card)
    simple_exhaust_card(f, 'RISING_ANGER', 1, lambda up: 4,
                        lambda up: {'strengthloss': 3 if up else 5, 'energyloss': 1 if up else 2})
    quiet(f)
    covert(f)
    temporary_card(f, 'LIGHTNING_EFFICIENCY', 'LIGHTNING_EFFICIENCY_DEXTERITY_POWER', lambda up: 2 if up else 1,
                   lambda up: 8)
    for upgraded in (False, True):
        fresh(f)
        card = spawn(f, 'JUDICIAL_MAJESTY', upgraded)
        assert card['cost'] == 1 and card['rarity'] == 'Uncommon', card
        stats(card, guard=3 if upgraded else 2)
    temporary_card(f, 'LIGHTNING_RUSH', 'LIGHTNING_RUSH_STRENGTH_POWER', lambda up: 2 if up else 1,
                   lambda up: 9 if up else 8)
    case_brief(f)
    for upgraded in (False, True):
        fresh(f)
        set_power(f, 'POSSESSION_POWER', 3)
        card = spawn(f, 'MYSTIC_AEGIS', upgraded)
        assert card['cost'] == (0 if upgraded else 1), card
        after = play(f, card)
        assert f.power(after, 'STRENGTH_POWER') == 3, after
        assert f.power(after, 'POSSESSION_POWER') == 0, after
    temporary_card(f, 'THUNDER_ROAR', 'THUNDER_ROAR_STRENGTH_POWER', lambda up: 3 if up else 2,
                   lambda up: 15 if up else 12)
    complete_preparation(f)
    for upgraded in (False, True):
        fresh(f)
        card = spawn(f, 'GENTLE_ENDING', upgraded)
        assert card['cost'] == (0 if upgraded else 1) and 'Retain' in card['keywords'], card
        stats(card, energy=2)
        after = play(f, card)
        assert after['energy'] == (5 if upgraded else 4), after
        assert in_pile(f, 'draw', card)
    return ['base and upgraded balance checks for all 15 adjusted cards']
