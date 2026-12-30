# SPDX-License-Identifier: CC0-1.0
"""Inspect source assets without changing the generated artwork."""
import csv, hashlib, json, struct, wave
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'docs/art/v06'
REPORT = ROOT / 'planning/evidence/P-ART-01'
ids = 'reimu marisa sakuya cirno sanae youmu nitori yukari'.split()
rows, images, audio, models = [], [], [], []
for character in ids:
    for kind in ('chibi', 'portrait'):
        path = ART / 'characters' / f'{character}-{kind}-neutral-v2.png'
        image = Image.open(path)
        assert image.mode == 'RGBA', str(path)
        alpha = image.getchannel('A')
        assert alpha.getextrema()[0] == 0 and alpha.getextrema()[1] >= 250, str(path)
        assert alpha.getbbox(), str(path)
        provenance = json.loads(path.with_suffix('.provenance.json').read_text(encoding='utf-8'))
        assert provenance['prompt'] and provenance['originalPath'], str(path)
        images.append({'id': character, 'kind': kind, 'size': image.size, 'alpha': alpha.getextrema(), 'visibleBounds': alpha.getbbox()})
for path in sorted((ART / 'audio').glob('*.wav')):
    with wave.open(str(path)) as wav:
        assert wav.getnchannels() == 1 and wav.getsampwidth() == 2
        samples = struct.unpack('<' + 'h' * wav.getnframes(), wav.readframes(wav.getnframes()))
        peak = max(abs(s) for s in samples)
        assert 0 < peak < 32767, str(path)
        audio.append({'id': path.stem, 'seconds': len(samples) / wav.getframerate(), 'peak': peak, 'sampleRate': wav.getframerate()})
for path in sorted((ART / 'models').glob('*.bbmodel')):
    model = json.loads(path.read_text(encoding='utf-8'))
    assert model['elements'] and model['textures'] and model['outliner'], str(path)
    data = json.loads(path.with_suffix('.meshdata.json').read_text(encoding='utf-8'))
    assert len(data['vertices']) == len(data['uv']) and len(data['triangles']) % 3 == 0
    assert max(data['triangles']) < len(data['vertices']) and min(data['triangles']) >= 0
    assert len(data['triangles']) // 3 < 5000, str(path)
    models.append({'id': path.stem, 'triangles': len(data['triangles']) // 3})
assert len(images) == 16 and len(audio) == 11 and len(models) == 20
for path in sorted(ART.rglob('*')):
    if not path.is_file() or path.name=='asset-register.csv':
        continue
    source = 'Original task-authored source'
    rights = 'Internal review; external release approval pending'
    if path.suffix == '.png' and 'characters' in path.parts:
        source = path.with_suffix('.provenance.json').relative_to(ROOT).as_posix()
        rights = 'AI-assisted Touhou fan art; OpenAI terms and Touhou guideline review recorded; release pending'
    elif 'fonts' in path.parts:
        source = 'Adobe source-han-sans official repository'
        rights = 'SIL Open Font License 1.1; accompanying LICENSE.txt'
    relative=path.relative_to(ART)
    editable=path
    if path.suffix=='.png' and path.with_suffix('.svg').exists():editable=path.with_suffix('.svg')
    elif path.suffix in ('.png','.wav') and 'characters' not in path.parts and 'fonts' not in path.parts:
        editable=ROOT/'tools/art'/('build_v06_models.py' if 'models' in path.parts else 'build_v06_ui_audio.py')
    elif path.suffix=='.obj':editable=path.with_suffix('.bbmodel')
    generated='characters' in path.parts and path.suffix=='.png'
    font='fonts' in path.parts
    digest=hashlib.sha256(path.read_bytes()).hexdigest()
    rows.append({'assetId':'art.v06.'+'.'.join(relative.parts),'category':relative.parts[0],
                 'path':path.relative_to(ROOT).as_posix(),'sourceEditablePath':editable.relative_to(ROOT).as_posix(),
                 'creator':'Adobe' if font else 'Project original; Codex assisted',
                 'provenance':source,'toolAndVersion':'image_gen imagegen; exact model/version UNKNOWN' if generated else 'Adobe official distribution' if font else 'Task-authored Python source; native Unity/Blockbench import verified',
                 'inputRights':'Text-directed unofficial Touhou fan work; account terms review pending' if generated else 'Adobe official font; OFL' if font else 'Original geometry, vector primitives or synthesis; no extracted game assets',
                 'termsUrl':'https://openai.com/policies/terms-of-use/ ; https://touhou-project.news/guideline/' if generated else 'https://github.com/adobe-fonts/source-han-sans/tree/release' if font else '',
                 'termsCheckedAt':'2026-12-01','licenseId':'OFL-1.1' if font else 'PENDING-INTERNAL',
                 'attribution':'Adobe Source Han Sans; accompanying OFL' if font else 'Unofficial Touhou fan project; final asset license pending',
                 'redistributionAllowed':'Yes subject to OFL' if font else 'PENDING',
                 'modificationAllowed':'Yes subject to OFL' if font else 'Internal project iteration; external terms pending',
                 'aiAssisted':'false' if font else 'true','contentHash':digest,
                 'reviewer':'Codex source/native checks; producer art review pending','reviewDate':'2026-12-01','status':'review',
                 'bytes':path.stat().st_size,'sha256':digest,'source':source,'rights':rights})
REPORT.mkdir(parents=True, exist_ok=True)
(REPORT / 'source-validation.json').write_text(json.dumps({'images': images, 'audio': audio, 'models': models, 'status': 'PASS source checks; native visual review separate'}, ensure_ascii=False, indent=2), encoding='utf-8')
with (ART / 'asset-register.csv').open('w', newline='', encoding='utf-8-sig') as stream:
    fields=next(csv.reader((ROOT/'templates/ASSET_REGISTER.csv').open(encoding='utf-8-sig')))
    writer = csv.DictWriter(stream, fieldnames=fields+['bytes','sha256','source','rights'])
    writer.writeheader(); writer.writerows(rows)
print(json.dumps({'characters':len(images),'models':len(models),'audio':len(audio),'registeredFiles':len(rows),'status':'PASS'}))
