"""Small native gameplay assertions, with debug used only to prepare test cards."""


def dehya(f):
    before = f.combat()
    assert f.power(before, 'PLATING_POWER') >= 5, 'starter did not grant plating'
    card = f.spawn('SEARING_BLOOD')
    before = f.combat()
    f.play(card)
    after = f.combat()
    assert after['hp'] == before['hp'] - 2, 'self HP loss did not settle'
    assert f.power(after, 'SEARING_BLOOD_STRENGTH_POWER') == 2
    assert f.power(after, 'SEARING_BLOOD_DEXTERITY_POWER') == 2
    f.client.rpc('end_turn')
    after = f.combat()
    assert f.power(after, 'SEARING_BLOOD_STRENGTH_POWER') == 0
    assert f.power(after, 'SEARING_BLOOD_DEXTERITY_POWER') == 0
    return ['starter plating', 'self HP loss', 'temporary strength/dexterity expire']


def navia(f):
    reload_card = f.spawn('QUICK_RELOAD')
    volley = f.spawn('VOLLEY_FIRE')
    f.play(reload_card)
    loaded = f.combat()
    amount = f.power(loaded, 'LOAD_POWER')
    assert amount >= 2, 'reload did not grant load'
    power = next(x for x in loaded['player_powers'] if x['id'].endswith('LOAD_POWER'))
    assert str(amount) in power['description'] and power['hover_tips']
    after = f.damage(volley)
    assert f.power(after, 'LOAD_POWER') == 0, 'volley did not consume load'
    return ['load gain and readable count', 'volley preview matches damage', 'load consumption']


def charlotte(f):
    kacha = f.spawn('CHARLOTTE_KACHA')
    target = f.spawn('CHARLOTTE_STRIKE')
    f.play(kacha)
    state = f.client.wait('get_state', lambda x: bool(x.get('card_select')))
    choice = state['card_select']
    assert choice['min'] == 1 and any(x['uid'] == target['uid'] for x in choice['options'])
    f.client.rpc('select_cards', {'cards': [target['uid']]})
    f.combat()
    exhausted = f.client.rpc('get_pile', {'pile': 'exhaust'})['cards']
    drawn = f.client.rpc('get_pile', {'pile': 'draw'})['cards']
    assert any(x['uid'] == target['uid'] for x in exhausted), 'snapshot did not exhaust selected instance'
    assert any(x['id'] == target['id'] and x.get('affliction') and 'Exhaust' in x['keywords'] for x in drawn), 'snapshot memento missing'
    return ['explicit snapshot selection', 'original instance exhausted', 'memento created in draw pile']


def cyno(f):
    before = f.combat()
    assert f.power(before, 'TIMING_POWER') == 1
    assert f.power(before, 'POSSESSION_POWER') >= 1
    timing = f.spawn('SEIZE_THE_MOMENT')
    justice = f.spawn('SUMMARY_JUSTICE')
    f.play(timing)
    after = f.combat()
    assert f.power(after, 'TIMING_POWER') == 2
    assert f.power(after, 'WEAK_POWER', enemy=True) >= 1
    assert f.power(after, 'VULNERABLE_POWER', enemy=True) >= 1
    block = after['block']
    f.play(justice)
    after = f.combat()
    assert after['block'] >= block + 4, 'timing-2 justice did not grant block'
    assert f.power(after, 'TIMING_POWER') == 2, 'justice advanced timing'
    return ['starter timing/possession', 'timing-1 debuffs and advance', 'justice at timing 2']


def ayaka(f):
    light = f.spawn('AYAKA_STRIKE')
    heavy = f.spawn('BINGHUA_BLOOM')
    after = f.damage(light)
    assert f.power(after, 'VULNERABLE_POWER', enemy=True) == 1, 'first Light effect missing'
    strength = f.power(after, 'STRENGTH_POWER')
    after = f.damage(heavy)
    assert f.power(after, 'STRENGTH_POWER') == strength + 1, 'second Heavy effect missing'
    return ['Light damage and vulnerable', 'Heavy damage and strength', 'both damage previews match']


def linnea(f):
    before = f.combat()
    lumi = next(x for x in before['hand'] if x['id'].endswith('_LUMI'))
    assert not lumi['can_play'], 'starter Lumi was enabled without a source'
    training = f.spawn('TRAINING_BEGINS')
    enable = f.spawn('LUMI_GO')
    f.play(training)
    after = f.combat()
    assert f.power(after, 'ENCOURAGEMENT_POWER') == 8
    f.play(enable)
    after = f.combat()
    lumi = next(x for x in after['hand'] if x['uid'] == lumi['uid'])
    assert lumi['can_play'] and lumi['stats']['damage'] >= 13
    f.damage(lumi)
    f.debug('relic remove STS2_LINNEA_RELIC_ADVENTURE_NOTES')
    f.debug('relic add STS2_LINNEA_RELIC_CONCH_GANG_LEGACY')
    f.debug('fight shrinker_beetle_weak')
    refined = f.combat()
    legacy_lumi = next(x for x in refined['hand'] if x['id'].endswith('_LUMI'))
    assert legacy_lumi['upgrade_level'] == 1, 'refined relic did not generate upgraded Lumi'
    assert f.power(refined, 'ENCOURAGEMENT_POWER') == 4, 'refined relic did not grant opening Encourage 4'
    assert sum(x['id'].endswith('_LUMI') for x in refined['hand']) == 1, 'refined relic generated duplicate Lumi'
    f.client.rpc('end_turn')
    next_turn = f.combat()
    assert f.power(next_turn, 'ENCOURAGEMENT_POWER') == 6, 'refined relic did not grant Encourage 4 on the next turn'
    assert sum(x['id'].endswith('_LUMI') for x in next_turn['hand']) == 1, 'turn-start Encourage duplicated Lumi'
    return ['starter companion disabled', 'encouragement', 'Lumi enabled and damage matches preview',
            'refined relic generates one Lumi+', 'refined relic grants opening Encourage 4',
            'refined relic grants Encourage each turn without duplicating Lumi']


def varka(f):
    assert f.choices and f.choices[0]['options'] == 2, 'starter did not request a two-token choice'
    selected = f.choices[0]['selected'][0]
    combat = f.combat()
    token = next(x for x in combat['hand'] if x['id'] == selected['id'])
    f.play(token)
    after = f.combat()
    assert any(x['id'].endswith('_MEMORY_POWER') for x in after['player_powers']), 'selected remembrance was not entered'
    fiery = f.spawn('FIERY_MEMORY')
    if not any(x['id'].endswith('FIERY_MEMORY_POWER') for x in after['player_powers']):
        f.play(fiery)
    after = f.combat()
    assert f.power(after, 'STRENGTH_POWER') >= 3
    strength = f.power(after, 'STRENGTH_POWER')
    chilly = f.spawn('CHILLY_MEMORY')
    f.play(chilly)
    after = f.combat()
    assert f.power(after, 'FIERY_MEMORY_POWER') == 0
    assert f.power(after, 'CHILLY_MEMORY_POWER') == 1
    assert f.power(after, 'STRENGTH_POWER') == strength - 3, 'fiery strength was not removed on switching'
    assert sum(x['id'].endswith('_MEMORY_POWER') for x in after['player_powers']) == 1
    return ['starter explicit token choice', 'enter fiery memory/strength', 'switch memory removes previous state']


CHECKS = {f.__name__: f for f in (dehya, navia, charlotte, cyno, ayaka, linnea, varka)}
