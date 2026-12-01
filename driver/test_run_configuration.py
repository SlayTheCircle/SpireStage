"""Prevent Dread defaults and mismatched native runs from producing false passes."""
import argparse
from contextlib import redirect_stderr
import io
import json
from pathlib import Path
import tempfile
import unittest

from acceptance_report import classify
from run_configuration import add_run_arguments, requested_run


class RunConfigurationChecks(unittest.TestCase):
    def test_dread_defaults_and_explicit_wrong_ascension(self):
        parser = argparse.ArgumentParser()
        add_run_arguments(parser)
        self.assertEqual(requested_run(parser, parser.parse_args([])), {'mode': 'standard', 'ascension': 0})
        self.assertEqual(requested_run(parser, parser.parse_args(['--mode', 'dread'])),
                         {'mode': 'dread', 'ascension': 10})
        with redirect_stderr(io.StringIO()), self.assertRaises(SystemExit):
            requested_run(parser, parser.parse_args(['--mode', 'dread', '--ascension', '0']))

    def classify_run(self, native, printed, earlier=None):
        with tempfile.TemporaryDirectory() as temporary:
            directory = Path(temporary)
            rows = []
            if earlier is not None:
                rows.append({'request': {'cmd': 'start_run'}, 'response': {'type': 'state', 'run': earlier}})
            rows.append({'request': {'cmd': 'get_state'}, 'response': {
                'type': 'state', 'run': native, 'game_over': {'victory': False}}})
            (directory / 'protocol.jsonl').write_text(''.join(json.dumps(r) + '\n' for r in rows))
            (directory / 'driver.log').write_text(json.dumps({'result': 'defeat', 'run': printed}) + '\n')
            return classify('ordinary', directory, 0, False, 0,
                            expected_run={'mode': 'dread', 'ascension': 10})

    def test_standard_cannot_pass_as_dread(self):
        actual = {'mode': 'standard', 'ascension': 10}
        self.assertEqual(self.classify_run(actual, actual)['category'], 'driver_error')

    def test_missing_native_mode_cannot_pass(self):
        self.assertEqual(self.classify_run(None, {'mode': 'dread', 'ascension': 10})['category'], 'driver_error')

    def test_stdout_cannot_forge_run_identity(self):
        actual = {'mode': 'dread', 'ascension': 10, 'seed': 'actual'}
        self.assertFalse(self.classify_run(actual, {**actual, 'seed': 'forged'})['passed'])
        self.assertTrue(self.classify_run(actual, actual)['passed'])

    def test_start_and_terminal_modes_must_both_match(self):
        actual = {'mode': 'dread', 'ascension': 10}
        earlier = {'mode': 'standard', 'ascension': 0}
        self.assertEqual(self.classify_run(actual, actual, earlier)['category'], 'driver_error')


if __name__ == '__main__':
    unittest.main()
