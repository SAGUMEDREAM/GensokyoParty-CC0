#!/usr/bin/env python3
# SPDX-License-Identifier: CC0-1.0
"""Build the P-UI-01 standalone presentation prototype. No Unity inputs are modified."""
import base64
import hashlib
import html
import io
import json
import pathlib
import re
from fontTools import subset
from fontTools.ttLib import TTFont

ROOT = pathlib.Path(__file__).resolve().parents[2]
SOURCE = ROOT / "tools/prototypes/grand-board.template.html"
OUT = ROOT / "planning/prototypes/gensokyo-grand-board.html"
VENDOR = ROOT / "Temp/P-UI-01-source/three-r160.min.js"
VENDOR_SHA256 = "170c6789f43217c96b3170f4b42fafe135de7f7cd48497a4218f9757ee1d49fa"


def uri(path, mime):
    return f"data:{mime};base64," + base64.b64encode(path.read_bytes()).decode("ascii")


def build():
    vendor = VENDOR.read_bytes()
    assert hashlib.sha256(vendor).hexdigest() == VENDOR_SHA256, "Pinned Three.js source mismatch"
    text = SOURCE.read_text(encoding="utf-8")
    assets = {"characters": {}, "models": {}}
    for name in ("reimu", "marisa", "cirno", "sanae"):
        assets["characters"][name] = uri(ROOT / f"docs/art/v06/characters/{name}-chibi-neutral-v2.png", "image/png")
    for name in ("hakurei-shrine", "human-village", "magic-forest", "scarlet-mansion", "youkai-mountain", "bamboo-forest", "old-hell", "netherworld", "myouren-temple", "pine-tree", "bamboo-clump", "torii", "bridge", "stone-lantern", "ownership-flag"):
        path = ROOT / f"docs/art/v06/models/{name}.meshdata.json"
        d = json.loads(path.read_text(encoding="utf-8"))
        assets["models"][name] = {
            "p": [round(v[k], 5) for v in d["vertices"] for k in ("x", "y", "z")],
            "uv": [round(v[k], 5) for v in d["uv"] for k in ("x", "y")],
            "i": d["triangles"],
            "texture": uri(ROOT / "docs/art/v06/models/palette.png", "image/png"),
        }
    assets["economy"] = json.loads((ROOT / "Shared/com.gensokyo.gamecore/Fixtures/economy-v06.json").read_text(encoding="utf-8"))
    # The renamed WOFF2 subset is embedded with its complete OFL, not distributed as a Source-named font.
    font = TTFont(ROOT / "docs/art/v06/fonts/SourceHanSansSC-Regular.otf")
    opts = subset.Options()
    opts.flavor = "woff2"
    subsetter = subset.Subsetter(options=opts)
    subsetter.populate(text=text + json.dumps(assets["economy"], ensure_ascii=False) + "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz ·—→+−×/%#.,:!?()「」￥↗↙…")
    subsetter.subset(font)
    for rec in font["name"].names:
        if rec.nameID in (1, 4, 6, 16):
            rec.string = "GPBoardPreviewSubset".encode(rec.getEncoding())
    font.flavor = "woff2"
    buf = io.BytesIO()
    font.save(buf)
    encoded_font = base64.b64encode(buf.getvalue()).decode("ascii")
    replacements = {
        "/*__THREE_INLINE__*/": vendor.decode("utf-8").replace("</script", "<\\/script"),
        "__FONT_DATA__": encoded_font,
        "/*__ASSET_DATA__*/": json.dumps(assets, ensure_ascii=False, separators=(",", ":")),
        "__LICENSES__": html.escape("Three.js r160 (MIT)\nhttps://github.com/mrdoob/three.js/tree/r160\nSHA-256 " + VENDOR_SHA256 + "\n\n" + (ROOT / "Temp/P-UI-01-source/THREE-LICENSE.txt").read_text(encoding="utf-8") + "\n\nEmbedded renamed font subset; original Adobe Source Han Sans SC (SIL OFL 1.1)\n\n" + (ROOT / "docs/art/v06/fonts/LICENSE.txt").read_text(encoding="utf-8")),
    }
    for marker, value in replacements.items():
        assert text.count(marker) == 1, marker
        text = text.replace(marker, value)
    assert not re.search(r'<(?:script|link)[^>]+(?:src|href)=["\']https?://', text)
    assert "__FONT_DATA__" not in text and "/*__ASSET_DATA__*/" not in text
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(text, encoding="utf-8")
    print(json.dumps({"artifact": str(OUT), "bytes": OUT.stat().st_size, "sha256": hashlib.sha256(OUT.read_bytes()).hexdigest(), "fontBytes": len(buf.getvalue()), "models": len(assets["models"]), "characters": len(assets["characters"])}, ensure_ascii=True))


if __name__ == "__main__":
    build()
