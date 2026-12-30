#!/usr/bin/env python3
# SPDX-License-Identifier: CC0-1.0
"""Check that the delivered HTML contains its resources and valid mesh buffers."""
import base64
import hashlib
import json
from html.parser import HTMLParser
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[2]


class Resources(HTMLParser):
    def __init__(self):
        super().__init__()
        self.external = []

    def handle_starttag(self, tag, attrs):
        for key, value in attrs:
            if key in ("src", "href", "poster") and value and not value.startswith(("data:", "#")):
                self.external.append((tag, key, value))


def check():
    artifact = ROOT / "planning/prototypes/gensokyo-grand-board.html"
    text = artifact.read_text(encoding="utf-8")
    parser = Resources()
    parser.feed(text)
    assert not parser.external, parser.external
    assert all(url.startswith("data:") for url in re.findall(r"url\(([^)]+)\)", text[:text.index("</style>")]))
    data = json.loads(re.search(r'<script id="inline-assets" type="application/json">(.*?)</script>', text, re.S).group(1))
    assert len(data["characters"]) == 4 and len(data["models"]) == 15
    for model in data["models"].values():
        assert len(model["p"]) % 3 == 0 and len(model["uv"]) == len(model["p"]) // 3 * 2
        assert len(model["i"]) % 3 == 0 and 0 <= min(model["i"]) <= max(model["i"]) < len(model["p"]) // 3
        assert base64.b64decode(model["texture"].split(",", 1)[1]).startswith(b"\x89PNG")
    for src in data["characters"].values():
        assert base64.b64decode(src.split(",", 1)[1]).startswith(b"\x89PNG")
    assert "The MIT License" in text and "SIL OPEN FONT LICENSE Version 1.1" in text
    script = re.findall(r"<script(?: [^>]*)?>(.*?)</script>", text, re.S)[-1]
    scratch = ROOT / "Temp/P-UI-01-source"
    scratch.mkdir(parents=True, exist_ok=True)
    (scratch / "runtime.js").write_text(script, encoding="utf-8")
    result = {"task": "P-UI-01", "result": "PASS", "bytes": artifact.stat().st_size,
              "sha256": hashlib.sha256(artifact.read_bytes()).hexdigest(), "models": len(data["models"]),
              "characters": len(data["characters"]), "externalResourceAttributes": parser.external,
              "meshBuffers": "PASS", "embeddedImageSignatures": "PASS", "licenseNotices": "PASS"}
    evidence = ROOT / "planning/evidence/P-UI-01"
    evidence.mkdir(parents=True, exist_ok=True)
    (evidence / "static-checks.json").write_text(json.dumps(result, indent=2), encoding="utf-8")
    print(json.dumps(result))


if __name__ == "__main__":
    check()
