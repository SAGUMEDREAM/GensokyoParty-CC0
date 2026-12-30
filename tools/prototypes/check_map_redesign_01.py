# SPDX-License-Identifier: CC0-1.0
"""Validate design artifacts only; does not run or modify the game."""
from pathlib import Path
from PIL import Image
import csv
import hashlib
import json
import re
from urllib.parse import unquote
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/"planning/map-redesign-01"
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
plan=json.loads((OUT/"layout-candidate.json").read_text(encoding="utf-8-sig"))
geometry=json.loads((OUT/"geometry-check.json").read_text(encoding="utf-8-sig"))
fixture=ROOT/"Shared/com.gensokyo.gamecore/Fixtures/board-v1.json"
baseline="4b6ae33478963be457fafc011a78953779631cc8436d82b467d5b31962239d26"
assert sha(fixture)==baseline==geometry["sourceFixtureSha256"]
assert len(plan["nodes"])==24 and len(plan["edges"])==27
assert geometry["result"]=="PASS"
assert all(e["meters"]==8 for e in geometry["edgeDistances"])
with (OUT/"resources.csv").open(encoding="utf-8-sig",newline="") as f:
 resources=list(csv.DictReader(f))
assert len(resources)==43
assert len({r["ID"] for r in resources})==43
required={f"MT-{i:02}" for i in range(1,11)}|{f"BL-{i:02}" for i in range(1,6)}
assert required <= {r["ID"] for r in resources}
images=[]
for name in ["A1-main.png","A2-shortcuts.png","A3-regions.png",
             "B1-mountain.png","C1-panorama-1920.png",
             "C2-turn-1920.png","C3-property-1920.png"]:
 p=OUT/name
 with Image.open(p) as im:
  assert im.size==(1920,1080),(name,im.size)
  im.verify()
 images.append({"file":name,"width":1920,"height":1080,"sha256":sha(p)})
raw=[]
for p in sorted((OUT/"art/source").glob("*.png")):
 with Image.open(p) as im:width,height=im.size;im.verify()
 raw.append({"file":str(p.relative_to(OUT)).replace("\\","/"),
             "width":width,"height":height,"sha256":sha(p)})
assert len(raw)==3
docs=list(OUT.glob("*.md"))+[
 ROOT/"planning/P-MAP-REDESIGN-01_HANDOFF.md",
 ROOT/"planning/P-MAP-REDESIGN-01_STAGE_REPORT.md",
 ROOT/"docs/adr/P-MAP-REDESIGN-01-equal-grid.md"]
checked=0
for p in docs:
 for link in re.findall(r"\[[^\]]*\]\(([^)]+)\)",p.read_text(encoding="utf-8-sig")):
  if re.match(r"^[a-zA-Z]+://",link) or link.startswith("#"):continue
  target=unquote(link.split("#",1)[0])
  assert (p.parent/target).resolve().is_file(),(p.name,link)
  checked+=1
html=(OUT/"boards.html").read_text(encoding="utf-8-sig")
for link in re.findall(r'<img[^>]+src="([^"]+)"',html):
 assert (OUT/link).is_file(),link
assert "1920px" in html and "1080px" in html
report={
 "task":"P-MAP-REDESIGN-01","result":"PASS",
 "scope":"DESIGN_ONLY_NOT_RUNTIME_ACCEPTANCE",
 "images":images,"rawImages":raw,"resourceTypeCount":len(resources),
 "localMarkdownLinksChecked":checked,"protectedFixtureSha256":sha(fixture),
 "browserExport":{"engine":"Chromium159.0.8154.6",
   "observedInToolOutput":{"externalHttp":0,"consoleErrors":0,"consoleWarnings":0},
   "session":"map-redesign-01","closed":True},
 "humanVisualAcceptance":"PENDING",
 "unityBuildAndRuntime":"NOT_RUN_DESIGN_SCOPE",
 "device":"NOT_RUN_DEFERRED_BY_OWNER"
}
(OUT/"delivery-check.json").write_text(
 json.dumps(report,ensure_ascii=False,indent=2),encoding="utf-8")
entries=[]
for p in sorted(OUT.rglob("*")):
 if p.is_file() and p.name!="SHA256SUMS.txt":
  entries.append(sha(p)+"  "+str(p.relative_to(OUT)).replace("\\","/"))
(OUT/"SHA256SUMS.txt").write_text("\n".join(entries)+"\n",encoding="utf-8")
print(json.dumps({"result":"PASS","finalPngCount":len(images),
 "rawImageCount":len(raw),"resourceTypes":len(resources),
 "localLinks":checked,"fixtureUnchanged":True}))

