# SPDX-License-Identifier: CC0-1.0
"""Validate presentation coordinates against the unchanged authoritative graph."""
import hashlib,json,math,re
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
fixture=ROOT/'Shared/com.gensokyo.gamecore/Fixtures/board-v1.json'
graph=json.loads(fixture.read_text(encoding='utf-8-sig'))
# Clockwise orthogonal loop with three one-edge openings across three-edge bays.
ring=[(3,0),(3,1),(3,2),(4,2),(4,3),(3,3),(2,3),(1,3),(0,3),(0,4),(-1,4),(-1,3),(-2,3),(-2,2),(-2,1),(-3,1),(-3,0),(-2,0),(-2,-1),(-1,-1),(0,-1),(0,0),(1,0),(2,0)]
points={f'{i:02}':(ring[(i-1)%24][0]*8,ring[(i-1)%24][1]*8) for i in range(24)}
def source_points(source):
    match=re.search(r'Map02Anchors\s*=\s*\{(.*?)\};',source,re.S)
    assert match is not None,'Map02Anchors declaration not found'
    values=re.findall(r'new\s+Vector2\(\s*([-\d.]+)\s*,\s*([-\d.]+)\s*\)',match.group(1))
    assert len(values)==24,'Expected 24 source anchors'
    return {f'{i:02}':tuple(map(float,p)) for i,p in enumerate(values)}
def check_source(source):
    actual=source_points(source)
    assert actual==points,'Runtime Map02Anchors differ from validated layout'
    return actual
source=(ROOT/'Shared/com.gensokyo.gamecore/Runtime/Play01/Play01Map02.cs').read_text(encoding='utf-8-sig')
points=check_source(source)
# Prove coordinate drift is rejected without touching production source.
mutated=re.sub(r'new Vector2\(16,0\)', 'new Vector2(18,0)', source, count=1)
assert mutated!=source,'Drift regression mutation no longer matches source'
try:
    check_source(mutated)
except AssertionError:
    pass
else:
    raise AssertionError('Coordinate drift regression was not rejected')
assert len(set(points.values()))==24
assert graph['nodes']==list(points)
assert [(e['from'],e['to']) for e in graph['edges'] if e['kind']=='main']==[(f'{i:02}',f'{(i+1)%24:02}') for i in range(24)]
assert [(e['from'],e['to']) for e in graph['edges'] if e['kind']=='shortcut']==[('03','06'),('09','12'),('15','18')]
def cross(a,b,c):return (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
def on(a,b,p):return cross(a,b,p)==0 and min(a[0],b[0])<=p[0]<=max(a[0],b[0]) and min(a[1],b[1])<=p[1]<=max(a[1],b[1])
def intersects(a,b,c,d):
    return cross(a,b,c)*cross(a,b,d)<0 and cross(c,d,a)*cross(c,d,b)<0 or any((on(a,b,c),on(a,b,d),on(c,d,a),on(c,d,b)))
for edge in graph['edges']:
    a,b=points[edge['from']],points[edge['to']]
    assert math.dist(a,b)==8,edge
for i,e in enumerate(graph['edges']):
    for f in graph['edges'][i+1:]:
        if {e['from'],e['to']}&{f['from'],f['to']}:continue
        assert not intersects(points[e['from']],points[e['to']],points[f['from']],points[f['to']]),(e,f)
assert all(x%2==z%2==0 for x,z in points.values())
out=ROOT/'planning/evidence/P-MAP-02';out.mkdir(parents=True,exist_ok=True)
data={'task':'P-MAP-02','fixtureSha256':hashlib.sha256(fixture.read_bytes()).hexdigest(),'gridMeters':2,'edgeMeters':8,'nodes':[{'id':id,'position':[x,0,z]} for id,(x,z) in points.items()],'edges':graph['edges'],'checks':{'uniqueNodes':24,'equalLengthEdges':27,'mainLengthMeters':192,'nonIncidentIntersections':0,'fixtureModified':False},'notRun':['building clearance: requires scene placements','camera occlusion: requires runtime scene'],'note':'Presentation coordinates only. Original node IDs, main order and shortcuts preserved. Regional geography differs from the rejected reordered candidate.'}
(out/'topology.json').write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(data['checks']))
