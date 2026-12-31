#!/usr/bin/env bash
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT

check_project_files() {
  python3 -I - "$1" <<'PYTHON'
import pathlib
import subprocess
import sys
import xml.etree.ElementTree as ET

root = pathlib.Path(sys.argv[1])
project = root / "ReversiForm/ReversiForm.csproj"
try:
    xml = ET.parse(project).getroot()
except (OSError, ET.ParseError) as exc:
    raise SystemExit(f"FAIL: cannot read project: {exc}")
registered = set()
for node in xml.iter():
    tag = node.tag.rsplit("}", 1)[-1]
    if tag not in {"Compile", "EmbeddedResource"}:
        continue
    include = node.attrib.get("Include", "").replace("/", "\\")
    if include:
        registered.add((tag, include))
result = subprocess.run(
    ["git", "-C", str(root), "ls-files", "-co", "--exclude-standard", "--", "ReversiForm"],
    check=True, capture_output=True, text=True,
)
actual = set()
for line in result.stdout.splitlines():
    suffix = pathlib.PurePosixPath(line).suffix.lower()
    if suffix == ".cs":
        actual.add(("Compile", line.removeprefix("ReversiForm/").replace("/", "\\")))
    elif suffix == ".resx":
        actual.add(("EmbeddedResource", line.removeprefix("ReversiForm/").replace("/", "\\")))
missing = sorted(path for tag, path in actual - registered)
extra = sorted(path for tag, path in registered - actual)
if missing or extra:
    if missing:
        print("FAIL: project files missing from csproj: " + ", ".join(missing))
    if extra:
        print("FAIL: csproj entries without project files: " + ", ".join(extra))
    raise SystemExit(1)
PYTHON
}

check_project_files "$ROOT"
mkdir -p "$TMP/ReversiForm/Model"
git -C "$TMP" init -q
cat >"$TMP/ReversiForm/ReversiForm.csproj" <<'XML'
<Project><ItemGroup><Compile Include="Model\A.cs" /><EmbeddedResource Include="Form.resx" /></ItemGroup></Project>
XML
cp "$TMP/ReversiForm/ReversiForm.csproj" "$TMP/baseline.csproj"
printf 'class A {}\n' >"$TMP/ReversiForm/Model/A.cs"
printf '<root />\n' >"$TMP/ReversiForm/Form.resx"
git -C "$TMP" add .
check_project_files "$TMP" || { echo 'FAIL: a matching project was refused'; exit 1; }

expect_refused() {
  if check_project_files "$TMP" >"$TMP/out" 2>&1; then echo "FAIL: accepted, expected: $1"; exit 1; fi
  while IFS= read -r expected; do
    grep -Fxq "$expected" "$TMP/out" || { echo "FAIL: wrong reason, expected: $expected"; cat "$TMP/out"; exit 1; }
  done <<<"$1"
}
cp "$TMP/baseline.csproj" "$TMP/ReversiForm/ReversiForm.csproj"
printf 'class B {}\n' >"$TMP/ReversiForm/Model/B.cs"
expect_refused 'FAIL: project files missing from csproj: Model\B.cs'
rm "$TMP/ReversiForm/Model/B.cs"

cp "$TMP/baseline.csproj" "$TMP/ReversiForm/ReversiForm.csproj"
printf '<root />\n' >"$TMP/ReversiForm/Model/B.resx"
expect_refused 'FAIL: project files missing from csproj: Model\B.resx'
rm "$TMP/ReversiForm/Model/B.resx"

cp "$TMP/baseline.csproj" "$TMP/ReversiForm/ReversiForm.csproj"
sed -i 's#<EmbeddedResource Include="Form.resx" />#<Compile Include="Form.resx" />#' "$TMP/ReversiForm/ReversiForm.csproj"
expect_refused $'FAIL: project files missing from csproj: Form.resx\nFAIL: csproj entries without project files: Form.resx'

cp "$TMP/baseline.csproj" "$TMP/ReversiForm/ReversiForm.csproj"
sed -i 's#</ItemGroup>#<Compile Include="Ghost.cs" /></ItemGroup>#' "$TMP/ReversiForm/ReversiForm.csproj"
expect_refused 'FAIL: csproj entries without project files: Ghost.cs'
echo 'project files: ok'
