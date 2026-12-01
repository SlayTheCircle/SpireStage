"""Regressions for relative host paths and multi-hit fixture false positives."""
import json
import os
from pathlib import Path
import tempfile
import unittest
from unittest.mock import Mock, patch

from acceptance_host import Host, configuration
from character_fixture import CharacterFixture


class HostPaths(unittest.TestCase):
    def test_relative_host_paths_are_absolute_before_launch(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            (root / 'case').mkdir()
            with patch('os.getcwd', return_value=str(root)):
                host = Host(({}, Path('engine'), Path('game')), Path('case/../case'), 0)
            with patch('acceptance_host.subprocess.Popen', side_effect=RuntimeError('captured launch')) as launch:
                try:
                    with self.assertRaisesRegex(RuntimeError, 'captured launch'):
                        host.start(0)
                    args, kwargs = launch.call_args
                    self.assertEqual(args[0][0], str(root / 'engine'))
                    self.assertEqual(args[0][3], str(root / 'game'))
                    self.assertEqual(kwargs['env']['XDG_DATA_HOME'], str(root / 'case/userdata'))
                    settings = root / 'case/userdata/SlayTheSpire2/default/1/settings.save'
                    self.assertTrue(json.loads(settings.read_text())['mod_settings']['mods_enabled'])
                finally:
                    host.stop()

    def test_runtime_env_paths_are_relative_to_repository(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            (root / 'runtime').mkdir()
            (root / 'runtime/game').touch()
            (root / 'runtime/SlayTheSpire2.pck').touch()
            (root / 'local_dev').mkdir()
            (root / 'local_dev/runtime.env').write_text(
                'STS2_RUNTIME_DIR=runtime\nSTS2_EXECUTABLE=runtime/game\n'
                'STS2_PROJECT_DIR=runtime\nSTS2_USERDATA_DIR=seed-userdata\n')
            with patch('acceptance_host.ROOT', root), patch.dict(os.environ, {}, clear=True):
                env, executable, project = configuration()
            self.assertEqual(executable, root / 'runtime/game')
            self.assertEqual(project, root / 'runtime')
            self.assertEqual(env['STS2_USERDATA_DIR'], str(root / 'seed-userdata'))

    def test_process_overrides_new_file_which_overrides_legacy(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            (root / 'local_dev').mkdir()
            (root / 'game dir').mkdir()
            (root / 'game dir/project.godot').touch()
            (root / 'game dir/game.exe').touch()
            (root / 'local_dev/runtime.env').write_text('STS2_PROJECT_DIR=old\n')
            (root / '.local-dev.env').write_text(
                'STS2_PROJECT_DIR="game dir"\nSTS2_EXECUTABLE=wrong\n')
            with patch('acceptance_host.ROOT', root), patch.dict(
                os.environ, {'STS2_EXECUTABLE': 'game dir/game.exe'}, clear=True
            ):
                _, executable, project = configuration()
            self.assertEqual(executable, root / 'game dir/game.exe')
            self.assertEqual(project, root / 'game dir')


class DamageAssertions(unittest.TestCase):
    def fixture(self, preview, actual, *, hitcount=1, reorder=False):
        card = {'uid': 1, 'stats_base': {'hitcount': hitcount}, 'damage_by_target': [
            {'target_uid': 2, **preview}]}
        before = {'hand': [card], 'enemies': [{'uid': 2, 'hp': 100, 'targetable': True}]}
        after = {'enemies': [{'uid': 2, 'hp': 100 - actual}]}
        if reorder:
            after['enemies'].insert(0, {'uid': 99, 'hp': 500})
        fixture = CharacterFixture.__new__(CharacterFixture)
        fixture.combat = Mock(side_effect=[before, after])
        fixture.play = Mock()
        return fixture, card

    def test_native_fixed_hitcount_and_repeat(self):
        for preview, hitcount in [({'damage': 5}, 2), ({'damage': 5, 'repeat': 2}, 1)]:
            with self.subTest(preview=preview):
                fixture, card = self.fixture(preview, 10, hitcount=hitcount)
                fixture.damage(card)
                fixture.play.assert_called_once_with(card, target=2)

    def test_total_preview_takes_precedence_without_per_hit_field(self):
        fixture, card = self.fixture({'total_damage': 12}, 12)
        fixture.damage(card)

    def test_zero_total_is_not_replaced_by_per_hit_damage(self):
        fixture, card = self.fixture({'damage': 5, 'total_damage': 0}, 0)
        fixture.damage(card)

    def test_comparing_only_one_hit_must_fail(self):
        fixture, card = self.fixture({'damage': 5, 'repeat': 2}, 5)
        with self.assertRaisesRegex(AssertionError, 'expected=10, actual=5'):
            fixture.damage(card)

    def test_target_matching_survives_enemy_list_reordering(self):
        fixture, card = self.fixture({'damage': 5}, 5, reorder=True)
        fixture.damage(card)

    def test_conditional_attack_requires_an_explicit_oracle(self):
        fixture, card = self.fixture({'damage': 3}, 12)
        fixture.damage(card, expected_damage=12)


if __name__ == '__main__':
    unittest.main()
