#!/usr/bin/env python3
# SPDX-License-Identifier: CC0-1.0
"""Author static planning diagrams/data. This is not a game or a Unity scene generator."""
from pathlib import Path
import csv
import hashlib
import json
import math
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib import font_manager
from matplotlib.patches import Circle, FancyArrowPatch, Rectangle, Polygon

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'planning/map-redesign-01'
OUT.mkdir(parents=True,exist_ok=True)
font_manager.fontManager.addfont(str(ROOT/'docs/art/v06/fonts/SourceHanSansSC-Regular.otf'))
plt.rcParams.update({'font.family':'Source Han Sans SC','svg.fonttype':'path','axes.unicode_minus':False})
ids=['00','23','03','04','05','06','19','20','09','10','11','12','07','08','15','16','17','18','13','14','21','22','02','01']
points=[(3,0),(3,1),(3,2),(4,2),(4,3),(3,3),(2,3),(1,3),(0,3),(0,4),(-1,4),(-1,3),(-2,3),(-2,2),(-2,1),(-3,1),(-3,0),(-2,0),(-2,-1),(-1,-1),(0,-1),(0,0),(1,0),(2,0)]
names=['博丽神社','商业街','寺子屋','林间歇脚处','雾雨魔法店','香霖堂','灵力泉','红魔馆庭院','大图书馆','山脚驿站','河童工坊','守矢参道','能力卡市场','竹林小径','永远亭药房','地底入口','旧都集市','地灵殿前庭','异变调查点','冥界入口','白玉楼庭院','寺院市集','寺院参道','神社茶歇']
regions=[
 dict(id='hakurei',name='博丽神社',nodes=['00','23'],bounds=[20,-12,26,24],color='#cc5065',label=[35,-9]),
 dict(id='forest',name='魔法之森',nodes=['03','04','05','06'],bounds=[20,12,28,20],color='#39725e',label=[41,29]),
 dict(id='nether',name='冥界入口（示意）',nodes=['19','20'],bounds=[4,20,16,18],color='#ad87b9',label=[12,35]),
 dict(id='mountain',name='妖怪之山 / 守矢',nodes=['09','10','11','12'],bounds=[-14,20,20,38],color='#677c9a',label=[-4,53]),
 dict(id='scarlet',name='雾之湖 / 红魔馆',nodes=['07','08'],bounds=[-44,12,30,34],color='#a44b64',label=[-29,42]),
 dict(id='hell',name='旧地狱（下层景观）',nodes=['15','16','17','18'],bounds=[-44,-4,32,16],color='#78657e',label=[-34,4]),
 dict(id='bamboo',name='迷途竹林 / 永远亭',nodes=['13','14'],bounds=[-24,-32,20,28],color='#679b4b',label=[-13,-29]),
 dict(id='temple',name='命莲寺',nodes=['21','22'],bounds=[-4,-24,12,28],color='#8a7089',label=[2,-21]),
 dict(id='village',name='人间之里',nodes=['01','02'],bounds=[8,-16,12,28],color='#b4894c',label=[14,-12]),
]
by_region={node:r['id'] for r in regions for node in r['nodes']}
nodes=[dict(order=i+1,id=id,name=names[int(id)],region=by_region[id],grid=[x*4,z*4],position=[x*8,0,z*8]) for i,(id,(x,z)) in enumerate(zip(ids,points))]
byid={n['id']:n for n in nodes}
edges=[dict(id=f"proposal-main-{a['id']}-{nodes[(i+1)%24]['id']}",fromId=a['id'],toId=nodes[(i+1)%24]['id'],kind='main',cost=1) for i,a in enumerate(nodes)]
for i,(a,b) in enumerate([('03','06'),('09','12'),('15','18')],1):
 edges.append(dict(id=f'S{i}',legacyEdgeId=f'e{a}_{b}',fromId=a,toId=b,kind='shortcut',cost=1))
