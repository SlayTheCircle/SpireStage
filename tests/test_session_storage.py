import json
import os
from pathlib import Path
import tempfile
from types import SimpleNamespace
import unittest
from unittest.mock import patch

from spirestage.host import launch


class SessionStorage(unittest.TestCase):
    def test_success_and_startup_failure_release_only_owned_files(self):
        for failed in (False, True):
            with self.subTest(failed=failed), tempfile.TemporaryDirectory() as temp:
                root = Path(temp)
                game, host, sessions, roaming = [root / name for name in ("game", "host", "sessions", "roaming")]
                for folder in (game, host, sessions, roaming):
                    folder.mkdir()
                (sessions / "keep").touch()
                exe = "SlayTheSpire2.exe" if os.name == "nt" else "SlayTheSpire2"
                (game / exe).touch()
                (game / "SlayTheSpire2.pck").touch()
                (game / "release_info.json").write_text('{"version":"v0.114.0"}')
                (host / "Sts2Harness.json").write_text('{"min_game_version":"0.114.0"}')
                (host / "Sts2Harness.dll").touch()
                args = SimpleNamespace(game=game, host=host, sessions=sessions, port=0, mode="test", renderer="opengl", mod=[])

                def run(command, cwd, env):
                    self.assertIn("--headless", command)
                    self.assertIn("gl_compatibility", command)
                    self.assertTrue((cwd / "mods/Sts2Harness/Sts2Harness.dll").is_file())
                    if failed:
                        raise OSError("startup failed")
                    return SimpleNamespace(returncode=0)

                with patch.dict(os.environ, APPDATA=str(roaming)), patch("spirestage.host.subprocess.run", side_effect=run):
                    if failed:
                        with self.assertRaises(OSError):
                            launch(args)
                    else:
                        self.assertEqual(launch(args), 0)
                self.assertEqual([p.name for p in sessions.iterdir()], ["keep"])
                self.assertEqual(list(roaming.iterdir()), [])
                self.assertFalse((game / "mods").exists())
