#!/usr/bin/env bash
set -uo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../../../.." && pwd)
cd "$root" || exit 2
base=${1:-develop}

if ! git rev-parse --verify --quiet "${base}^{commit}" >/dev/null; then
  echo "coverage-gate: base ref does not exist: $base" >&2
  exit 2
fi

merge=$(git merge-base "$base" HEAD 2>/dev/null) || {
  echo "coverage-gate: no merge-base for $base and HEAD" >&2
  exit 2
}
mkdir -p "$root/TestResults" || exit 1

file_list=$(python3 -I - "$merge" <<'PY'
import pathlib
import subprocess
import sys

base = sys.argv[1]
root = pathlib.Path.cwd()

def run(*args):
    return subprocess.run(["git", *args], stdout=subprocess.PIPE, stderr=subprocess.PIPE)

tracked = run("ls-files", "-z", "--", "ReversiForm/Model")
if tracked.returncode:
    print(tracked.stderr.decode(), file=sys.stderr)
    raise SystemExit(2)

targets = [
    path.decode()
    for path in tracked.stdout.split(b"\0")
    if path.endswith(b".cs")
]
if not targets:
    print("coverage-gate: no tracked C# target files", file=sys.stderr)
    raise SystemExit(2)

changed = set()
queries = (
    ("diff", "--name-only", "-z", base, "--", "ReversiForm/Model"),
    ("diff", "--cached", "--name-only", "-z", "--", "ReversiForm/Model"),
    ("ls-files", "--others", "--exclude-standard", "-z", "--", "ReversiForm/Model"),
)
for query in queries:
    result = run(*query)
    if result.returncode:
        print(result.stderr.decode(), file=sys.stderr)
        raise SystemExit(2)
    changed.update(path.decode() for path in result.stdout.split(b"\0") if path)

for path in sorted(changed):
    if (
        path.startswith("ReversiForm/Model/")
        and path.endswith(".cs")
    ):
        print(path)
PY
)
status=$?
((status == 0)) || exit "$status"

mapfile -t files <<<"$file_list"
if [[ -z $file_list ]]; then
  files=()
fi
if ((${#files[@]} == 0)); then
  echo 'coverage-gate: no changed in-scope C# files; skipping tests'
  exit 0
fi

results=$(mktemp -d "$root/TestResults/coverage-gate.XXXXXXXX") || exit 1
trap 'rm -rf -- "$results"' EXIT
TEST_RESULTS_DIR="$results" "$root/scripts/test.sh"
status=$?
if ((status)); then
  echo 'coverage-gate: tests failed' >&2
  exit 1
fi

python3 -I - "$merge" "$results" "${files[@]}" <<'PY'
import pathlib
import re
import subprocess
import sys
import xml.etree.ElementTree as ET

base, results = sys.argv[1:3]
files = sys.argv[3:]
root = pathlib.Path.cwd()
reports = list(pathlib.Path(results).rglob("coverage.cobertura.xml"))
if not reports:
    print("coverage-gate: coverage.cobertura.xml was not produced", file=sys.stderr)
    raise SystemExit(1)

covered = {}
for report in reports:
    document = ET.parse(report).getroot()
    sources = [pathlib.Path(source.text or "") for source in document.findall("./sources/source")]
    for class_node in document.findall(".//class"):
        name = class_node.attrib.get("filename", "")
        candidates = [pathlib.Path(name)]
        for source in sources:
            candidates.extend((source / pathlib.Path(name), root / source / pathlib.Path(name)))
        # Coverlet may report a linked source by its physical path outside the project directory.
        candidates.extend(root.glob("ReversiForm/Model/" + pathlib.Path(name).name))
        file_path = next((candidate.resolve() for candidate in candidates if candidate.is_file()), None)
        if file_path is None:
            continue
        if file_path.is_relative_to(root):
            key = file_path.relative_to(root).as_posix()
        else:
            key = str(file_path)
        rows = covered.setdefault(key, {})
        for line in class_node.findall("./lines/line"):
            number = int(line.attrib["number"])
            hits = int(line.attrib.get("hits", 0))
            rows[number] = max(rows.get(number, 0), hits)

def diff_lines(path):
    result = subprocess.run(
        ["git", "diff", "--no-ext-diff", "--unified=0", base, "--", path],
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        text=True,
    )
    if result.returncode:
        raise RuntimeError(result.stderr)

    changed_lines = set()
    line_number = 0
    for line in result.stdout.splitlines():
        match = re.match(r"@@ -\d+(?:,\d+)? \+(\d+)(?:,(\d+))? @@", line)
        if match:
            line_number = int(match.group(1))
            count = int(match.group(2) or 1)
            if count == 0:
                line_number -= 1
            continue
        if line.startswith("+") and not line.startswith("+++"):
            changed_lines.add(line_number)
            line_number += 1
        elif line.startswith(" ") or line.startswith("\\"):
            line_number += 1

    tracked_file = subprocess.run(
        ["git", "ls-files", "--error-unmatch", path],
        stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
    )
    if tracked_file.returncode:
        content = (root / path).read_text(encoding="utf-8-sig")
        changed_lines = set(range(1, len(content.splitlines()) + 1))
    return changed_lines

failed = False
for path in files:
    if not (root / path).is_file():
        continue
    changed = diff_lines(path)
    report = covered.get(path)
    if report is None:
        source = (root / path).read_text(encoding="utf-8-sig")
        body = bool(
            re.search(
                r"\b(?!if\b|for\b|foreach\b|while\b|switch\b|catch\b|using\b|lock\b)"
                r"[A-Za-z_]\w*(?:<[^>]+>)?\s*\([^;{}]*\)\s*(?:where[^{}]+)?(?:\{|=>)",
                source,
            )
        )
        if body:
            print(f"{path}: no coverage entries for file with a method body")
            failed = True
        else:
            print(f"{path}: no executable changed lines")
        continue

    executable = {number for number in changed if number in report}
    if not executable:
        print(f"{path}: no changed executable lines")
        continue
    hits = sum(report[number] > 0 for number in executable)
    total = len(executable)
    print(f"{path}: {hits}/{total} changed executable lines ({hits * 100 / total:.1f}%)")
    if hits * 5 < total * 4:
        failed = True

if failed:
    print("coverage-gate: FAIL (80% required per changed file)", file=sys.stderr)
    raise SystemExit(1)
print("coverage-gate: PASS")
PY
