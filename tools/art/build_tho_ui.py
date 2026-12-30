# SPDX-License-Identifier: CC0-1.0
"""Author small nine-slice UI surfaces from original vector geometry, never a reference screenshot."""
import hashlib
import json
import pathlib
from PIL import Image, ImageDraw

ROOT = pathlib.Path(__file__).resolve().parents[2]
DEST = ROOT / 'Assets/GensokyoPartyMap02/Art/VisualV11/Resources/Paper11'
SPECS = {
    'StageCard': ('#FFFDF6', '#C9D0C1'),
    'StageInk': ('#173E3C', '#456A5B'),
    'StageEvent': ('#FFFDF6', '#C9D0C1'),
    'StagePrimary': ('#B44339', '#B44339'),
    'StagePrimaryHighlight': ('#C24D40', '#D7AA55'),
    'StagePrimaryPressed': ('#87352E', '#D7AA55'),
    'StagePrimarySelected': ('#B44339', '#E8C882'),
    'StageSecondary': ('#E7EDDF', '#A4B49D'),
    'StageSecondaryHighlight': ('#F2F4E8', '#63816C'),
    'StageSecondaryPressed': ('#C7D6C0', '#456A5B'),
    'StageSecondarySelected': ('#F5E8C4', '#A77E32'),
    'StageDisabled': ('#D8DED6', '#BBC5B8'),
}


def build():
    entries = []
    for name, (fill, border) in SPECS.items():
        # Oversample the original paths for clean corners. The 18px border is fixed in Unity.
        image = Image.new('RGBA', (2048, 2048))
        draw = ImageDraw.Draw(image)
        draw.rounded_rectangle((8, 20, 2040, 2044), radius=64, fill='#BFC8B6')
        draw.rounded_rectangle((4, 4, 2040, 2028), radius=64, fill=fill, outline=border, width=8)
        if name.endswith('Selected'):
            draw.rounded_rectangle((16, 16, 2028, 2016), radius=52, outline=border, width=8)
        image = image.resize((512, 512), Image.Resampling.LANCZOS)
        path = DEST / (name + '.png')
        image.save(path)
        assert image.size == (512, 512) and image.mode == 'RGBA'
        assert image.getpixel((256, 256))[3] == 255
        entries.append({'id': name, 'path': path.relative_to(ROOT).as_posix(),
                        'editableSource': 'tools/art/build_tho_ui.py', 'size': [512, 512], 'sliceBorder': 18,
                        'source': 'Original task-authored vector paths, rasterized by Pillow; R02/R03 layout reference only',
                        'creator': 'Project / Codex assisted', 'externalRelease': 'PENDING; internal iteration only',
                        'bytes': path.stat().st_size, 'sha256': hashlib.sha256(path.read_bytes()).hexdigest()})
    output = ROOT / 'docs/art/tho-stage-ui'
    output.mkdir(parents=True, exist_ok=True)
    (output / 'asset-register.json').write_text(json.dumps(entries, indent=2) + '\n', encoding='utf-8')
    print(f'Authored {len(entries)} RGBA 512px nine-slice surfaces; {sum(e["bytes"] for e in entries)} bytes')


if __name__ == '__main__':
    build()
