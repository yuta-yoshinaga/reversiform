#!/usr/bin/env bash
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT

check_versions() {
  python3 -I - "$1" <<'PY'
import pathlib
import re
import sys

root = pathlib.Path(sys.argv[1])
tests = (root / "ReversiForm.Tests/ReversiForm.Tests.csproj").read_text()
wrapper = (root / "scripts/dotnet.sh").read_text()

def require(pattern, source, label):
    match = re.search(pattern, source, re.MULTILINE)
    if not match:
        raise SystemExit(f"FAIL: cannot read {label}")
    return match.group(1).replace(r"\.", ".")

versions = [
    require(r"<TargetFramework>net([0-9]+\.[0-9]+)</TargetFramework>", tests, "test TargetFramework"),
    require(r"image=\$\{REVERSIFORM_DOTNET_IMAGE:-mcr\.microsoft\.com/dotnet/sdk:([0-9]+\.[0-9]+)\}", wrapper, "default SDK image"),
    require(r"grep -Eq '\^([0-9]+\\\.[0-9]+)\\\.'", wrapper, "host SDK check"),
]
if len(set(versions)) != 1:
    raise SystemExit("FAIL: .NET major.minor versions disagree: " + ", ".join(versions))
PY
}

mkdir -p "$TMP/ReversiForm.Tests" "$TMP/scripts"
cp "$ROOT/ReversiForm.Tests/ReversiForm.Tests.csproj" "$TMP/ReversiForm.Tests/"
cp "$ROOT/scripts/dotnet.sh" "$TMP/scripts/"
check_versions "$ROOT"

reject_changed_copy() {
  local file=$1 label=$2
  if cmp -s "$ROOT/$file" "$TMP/$file"; then
    echo "FAIL: $label mutation did not change its copied source"
    exit 1
  fi
  if check_versions "$TMP" >/dev/null 2>&1; then
    echo "FAIL: $label version mismatch was accepted"
    exit 1
  fi
}

# Each negative control changes exactly one of the three checked version sources.
cp "$ROOT/ReversiForm.Tests/ReversiForm.Tests.csproj" "$TMP/ReversiForm.Tests/ReversiForm.Tests.csproj"
sed -i 's/net10\.0/net9.0/' "$TMP/ReversiForm.Tests/ReversiForm.Tests.csproj"
reject_changed_copy 'ReversiForm.Tests/ReversiForm.Tests.csproj' 'TargetFramework'

cp "$ROOT/ReversiForm.Tests/ReversiForm.Tests.csproj" "$TMP/ReversiForm.Tests/ReversiForm.Tests.csproj"
cp "$ROOT/scripts/dotnet.sh" "$TMP/scripts/dotnet.sh"
sed -i 's#sdk:10\.0#sdk:9.0#' "$TMP/scripts/dotnet.sh"
reject_changed_copy 'scripts/dotnet.sh' 'default SDK image'

cp "$ROOT/scripts/dotnet.sh" "$TMP/scripts/dotnet.sh"
sed -i "s/grep -Eq '\^10\\\\\\.0\\\\\\.'/grep -Eq '^9\\\\\\.0\\\\\\.'/" "$TMP/scripts/dotnet.sh"
reject_changed_copy 'scripts/dotnet.sh' 'host SDK check'

echo 'dotnet versions: ok'
