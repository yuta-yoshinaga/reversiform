#!/usr/bin/env bash
set -uo pipefail

payload=$(cat)
command=$(printf '%s' "$payload" | jq -r '.tool_input.command // ""')
hook_root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)
# The command comes through a file descriptor, because a long one does not fit into an argument.
python3 -I - "$(dirname "${BASH_SOURCE[0]}")/lib/shell_segments.py" "$hook_root" 3< <(printf '%s' "$command") <<'PY'
import importlib.util
import json
import os
import subprocess
import sys

parser_path, hook_root = sys.argv[1:]
with open(3, encoding="utf-8", errors="replace") as text:
    command = text.read()
spec = importlib.util.spec_from_file_location("shell_segments", parser_path)
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)

try:
    commands = module.commands(command, os.getcwd())
except Exception:
    print("{}")
    raise SystemExit

def emit(value="{}"):
    print(value)

commit_targets = []
for name, args, directory in commands:
    if name != "git":
        continue
    target, subcommand, subcommand_args = module.git_call(args, directory)
    if subcommand == "commit" and not any(
        option in {"--help", "-h", "--dry-run"} for option in subcommand_args
    ):
        commit_targets.append(target)

if not commit_targets:
    emit()
    raise SystemExit

hook_repo = subprocess.run(
    ["git", "-C", hook_root, "rev-parse", "--show-toplevel"],
    stdout=subprocess.PIPE,
    stderr=subprocess.DEVNULL,
    check=False,
    text=True,
)
if hook_repo.returncode:
    emit()
    raise SystemExit
hook_repo_root = os.path.realpath(hook_repo.stdout.strip())

seen_repositories = set()
for target in commit_targets:
    repo = subprocess.run(
        ["git", "-C", target, "rev-parse", "--show-toplevel"],
        stdout=subprocess.PIPE,
        stderr=subprocess.DEVNULL,
        check=False,
        text=True,
    )
    if repo.returncode or os.path.realpath(repo.stdout.strip()) != hook_repo_root:
        continue
    if hook_repo_root in seen_repositories:
        continue
    seen_repositories.add(hook_repo_root)

    status = subprocess.run(
        ["git", "-C", hook_repo_root, "status", "--porcelain", "-z", "--untracked-files=all"],
        stdout=subprocess.PIPE,
        stderr=subprocess.DEVNULL,
        check=False,
    )
    if status.returncode:
        continue

    paths = []
    records = status.stdout.split(b"\0")
    index = 0
    while index < len(records):
        record = records[index]
        index += 1
        if len(record) < 4:
            continue
        paths.append(record[3:])
        if record[:2] in {b"R ", b" R", b"C ", b" C", b"RC", b"CR"}:
            index += 1
    if not any(path.endswith((b".cs", b".csproj", b".sln", b".props", b".targets", b".resx")) for path in paths):
        continue

    lint = subprocess.run(
        ["bash", os.path.join(hook_repo_root, "scripts", "lint.sh")],
        cwd=hook_repo_root,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        check=False,
        text=True,
    )
    if lint.returncode:
        reason = f"Blocked: C# build guard failed (exit {lint.returncode}).\n" + "\n".join(lint.stdout.splitlines()[-20:])
        print(json.dumps({"hookSpecificOutput": {"hookEventName": "PreToolUse", "permissionDecision": "deny", "permissionDecisionReason": reason}}))
        raise SystemExit

emit()
PY
