import argparse
import json
from pathlib import Path
from .client import Client
from .host import inspect, launch, TARGETS


def main():
    parser = argparse.ArgumentParser(prog="spirestage")
    sub = parser.add_subparsers(dest="command", required=True)
    for cmd in ("doctor", "launch", "mcp", "verify", "watch-control"):
        child = sub.add_parser(cmd)
        if cmd in ("launch", "doctor"):
            child.add_argument("--game", type=Path, required=True)
        if cmd != "doctor":
            child.add_argument("--port", type=int, default=9871)
        if cmd == "watch-control":
            pause = child.add_mutually_exclusive_group()
            pause.add_argument("--pause", dest="paused", action="store_true", default=None)
            pause.add_argument("--resume", dest="paused", action="store_false", default=None)
            child.add_argument("--delay-ms", type=int)
        if cmd == "launch":
            child.add_argument("--mode", choices=("test", "watch"), required=True)
            child.add_argument("--renderer", choices=("auto", "opengl"), default="auto",
                               help="Use the game's default renderer or OpenGL compatibility mode")
            child.add_argument("--host", type=Path, required=True)
            child.add_argument("--sessions", type=Path, default=Path.home() / "SpireStage-sessions")
            child.add_argument("--mod", type=Path, action="append", default=[])
    args = parser.parse_args()
    if args.command == "doctor":
        version, executable = inspect(args.game)
        print(f"{version} | {TARGETS[version]} | {args.game / executable}")
    elif args.command == "launch":
        return launch(args)
    elif args.command == "mcp":
        from .mcp_server import serve
        serve(args.port)
    else:
        client = Client(args.port, connect_timeout=3)
        try:
            if args.command == "watch-control":
                changes = {key: value for key, value in {"paused": args.paused, "delay_ms": args.delay_ms}.items() if value is not None}
                print(json.dumps(client.rpc("watch_control", changes)))
                return 0
            status = client.rpc("ping")
            print(json.dumps(status))
            return int(not status.get("patches_applied") or status.get("session_mode") not in ("watch","test"))
        finally:
            client.close()


if __name__ == "__main__":
    raise SystemExit(main())
