#!/usr/bin/env bash
# scripts/package-app.sh <app-dir> <version> <out-dir> makes the zip to attach to a release.
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd); TMP=$(mktemp -d); trap 'rm -rf "$TMP"' EXIT
fail(){ echo "FAIL $*"; exit 1; }
app(){ rm -rf "$TMP/app"; mkdir "$TMP/app"; printf 'MZexe' >"$TMP/app/ReversiForm.exe"; printf 'net' >"$TMP/app/DOTNET-LICENSE.txt"; printf 'others' >"$TMP/app/DOTNET-THIRD-PARTY-NOTICES.txt"; }
package(){ rm -rf "$TMP/out"; bash "$ROOT/scripts/package-app.sh" "$TMP/app" "$1" "$TMP/out" >"$TMP/log" 2>&1; }
refused(){ if package "$2"; then fail "accepted $1"; fi; [[ -s $TMP/log ]] || fail "no message for $1"; [[ -z $(ls -A "$TMP/out" 2>/dev/null) ]] || fail "left output for $1"; }

app; package 1.2.3 || { cat "$TMP/log"; fail 'refused a good app'; }
zip=ReversiForm-1.2.3.zip
[[ $(ls "$TMP/out" | sort | tr '\n' ' ') == "$zip $zip.sha256 " ]] || fail "files: $(ls "$TMP/out")"
(cd "$TMP/out" && sha256sum -c --quiet "$zip.sha256") || fail 'checksum'
python3 -I - "$TMP/out/$zip" "$ROOT/LICENSE" <<'P' || fail 'zip content'
import sys, zipfile
z = zipfile.ZipFile(sys.argv[1])
d = 'ReversiForm-1.2.3/'
assert sorted(z.namelist()) == [d + 'DOTNET-LICENSE.txt', d + 'DOTNET-THIRD-PARTY-NOTICES.txt', d + 'LICENSE', d + 'ReversiForm.exe'], z.namelist()
assert z.read(d + 'ReversiForm.exe') == b'MZexe'
assert z.read(d + 'LICENSE') == open(sys.argv[2], 'rb').read()
P

app; rm "$TMP/app/ReversiForm.exe"; refused 'a missing exe' 1.2.3
# The exe holds .NET, so the terms of .NET go with it.
app; rm "$TMP/app/DOTNET-LICENSE.txt"; refused 'a missing license of .NET' 1.2.3
app; rm "$TMP/app/DOTNET-THIRD-PARTY-NOTICES.txt"; refused 'missing notices of .NET' 1.2.3
app; : >"$TMP/app/ReversiForm.exe.config"; refused 'a config of .NET Framework' 1.2.3
app; : >"$TMP/app/ReversiForm.exe"; refused 'an empty exe' 1.2.3
app; printf 'text' >"$TMP/app/ReversiForm.exe"; refused 'an exe without the MZ mark' 1.2.3
app; : >"$TMP/app/System.Resources.Extensions.dll"; refused 'an extra DLL' 1.2.3
app; : >"$TMP/app/ReversiForm.pdb"; refused 'debug symbols' 1.2.3
app; refused 'an empty version' ''
app; refused 'a path as the version' ../1.2.3
app; refused 'a version with a prefix' v1.2.3

# The release must package before it creates the tag: a rerun after the tag exists makes no release.
python3 -I - "$ROOT/.github/workflows/release-tag.yml" <<'P' || fail 'release-tag.yml'
import re, sys
s = open(sys.argv[1]).read()
order = [s.index(x) for x in ('github-tag-action@', 'build-app.ps1', 'smoke-app.ps1', 'upload-artifact@', 'download-artifact@', 'package-app.sh', 'release-action@')]
assert order == sorted(order), order
assert re.search(r'dry_run: true', s), 'the tag action must only compute the version'
assert re.search(r'artifactErrorsFailBuild: true', s)
assert re.search(r'commit: \$\{\{ github\.sha \}\}', s)
assert s.count('contents: write') == 1
assert re.search(r'needs: version', s)
assert re.search(r'needs: \[version, build\]', s)
assert re.search(r'immutableCreate: true', s)
P
echo 'ok package-app'
