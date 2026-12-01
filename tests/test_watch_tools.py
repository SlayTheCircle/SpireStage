"""The public MCP surface only accepts player operations."""
import unittest
from spirestage.mcp_server import READS, ACTIONS


class WatchSurface(unittest.TestCase):
    def test_orders_are_distinct_from_reads(self):
        self.assertFalse(READS & ACTIONS)
        self.assertTrue({"start_run", "play_card", "take_reward"} <= ACTIONS)

    def test_no_fixture_or_recovery_commands(self):
        self.assertFalse(any(cmd.startswith("debug_") for cmd in READS | ACTIONS))
        for cmd in ("give_rewards", "save_checkpoint", "load_checkpoint", "quit"):
            self.assertNotIn(cmd, READS | ACTIONS)
