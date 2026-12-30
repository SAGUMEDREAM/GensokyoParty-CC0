# SPDX-License-Identifier: CC0-1.0
"""Author original miniature scenery in editable bbmodel + portable OBJ + Unity mesh data.

Shapes follow the observed v0.6 pages 36/37, not extracted game assets. 1 unit = 1 m;
Y up, front -Z, ground pivot. Blockbench coordinates use 16 units per metre.
"""
from __future__ import annotations
import base64
import io
import json
import math
from pathlib import Path
import uuid
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'docs/art/v06/models'
PALETTE = ['#F5F6F8','#293A40','#A83B48','#556878','#6D8A75','#A8C8BA',
           '#8A6F5A','#C6B8A4','#B09BC7','#D9B8D2','#718CA0','#C6D8E4',
           '#E0C68E','#52614F','#544A5D','#A5A9AE']
UID = uuid.UUID('793bc17b-5279-4c81-b9bb-2a41442cd4af')

def uid(name): return str(uuid.uuid5(UID, name))

class Model:
    def __init__(self, name): self.name, self.parts = name, []

    def mesh(self, name, vertices, faces, color):
        assert 0 <= color < len(PALETTE)
        assert all(len(f) >= 3 and all(0 <= k < len(vertices) for k in f) for f in faces)
        for f in faces:
            a,b,c = [vertices[k] for k in f[:3]]
            ab=[b[i]-a[i] for i in range(3)]; ac=[c[i]-a[i] for i in range(3)]
            cross=[ab[1]*ac[2]-ab[2]*ac[1],ab[2]*ac[0]-ab[0]*ac[2],ab[0]*ac[1]-ab[1]*ac[0]]
            assert sum(v*v for v in cross)>1e-12, (name,f)
        self.parts.append(dict(name=name,vertices=vertices,faces=faces,color=color))

    def box(self, name, x,y,z, w,h,d, color):
        assert min(w,h,d)>0
        v=[[x+sx*w/2,y+sy*h,z+sz*d/2] for sy in [0,1] for sz in [-1,1] for sx in [-1,1]]
        faces=[[0,2,3,1],[4,5,7,6],[0,1,5,4],[2,6,7,3],[0,4,6,2],[1,3,7,5]]
        self.mesh(name,v,[list(reversed(f)) for f in faces],color)

    def cylinder(self,name,x,y,z,r,h,color,n=8,top_radius=None):
        rt=r if top_radius is None else top_radius
        assert rt>0 and r>0 and h>0
        v=[[x+rr*math.cos(i*2*math.pi/n),y+yy,z+rr*math.sin(i*2*math.pi/n)]
           for yy,rr in [(0,r),(h,rt)] for i in range(n)]
        faces=[list(reversed(range(n))),list(range(n,2*n))]
        faces += [[i,(i+1)%n,(i+1)%n+n,i+n] for i in range(n)]
        self.mesh(name,v,[list(reversed(f)) for f in faces],color)

    def roof(self,name,x,y,z,w,d,h,color):
        # Continuous curved eaves: ring samples share vertices; no floating roof strips.
        rings=[(1,0),(.82,.08),(.57,.43),(.22,.88)]
        v=[]
        for s,t in rings:
            for xx,zz in [(-1,-1),(1,-1),(1,1),(-1,1)]:
                v.append([x+xx*w*s/2,y+h*t,z+zz*d*s/2])
        v += [[x-w*.15,y+h,z],[x+w*.15,y+h,z]]
        faces=[]
        for j in range(3):
            for i in range(4): faces.append([j*4+i,j*4+(i+1)%4,(j+1)*4+(i+1)%4,(j+1)*4+i])
        faces += [[12,13,17,16],[13,14,17],[14,15,16,17],[15,12,16]]
        # Roof upper face winding points up.
        faces=[list(reversed(f)) for f in faces]
        self.mesh(name,v,faces,color)
        self.box(name+' ridge',x,y+h-.015,z,w*.36,.09,.12,color)

    def house(self,name,x,z,w=2.5,d=1.8,wall=0,roof=3,height=1.1):
        self.box(name+' foundation',x,0,z,w+.18,.15,d+.18,15)
        self.box(name+' plaster',x,.15,z,w,height,d,wall)
        self.box(name+' lower timber',x,.20,z,w+.03,.12,d+.03,6)
        for sx in [-1,1]:
            for sz in [-1,1]: self.box(name+' post',x+sx*(w/2-.09),.15,z+sz*(d/2-.06),.13,height+.04,.13,6)
        self.box(name+' door',x,.15,z-d/2-.015,.4,.85,.055,6)
        for sx in [-1,1]:
            wx=x+sx*w*.29
            self.box(name+' window frame',wx,.55,z-d/2-.035,.48,.46,.055,6)
            self.box(name+' paper window',wx,.59,z-d/2-.07,.39,.37,.025,11)
            self.box(name+' window bar',wx,.59,z-d/2-.09,.025,.37,.015,6)
        self.roof(name+' roof',x,height+.15,z,w+.55,d+.55,.72,roof)

    def torii(self,name,x,z,scale=1,color=2):
        for sx in [-1,1]:
            self.cylinder(name+' post',x+sx*.72*scale,0,z,.09*scale,1.65*scale,color)
            self.cylinder(name+' foot',x+sx*.72*scale,0,z,.13*scale,.20*scale,1)
        self.box(name+' cross tie',x,1.20*scale,z,1.85*scale,.12*scale,.13*scale,color)
        self.box(name+' top beam',x,1.62*scale,z,2.0*scale,.14*scale,.24*scale,color)
        self.box(name+' cap',x,1.76*scale,z,2.2*scale,.09*scale,.28*scale,1)
        self.box(name+' plaque',x,1.34*scale,z-.1*scale,.2*scale,.27*scale,.04*scale,12)

    def lantern(self,name,x,z):
        self.box(name+' base',x,0,z,.35,.12,.35,15)
        self.cylinder(name+' stem',x,.12,z,.10,.45,15)
        self.box(name+' light',x,.57,z,.28,.27,.28,0)
        self.roof(name+' hood',x,.84,z,.48,.48,.18,3)

    def tree(self,name,x,z,color=4):
        self.cylinder(name+' trunk',x,0,z,.10,.7,6,6)
        for y,r,h in [(.45,.65,.65),(.93,.5,.58),(1.35,.3,.5)]:
            self.cylinder(name+' crown',x,y,z,r,h,color,7,.035)

    def bamboo(self,name,x,z):
        for dx,dz,h in [(0,0,1.8),(.22,.13,2.2),(-.18,.25,1.55)]:
            self.cylinder(name+' stalk',x+dx,0,z+dz,.045,h,4,6)
            for y in [.4,.8,1.2]: self.cylinder(name+' node',x+dx,y,z+dz,.06,.035,5,6)
            for side in [-1,1]:
                self.mesh(name+' leaf',[[x+dx,y0,z+dz] for y0 in [h*.7,h*.7+.06]]+
                          [[x+dx+side*.46,h*.7+.24,z+dz+.13]],[[0,1,2],[2,1,0]],13)

    def write(self):
        OUT.mkdir(parents=True,exist_ok=True)
        atlas=Image.new('RGB',(len(PALETTE)*16,16))
        for i,col in enumerate(PALETTE): atlas.paste(col,(i*16,0,(i+1)*16,16))
        buf=io.BytesIO(); atlas.save(buf,format='PNG')
        (OUT/'palette.png').write_bytes(buf.getvalue())
        tex='data:image/png;base64,'+base64.b64encode(buf.getvalue()).decode()
        elements=[]; obj=['# Original GensokyoParty P-ART-01, 1 unit = 1 metre','mtllib palette.mtl']; offset=1
        flat_vertices=[]; flat_uv=[]; triangles=[]
        for index,p in enumerate(self.parts):
            color=p['color']; u=(color+.5)/len(PALETTE)
            elements.append(dict(name=p['name'],type='mesh',uuid=uid(self.name+str(index)),origin=[0,0,0],rotation=[0,0,0],
                shading='flat',vertices={str(i):[round(c*16,6) for c in v] for i,v in enumerate(p['vertices'])},
                faces={str(i):dict(vertices=[str(k) for k in f],uv={str(k):[color*16+8,8] for k in f},texture=0) for i,f in enumerate(p['faces'])}))
            obj += ['o '+p['name'].replace(' ','_'),'usemtl Palette']
            obj += ['v '+' '.join(f'{c:.6f}' for c in v) for v in p['vertices']]
            obj += [f'vt {u:.8f} 0.5' for v in p['vertices']]
            for f in p['faces']:
                obj.append('f '+' '.join(f'{offset+k}/{offset+k}' for k in f))
                # Duplicate per face for hard normals in the Unity mesh.
                start=len(flat_vertices)
                flat_vertices.extend([dict(x=p['vertices'][k][0],y=p['vertices'][k][1],z=p['vertices'][k][2]) for k in f])
                flat_uv.extend([dict(x=u,y=.5) for k in f])
                for k in range(1,len(f)-1): triangles += [start,start+k,start+k+1]
            offset+=len(p['vertices'])
        bb=dict(meta=dict(format_version='4.12',model_format='free',box_uv=False),name=self.name,model_identifier=self.name,
                resolution=dict(width=256,height=16),elements=elements,outliner=[e['uuid'] for e in elements],
                textures=[dict(name='palette.png',id='0',uuid=uid('palette'),source=tex,mode='bitmap',width=256,height=16,uv_width=256,uv_height=16)])
        (OUT/(self.name+'.bbmodel')).write_text(json.dumps(bb,ensure_ascii=False),encoding='utf8')
        (OUT/(self.name+'.obj')).write_text('\n'.join(obj)+'\n',encoding='utf8')
        (OUT/(self.name+'.meshdata.json')).write_text(json.dumps(dict(id=self.name,vertices=flat_vertices,uv=flat_uv,triangles=triangles),separators=(',',':')),encoding='utf8')
        (OUT/'palette.mtl').write_text('newmtl Palette\nKd 1 1 1\nmap_Kd palette.png\n',encoding='utf8')
        return dict(id=self.name,parts=len(self.parts),triangles=len(triangles)//3,vertices=len(flat_vertices),status='review')

def make_models():
    result=[]
    m=Model('hakurei-shrine'); m.house('main shrine',0,.55,3,2,0,3,1.4); m.torii('vermilion torii',0,-1.8,1.1)
    for x in [-1.5,1.5]: m.lantern('stone lantern',x,-1.1)
    m.box('offering box',0,.15,-.72,.62,.38,.4,6)
    for i in range(5): m.box('offering slots',-.24+i*.12,.53,-.72,.065,.025,.3,1)
    result.append(m)
    m=Model('human-village'); m.house('shop',-.9,0,2.0,1.6,7,3); m.house('school',1.2,.45,1.5,1.5,0,6,1.35)
    m.box('shop sign',-.9,1.0,-.86,.68,.3,.07,0)
    for x in [-1.5,-.3]: m.cylinder('red lantern',x,.75,-1,.13,.3,2)
    result.append(m)
    m=Model('magic-forest'); m.house('magic shop',-.65,.1,2.1,1.7,7,13,1.25)
    m.cylinder('chimney',-.2,1.4,.6,.18,1.3,15,6)
    m.tree('forest pine',1.05,.9,13); m.tree('small pine',-1.7,.8,4)
    for x,z in [(1,-.65),(1.5,-.3),(-1.5,-1)]:
        m.cylinder('mushroom stalk',x,0,z,.07,.3,0,6);m.cylinder('mushroom cap',x,.3,z,.24,.14,8,8,.07)
    result.append(m)
    m=Model('scarlet-mansion'); m.house('mansion main',0,.2,3.1,1.8,2,14,1.65)
    for x in [-1.42,1.42]:
        m.box('tower',x,0,.25,.8,2.35,.9,2);m.roof('tower spire',x,2.35,.25,1.1,1.1,.92,14)
        for y in [.65,1.55]:m.box('tower window',x,y,-.22,.23,.45,.04,11)
    for x in [-1.8,1.8]:m.box('gate pillar',x,0,-1.3,.25,.9,.25,15)
    for x in [-1.5,-1,-.5,0,.5,1,1.5]:m.box('iron fence',x,0,-1.3,.045,.7,.045,1)
    m.box('gate rail',0,.55,-1.3,3.2,.045,.045,1); result.append(m)
    m=Model('youkai-mountain'); m.house('kappa workshop',-.75,0,2,1.6,10,3)
    for i in range(8):
        angle=i*math.pi/4;x=.75+.57*math.cos(angle);y=.65+.57*math.sin(angle)
        m.box('waterwheel paddle',x,y-.07,-.4,.18,.14,.32,6)
    m.cylinder('wheel axle',.75,.35,-.4,.1,.5,15)
    m.torii('mountain shrine gate',1.2,.7,.65)
    for i in range(4):m.box('stone stair',1.2,i*.08,-.25-i*.22,1,.08,.22,15)
    result.append(m)
    m=Model('bamboo-forest');m.house('eientei pharmacy',0,.3,3.2,1.5,0,4,1.05)
    for x,z in [(-1.9,.2),(1.9,.45),(-1.6,1.3),(1.4,1.25)]:m.bamboo('bamboo',x,z)
    m.box('medicine drawer cabinet',-1,0,-.75,.6,.6,.25,6)
    for x in [-1.17,-.85]:
        for y in [.16,.36]:m.box('drawer handle',x,y,-.9,.08,.03,.025,12)
    result.append(m)
    m=Model('old-hell');m.house('palace',.6,.5,2.3,1.9,8,14,1.5)
    for x in [-1.4,-.2]:
        m.box('market counter',x,0,-.9,.9,.5,.65,6);m.roof('market canopy',x,1.0,-.9,1.15,.9,.22,2)
        for dx in [-.42,.42]:m.box('stall post',x+dx,0,-.9,.05,1.05,.05,6)
    m.cylinder('hot spring stone rim',-1.4,0,.65,.65,.18,15,10)
    m.cylinder('hot spring water',-1.4,.18,.65,.50,.025,10,10);result.append(m)
    m=Model('netherworld');m.house('hakugyokurou',0,.45,3.1,1.8,0,8,1.3)
    for x in [-1.75,1.75]:
        m.cylinder('cherry trunk',x,0,-.15,.09,.85,6,6)
        for dx,yy,dz,r in [(-.23,.85,0,.38),(.22,1.05,.1,.48),(0,1.4,0,.38)]:
            m.cylinder('cherry blossom crown',x+dx,yy,-.15+dz,r,.45,9,7,r*.6)
    for i in range(4):m.box('garden stair',0,i*.07,-1.2-i*.2,1.3,.07,.21,15)
    result.append(m)
    m=Model('myouren-temple');m.house('temple hall',0,.5,3.2,2,0,3,1.3)
    for x in [-.8,.8]:m.box('sanmon pillar',x,0,-1.2,.15,1.2,.15,6)
    m.roof('sanmon roof',0,1.2,-1.2,2.3,1,.65,3)
    for x in [-1.6,1.6]:m.lantern('temple stone lantern',x,-.7)
    result.append(m)
    m=Model('torii');m.torii('torii',0,0);result.append(m)
    m=Model('stone-lantern');m.lantern('lantern',0,0);result.append(m)
    m=Model('pine-tree');m.tree('pine',0,0);result.append(m)
    m=Model('bamboo-clump');m.bamboo('bamboo',0,0);result.append(m)
    m=Model('bridge')
    for i in range(9):
        z=-1.2+i*.3;y=.15+.2*math.sin(i*math.pi/8)
        m.box('bridge plank',0,y,z,1.3,.10,.29,6)
        for x in [-.68,.68]:m.box('bridge post',x,y,z,.07,.42,.07,2)
    for x in [-.68,.68]:m.box('bridge handrail',x,.68,0,.09,.08,2.7,2)
    result.append(m)
    m=Model('road');m.box('road slab',0,0,0,1.5,.07,1.5,7);result.append(m)
    m=Model('ownership-flag');m.cylinder('flag pole',0,0,0,.035,.85,1);m.box('flag',.23,.42,0,.46,.35,.035,0);result.append(m)
    for level in [1,2,3]:
        m=Model('level-'+str(level));m.box('level plaque',0,0,0,.5,.25,.06,0)
        for i in range(level):m.box('level notch',-.14+i*.14,.06,-.04,.08,.13,.025,2)
        result.append(m)
    m=Model('fountain');m.cylinder('fountain basin',0,0,0,.8,.2,15,12);m.cylinder('water',0,.2,0,.67,.02,10,12);m.cylinder('pedestal',0,.22,0,.14,.5,0);result.append(m)
    return result

def main():
    def volume(part):
        total=0
        for face in part['faces']:
            for k in range(1,len(face)-1):
                a,b,c=[part['vertices'][i] for i in [face[0],face[k],face[k+1]]]
                total+=(a[0]*(b[1]*c[2]-b[2]*c[1])+a[1]*(b[2]*c[0]-b[0]*c[2])+a[2]*(b[0]*c[1]-b[1]*c[0]))/6
        return total
    check=Model('normal-check');check.box('box',0,0,0,2,3,4,0);check.cylinder('cylinder',0,0,0,1,1,0)
    assert abs(volume(check.parts[0])-24)<1e-8
    assert volume(check.parts[1])>0
    models=make_models(); catalog=[m.write() for m in models]
    assert len({m['id'] for m in catalog})==len(catalog)
    assert all(m['triangles']<5000 for m in catalog)
    (OUT/'catalog.json').write_text(json.dumps(catalog,indent=2),encoding='utf8')
    print(json.dumps(dict(models=len(catalog),triangles=sum(m['triangles'] for m in catalog),maxModelTriangles=max(m['triangles'] for m in catalog))))

if __name__=='__main__':main()
