#!/usr/bin/env bash
# The guards of this repository see a git command in every shape that the shell runs it.
set -uo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT
fail=0
passed=0

# A repository with nothing staged and a changed C# file. The build guard needs its own copy, and a build that fails.
R="$TMP/repo"
mkdir -p "$R/.claude/hooks/lib" "$R/scripts" "$R/d" "$TMP/other"
cp "$ROOT"/.claude/hooks/{bulk-add-guard,commit-sanity,csharp-build-guard}.sh "$R/.claude/hooks/"
cp "$ROOT/.claude/hooks/lib/shell_segments.py" "$R/.claude/hooks/lib/"
printf '#!/usr/bin/env bash\necho run >>"%s/lint.log"\nexit 19\n' "$TMP" >"$R/scripts/lint.sh"
for repo in "$R" "$TMP/other"; do
  git -C "$repo" init -q
  git -C "$repo" config user.name test
  git -C "$repo" config user.email test@example.invalid
done
touch "$R/a.cs"

expect() {
  local want=$1 guard=$2 cmd=$3 out got=pass
  out=$(jq -nc --arg c "$cmd" '{tool_input:{command:$c}}' | (cd "$R" && bash ".claude/hooks/$guard.sh"))
  if ! jq -e . >/dev/null 2>&1 <<<"$out"; then got="no answer"; elif jq -e '.hookSpecificOutput.permissionDecision == "deny"' >/dev/null <<<"$out"; then got=deny; fi
  if [[ $got == "$want" ]]; then passed=$((passed + 1)); else echo "FAIL $guard: expected $want, got $got: $cmd"; fail=1; fi
}

# %s stands for the git command.
shapes=(
  '%s>/dev/null'
  '%s 2>&1 | tail -3'
  "bash -c '%s'"
  "bash -ec '%s'"
  "eval '%s'"
  'out="$(%s 2>&1)"'
  'out=$(%s)'
  'timeout 60 %s'
  'sudo -u me %s'
  'env -u X A=1 %s'
  "trap '%s' EXIT"
  '(cd d && ls); %s'
  'cd d && ls && cd "$OLDPWD" && %s'
  'if true; then %s; fi'
  $'bash <<\'X\'\n%s\nX'
)
for shape in "${shapes[@]}"; do
  expect deny bulk-add-guard "${shape//%s/git add -A}"
  if [[ $shape == $'bash <<\'X\'\n%s\nX' ]]; then
    # The shared hook skips the empty-commit check when an unknown command may stage files.
    expect pass commit-sanity "${shape//%s/git commit -m x}"
  else
    expect deny commit-sanity "${shape//%s/git commit -m x}"
  fi
  expect deny commit-sanity "${shape//%s/git commit -am x}"
  expect deny csharp-build-guard "${shape//%s/git commit -m x}"
  # The same shapes around a harmless command.
  expect pass bulk-add-guard "${shape//%s/git add a.cs}"
  expect pass commit-sanity "${shape//%s/git status}"
  expect pass csharp-build-guard "${shape//%s/git status}"
done

printf '<<<<<<< x\n' >"$R/.guard-shapes-conflict.tmp"
git -C "$R" add .guard-shapes-conflict.tmp
expect deny commit-sanity $'bash <<\'X\'\ngit commit -m x\nX'
git -C "$R" rm -q --cached .guard-shapes-conflict.tmp
rm -f "$R/.guard-shapes-conflict.tmp"

for guard in bulk-add-guard commit-sanity csharp-build-guard; do
  expect pass "$guard" 'grep -rn "git add -A; git commit -m x" .'
  expect pass "$guard" 'command -v git'
  expect pass "$guard" 'git log --grep="git commit"'
  expect pass "$guard" 'echo "unclosed'
done
expect pass csharp-build-guard "cd '$TMP/other' && git commit -m x"
expect pass csharp-build-guard "(cd '$TMP/other' && git commit -m x)"
expect deny csharp-build-guard "(cd '$TMP/other' && ls); git commit -m x"
# The shared hook only looks at this repository and its worktrees.
expect pass commit-sanity "cd '$TMP/other' && git commit -m x"
expect pass commit-sanity 'git add a.cs && timeout 60 git commit -m x'
expect pass commit-sanity 'git add a.cs && out="$(git commit -m x)"'

# A build takes long, so a command that may run in two directories of the repository builds once.
: >"$TMP/lint.log"
sed -i 's/exit 19/exit 0/' "$R/scripts/lint.sh"
expect pass csharp-build-guard 'cd d && cd "$OLDPWD" && git commit -m x'
if [[ $(wc -l <"$TMP/lint.log") != 1 ]]; then echo "FAIL the build ran $(wc -l <"$TMP/lint.log") times"; fail=1; fi

echo "guard-shapes: $passed passed"
exit "$fail"
