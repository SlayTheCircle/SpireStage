"""Explicit checkpoint/debug setup for native Dread regressions; never ordinary-run evidence."""
from copy import deepcopy
import json

from character_fixture import CharacterFixture


class DreadFixture:
    def __init__(self, client, directory):
        self.client = client
        self.directory = directory
        self.expected = {'mode': 'dread', 'ascension': 10}
        client.rpc('start_run', {'character': 'ironclad', **self.expected,
                                 'seed': 'dread-regression-1', 'lang': 'zhs'})
        CharacterFixture(client, 'ironclad').opening()
        self.baseline = self.save('baseline')

    def debug(self, command):
        return self.client.rpc('debug_console', {'command': command})

    def save(self, name):
        path = self.directory / (name + '.json')
        self.client.rpc('save_checkpoint', {'path': str(path)})
        return json.loads(path.read_text())

    def configure(self, boss, second=None):
        # Synthetic boss configuration is fixture preparation, not a playable-run result.
        data = deepcopy(self.baseline)
        rooms = data['acts'][data['current_act_index']]['rooms']
        rooms['boss_id'] = 'ENCOUNTER.' + boss + '_BOSS'
        rooms['second_boss_id'] = 'ENCOUNTER.' + second + '_BOSS' if second else None
        path = self.directory / ('fixture-' + boss.lower() + '.json')
        path.write_text(json.dumps(data) + '\n')
        state = self.client.rpc('load_checkpoint', {'path': str(path)})
        assert state['run']['mode'] == 'dread' and state['run']['ascension'] == 10, state
        assert state['dominion']['source_boss']['id'] == (rooms['second_boss_id'] or rooms['boss_id']), state
        assert state['dominion']['description'] and not state['dominion']['active_in_combat'], state
        return state

    def fight(self, boss, encounter='SHRINKER_BEETLE_WEAK'):
        self.configure(boss)
        self.debug('fight ' + encounter)
        return self.combat()

    def combat(self, turn=None):
        result = self.client.wait('get_combat', lambda r: r.get('phase') == 'Play'
                                  and (turn is None or r['turn'] > turn))
        assert result['run']['mode'] == 'dread' and result['run']['ascension'] == 10, result
        return result

    def end_turn(self):
        turn = self.combat()['turn']
        self.client.rpc('end_turn')
        return self.combat(turn)

    def card(self, model):
        before = {c['uid'] for c in self.combat()['hand']}
        self.debug('card ' + model)
        return next(c for c in self.combat()['hand'] if c['uid'] not in before)

    def play(self, card):
        before = self.combat()
        args = {'card': card['uid']}
        if card['target_type'] == 'AnyEnemy':
            args['target'] = next(e['uid'] for e in before['enemies'] if e['targetable'])
        return self.client.rpc('play_card', args)

    def cards(self):
        result = list(self.combat()['hand'])
        for pile in ('draw', 'discard', 'exhaust'):
            result.extend(self.client.rpc('get_pile', {'pile': pile})['cards'])
        return result

    def finish_boss(self):
        for _ in range(12):
            self.debug('kill all')
            def ready(state):
                if state.get('rewards_screen'):
                    return True
                combat = self.client.rpc('get_combat', allow_error=True)
                return combat.get('phase') == 'Play' and state['combat_in_progress']
            state = self.client.wait('get_state', ready)
            if state.get('rewards_screen'):
                assert not state.get('game_over'), state
                self.client.rpc('skip_rewards')
                return
            combat = self.client.rpc('get_combat')
            if not any(e['targetable'] for e in combat['enemies']):
                # Test Subject revives through the native enemy turn, while dead
                # but still present. Empty live targets are not combat victory.
                self.client.rpc('end_turn')
                self.client.wait('get_combat', lambda r: r.get('phase') == 'Play'
                                 and any(e['targetable'] for e in r['enemies']))
        raise AssertionError('boss fixture did not reach native rewards')

    @staticmethod
    def power(combat, suffix, enemy=False, display=False):
        powers = combat['enemies'][0]['powers'] if enemy else combat['player_powers']
        return sum(p['display_amount' if display else 'amount'] for p in powers or [] if p['id'].endswith(suffix))

    def bane_count(self):
        return sum(c['id'] == 'CARD.ASCENDERS_BANE' for c in self.client.rpc('get_deck')['cards'])

    def checkpoint(self, name):
        before = self.save(name)
        mapping = self.client.rpc('get_map')
        self.client.rpc('load_checkpoint', {'path': str(self.directory / (name + '.json'))})
        after = self.save(name + '-restored')
        for key in ('players', 'rng', 'odds', 'current_act_index', 'game_mode', 'ascension'):
            assert before[key] == after[key], ('restore changed', key)
        assert before.get('visited_map_coords', []) == after.get('visited_map_coords', [])
        # Native SavedActMap changes internal CanModify flags on restoration.
        # Protect the public graph and generated room/boss identities separately.
        assert self.client.rpc('get_map') == mapping, 'restore changed public map/rules'
        for original, restored in zip(before['acts'], after['acts'], strict=True):
            assert original['id'] == restored['id'] and original['rooms'] == restored['rooms']
