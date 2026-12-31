#!/usr/bin/env bash
# The SDK project takes every source and resource file by itself. A list of its own could miss one again.
set -euo pipefail
ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
python3 -I - "$ROOT" <<'PY'
import subprocess, sys
import xml.etree.ElementTree as ET
from pathlib import Path
root = Path(sys.argv[1])
project = ET.parse(root / 'ReversiForm/ReversiForm.csproj').getroot()
assert project.attrib == {'Sdk': 'Microsoft.NET.Sdk'}, 'the app must be an SDK project'
values = {node.tag: (node.text or '').strip() for group in project.iter('PropertyGroup') for node in group}
listed = [ET.tostring(node, encoding='unicode').strip() for node in project.iter() if node.tag in ('Compile', 'EmbeddedResource')]
assert not listed, f'files are listed by hand: {listed}'
assert not {name for name in values if name.startswith('EnableDefault')}, 'the default files are turned off'
for name, value in {
    'OutputType': 'WinExe', 'UseWindowsForms': 'true', 'RuntimeIdentifier': 'win-x64', 'SelfContained': 'true',
    'PublishSingleFile': 'true', 'IncludeNativeLibrariesForSelfExtract': 'true', 'ApplicationIcon': 'favicon.ico',
    'Product': 'ReversiForm', 'IncludeSourceRevisionInInformationalVersion': 'false',
}.items():
    assert values.get(name) == value, f'{name} must be {value}, not {values.get(name)}'
assert 'PublishTrimmed' not in values, 'Windows Forms does not support trimming'
assert '2017 Yuta Yoshinaga' in values['Copyright']
for name in ('Directory.Build.targets', 'tools/WinFormsBuildCheck', 'ReversiForm/App.config', 'ReversiForm/Properties/AssemblyInfo.cs'):
    assert not (root / name).exists(), f'{name} belongs to .NET Framework'
# Version 1 used the font of the system. .NET has another default, which makes the windows wider.
program = (root / 'ReversiForm/Program.cs').read_text(encoding='utf-8-sig')
order = [program.index(x) for x in ('SetHighDpiMode(HighDpiMode.DpiUnaware)', 'EnableVisualStyles()', 'SetCompatibleTextRenderingDefault(false)', 'SetDefaultFont(SystemFonts.DefaultFont)', 'Application.Run(new Reversi())')]
assert order == sorted(order), order
assert 'ApplicationConfiguration' not in program
assert "GetMethod('ConfigureLook'" in (root / 'scripts/try-forms.ps1').read_text(), 'the pictures must show the look of the app'
# Nothing may still speak of the old framework. The installer removes the old config, and its tests name it.
old = subprocess.run(['git', '-C', str(root), 'grep', '-nIiE', r'4\.6\.1|net461|vswhere|\.NET Framework|NETFramework|AssemblyInfo\.cs|exe\.config', '--', '.', ':!.claude/hooks/*.test.sh', ':!installer/*.iss', ':!scripts/test-installer.ps1', ':!*.resx', ':!*.Designer.cs', ':!Doxygen/Doxyfile.doxy', ':!.gitignore'], capture_output=True, text=True)
assert old.returncode == 1, 'the old framework is still named:\n' + old.stdout + old.stderr
PY
echo 'project files: ok'