buildings=[
 dict(id='hakurei-shrine',name='博丽神社主殿',center=[34,0,1],cells=[6,5],height=7),
 dict(id='magic-shop',name='雾雨魔法店',center=[40,0,21],cells=[4,3],height=6),
 dict(id='scarlet-mansion',name='红魔馆',center=[-30,0,22],cells=[8,6],height=10),
 dict(id='human-village',name='人里街区组合',center=[12,0,8],cells=[6,4],height=6),
 dict(id='moriya-shrine',name='守矢神社',center=[-4,12,44],cells=[6,4],height=7),
 dict(id='eientei',name='永远亭',center=[-9,0,-21],cells=[7,5],height=6),
 dict(id='myouren-temple',name='命莲寺',center=[2,0,-16],cells=[4,4],height=7),
 dict(id='old-hell-palace',name='地灵殿景观',center=[-34,-6,0],cells=[6,4],height=7),
 dict(id='nether-gate',name='冥界结界地标',center=[12,0,35],cells=[4,3],height=6),
]
plan=dict(task='P-MAP-REDESIGN-01',status='DESIGN_CANDIDATE_NOT_IMPLEMENTED',gridCellMeters=2,nodeSpacingMeters=8,nodeGridInterval=4,nodePlaneY=0,routeVersion='map-redesign-01-candidate',mainOrder=ids,nodes=nodes,edges=edges,regions=regions,buildings=buildings,mountain=dict(bounds=[-16,36,24,20],topY=20,platformY=12),note='Existing fixture is preserved. Proposed main-edge rewiring requires design approval and a new content version; stable node IDs/names and three shortcut endpoint pairs are retained.')
(OUT/'layout-candidate.json').write_text(json.dumps(plan,ensure_ascii=False,indent=2),encoding='utf-8')
with (OUT/'nodes.csv').open('w',encoding='utf-8-sig',newline='') as f:
 w=csv.writer(f);w.writerow(['巡游序号','稳定ID','名称','区域','格X','格Z','世界X米','世界Y米','世界Z米','下一主路ID'])
 for i,n in enumerate(nodes):w.writerow([n['order'],n['id'],n['name'],n['region'],*n['grid'],*n['position'],nodes[(i+1)%24]['id']])

def draw(mode):
 fig=plt.figure(figsize=(19.2,10.8),dpi=100,facecolor='#fafbf7')
 ax=fig.add_axes([.055,.13,.67,.77]);ax.set_aspect('equal');ax.set_facecolor('#fafbf7')
 ax.set_xlim(-48,52);ax.set_ylim(-36,62)
 title={'main':'A1 · 24 节点等距主环','shortcuts':'A2 · 三个三步绕行段 / 一步捷径','regions':'A3 · 区域与模块占格'}[mode]
 fig.text(.055,.947,title,fontsize=25,color='#273f35',weight='bold')
 fig.text(.055,.906,'P-MAP-REDESIGN-01   /   设计候选   /   2 m 隐藏单位格 · 8 m 节点间距',fontsize=12,color='#64756a')
 for r in regions:
  x,z,w,h=r['bounds'];ax.add_patch(Rectangle((x,z),w,h,color=r['color'],alpha=.09 if mode!='regions' else .16,zorder=0))
  ax.text(*r['label'],r['name'],ha='center',va='center',fontsize=11,color=r['color'],weight='bold',zorder=2)
 for x in range(-48,53,2):ax.axvline(x,color='#b9c9bc',lw=.35,alpha=.35,zorder=0)
 for z in range(-36,63,2):ax.axhline(z,color='#b9c9bc',lw=.35,alpha=.35,zorder=0)
 for b in buildings:
  x,y,z=b['center'];w,h=[v*2 for v in b['cells']];ax.add_patch(Rectangle((x-w/2,z-h/2),w,h,fill=False,edgecolor='#7f9181',linewidth=.8,linestyle='--',zorder=1))
  if mode=='regions':ax.text(x,z,b['name']+'\n'+str(b['cells'][0])+'×'+str(b['cells'][1])+' 格',ha='center',va='center',fontsize=8,color='#4b6554')
 x,z,w,h=plan['mountain']['bounds'];ax.add_patch(Rectangle((x,z),w,h,facecolor='#74889c',edgecolor='#687e8a',alpha=.16,zorder=0));ax.text(-4,57,'模块山体 12×10 格 · 最高 20 m',ha='center',fontsize=9,color='#51667e')
 for e in edges:
  a=byid[e['fromId']]['position'];b=byid[e['toId']]['position']
  short=e['kind']=='shortcut'
  if short and mode=='main':continue
  color=('#aa3d5c' if short else '#435b4a');lw=3 if short else 2.2
  ax.plot([a[0],b[0]],[a[2],b[2]],color=color,lw=lw,linestyle='--' if short else '-',zorder=4)
  mid=((a[0]+b[0])/2,(a[2]+b[2])/2);dx=(b[0]-a[0])/8;dz=(b[2]-a[2])/8
  ax.add_patch(FancyArrowPatch((mid[0]-dx*.8,mid[1]-dz*.8),(mid[0]+dx*.8,mid[1]+dz*.8),arrowstyle='-|>',mutation_scale=11,color=color,lw=1.0,zorder=5))
  if short:ax.text(mid[0]-dz*2,mid[1]+dx*2,e['id']+' · 8 m',fontsize=9,color=color,ha='center',va='center',bbox=dict(facecolor='#fafbf7',edgecolor='none',pad=1),zorder=8)
 for n in nodes:
  x,_,z=n['position'];r=next(r for r in regions if r['id']==n['region']);branch=n['id'] in ['03','09','15']
  ax.add_patch(Circle((x,z),1.55,facecolor='#fffdf7',edgecolor='#aa3d5c' if branch else r['color'],lw=2.3 if branch else 1.5,zorder=6));ax.text(x,z,n['id'],fontsize=8,ha='center',va='center',color='#263c32',weight='bold',zorder=7)
  if mode=='regions':continue
  # Full names are in nodes.csv; removing edge labels keeps adjacent nodes readable.
 ax.set_xticks(range(-48,53,8));ax.set_yticks(range(-32,57,8));ax.tick_params(labelsize=8,colors='#6c8272');ax.set_xlabel('世界 X / m；右方',fontsize=10,color='#64756a');ax.set_ylabel('世界 Z / m；参考图上方',fontsize=10,color='#64756a')
 for spine in ax.spines.values():spine.set_visible(False)
 fig.text(.755,.82,'每一步都有相同尺度',fontsize=19,color='#334e3c',weight='bold')
 lines=['单位格：2 m × 2 m',
        '节点间距：4 格 = 8 m',
        '所有路线锚点：Y = 0',
        '24 段主路：每段 8 m',
        '3 条捷径：每条 8 m',
        '',
        '03 → 04 → 05 → 06：24 m',
        '03 → 06：8 m',
        '09 → 10 → 11 → 12：24 m',
        '09 → 12：8 m',
        '15 → 16 → 17 → 18：24 m',
        '15 → 18：8 m',
        '',
        '实线：单向主路',
        '虚线：单向捷径',
        '红边圆点：路线选择点',
        '',
        '圆内数字为稳定 ID，非巡游序号。',
        '完整新主路顺序见 nodes.csv。',
        '网格只在设计/编辑器内显示。',
        '正式画面隐藏格线。']
 fig.text(.755,.77,'\n'.join(lines),fontsize=11,color='#536c5b',va='top',linespacing=1.65)
 fig.text(.055,.055,'地理为棋盘抽象；冥界是入口示意。主路顺序调整待设计批准，正式 C# fixture 未改动。',fontsize=11,color='#657b6c')
 fig.savefig(OUT/f'A{1 if mode=="main" else 2 if mode=="shortcuts" else 3}-{mode}.png',dpi=100)
 fig.savefig(OUT/f'A{1 if mode=="main" else 2 if mode=="shortcuts" else 3}-{mode}.svg',dpi=100)
 plt.close(fig)
