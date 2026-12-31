#!/usr/bin/env bash
# Only Windows can build the installer, so check here what must not change and how the workflows use it.
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
python3 -I - "$ROOT" <<'PY'
import re
import sys
from pathlib import Path

root = Path(sys.argv[1])
raw = (root / 'installer/ReversiForm.iss').read_bytes()
assert raw.isascii(), 'the .iss file must be ASCII'
iss = raw.decode().replace('\r\n', '\n').split('\n')
# Installed copies are found by these values, so a published one must never change.
for line in (
    'AppId={{026E89CF-C5D6-4E92-B186-33AF643270BF}',
    'AppName=ReversiForm',
    'DefaultDirName={autopf}\\ReversiForm',
    'PrivilegesRequired=lowest',
    'OutputBaseFilename=ReversiForm-Setup-{#AppVersion}',
):
    assert line in iss, line

def ordered(text, *parts):
    at = -1
    for part in parts:
        at = text.find(part, at + 1)
        assert at >= 0, f'missing or out of order: {part}'

ci = (root / '.github/workflows/ci.yml').read_text()
app_job = ci[ci.index('  windows-app:'):]
ordered(app_job, 'name: Windows App', 'build-app.ps1 -Version', 'smoke-app.ps1', 'build-installer.ps1 -Version', 'test-installer.ps1', 'upload-artifact@')

release = (root / '.github/workflows/release-tag.yml').read_text()
ordered(release, 'github-tag-action@', 'dry_run: true', 'build-app.ps1 -Version', 'smoke-app.ps1', 'build-installer.ps1 -Version', 'test-installer.ps1', 'upload-artifact@', 'download-artifact@', 'package-app.sh', 'release-action@')
assert release.count('github-tag-action@') == 1, 'the version must be computed once'
for line in ("tag_prefix: ''", 'artifactErrorsFailBuild: true', 'immutableCreate: true', 'artifacts: artifacts/release/*'):
    assert len(re.findall(rf'^\s*{re.escape(line)}\s*$', release, re.M)) == 1, line
assert release.count('contents: write') == 1, 'only the release job may write'
assert release.index('contents: write') > release.index('test-installer.ps1'), 'the build job must not write'
for name in ('ci.yml', 'release-tag.yml'):
    text = (root / '.github/workflows' / name).read_text()
    assert not re.search(r'^\s*(?:- )?run:.*\$\{\{ *(?:needs|steps)', text, re.M), f'{name}: pass the version through env'
assert not (root / 'Setup').exists() and 'Setup' not in (root / 'ReversiForm.sln').read_text(encoding='utf-8-sig'), 'the old setup project is back'
PY
echo 'windows installer: ok'
