"""Build the complete version manifest and the independently addressable content asset.

The content asset is a STORED zip: every managed file occupies a contiguous byte
range, so the launcher can fetch one file with a single HTTPS Range request.
No intermediate release, source checkout or third-party runtime is required.

Usage:
  python tools/build_manifest.py --version 1.2.5.0 --package <full-package.zip> \
      --extra <file=install/path> ... --out <release-dir>
"""
import argparse, hashlib, json, os, struct, sys, zipfile
from pathlib import Path

REPO = 'a2754657068/GTA6lmb-Launcher'
ASSET_NAME = 'content-{version}.zip'
# Files whose values belong to the user: replaced by field-level migration.
CONFIG = {
    'options.ini', 'bindings.ini', 'controls.ini', 'data/7952987A/settings.ini',
    'env.ini', 'KaJn/paths.ini', 'game-dir.txt',
}
# User-owned data never enters the managed file set; LocalState.Protected()
# guards those paths on disk. 'protected' is reserved for explicitly listed
# package files that must never be written by an update.
PROTECTED = set()


def sha(data):
    return hashlib.sha256(data).hexdigest()


def stored_zip(target, items):
    """Write a STORED zip by hand and return {path: (offset, size, sha256)}."""
    offsets = {}
    central = []
    with open(target, 'wb') as f:
        for path, data in items:
            name = path.encode('utf-8')
            crc = zlib_crc(data)
            offset = f.tell()
            f.write(struct.pack('<IHHHHHIIIHH', 0x04034b50, 20, 0x800, 0, 0, 0,
                                crc, len(data), len(data), len(name), 0))
            f.write(name)
            start = f.tell()
            f.write(data)
            offsets[path] = (start, len(data), sha(data))
            central.append((name, crc, len(data), offset))
        cd_start = f.tell()
        for name, crc, size, offset in central:
            f.write(struct.pack('<IHHHHHHIIIHHHHHII', 0x02014b50, 20, 20, 0x800, 0, 0, 0,
                                crc, size, size, len(name), 0, 0, 0, 0, 0, offset))
            f.write(name)
        cd_size = f.tell() - cd_start
        f.write(struct.pack('<IHHHHIIH', 0x06054b50, 0, 0, len(central), len(central), cd_size, cd_start, 0))
    return offsets


def zlib_crc(data):
    import zlib
    return zlib.crc32(data) & 0xffffffff


def verify_asset(target, offsets):
    with open(target, 'rb') as f:
        for path, (offset, size, digest) in offsets.items():
            f.seek(offset)
            data = f.read(size)
            if len(data) != size or sha(data) != digest:
                raise SystemExit('content asset mismatch: ' + path)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--version', required=True)
    ap.add_argument('--package', required=True, help='zip of the complete release directory')
    ap.add_argument('--extra', action='append', default=[], help='install/path=local/file')
    ap.add_argument('--out', required=True)
    ap.add_argument('--minimum-updater', default='1.2.4.7')
    ap.add_argument('--notes', default='')
    ap.add_argument('--sign', default='', help='PowerShell signing script')
    args = ap.parse_args()

    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    files = {}
    with zipfile.ZipFile(args.package) as z:
        for n in z.namelist():
            if n.endswith('/'):
                continue
            files[n.replace('\\', '/')] = z.read(n)
    for spec in args.extra:
        if '=' not in spec:
            raise SystemExit('bad --extra: ' + spec)
        path, src = spec.split('=', 1)
        files[path.replace('\\', '/')] = Path(src).read_bytes()
    # Checksum manifests are derived from the complete release directory.
    files.pop('KaJn/SHA256SUMS.txt', None)
    files.pop('bin/SHA256SUMS.txt', None)
    with zipfile.ZipFile(args.package) as z:
        bin_names = [l[66:] for l in z.read('bin/SHA256SUMS.txt').decode().splitlines() if len(l) >= 67]
    hashes = {n: sha(files[n]) for n in files}

    def rows(keys):
        return ''.join('%s  %s\r\n' % (hashes[n], n) for n in sorted(keys))

    chunk_b = rows([n for n in bin_names if n in hashes])
    bin_sha = sha(chunk_b.encode('utf-8'))
    chunk_m = rows(list(hashes)) + '%s  bin/SHA256SUMS.txt\r\n' % bin_sha
    # The main checksum file lists every other file but not itself.
    files['bin/SHA256SUMS.txt'] = chunk_b.encode('utf-8')
    files['KaJn/SHA256SUMS.txt'] = chunk_m.encode('utf-8')

    names = sorted(files)
    asset = ASSET_NAME.format(version=args.version)
    offsets = stored_zip(out / asset, [(n, files[n]) for n in names])
    verify_asset(out / asset, offsets)
    entries = []
    for n in names:
        start, size, digest = offsets[n]
        policy = 'protected' if n in PROTECTED else ('config' if n in CONFIG else 'managed')
        entries.append({'path': n, 'size': size, 'sha256': digest,
                        'asset': asset, 'offset': start, 'policy': policy})
    main_entry = [e for e in entries if e['path'] == 'KaJn/SHA256SUMS.txt'][0]
    if main_entry['sha256'] != sha(chunk_m.encode('utf-8')):
        raise SystemExit('checksum manifest mismatch')
    body = {
        'schemaVersion': 1,
        'version': args.version,
        'minimumUpdaterVersion': args.minimum_updater,
        'notes': args.notes or ('GTA6lmb 启动器 v%s 完整受管理文件清单' % args.version),
        'project': REPO,
        'files': entries,
    }
    raw = json.dumps(body, ensure_ascii=False, separators=(',', ':'), sort_keys=True).encode('utf-8')
    (out / 'manifest-body.json').write_bytes(raw)
    # Release-directory copies of the two checksum manifests.
    (out / 'KaJn-SHA256SUMS.txt').write_bytes(chunk_m.encode('utf-8'))
    (out / 'bin-SHA256SUMS.txt').write_bytes(chunk_b.encode('utf-8'))
    (out / 'file-list.txt').write_text('\n'.join(names) + '\n', encoding='utf-8')
    info = {'version': args.version, 'asset': asset, 'assetSize': (out / asset).stat().st_size,
            'files': len(entries), 'managed': sum(1 for e in entries if e['policy'] == 'managed'),
            'config': sum(1 for e in entries if e['policy'] == 'config'),
            'protected': sum(1 for e in entries if e['policy'] == 'protected'),
            'totalBytes': sum(e['size'] for e in entries),
            'manifestBodySha256': sha(raw), 'notes': body['notes']}
    (out / 'version.json').write_text(json.dumps(info, ensure_ascii=False, indent=2), encoding='utf-8')
    print(json.dumps(info, ensure_ascii=False))
    if args.sign:
        import subprocess
        subprocess.check_call(['powershell.exe', '-NoProfile', '-ExecutionPolicy', 'Bypass',
                               '-File', args.sign, '-Body', str(out / 'manifest-body.json'),
                               '-Output', str(out / 'manifest.json')])
        env = json.loads((out / 'manifest.json').read_text(encoding='utf-8'))
        if __import__('base64').b64decode(env['body']) != raw:
            raise SystemExit('signed body differs from the generated manifest')


if __name__ == '__main__':
    main()
