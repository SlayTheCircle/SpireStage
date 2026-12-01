"""Assemble distributable host packages and checksums from both local game branches."""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[1]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for branch in ("stable", "beta"):
        parser.add_argument(f"--{branch}", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    destination = args.output.resolve()
    if destination.exists():
        parser.error(f"Output already exists: {destination}")
    destination.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=destination.parent) as workspace:
        output = Path(workspace) / "artifacts"
        output.mkdir()
        assemble(args, output)
        output.rename(destination)


def assemble(args, output):
    with tempfile.TemporaryDirectory() as tmp:
        for branch, version in (("stable", "0.111.1"), ("beta", "0.114.0")):
            game = getattr(args, branch)
            host = Path(tmp) / branch
            subprocess.run([sys.executable, str(ROOT / "scripts/build-host.py"), str(game), "--output", str(host)], check=True)
            if json.loads((host / "Sts2Harness.json").read_text())["min_game_version"] != version:
                raise ValueError(f"Wrong {branch} game input")
            with zipfile.ZipFile(output / f"SpireStage-0.1.0-{branch}-{version}.zip", "w", zipfile.ZIP_DEFLATED) as archive:
                for file in ("Sts2Harness.dll", "Sts2Harness.json"):
                    archive.write(host / file, "Sts2Harness/" + file)
                archive.write(ROOT / "LICENSE", "LICENSE")
    subprocess.run([sys.executable, "-m", "build", "--wheel", "--outdir", str(output), str(ROOT)], check=True)
    checksums = [f"{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.name}" for p in sorted(output.iterdir())]
    (output / "SHA256SUMS").write_text("\n".join(checksums) + "\n")


if __name__ == "__main__":
    main()
