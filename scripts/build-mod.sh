#!/usr/bin/env bash
# 构建 harness mod 并部署到 runtime/mods/（exe 旁 mods/ 是 ModManager 的硬约定）。
# 可选：--refresh-refs 从 STS2_GAME_DATA_DIR（或本机 linux-depot）刷新同版本引用。
set -euo pipefail
cd "$(dirname "$0")/.."

export PATH="$HOME/.dotnet:$PATH"
export DOTNET_ROOT="$HOME/.dotnet"
[[ ! -f local_dev/runtime.env ]] || source local_dev/runtime.env

DEPOT=local_dev/linux-depot
REFS="${GAME_REFS_DIR:-$PWD/local_dev/refs}"
STS2_RUNTIME_DIR="${STS2_RUNTIME_DIR:-$PWD/local_dev/runtime}"
STS2_EXECUTABLE="${STS2_EXECUTABLE:-$STS2_RUNTIME_DIR/Godot_v4.5.1-stable_mono_linux.x86_64}"
MOD_OUT="$STS2_RUNTIME_DIR/mods/Sts2Harness"
export GAME_REFS_DIR="$REFS" STS2_EXECUTABLE
BUILD_ONLY=false
REFRESH_REFS=false
for arg in "$@"; do
    case "$arg" in
        --build-only) BUILD_ONLY=true ;;
        --refresh-refs) REFRESH_REFS=true ;;
        *) echo "未知参数：$arg" >&2; exit 1 ;;
    esac
done

if $REFRESH_REFS; then
    DATA_DIR="${STS2_GAME_DATA_DIR:-}"
    if [[ -z "$DATA_DIR" ]]; then
        for candidate in "$DEPOT"/data_sts2_linux*; do
            [[ ! -d "$candidate" ]] || { DATA_DIR="$candidate"; break; }
        done
    fi
    [[ -f "$DATA_DIR/sts2.dll" ]] || { echo '错误：请配置 STS2_GAME_DATA_DIR 指向目标版本游戏程序集目录。' >&2; exit 1; }
    RELEASE_INFO="$(dirname "$DATA_DIR")/release_info.json"
    python3 - "$RELEASE_INFO" src/Sts2Harness/Sts2Harness.json <<'CHECK_VERSION'
import json, sys
version = json.load(open(sys.argv[1]))['version'].removeprefix('v')
target = json.load(open(sys.argv[2]))['min_game_version']
if version != target:
    raise SystemExit(f'错误：刷新引用要求 {target}，实际为 {version}；未覆盖引用。')
CHECK_VERSION
    mkdir -p "$REFS"
    for dll in sts2.dll GodotSharp.dll 0Harmony.dll; do
        cp -f "$DATA_DIR/$dll" "$REFS/"
        echo "refs ← $DATA_DIR/$dll"
    done
    cp "$RELEASE_INFO" "$REFS/release_info.json"
fi

[[ -f "$REFS/sts2.dll" ]] || { echo "错误：缺 $REFS/sts2.dll（先跑 --refresh-refs）" >&2; exit 1; }
python3 - "$REFS/release_info.json" src/Sts2Harness/Sts2Harness.json <<'CHECK_REFS'
import json, sys
version = json.load(open(sys.argv[1]))['version'].removeprefix('v')
target = json.load(open(sys.argv[2]))['min_game_version']
if version != target:
    raise SystemExit(f'错误：编译引用为 {version}，目标为 {target}；先刷新引用。')
CHECK_REFS

dotnet build src/Sts2Harness/Sts2Harness.csproj -c Release

$BUILD_ONLY && exit 0
# Check the actual executable, not shell command text containing its name.
python3 - <<'CHECK_RUNNING'
import os
from pathlib import Path
runtime = Path(os.environ['STS2_EXECUTABLE']).resolve()
for proc in Path('/proc').iterdir():
    if not proc.name.isdigit() or proc.stat().st_uid != os.getuid():
        continue
    try:
        executable = (proc / 'exe').resolve(strict=True)
    except (FileNotFoundError, PermissionError):
        continue  # exited/kernel process, or a protected process from another session
    if executable == runtime:
        raise SystemExit(f'拒绝部署：Harness 宿主 PID {proc.name} 仍在运行；先 quit，或用 --build-only。')
CHECK_RUNNING
mkdir -p "$MOD_OUT"
cp -f src/Sts2Harness/bin/Release/net9.0/Sts2Harness.dll "$MOD_OUT/"
cp -f src/Sts2Harness/Sts2Harness.json "$MOD_OUT/"
echo "deployed → $MOD_OUT"
