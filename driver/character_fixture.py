"""Explicit debug fixtures shared by the seven character mechanism checks."""
import json
import time

from full_run import choose_pending


class CharacterFixture:
    def __init__(self, client, character):
        self.client = client
        self.character = character
        self.codex = client.rpc('get_codex')
        self.choices = []

    def debug(self, command):
        return self.client.rpc('debug_console', {'command': command})

    def opening(self):
        deadline = time.monotonic() + 45
        while time.monotonic() < deadline:
            state = self.client.rpc('get_state')
            if choose_pending(self.client, state):
                continue
            if state.get('rewards_screen'):
                self.client.rpc('skip_rewards')
            elif state.get('event'):
                event = state['event']
                if event['finished']:
                    self.client.rpc('leave')
                elif (event.get('dialogue') or {}).get('has_more'):
                    self.client.rpc('advance_dialogue')
                else:
                    options = [x for x in event['options'] if x['enabled']]
                    if options:
                        self.client.rpc('choose_event', {'option_index': options[0]['index']})
                    else:
                        time.sleep(.05)
            elif state['status'] == 'map':
                return
            else:
                time.sleep(.05)
        raise TimeoutError('opening decisions did not settle')

    def checkpoint(self, directory):
        # Native room-boundary restoration is a separate fixture, not ordinary play.
        path = directory / 'checkpoint.json'
        self.client.rpc('save_checkpoint', {'path': str(path)})
        before = json.loads(path.read_text())
        self.client.rpc('load_checkpoint', {'path': str(path)})
        after_path = directory / 'restored.json'
        self.client.rpc('save_checkpoint', {'path': str(after_path)})
        after = json.loads(after_path.read_text())
        for key in ('players', 'rng', 'odds', 'current_act_index', 'visited_map_coords'):
            assert before[key] == after[key], f'checkpoint changed {key}'

    def combat(self):
        deadline = time.monotonic() + 30
        while time.monotonic() < deadline:
            state = self.client.rpc('get_state')
            if state.get('card_select'):
                choice = state['card_select']
                count = max(choice['min'], min(1, choice['max']))
                selected = choice['options'][-count:] if count else []
                self.choices.append({'options': len(choice['options']), 'selected': selected})
                self.client.rpc('select_cards', {'cards': [x['uid'] for x in selected]})
                continue
            if choose_pending(self.client, state):
                continue
            result = self.client.rpc('get_combat')
            if result.get('phase') == 'Play':
                assert not result.get('mechanic_export_error'), result
                return result
            time.sleep(.05)
        raise TimeoutError('combat did not reach Play')

    def spawn(self, suffix, *, upgraded=False, pile='hand'):
        model = next(x for x in self.codex['cards'] if x['id'].endswith('_' + suffix))
        if pile != 'hand':
            before = {x['uid'] for x in self.client.rpc('get_pile', {'pile': pile})['cards']}
            self.debug('card ' + model['id'].removeprefix('CARD.') + ' ' + pile)
            return next(x for x in self.client.rpc('get_pile', {'pile': pile})['cards'] if x['uid'] not in before)
        before = {x['uid'] for x in self.combat()['hand']}
        self.debug('card ' + model['id'].removeprefix('CARD.'))
        card = next(x for x in self.combat()['hand'] if x['uid'] not in before)
        if upgraded:
            hand = self.combat()['hand']
            index = next(i for i, x in enumerate(hand) if x['uid'] == card['uid'])
            self.debug(f'upgrade {index}')
            card = next(x for x in self.combat()['hand'] if x['uid'] == card['uid'])
        return card

    def play(self, card, *, target=None):
        combat = self.combat()
        args = {'card': card['uid']}
        if card['target_type'] == 'AnyEnemy':
            args['target'] = target if target is not None else next(x['uid'] for x in combat['enemies'] if x['targetable'])
        self.client.rpc('play_card', args)

    @staticmethod
    def power(combat, suffix, *, enemy=False):
        powers = combat['enemies'][0]['powers'] if enemy else combat['player_powers']
        return sum(x['amount'] for x in powers or [] if x['id'].endswith(suffix))

    def damage(self, card, *, expected_damage=None):
        before = self.combat()
        card = next(x for x in before['hand'] if x['uid'] == card['uid'])
        target = next(x for x in before['enemies'] if x['targetable'])
        if expected_damage is None:
            preview = next(x for x in card['damage_by_target'] if x['target_uid'] == target['uid'])
            if 'total_damage' in preview:
                expected_damage = preview['total_damage']
            else:
                # HitCount is the native fixed hit-count preview. Arbitrary Mod
                # branches (e.g. conditional extra hits) need an explicit oracle.
                hits = preview.get('repeat', card['stats_base'].get('hitcount', 1))
                expected_damage = preview['damage'] * hits
        self.play(card, target=target['uid'])
        after = self.combat()
        remaining = next(x for x in after['enemies'] if x['uid'] == target['uid'])
        actual = target['hp'] - remaining['hp']
        assert actual == expected_damage, f'damage expected={expected_damage}, actual={actual}'
        return after
