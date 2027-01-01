#!/usr/bin/env bash
# Renovate runs outside this repository, so check here that its patterns still find the versions they must update.
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
python3 -I - "$ROOT" <<'PY'
import json, re, subprocess, sys
from pathlib import Path
root = Path(sys.argv[1])
config = json.loads((root / 'renovate.json').read_text())
files = subprocess.run(['git', '-C', str(root), 'ls-files'], capture_output=True, text=True, check=True).stdout.splitlines()
found = {}
for manager in config['customManagers']:
    assert manager['customType'] == 'regex'
    for name in files:
        if not any(re.search(p.strip('/'), name) for p in manager['managerFilePatterns']):
            continue
        text = (root / name).read_text(encoding='utf-8-sig')
        for pattern in manager['matchStrings']:
            for match in re.finditer(pattern.replace('(?<', '(?P<'), text):
                dep = match.groupdict().get('depName') or manager['depNameTemplate']
                source = match.groupdict().get('datasource') or manager['datasourceTemplate']
                found.setdefault((source, dep), []).append((name, match['currentValue']))
sdk = found.pop(('docker', 'mcr.microsoft.com/dotnet/sdk'))
assert sorted(name for name, _ in sdk) == ['ReversiForm.Tests/ReversiForm.Tests.csproj', 'ReversiForm/ReversiForm.csproj', 'global.json', 'scripts/dotnet.sh'], sdk
assert len({value for _, value in sdk}) == 1 and re.fullmatch(r'\d+\.0', sdk[0][1]), sdk
(name, tag), = found.pop(('custom.doxygen', 'doxygen/doxygen'))
assert name == '.github/workflows/api-docs.yml' and re.fullmatch(r'Release_\d+_\d+_\d+', tag), (name, tag)
assert not found, found
# A new version changes one value in each file, so no second spelling may be left behind.
docs = (root / name).read_text()
assert docs.count(tag) == 1 and tag[8:].replace('_', '.') not in docs, 'api-docs.yml writes the version twice'
wrapper = (root / 'scripts/dotnet.sh').read_text()
assert len(re.findall(r'\b10\\?\.0\b', wrapper)) == 1, 'dotnet.sh writes the version twice'

rules = config['packageRules']
rule = lambda dep: [r for r in rules if dep in r.get('matchDepNames', [])]
(sdk_rule,), (doxygen_rule,) = rule('mcr.microsoft.com/dotnet/sdk'), rule('doxygen/doxygen')
allowed = re.compile(sdk_rule['allowedVersions'].strip('/'))
assert [v for v in ('8.0', '9.0', '10.0', '11.0', '12.0', '13.0', '20.0', '21.0') if allowed.search(v)] == ['8.0', '10.0', '12.0', '20.0'], 'only long-term versions of .NET'
# The built-in manager would move global.json alone.
assert [r['enabled'] for r in rule('dotnet-sdk')] == [False]
assert 'Microsoft.NETFramework' not in json.dumps(config) and 'System.Resources.Extensions' not in json.dumps(config), 'rules of packages that are gone'
# This registry gives no dates: waiting for an age would hold the updates forever.
assert sdk_rule['minimumReleaseAge'] is None
# A person must write the new checksum, so this update must not hold back the others.
small = next(r['groupSlug'] for r in rules if r.get('groupSlug') == 'non-major')
for r in (sdk_rule, doxygen_rule):
    assert r['groupSlug'] != small and rules.index(r) > next(i for i, x in enumerate(rules) if x.get('groupSlug') == small), 'a later rule wins'
assert any('<currentDigest>' in p for m in config['customManagers'] for p in m['matchStrings']), 'the hash changes with the release'
assert '"automerge": true' not in json.dumps(config), 'merges need the user'
PY
echo 'renovate: ok'
