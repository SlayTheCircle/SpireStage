"""Build the redistributable host from locally owned game references."""
import argparse
import json
from pathlib import Path
import shutil
import subprocess

ROOT = Path(__file__).resolve().parents[1]
VERSIONS = {"0.111.1": "stable", "0.114.0": "beta"}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    version = json.loads((args.game / "release_info.json").read_text())["version"].lstrip("v")
    if version not in VERSIONS:
        parser.error(f"Unsupported game version {version}")
    refs, = args.game.glob("data_sts2_*/sts2.dll")
    project = ROOT / "src/Sts2Harness/Sts2Harness.csproj"
    subprocess.run(["dotnet", "build", str(project), "-c", "Release",
                    f"-p:GameBranch={VERSIONS[version]}", f"-p:GameRefsDir={refs.parent.resolve()}"], check=True)
    args.output.mkdir(parents=True, exist_ok=True)
    dll = project.parent / "bin/Release/net9.0/Sts2Harness.dll"
    if str(ROOT.resolve()).encode("utf-8") in dll.read_bytes():
        raise ValueError("The release DLL contains the checkout path")
    shutil.copy2(dll, args.output)
    manifest = json.loads(project.with_suffix(".json").read_text())
    manifest["min_game_version"] = version
    (args.output / "Sts2Harness.json").write_text(json.dumps(manifest, indent=2) + "\n")


if __name__ == "__main__":
    main()
