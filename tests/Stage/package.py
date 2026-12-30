"""Package an already verified internal Windows directory and verify every entry."""
import hashlib
import json
from pathlib import Path
import sys
import zipfile

root = Path(sys.argv[1]).resolve(strict=True)
archive = root.with_name(root.name + '-Windows-x64.zip')
if archive.exists() and '--verify-existing' not in sys.argv:
    raise SystemExit('Existing archive preserved: ' + str(archive))
files = sorted(p for p in root.rglob('*') if p.is_file())
if any('stage-seat-codes' in p.name or 'SmokeEvidence' in p.parts for p in files):
    raise SystemExit('Private/runtime evidence does not belong in the portable package')
manifest = {p.relative_to(root).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in files}
if not archive.exists():
    with zipfile.ZipFile(archive, 'w', zipfile.ZIP_DEFLATED, compresslevel=6) as out:
        for p in files:
            out.write(p, root.name + '/' + p.relative_to(root).as_posix())
with zipfile.ZipFile(archive) as package:
    assert len(package.namelist()) == len(manifest)
    for name, expected in manifest.items():
        with package.open(root.name + '/' + name) as item:
            hasher = hashlib.sha256()
            for chunk in iter(lambda: item.read(1024 * 1024), b''):
                hasher.update(chunk)
            digest = hasher.hexdigest()
        assert digest == expected, name
digest = hashlib.sha256(archive.read_bytes()).hexdigest()
archive.with_suffix(archive.suffix + '.sha256').write_text(digest + '  ' + archive.name + '\n', encoding='utf-8')
evidence = Path('planning/evidence/StageV21')
(evidence / 'package-source-manifest.json').write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding='utf-8')
result = dict(status='PASS', archive=str(archive), files=len(manifest), runtimeBytes=sum(p.stat().st_size for p in files), zipBytes=archive.stat().st_size, sha256=digest, verification='Every ZIP entry SHA256 equals its source file')
(evidence / 'package-verification.json').write_text(json.dumps(result, indent=2, ensure_ascii=False), encoding='utf-8')
print(json.dumps(result, indent=2, ensure_ascii=False))
