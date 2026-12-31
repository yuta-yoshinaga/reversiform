#!/usr/bin/env bash
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd); TMP=$(mktemp -d); trap 'rm -rf "$TMP"' EXIT
python3 -I - "$ROOT" "$TMP" <<'PY'
import json,pathlib,subprocess,sys,os
root=pathlib.Path(sys.argv[1]); tmp=pathlib.Path(sys.argv[2]); settings=json.loads((root/'.claude/settings.json').read_text()); hooks=[h for group in settings['hooks']['PreToolUse'] for h in group['hooks']]
assert len(hooks)==7, len(hooks)
assert all(h['timeout']==(180 if 'csharp-build-guard.sh' in h['command'] else 15) for h in hooks)
expected={'commit-sanity.sh','git-restore-guard.sh','proc-kill-guard.sh','unquoted-heredoc-backtick-guard.sh','worktree-branch-guard.sh','bulk-add-guard.sh','csharp-build-guard.sh'}
for name in expected:
 assert (root/'.claude/hooks'/name).is_file(), name
 assert any(f'/.claude/hooks/{name}' in h['command'] for h in hooks), name
# Resolve the hook root from a nested working directory, with no project-dir override.
subprocess.run(['git','init','-q',str(tmp)],check=True)
(tmp/'.claude').mkdir(); (tmp/'.claude/hooks').symlink_to(root/'.claude/hooks',target_is_directory=True)
(tmp/'nested').mkdir()
(tmp/'json.py').write_text("open('POISONED','w').write('x')\nraise RuntimeError('loaded local json')\n")
env={k:v for k,v in os.environ.items() if k!='CLAUDE_PROJECT_DIR'}
for h in hooks:
 p=subprocess.run(['bash','-c',h['command']],cwd=tmp/'nested',input=json.dumps({'tool_input':{'command':'echo hi'}}),text=True,capture_output=True,timeout=15,env=env)
 assert p.returncode==0,(h,p.stdout,p.stderr)
 assert json.loads(p.stdout)=={},(h,p.stdout)
assert not (tmp/'nested/POISONED').exists()
print('settings and isolated-python guards: ok')
PY
