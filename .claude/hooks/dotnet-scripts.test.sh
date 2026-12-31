#!/usr/bin/env bash
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd); TMP=$(mktemp -d); trap 'rm -rf "$TMP"' EXIT
mkdir -p "$TMP/repo/scripts" "$TMP/bin"; cp "$ROOT/scripts/dotnet.sh" "$ROOT/scripts/test.sh" "$TMP/repo/scripts/"
cat >"$TMP/bin/dotnet" <<'D'
#!/usr/bin/env bash
if [[ ${1:-} == --list-sdks ]]; then printf '%s\n' "${SDK_LIST:-10.0.405 [/fake]}"; exit 0; fi
printf '%s\n' "$*" >>"$LOG"
if [[ ${1:-} == --version ]]; then echo '10.0.405'; exit 0; fi
r=; while (($#)); do if [[ $1 == --results-directory ]]; then r=$2; shift 2; else shift; fi; done
mkdir -p "$r"; case ${MODE:-ok} in none) exit 0;; zero) n=0;p=0;; failed) n=2;p=1;; *) n=2;p=2;; esac
echo "<TestRun><ResultSummary><Counters total=\"$n\" executed=\"$n\" passed=\"$p\" failed=\"$((n-p))\"/></ResultSummary></TestRun>" >"$r/x.trx"
[[ ${MODE:-ok} != nocov ]] && echo '<coverage/>' >"$r/coverage.cobertura.xml"
exit "${RC:-0}"
D
cat >"$TMP/bin/docker" <<'D'
#!/usr/bin/env bash
if [[ $1 == kill ]]; then echo "$*" >>"$LOG"; exit 0; fi
printf '%s\n' "$*" >>"$LOG"
sleep 30
D
chmod +x "$TMP/bin/"*; export PATH="$TMP/bin:$PATH" LOG="$TMP/log" XDG_CACHE_HOME="$TMP/cache"
# Waits until the docker stub has started, so the signal cannot arrive before the wrapper is ready.
await_docker(){ for _ in {1..200}; do if grep -q '^run ' "$LOG"; then return; fi; sleep .05; done; echo 'FAIL docker did not start'; exit 1; }
runfail(){ if "$@" >"$TMP/out" 2>&1; then echo "FAIL accepted $*"; exit 1; fi; }
runfail env MODE=none bash "$TMP/repo/scripts/test.sh"
runfail env MODE=zero bash "$TMP/repo/scripts/test.sh"
runfail env MODE=failed bash "$TMP/repo/scripts/test.sh"
: >"$LOG"; env MODE=ok TEST_RESULTS_DIR="$TMP/result" bash "$TMP/repo/scripts/test.sh" --filter FullyQualifiedName~X >"$TMP/out"
grep -q '^tests: 2 passed$' "$TMP/out"; grep -q -- '--filter FullyQualifiedName~X' "$LOG"
SDK_LIST='10.0.405 [/fake]' bash "$TMP/repo/scripts/dotnet.sh" --version >"$TMP/out"
grep -q '^--version$' "$LOG" || { echo 'FAIL host dotnet not selected for 10.0 SDK'; exit 1; }
: >"$LOG"
SDK_LIST='3.1.426 [/fake]' bash "$TMP/repo/scripts/dotnet.sh" build >"$TMP/out" & sdk_pid=$!
await_docker; kill -TERM "$sdk_pid" 2>/dev/null || :; wait "$sdk_pid" 2>/dev/null || :
grep -q '^kill reversiform-dotnet-' "$LOG" || { echo 'FAIL docker not selected for 3.1-only SDK'; exit 1; }
grep -q 'mcr.microsoft.com/dotnet/sdk:10.0' "$LOG" || { echo 'FAIL default Docker SDK image is not 10.0'; exit 1; }; grep -q -- '-e DOTNET_SYSTEM_NET_DISABLEIPV6=1' "$LOG" || { echo 'FAIL IPv6 workaround not passed to Docker'; exit 1; }
: >"$LOG"
SDK_LIST='9.10.0 [/fake]' bash "$TMP/repo/scripts/dotnet.sh" build >"$TMP/out" & sdk_pid=$!
await_docker; kill -TERM "$sdk_pid" 2>/dev/null || :; wait "$sdk_pid" 2>/dev/null || :
grep -q '^kill reversiform-dotnet-' "$LOG" || { echo 'FAIL docker selected for non-leading 10.0 SDK'; exit 1; }
mkdir -p "$TMP/no-docker"
ln -s "$TMP/bin/dotnet" "$TMP/no-docker/dotnet"
ln -s /bin/bash "$TMP/no-docker/bash"
ln -s /usr/bin/grep "$TMP/no-docker/grep"
ln -s /usr/bin/dirname "$TMP/no-docker/dirname"
rc=0; PATH="$TMP/no-docker" SDK_LIST='3.1.426 [/fake]' bash "$TMP/repo/scripts/dotnet.sh" build >"$TMP/out" 2>&1 || rc=$?
[[ $rc == 127 ]] && grep -q 'host dotnet does not have a 10.0 SDK' "$TMP/out" || { echo 'FAIL missing docker did not explain SDK fallback'; cat "$TMP/out"; exit 1; }
# Without any dotnet. The machine may have a real one, so the search path holds only the needed tools.
mkdir -p "$TMP/no-dotnet"; ln -s "$TMP/bin/docker" "$TMP/no-dotnet/docker"
for tool in bash dirname grep id mkdir sleep; do ln -s "$(command -v "$tool")" "$TMP/no-dotnet/$tool"; done
: >"$LOG"
PATH="$TMP/no-dotnet" XDG_CACHE_HOME="$TMP/cache" bash "$TMP/repo/scripts/dotnet.sh" build >"$TMP/out" & pid=$!; await_docker; kill -TERM "$pid"
for _ in {1..40}; do kill -0 "$pid" 2>/dev/null || break; sleep .1; done
if kill -0 "$pid" 2>/dev/null; then echo 'FAIL wrapper did not exit promptly'; kill -KILL "$pid"; exit 1; fi
wait "$pid" || :; grep -q '^kill reversiform-dotnet-' "$LOG" || { echo 'FAIL docker kill missing'; exit 1; }
echo 'dotnet scripts: ok'
