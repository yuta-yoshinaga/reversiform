#!/usr/bin/env bash
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd); TMP=$(mktemp -d); trap 'rm -rf "$TMP"' EXIT
R="$TMP/repo"; mkdir -p "$R/ReversiForm/Model" "$R/scripts" "$R/.claude/skills/coverage-gate/scripts" "$TMP/bin"
git -C "$R" init -q -b develop; git -C "$R" config user.name Test; git -C "$R" config user.email test@example.invalid
cp "$ROOT/scripts/dotnet.sh" "$ROOT/scripts/test.sh" "$R/scripts/"; cp "$ROOT/.claude/skills/coverage-gate/scripts/coverage-gate.sh" "$R/.claude/skills/coverage-gate/scripts/"
python3 -I - "$R/ReversiForm/Model/Base.cs" <<'PYCODE'
import pathlib,sys
p=pathlib.Path(sys.argv[1]); p.write_text('\n'.join(f'class B{i} {{ int M() {{ return {i}; }} }}' for i in range(1,101))+'\n')
PYCODE
git -C "$R" add .; python3 -I - "$R" <<'PY'
import subprocess,sys
r=sys.argv[1]; tree=subprocess.check_output(['git','-C',r,'write-tree']).strip(); c=subprocess.check_output(['git','-C',r,'-c','user.name=Test','-c','user.email=test@example.invalid','commit-tree',tree,'-m','base']).strip(); subprocess.run(['git','-C',r,'update-ref','refs/heads/develop',c],check=True); subprocess.run(['git','-C',r,'symbolic-ref','HEAD','refs/heads/develop'],check=True)
PY
cat >"$TMP/bin/dotnet" <<'D'
#!/usr/bin/env bash
if [[ ${1:-} == --list-sdks ]]; then echo '10.0.405 [/fake]'; exit 0; fi
r=; while (($#)); do if [[ $1 == --results-directory ]]; then r=$2; shift 2; else shift; fi; done
mkdir -p "$r"; [[ ${FAIL:-0} != 1 ]] || exit 17
echo '<TestRun><ResultSummary><Counters total="1" executed="1" passed="1" failed="0"/></ResultSummary></TestRun>' >"$r/x.trx"
[[ ${NOCOV:-0} == 1 ]] && exit 0
[[ ${EMPTYCOV:-0} == 1 ]] && { python3 -I - "$r" <<'EMPTYXML'
import pathlib,sys
r=pathlib.Path(sys.argv[1]); lines=''.join(f'<line number="{i}" hits="0"/>' for i in range(1,101)); (r/'coverage.cobertura.xml').write_text(f'<coverage><sources><source>{pathlib.Path.cwd()}</source></sources><packages><package><classes><class filename="ReversiForm/Model/Base.cs"><lines>{lines}</lines></class></classes></package></packages></coverage>')
EMPTYXML
exit 0; }
python3 -I - "$r" "${COVER:-80}" <<'PY'
import pathlib,sys
p=pathlib.Path(sys.argv[1])/'coverage.cobertura.xml'; n=int(sys.argv[2]); ls=''.join(f'<line number="{i}" hits="{int(i<=n)}"/>' for i in range(1,101)); b=''.join(f'<line number="{i}" hits="{int(i==50)}"/>' for i in range(1,101)); p.write_text(f'<coverage><sources><source>{pathlib.Path.cwd()}</source></sources><packages><package><classes><class filename="ReversiForm/Model/New.cs"><lines>{ls}</lines></class><class filename="ReversiForm/Model/Base.cs"><lines>{b}</lines></class></classes></package></packages></coverage>')
PY
D
chmod +x "$TMP/bin/dotnet"; export PATH="$TMP/bin:$PATH"; G="$R/.claude/skills/coverage-gate/scripts/coverage-gate.sh"
run(){ name=$1 want=$2; shift 2; rc=0; (cd "$R" && "$@" bash "$G" develop) >"$TMP/out" 2>&1 || rc=$?; if [[ $rc != "$want" ]]; then echo "FAIL $name ($rc expected $want)"; cat "$TMP/out"; exit 1; fi; echo "ok $name"; }
# New file ensures first TestResults creation and the exact boundary.
python3 -I - "$R/ReversiForm/Model/New.cs" <<'PYCODE'
import pathlib,sys
p=pathlib.Path(sys.argv[1]); p.write_text('\n'.join(f'class C{i} {{ int M() {{ return {i}; }} }}' for i in range(1,101))+'\n')
PYCODE
 run 'first run / 80%' 0 env COVER=80; run '79%' 1 env COVER=79
# Only the edited line is measured; the other 99 uncovered lines are unchanged.
sed -i '50s/return 50/return 500/' "$R/ReversiForm/Model/Base.cs"; run 'unchanged uncovered lines excluded' 0 env COVER=80
# The 100 added lines exercise untracked-file handling.
run 'missing coverage' 1 env NOCOV=1; run 'failed test' 1 env FAIL=1
rc=0; (cd "$R" && bash "$G" missing) >"$TMP/out" 2>&1 || rc=$?; [[ $rc == 2 ]] || { echo 'FAIL missing base'; exit 1; }; echo 'ok missing base'
# Base-only changes are excluded on a topic branch.
git -C "$R" branch topic; git -C "$R" checkout -q topic
python3 -I - "$R" <<'PYRESTORE'
import subprocess,sys,pathlib
r=sys.argv[1]; data=subprocess.check_output(['git','-C',r,'show','topic:ReversiForm/Model/Base.cs']); (pathlib.Path(r)/'ReversiForm/Model/Base.cs').write_bytes(data)
PYRESTORE
echo 'class Base { void A() { int x = 1; } }' >"$R/ReversiForm/Model/Base.cs"
git -C "$R" add ReversiForm/Model/Base.cs
python3 -I - "$R" <<'PYADVANCE'
import subprocess,sys
r=sys.argv[1]; tree=subprocess.check_output(['git','-C',r,'write-tree']).strip(); parent=subprocess.check_output(['git','-C',r,'rev-parse','develop']).strip(); c=subprocess.check_output(['git','-C',r,'-c','user.name=Test','-c','user.email=test@example.invalid','commit-tree',tree,'-p',parent,'-m','base advance']).strip(); subprocess.run(['git','-C',r,'update-ref','refs/heads/develop',c],check=True)
PYADVANCE
python3 -I - "$R" <<'PYCLEAN'
import subprocess,sys,pathlib
r=sys.argv[1]; data=subprocess.check_output(['git','-C',r,'show','topic:ReversiForm/Model/Base.cs']); (pathlib.Path(r)/'ReversiForm/Model/Base.cs').write_bytes(data)
PYCLEAN
# The topic worktree has no changed lines from this base-only edit.
run 'base only change excluded' 0 env
rm -f "$R/ReversiForm/Model/New.cs"; run 'no changed target' 0 env
# Declarations alone pass without entries; a method body does not.
git -C "$R" checkout -q topic
rm -f "$R/ReversiForm/Model/New.cs"
echo 'enum E { A, B }' >"$R/ReversiForm/Model/Enum.cs"; rc=0; (cd "$R" && env EMPTYCOV=1 bash "$G" topic) >"$TMP/out" 2>&1 || rc=$?; [[ $rc == 0 ]] || { echo 'FAIL enum-only without file entries'; cat "$TMP/out"; exit 1; }; echo 'ok enum-only without file entries'
rm "$R/ReversiForm/Model/Enum.cs"
echo 'class Body { Custom Run() {} }' >"$R/ReversiForm/Model/Body.cs"; rc=0; (cd "$R" && env NOCOV=1 bash "$G" topic) >"$TMP/out" 2>&1 || rc=$?; [[ $rc == 1 ]] || { echo 'FAIL method body without coverage'; cat "$TMP/out"; exit 1; }; echo 'ok method body without coverage'

# A repository without tracked C# targets is a configuration error.
Z="$TMP/empty"; mkdir -p "$Z/ReversiForm" "$Z/.claude/skills/coverage-gate/scripts"; cp "$G" "$Z/.claude/skills/coverage-gate/scripts/coverage-gate.sh"
git -C "$Z" init -q -b develop; git -C "$Z" config user.name Test; git -C "$Z" config user.email test@example.invalid
echo docs >"$Z/README"; git -C "$Z" add README
python3 -I - "$Z" <<'EMPTYREPO'
import subprocess,sys
r=sys.argv[1]; t=subprocess.check_output(['git','-C',r,'write-tree']).strip(); c=subprocess.check_output(['git','-C',r,'-c','user.name=Test','-c','user.email=test@example.invalid','commit-tree',t,'-m','base']).strip(); subprocess.run(['git','-C',r,'update-ref','refs/heads/develop',c],check=True); subprocess.run(['git','-C',r,'symbolic-ref','HEAD','refs/heads/develop'],check=True)
EMPTYREPO
rc=0; (cd "$Z" && bash .claude/skills/coverage-gate/scripts/coverage-gate.sh develop) >"$TMP/out" 2>&1 || rc=$?; [[ $rc == 2 ]] || { echo 'FAIL zero tracked targets'; cat "$TMP/out"; exit 1; }; echo 'ok zero tracked targets'
