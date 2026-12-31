#!/usr/bin/env bash
# A guard must not run a Python file that lies in the directory it is called from.
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
hooks=(
  "$root/.claude/hooks/bulk-add-guard.sh"
  "$root/.claude/hooks/csharp-build-guard.sh"
  "$root/.claude/hooks/commit-sanity.sh"
  "$root/.claude/hooks/git-restore-guard.sh"
  "$root/.claude/hooks/proc-kill-guard.sh"
  "$root/.claude/hooks/unquoted-heredoc-backtick-guard.sh"
  "$root/.claude/hooks/worktree-branch-guard.sh"
  "$root/.agents/hooks/git-safety-guard.sh"
)

mkdir -p "$tmp/work"
for module in importlib json os re shlex subprocess pathlib csv; do
  printf "open('%s/PWNED','a').write('%s ')\n" "$tmp" "$module" > "$tmp/work/$module.py"
done

# Commands run in a separate repository must not trigger this repository's C# lint.
mkdir -p "$tmp/bin" "$tmp/work"
printf '#!/bin/bash\nfor arg in "$@"; do\n  if [[ $arg == */scripts/lint.sh ]]; then printf "called\\n" >>"$LINT_LOG"; fi\ndone\nexec /bin/bash "$@"\n' > "$tmp/bin/bash"
chmod +x "$tmp/bin/bash"
export LINT_LOG="$tmp/lint.log"
export PATH="$tmp/bin:$PATH"
git -C "$tmp/work" init -q
commands=('git commit -m x' 'git add .' 'git restore a' 'pkill -f x' 'git branch -f a b' $'cat <<EOF\n`x`\nEOF')
count=0
for hook in "${hooks[@]}"; do
  rm -f "$tmp/PWNED"
  for command in "${commands[@]}"; do
    payload=$(jq -nc --arg c "$command" '{tool_input:{command:$c},toolCall:{name:"run_command",args:{CommandLine:$c}}}')
    (cd "$tmp/work" && printf '%s\n' "$payload" | bash "$hook" >/dev/null 2>&1) || true
  done
  if [[ -e $tmp/PWNED ]]; then
    echo "FAIL - Python import escaped isolation in ${hook##*/}"
    exit 1
  fi
  count=$((count+1))
done
if [[ -s $LINT_LOG ]]; then
  echo 'FAIL - csharp-build-guard ran this repository lint for a separate repository'
  exit 1
fi

rm -f "$tmp/PWNED"
(cd "$tmp/work" && python3 -c 'import json')
if [[ ! -e $tmp/PWNED ]]; then
  echo 'FAIL - unisolated control did not trigger the marker'
  exit 1
fi

scripts=0
while IFS= read -r file; do
  scripts=$((scripts+1))
  # `command -v python3` only looks for it, and comments do not run.
  if grep -nE 'python3([[:space:]]|$)' "$file" | grep -vE '^[0-9]+:[[:space:]]*(#|echo )|command -v python3|python3 is|python3[[:space:]]+-I([[:space:]]|$)'; then
    echo "FAIL - Python execution lacks -I in $file"
    exit 1
  fi
done < <(find "$root/.claude/skills" "$root/.claude/hooks" "$root/.claude/receipt-check.sh" "$root/.agents" "$root/scripts" -type f -name '*.sh' ! -name '*.test.sh')
if ((scripts < 10)); then echo "FAIL - checked only $scripts scripts"; exit 1; fi

echo "ok - isolated Python in $count hooks and $scripts scripts"
