"""Expose ordinary player decisions through a local stdio MCP server."""
from threading import Lock

from .client import Client

READS = {"ping", "get_state", "get_combat", "get_map", "get_deck", "get_pile",
         "get_codex", "inspect_card", "inspect_model"}
ACTIONS = {"start_run", "advance_dialogue", "choose_event", "travel", "play_card", "end_turn",
           "use_potion", "discard_potion", "cancel_selection", "select_bundle", "select_cards",
           "pick_reward_card", "rest_option", "leave", "buy_card", "buy_relic", "buy_potion",
           "remove_card", "crystal_set_tool", "crystal_click", "crystal_proceed", "treasure_open",
           "treasure_claim_relic", "skip_rewards", "take_reward", "proceed"}


def serve(port):
    from mcp.server.fastmcp import FastMCP

    server = FastMCP("SpireStage")
    client = None
    lock = Lock()

    def call(cmd, args):
        nonlocal client
        with lock:
            if client is None:
                client = Client(port, connect_timeout=2)
            try:
                return client.rpc(cmd, args)
            except (OSError, RuntimeError, ValueError):
                client.close()
                client = None
                raise

    @server.tool()
    def commands() -> dict:
        """List observation and player commands. Read state after each decision."""
        return {"observe": sorted(READS), "act": sorted(ACTIONS)}

    @server.tool()
    def observe(command: str = "get_state", arguments: dict | None = None) -> dict:
        """Read player-visible state, inspect a card or list legal map destinations."""
        if command not in READS:
            raise ValueError("Unknown observation; list commands")
        return call(command, arguments)

    @server.tool()
    def act(command: str, arguments: dict | None = None) -> dict:
        """Perform one player decision. After timeout, observe before choosing another action."""
        if command not in ACTIONS:
            raise ValueError("Unknown player action; list commands")
        return call(command, arguments)

    try:
        server.run(transport="stdio")
    finally:
        if client is not None:
            client.close()
