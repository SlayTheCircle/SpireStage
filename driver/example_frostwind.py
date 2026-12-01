"""Compare Frostwind Return's preview with actual HP loss in a fresh Ayaka test session."""
import argparse
import json
from character_fixture import CharacterFixture
from client import Client


def check(client, expected_zero=0):
    if client.rpc("ping").get("session_mode") != "test":
        raise ValueError("Launch a fresh test session with Ayaka and RitsuLib")
    client.rpc("start_run", {"character": "ayaka", "seed": "SpireStage-Frostwind", "lang": "eng"})
    f = CharacterFixture(client, "ayaka")
    f.opening()
    f.debug("fight shrinker_beetle_weak")
    f.combat()
    f.debug("power STRENGTH_POWER 2 0")
    f.debug("power VULNERABLE_POWER 2 1")
    for gates, expected in [(0, expected_zero), (1, 6)]:
        if gates:
            gate = next(x for x in f.codex["cards"] if x["id"].endswith("FROSTVEIL_GATE"))
            f.debug("card " + gate["id"].removeprefix("CARD.") + " Discard")
        card = f.spawn("FROSTWIND_RETURN")
        target = next(x for x in f.combat()["enemies"] if x["targetable"])
        preview = next(x["damage"] for x in card["damage_by_target"] if x["target_uid"] == target["uid"])
        f.play(card)
        remaining = next(x for x in f.combat()["enemies"] if x["uid"] == target["uid"])
        actual = target["hp"] - remaining["hp"]
        print(json.dumps(dict(gates=gates, expected=expected, preview=preview, actual=actual)), flush=True)
        if (actual, preview) != (expected, expected):
            raise AssertionError(f"{gates} gates: expected {expected}, preview {preview}, HP loss {actual}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--port", type=int, default=9871)
    parser.add_argument("--expected-zero", type=int, default=0)
    args = parser.parse_args()
    c = Client(args.port)
    try:
        check(c, args.expected_zero)
    finally:
        c.close()
