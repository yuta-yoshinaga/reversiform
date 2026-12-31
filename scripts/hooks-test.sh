#!/usr/bin/env bash
set -uo pipefail
root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
shopt -s nullglob
claude_tests=("$root"/.claude/hooks/*.test.sh)
agents_tests=("$root"/.agents/hooks/*.test.sh)
if ((${#claude_tests[@]} == 0)); then echo 'hooks-test: no .claude hook tests found' >&2; exit 1; fi
if ((${#agents_tests[@]} == 0)); then echo 'hooks-test: no .agents hook tests found' >&2; exit 1; fi
tests=("${claude_tests[@]}" "${agents_tests[@]}")
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
pids=() names=()
for test_file in "${tests[@]}"; do
  name=${test_file#"$root"/}
  (bash "$test_file") >"$tmp/$(( ${#pids[@]} )).out" 2>&1 &
  pids+=("$!") names+=("$name")
done
failed=0
for i in "${!pids[@]}"; do
  if wait "${pids[$i]}"; then continue; fi
  failed=1
  printf '\nFAILED: %s\n' "${names[$i]}" >&2
  cat "$tmp/$i.out" >&2
done
exit "$failed"
