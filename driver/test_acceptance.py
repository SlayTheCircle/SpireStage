"""Failure-path checks for unattended execution; no game files required."""
import json
import os
from pathlib import Path
import socket
import subprocess
import sys
import tempfile
import threading
import unittest
from unittest.mock import patch

import acceptance_batch
from acceptance_host import Host
from acceptance_report import classify
from client import Client


class AcceptanceFailures(unittest.TestCase):
    def test_disconnect_retains_request_without_replay(self):
        requests = []
        with tempfile.TemporaryDirectory() as temporary, socket.socket() as server:
            server.bind(('127.0.0.1', 0))
            server.listen()
            def disconnect():
                connection, _ = server.accept()
                with connection, connection.makefile('rb') as reader:
                    requests.append(json.loads(reader.readline()))
            thread = threading.Thread(target=disconnect)
            thread.start()
            path = Path(temporary) / 'protocol.jsonl'
            c = Client(server.getsockname()[1], path, connect_timeout=0)
            try:
                with self.assertRaisesRegex(RuntimeError, 'connection closed'):
                    c.rpc('play_card', {'card': 7})
            finally:
                c.close()
            thread.join(timeout=2)
            self.assertEqual(requests, [{'cmd': 'play_card', 'args': {'card': 7}}])
            record = json.loads(path.read_text())
            self.assertEqual(record['request'], requests[0])
            self.assertIsNone(record['response'])

    def test_occupied_listener_is_not_contacted_or_replaced(self):
        with tempfile.TemporaryDirectory() as temporary, socket.socket() as server:
            server.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
            server.bind(('127.0.0.1', 0))
            server.listen()
            host = Host(({}, Path('/does-not-exist'), Path(temporary)), Path(temporary), server.getsockname()[1])
            with self.assertRaises(OSError):
                host.start(.1)
            self.assertIsNone(host.process)

    def test_unreachable_host_is_terminated(self):
        with tempfile.TemporaryDirectory() as temporary, socket.socket() as server:
            server.bind(('127.0.0.1', 0))
            port = server.getsockname()[1]
            # Bound but not listening: deterministic refusal without using the game's port.
            host = Host(({}, Path(sys.executable), Path(temporary)), Path(temporary), port)
            host.process = subprocess.Popen([sys.executable, '-c', 'import time; time.sleep(60)'], start_new_session=True)
            result = host.stop()
            self.assertEqual(result['termination'], 'terminated')
            self.assertIsNotNone(host.process.poll())

    def test_worker_timeout_kills_worker_and_preserves_output(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            (root / 'driver').mkdir()
            (root / 'driver/full_run.py').write_text('import os, time\nprint(os.getpid(), flush=True)\ntime.sleep(60)\n')
            with patch.object(acceptance_batch, 'ROOT', root):
                code, expired, _ = acceptance_batch.run_phase('ordinary', 'navia', root / 'case', 1, .3, 'test')
            self.assertIsNone(code)
            self.assertTrue(expired)
            pid = int((root / 'case/driver.log').read_text())
            with self.assertRaises(ProcessLookupError):
                os.kill(pid, 0)
            self.assertTrue((root / 'case/command.json').exists())

    def test_ordinary_defeat_requires_no_recovery_and_no_errors(self):
        with tempfile.TemporaryDirectory() as temporary:
            directory = Path(temporary)
            (directory / 'driver.log').write_text('{"result":"defeat","floor":3}\n')
            log = directory / 'protocol.jsonl'
            log.write_text('{"request":{"cmd":"get_state"},"response":{"type":"state","game_over":{"victory":false}}}\n')
            self.assertTrue(classify('ordinary', directory, 0, False, 0)['passed'])
            with log.open('a') as out:
                out.write('{"request":{"cmd":"debug_force_leave"},"response":{"type":"state"}}\n')
            self.assertEqual(classify('ordinary', directory, 0, False, 0)['category'], 'driver_error')

    def test_stdout_alone_cannot_claim_ordinary_success(self):
        with tempfile.TemporaryDirectory() as temporary:
            directory = Path(temporary)
            (directory / 'driver.log').write_text('{"result":"victory"}\n')
            self.assertFalse(classify('ordinary', directory, 0, False, 0)['passed'])
            (directory / 'protocol.jsonl').write_text('{"request":')
            self.assertEqual(classify('ordinary', directory, None, True, None)['category'], 'timeout')

    def test_batch_continues_and_reports_failure(self):
        with tempfile.TemporaryDirectory() as temporary:
            directory = Path(temporary) / 'batch'
            outcomes = [{'character': 'dehya', 'category': 'host_crash'}, {'character': 'navia', 'category': 'pass'}]
            with patch.object(sys, 'argv', ['acceptance_batch.py', '--characters', 'dehya', 'navia', '--output', str(directory)]), \
                 patch.object(acceptance_batch, 'configuration', return_value=({}, Path('/unused'), Path('/unused'))), \
                 patch.object(acceptance_batch, 'inventory', return_value=[]), \
                 patch.object(acceptance_batch, 'run_character', side_effect=outcomes):
                self.assertEqual(acceptance_batch.main(), 1)
            report = json.loads((directory / 'report.json').read_text())
            self.assertEqual(report['status'], 'failed')
            self.assertEqual(len(report['characters']), 2)

    def test_stack_attribution_and_unknown_crash_remain_distinct(self):
        with tempfile.TemporaryDirectory() as temporary:
            directory = Path(temporary)
            for namespace, expected in [('NaviaMod.Content.Cards.X', 'mod_error'),
                                        ('Sts2Harness.Commands.X', 'harness_error'), ('MegaCrit.Sts2.X', 'unclassified_failure')]:
                row = {'request': {'cmd': 'play_card'}, 'response': {'type': 'error', 'stack_trace': ' at ' + namespace + '()'}}
                (directory / 'protocol.jsonl').write_text(json.dumps(row) + '\n')
                self.assertEqual(classify('ordinary', directory, 1, False, None)['category'], expected)
            self.assertEqual(classify('ordinary', directory, 1, False, -11)['category'], 'host_crash')


if __name__ == '__main__':
    unittest.main()
