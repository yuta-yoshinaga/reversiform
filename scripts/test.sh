#!/usr/bin/env bash
set -uo pipefail
root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
owned=0
if [[ -n ${TEST_RESULTS_DIR:-} ]]; then
  results=$TEST_RESULTS_DIR
  mkdir -p "$results" || exit 1
else
  mkdir -p "$root/TestResults" || exit 1
  results=$(mktemp -d "$root/TestResults/run.XXXXXXXX") || exit 1
  owned=1
fi
cleanup() { if (( owned )); then rm -rf -- "$results"; fi; }
trap cleanup EXIT
"$root/scripts/dotnet.sh" test "$root/ReversiForm.Tests/ReversiForm.Tests.csproj" "$@" --logger trx --results-directory "$results" --collect 'XPlat Code Coverage'
status=$?
if (( status != 0 )); then exit "$status"; fi
python3 -I - "$results" <<'PY'
import pathlib, sys, xml.etree.ElementTree as ET
root = pathlib.Path(sys.argv[1])
files = list(root.rglob('*.trx'))
if not files:
    print('test.sh: no TRX result was produced', file=sys.stderr)
    raise SystemExit(1)
total = executed = passed = failed = 0
for path in files:
    try:
        tree = ET.parse(path)
    except (ET.ParseError, OSError) as exc:
        print(f'test.sh: cannot read {path}: {exc}', file=sys.stderr)
        raise SystemExit(1)
    for node in tree.iter():
        if node.tag.rsplit('}', 1)[-1] == 'Counters':
            total += int(node.attrib.get('total', '0'))
            executed += int(node.attrib.get('executed', '0'))
            passed += int(node.attrib.get('passed', '0'))
            failed += int(node.attrib.get('failed', '0'))
if total == 0:
    print('test.sh: TRX results contain zero tests', file=sys.stderr)
    raise SystemExit(1)
if passed != total or failed:
    print(f'test.sh: {passed}/{total} tests passed ({failed} failed, {executed} executed)', file=sys.stderr)
    raise SystemExit(1)
print(f'tests: {passed} passed')
PY
