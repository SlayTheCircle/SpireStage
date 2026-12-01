"""Reject stale refs before building or replacing the reference assemblies."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest


class BuildVersionChecks(unittest.TestCase):
    def fixture(self, root):
        (root / 'scripts').mkdir()
        script = root / 'scripts/build-mod.sh'
        shutil.copy2(Path(__file__).resolve().parents[1] / 'scripts/build-mod.sh', script)
        shutil.copy2(Path(__file__).resolve().parents[1] / 'scripts/local-env.sh', script.parent)
        manifest = root / 'src/Sts2Harness/Sts2Harness.json'
        manifest.parent.mkdir(parents=True)
        manifest.write_text(json.dumps({'min_game_version': '0.113.1'}))
        refs = root / 'local_dev/refs'
        refs.mkdir(parents=True)
        (refs / 'sts2.dll').write_bytes(b'original reference')
        (refs / 'release_info.json').write_text(json.dumps({'version': 'v0.113.0'}))
        return script, refs

    def test_old_cached_refs_refuse_build(self):
        with tempfile.TemporaryDirectory() as temporary:
            script, refs = self.fixture(Path(temporary))
            result = subprocess.run(['bash', str(script), '--build-only'], capture_output=True, text=True,
                                    env={**os.environ, 'GAME_REFS_DIR': str(refs)})
            self.assertNotEqual(result.returncode, 0)
            self.assertIn('目标为 0.113.1', result.stderr)

    def test_old_game_input_does_not_overwrite_refs(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            script, refs = self.fixture(root)
            data = root / 'game/data'
            data.mkdir(parents=True)
            (data / 'sts2.dll').write_bytes(b'wrong game reference')
            (data.parent / 'release_info.json').write_text(json.dumps({'version': 'v0.113.0'}))
            result = subprocess.run(['bash', str(script), '--refresh-refs', '--build-only'], capture_output=True,
                                    text=True, env={**os.environ, 'GAME_REFS_DIR': str(refs),
                                                   'STS2_GAME_DATA_DIR': str(data)})
            self.assertNotEqual(result.returncode, 0)
            self.assertIn('未覆盖引用', result.stderr)
            self.assertEqual((refs / 'sts2.dll').read_bytes(), b'original reference')


if __name__ == '__main__':
    unittest.main()
