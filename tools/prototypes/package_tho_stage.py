# SPDX-License-Identifier: CC0-1.0
"""Package an existing internal Windows stage build and verify every archived byte."""
import hashlib
import json
import pathlib
import sys
import zipfile

root = pathlib.Path(__file__).resolve().parents[2]
build = (root / sys.argv[1]).resolve()
task = sys.argv[2] if len(sys.argv) > 2 else 'THO-02'
assert task.startswith('THO-') and task[4:].isdigit()
assert build.parent == (root / 'Builds').resolve() and (build / 'GensokyoParty.exe').is_file()
assert (build / 'StageGateway/StageGateway.exe').is_file()
archive = build.with_name(build.name + '-Windows-x64.zip')
assert not archive.exists(), 'Existing package preserved: ' + str(archive)
web_sources = {source: build / 'StageGateway/portrait' / source.relative_to(root / 'server/StagePreview/wwwroot')
               for source in (root / 'server/StagePreview/wwwroot').rglob('*') if source.is_file()}
web_sources.update({root / 'controller' / name: build / 'StageGateway' / name for name in ['stage.html', 'stage-product.html']})
for source, shipped in web_sources.items():
    assert shipped.is_file() and source.read_bytes() == shipped.read_bytes(), 'Stale web asset: ' + str(source)
(build / '开始试玩.cmd').write_bytes(b'@echo off\r\ncd /d "%~dp0"\r\nstart "" "%~dp0GensokyoParty.exe"\r\n')
(build / '试玩说明.md').write_text(f'''# THO舞台试玩 · 截至{task}

本机内部试玩，Unity 6000.3.29f1，stage36-v2.8共享规则。完整保留本目录；双击“开始试玩.cmd”，进入后选左侧“开始十二轮试玩”。你操作灵梦，其余三席电脑；无需Unity、手机或额外安装。

本轮：顶部固定四席现金/资产与轮次，地图铺满顶部状态栏以下区域直至屏幕底边；当前玩家的操作集中在左下角小面板。按制作人12月7日意见移除横贯底部的事件/金额栏。统一浅色纸面、深青行动席、朱红主按钮，选中/按下/不可用有独立样式。暂停时决定按钮不可用。人物、建筑沿用。舞台普通骰几点走几步，咲夜/疾风改点另行显示；旧36格和大巡游规则不变。

{'人物上方显示A–D席位牌，同格排开；店铺标出归属字母、Lv.等级和三级标记，购买/扩建即时更新。选路标出方向和终点ID，当前格有本席色圈。全图与跟随保持标识大小。' if task != 'THO-02' else '棋盘归属/等级与镜头精修继续按THO-03/04推进。'}

{'镜头保留当前人物与前方六格，追讨时看双方，前景树木和建筑为人物、路线让开。骰点、移动步数和应答金额显示在右上状态内。720p/1080p/1440p已做本机布局检查，实际公共大屏等场地确定后另验。' if int(task[4:]) >= 4 else '后续继续镜头与十种局面检查。'}

{'场景保留神社、人间之里、红魔馆与森林/竹林原模型，屋瓦、木材和石材使用同一纸面颜料材质；树冠改为较完整的纸叶，草地、水面降低细碎反差。原角色和地区色彩保留。' if int(task[4:]) >= 5 else ''}

本轮事件：骰面、交易金额、追讨双方、折半结界、红雾和结算使用同一权威结果；右上主持面板“声音”循环0/25/50/75/100%，0为静音。

操作：点击“掷骰 D6”或空格；在左下角选路、买店或保留现金，面板内“更多”切换合法操作。上方“符卡”查看自己的牌；M全图，F跟随；P暂停/继续，右上主持菜单可接管、本轮收尾。完成十二轮看排名，点“再来一局”按原模式重开。

手机：在大厅选择实际局域网网卡，开放手机房间；四部手机连同一网络并访问主机显示的地址，主持私下分发四席码，认席、选角、准备后开场。公共屏不显示私牌。手机棋盘来自Unity公共相机，约2帧/秒；WebGL按本月范围暂缓。

保留经营、灵力、随机22张牌库与每席3张起手、追讨/结界、红雾、委托、变卖破产、十二轮排名。经营攻防和岔路演练明确独立，正常入口不带QA参数，不使用演练手牌。

这是可继续玩的初版，不代表四真手机、现场投影/音响、真人局长或整月美术验收通过。异常时退出本窗口后重新打开；需要原版时，原Stage-V24-1206-203115目录仍保留。请向制作人反馈画面与实际操作感受。
''', encoding='utf-8')


def digest(stream):
    result = hashlib.sha256()
    for chunk in iter(lambda: stream.read(1024 * 1024), b''):
        result.update(chunk)
    return result.hexdigest()


files = sorted(p for p in build.rglob('*') if p.is_file() and not any('donotship' in part.lower() or 'dontship' in part.lower() for part in p.parts))
manifest = {}
with zipfile.ZipFile(archive, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=6) as bundle:
    for file in files:
        name = build.name + '/' + file.relative_to(build).as_posix()
        bundle.write(file, name)
        with file.open('rb') as source:
            manifest[name] = digest(source)
with zipfile.ZipFile(archive) as bundle:
    assert set(bundle.namelist()) == set(manifest)
    for name, expected in manifest.items():
        with bundle.open(name) as stream:
            assert digest(stream) == expected, name
with archive.open('rb') as stream:
    sha256 = digest(stream)
archive.with_suffix(archive.suffix + '.sha256').write_text(sha256 + '  ' + archive.name + '\n', encoding='ascii')
report = {'passed': True, 'build': str(build), 'archive': str(archive), 'bytes': archive.stat().st_size,
          'sha256': sha256, 'verifiedEntries': len(manifest), 'entries': manifest,
          'webAssetsMatchCurrentSource': len(web_sources),
          'excludes': 'Unity folders explicitly marked DoNotShip / DontShip only; source build retained'}
evidence = root / 'planning/evidence' / task
evidence.mkdir(parents=True, exist_ok=True)
(evidence / 'package-verification.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps({k: v for k, v in report.items() if k != 'entries'}, ensure_ascii=False, indent=2))
