#!/usr/bin/env bash
set -euo pipefail

ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT

run() {
  local name=$1
  local want=$2
  shift 2
  local rc=0
  "$@" >"$TMP/out" 2>&1 || rc=$?
  if [[ $rc != "$want" ]]; then
    echo "FAIL $name ($rc != $want)"
    cat "$TMP/out"
    exit 1
  fi
  echo "ok $name"
}

# Mutation classifications, duplicate literals, and byte-for-byte restore.
file="$TMP/m.cs"
printf '\357\273\277old\r\n' >"$file"
original=$(od -An -tx1 "$file")
run 'mutation proven' 0 bash "$ROOT/.claude/skills/mutation-proof/scripts/mutate.sh" "$file" old new -- bash -c 'grep -q new "$1" && exit 1 || exit 0' _ "$file"
[[ $(od -An -tx1 "$file") == "$original" ]] || { echo 'FAIL mutation restore bytes'; exit 1; }
run 'mutation not proven' 1 bash "$ROOT/.claude/skills/mutation-proof/scripts/mutate.sh" "$file" old new -- true
run 'broken baseline' 1 bash "$ROOT/.claude/skills/mutation-proof/scripts/mutate.sh" "$file" old new -- false
printf 'old old\n' >"$file"
run 'duplicate zero matches' 3 bash "$ROOT/.claude/skills/mutation-proof/scripts/mutate.sh" "$file" nope new -- true
run 'duplicate two matches' 3 bash "$ROOT/.claude/skills/mutation-proof/scripts/mutate.sh" "$file" old new -- true

printf 'old\n' >"$file"
cat >"$TMP/failure-output" <<'OUTPUT'
  X Ns.Class.Name(y: 2, x: 3) [13ms]
  X Ns.Other(y: 1, x: 1) [< 1ms]
  X Ns.Third(y: 0, x: 0) [1s 20ms]
  X Ns.Fourth() no-duration
  Passed Ns.Good() [9ms]
  Failed Ns.Sample() [9 ms]
  X Ns.OtherGood() no-duration
OUTPUT
cat >"$TMP/emit-failures" <<'EMIT'
#!/usr/bin/env bash
cat "$FAILURE_OUTPUT"
grep -q new "$MUTATED_FILE" && exit 1
exit 0
EMIT
chmod +x "$TMP/emit-failures"
FAILURE_OUTPUT="$TMP/failure-output" MUTATED_FILE="$file" MUTATION_MAX_FAILURES=3 bash "$ROOT/.claude/skills/mutation-proof/scripts/mutate.sh" "$file" old new -- "$TMP/emit-failures" >"$TMP/out" 2>&1
grep -q 'WARNING: mutation caused 4 failing tests' "$TMP/out"
sed -i '/Ns.Sample/d' "$TMP/failure-output"
FAILURE_OUTPUT="$TMP/failure-output" MUTATED_FILE="$file" MUTATION_MAX_FAILURES=3 bash "$ROOT/.claude/skills/mutation-proof/scripts/mutate.sh" "$file" old new -- "$TMP/emit-failures" >"$TMP/out" 2>&1
! grep -q 'WARNING:' "$TMP/out"

# The merge gate uses only the four configured required jobs.
mkdir -p "$TMP/bin"
cat >"$TMP/bin/gh" <<'GH'
#!/usr/bin/env bash
case "$*" in
  *headRefOid*) echo "${HEAD:-abc}" ;;
  *checks*)
    default='[{"bucket":"pass","name":"Hook Tests"},{"bucket":"pass","name":"Lint"},{"bucket":"pass","name":"Tests"},{"bucket":"pass","name":"Windows App"}]'
    printf '%s\n' "${CHECKS:-$default}"
    ;;
  *comments*) echo 0 ;;
  *reviews*) echo 0 ;;
  *api*) echo '' ;;
esac
GH
chmod +x "$TMP/bin/gh"
export PATH="$TMP/bin:$PATH" GATE_RETRY_WAIT=0

run 'merge gate all pass' 0 bash "$ROOT/.claude/skills/land-pr/scripts/merge-gate.sh" 1 abc
run 'merge gate wrong head' 1 env HEAD=wrong bash "$ROOT/.claude/skills/land-pr/scripts/merge-gate.sh" 1 abc
run 'merge gate missing required job' 1 env CHECKS='[{"bucket":"pass","name":"Hook Tests"}]' bash "$ROOT/.claude/skills/land-pr/scripts/merge-gate.sh" 1 abc

pass_all='[{"bucket":"pass","name":"Hook Tests"},{"bucket":"pass","name":"Lint"},{"bucket":"pass","name":"Tests"},{"bucket":"pass","name":"Windows App"}'
pending_checks="$pass_all,{\"bucket\":\"pending\",\"name\":\"Extra Check\"}]"
fail_checks="$pass_all,{\"bucket\":\"fail\",\"name\":\"Extra Check\"}]"
run 'merge gate pending extra check' 1 env CHECKS="$pending_checks" bash "$ROOT/.claude/skills/land-pr/scripts/merge-gate.sh" 1 abc
grep -q '1 check(s) pending -- wait for them to finish' "$TMP/out"
run 'merge gate failing extra check' 1 env CHECKS="$fail_checks" bash "$ROOT/.claude/skills/land-pr/scripts/merge-gate.sh" 1 abc
grep -q 'failing/cancelled/unknown: Extra Check' "$TMP/out"

python3 -I - "$ROOT/.github/workflows/ci.yml" "$ROOT/.claude/skills/land-pr/scripts/merge-gate.sh" <<'PY'
import json
import pathlib
import re
import sys

workflow = pathlib.Path(sys.argv[1]).read_text()
gate = pathlib.Path(sys.argv[2]).read_text()
names = re.findall(r"^    name: (.+)$", workflow, re.M)
required = re.search(r"required='(\[.*?\])'", gate).group(1)
assert json.loads(required) == names, (json.loads(required), names)
PY

echo 'skill scripts: ok'
