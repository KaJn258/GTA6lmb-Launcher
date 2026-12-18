"""Prepare the local release directory for the cross-version update system.

Step 1-7 and 9-10 of the release pipeline. Signing is a separate step
(New-VersionManifest.ps1) and nothing is pushed to GitHub here.
"""
import json, subprocess, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
BASE = Path('G:/GTA6/lmb-1/installer-src/v1247/build/package.zip')
OUT = ROOT / 'release/1.2.5.0'
VERSION = '1.2.5.0'
EXTRA = [
    ('GTA6lmb启动器v1.2.3.exe', ROOT/'artifacts/GTA6lmb启动器v1.2.3.exe'),
    ('larp-launcher.exe', ROOT/'artifacts/larp-launcher.exe'),
    ('KaJn/bin/KaJn.Updater.exe', ROOT/'artifacts/KaJn/bin/KaJn.Updater.exe'),
    ('KaJn/source/Manifest.cs', ROOT/'src/Manifest.cs'),
    ('KaJn/source/LocalState.cs', ROOT/'src/LocalState.cs'),
    ('KaJn/source/UpdatePlan.cs', ROOT/'src/UpdatePlan.cs'),
    ('KaJn/source/ResourceFetcher.cs', ROOT/'src/ResourceFetcher.cs'),
    ('KaJn/source/UpdateTransaction.cs', ROOT/'src/UpdateTransaction.cs'),
    ('KaJn/source/UpdateUi.cs', ROOT/'src/UpdateUi.cs'),
    ('KaJn/source/Program.cs', ROOT/'src/Program.cs'),
    ('KaJn/source/Actions.cs', ROOT/'src/Actions.cs'),
    ('KaJn/source/Advice.cs', ROOT/'src/Advice.cs'),
    ('KaJn/source/Window.cs', ROOT/'src/Window.cs'),
    ('KaJn/source/Config.cs', ROOT/'src/Config.cs'),
    ('KaJn/source/Entry.cs', ROOT/'src/Entry.cs'),
    ('KaJn/source/LauncherUpdate.cs', ROOT/'src/LauncherUpdate.cs'),
    ('KaJn/source/build.ps1', ROOT/'build.ps1'),
    ('KaJn/source/history.tsv', ROOT/'src/history.tsv'),
    ('readme.md', ROOT/'artifacts/readme.md'),
    ('KaJn/changes-and-credits.md', ROOT/'docs/changes-and-credits.md'),
]

def main():
    for _, src in EXTRA:
        if not src.is_file():
            raise SystemExit('missing release input: ' + str(src))
    OUT.mkdir(parents=True, exist_ok=True)
    args = [sys.executable, '-B', str(ROOT/'tools/build_manifest.py'),
            '--version', VERSION, '--minimum-updater', '1.2.4.7',
            '--package', str(BASE), '--out', str(OUT),
            '--notes', 'v1.2.5.0 跨版本增量更新：完整签名清单、文件级断点下载、事务式安装与回滚、检查与修复，以及全新更新界面。']
    for path, src in EXTRA:
        args += ['--extra', path + '=' + str(src)]
    subprocess.check_call(args)
    info = json.loads((OUT/'version.json').read_text(encoding='utf-8'))
    print('release dir', OUT)
    print('asset', info['asset'], info['assetSize'], 'bytes')
    print('files', info['files'], 'total', info['totalBytes'])
    # Step 9: manifest vs actual release files.
    body = json.loads((OUT/'manifest-body.json').read_text(encoding='utf-8'))
    import hashlib
    with open(OUT/info['asset'], 'rb') as f:
        for e in body['files']:
            f.seek(e['offset'])
            data = f.read(e['size'])
            if len(data) != e['size'] or hashlib.sha256(data).hexdigest() != e['sha256']:
                raise SystemExit('manifest/file mismatch: ' + e['path'])
    print('VERIFIED all', len(body['files']), 'manifest entries against the content asset')

if __name__ == '__main__':
    main()
