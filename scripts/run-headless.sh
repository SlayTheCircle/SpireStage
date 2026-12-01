#!/usr/bin/env bash
# Separate process/userdata, with Steam integration disabled for the acceptance host.
set -euo pipefail
cd "$(dirname "$0")/.."
[[ ! -f local_dev/runtime.env ]] || source local_dev/runtime.env
STS2_RUNTIME_DIR="${STS2_RUNTIME_DIR:-$PWD/local_dev/runtime}"
STS2_EXECUTABLE="${STS2_EXECUTABLE:-$STS2_RUNTIME_DIR/Godot_v4.5.1-stable_mono_linux.x86_64}"
STS2_PROJECT_DIR="${STS2_PROJECT_DIR:-$STS2_RUNTIME_DIR}"
[[ -f "$STS2_PROJECT_DIR/project.godot" || -f "$STS2_PROJECT_DIR/SlayTheSpire2.pck" ]] || { echo '宿主目录缺少 project.godot 或 SlayTheSpire2.pck。' >&2; exit 1; }
export XDG_DATA_HOME="${STS2_USERDATA_DIR:-$STS2_RUNTIME_DIR/userdata}"
exec "$STS2_EXECUTABLE" \
    --headless --path "$STS2_PROJECT_DIR" --force-steam=off -- \
    --spirestage-mode=test --harness-port="${STS2_HARNESS_PORT:-9871}"