for mode in ['main','shortcuts','regions']:draw(mode)

def orientation(a,b,c):return (b[0]-a[0])*(c[2]-a[2])-(b[2]-a[2])*(c[0]-a[0])
report={'task':plan['task'],'mainCount':24,'shortcutCount':3,'nodeCount':len(nodes),'uniqueAnchors':len({tuple(n['position']) for n in nodes}),'edgeDistances':[],'errors':[]}
for e in edges:
 a,b=byid[e['fromId']]['position'],byid[e['toId']]['position'];distance=math.dist(a,b);report['edgeDistances'].append(dict(edge=e['id'],meters=distance));assert distance==8
assert all(n['position'][1]==0 for n in nodes)
assert set(ids)=={f'{i:02}' for i in range(24)}
for n in nodes:assert all(v%4==0 for v in n['grid'])
for i,e in enumerate(edges):
 for j,f in enumerate(edges):
  if j<=i or {e['fromId'],e['toId']}&{f['fromId'],f['toId']}:continue
  a,b,c,d=[byid[k]['position'] for k in [e['fromId'],e['toId'],f['fromId'],f['toId']]]
  assert not (max(min(a[0],b[0]),min(c[0],d[0]))<=min(max(a[0],b[0]),max(c[0],d[0])) and max(min(a[2],b[2]),min(c[2],d[2]))<=min(max(a[2],b[2]),max(c[2],d[2]))),(e['id'],f['id'])
assert {e['fromId'] for e in edges if e['kind']=='shortcut'}=={'03','09','15'}
assert len({e['id'] for e in edges})==27 and all(e['cost']==1 for e in edges)
for b in buildings:
 x,y,z=b['center'];wx,wz=[c*2 for c in b['cells']]
 assert all(v%2==0 for v in [x-wx/2,x+wx/2,z-wz/2,z+wz/2]),b['id']
 for e in edges:
  a,c=byid[e['fromId']]['position'],byid[e['toId']]['position']
  # Reject building footprint intersections against the road corridor including a 1.5 m half-width.
  xmin,xmax=min(a[0],c[0])-1.5,max(a[0],c[0])+1.5;zmin,zmax=min(a[2],c[2])-1.5,max(a[2],c[2])+1.5
  assert not (x-wx/2<xmax and x+wx/2>xmin and z-wz/2<zmax and z+wz/2>zmin),(b['id'],e['id'])
report.update(result='PASS',minMeters=8,maxMeters=8,mainLengthMeters=192,mainCrossings=0,allEdgeNonEndpointIntersections=0,buildingRoadOverlaps=0,buildingGridBoundaryChecks=len(buildings),sourceFixtureSha256=hashlib.sha256((ROOT/'Shared/com.gensokyo.gamecore/Fixtures/board-v1.json').read_bytes()).hexdigest())
(OUT/'geometry-check.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({k:report[k] for k in ['result','nodeCount','mainCount','shortcutCount','minMeters','maxMeters','mainCrossings','buildingRoadOverlaps']}))
