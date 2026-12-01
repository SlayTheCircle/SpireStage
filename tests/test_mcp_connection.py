"""Exercise the installed stdio adapter against a local protocol peer."""
import asyncio
import json
import socketserver
import sys
import threading
import tempfile
import unittest

from mcp import ClientSession, StdioServerParameters
from mcp.client.stdio import stdio_client


class MCPConnection(unittest.TestCase):
    def test_reuses_connection_and_never_replays_a_disconnected_action(self):
        calls = []
        connections = []

        class Peer(socketserver.StreamRequestHandler):
            def handle(self):
                connections.append(1)
                for line in self.rfile:
                    command = json.loads(line)["cmd"]
                    calls.append(command)
                    if command == "end_turn":
                        return
                    self.wfile.write(b'{"type":"ok"}\n')

        async def scenario(port, directory):
            params = StdioServerParameters(command=sys.executable,
                                         args=["-m", "spirestage.cli", "mcp", "--port", str(port)], cwd=directory)
            async with stdio_client(params) as (reader, writer):
                async with ClientSession(reader, writer) as session:
                    await session.initialize()
                    for tool, cmd, expected_error in [("observe", "ping", False), ("observe", "get_state", False),
                                                       ("act", "end_turn", True), ("observe", "get_state", False)]:
                        result = await session.call_tool(tool, {"command": cmd})
                        self.assertEqual(result.isError, expected_error)

        with socketserver.ThreadingTCPServer(("127.0.0.1", 0), Peer) as host:
            thread = threading.Thread(target=host.serve_forever, daemon=True)
            thread.start()
            try:
                with tempfile.TemporaryDirectory() as directory:
                    asyncio.run(asyncio.wait_for(scenario(host.server_address[1], directory), timeout=25))
            finally:
                host.shutdown()
                thread.join(timeout=3)
        self.assertEqual(len(connections), 2)
        self.assertEqual(calls, ["ping", "get_state", "end_turn", "get_state"])
