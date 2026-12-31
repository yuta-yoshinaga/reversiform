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
    require(r"^sdk_version=([0-9]+\.[0-9]+)$", wrapper, "SDK version variable"),
]
if "image=${REVERSIFORM_DOTNET_IMAGE:-mcr.microsoft.com/dotnet/sdk:$sdk_version}" not in wrapper:
    raise SystemExit("FAIL: default SDK image does not use SDK version variable")
if 'grep -Eq "^${sdk_version//./\\\\.}\\\\."' not in wrapper:
    raise SystemExit("FAIL: host SDK check must escape the literal dot and require the major.minor boundary")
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
python3 -I - "$TMP/scripts/dotnet.sh" <<'PYI'
from pathlib import Path
p = Path(__import__('sys').argv[1])
p.write_text(p.read_text().replace('mcr.microsoft.com/dotnet/sdk:$sdk_version}', 'mcr.microsoft.com/dotnet/sdk:9.0}'))
PYI
reject_changed_copy 'scripts/dotnet.sh' 'default SDK image'

cp "$ROOT/scripts/dotnet.sh" "$TMP/scripts/dotnet.sh"
python3 -I - "$TMP/scripts/dotnet.sh" <<'PYM'
from pathlib import Path
p = Path(__import__('sys').argv[1])
p.write_text(p.read_text().replace('${sdk_version//./\\\\.}', '${sdk_version//./.}'))
PYM
reject_changed_copy 'scripts/dotnet.sh' 'host SDK check'

echo 'dotnet versions: ok'
