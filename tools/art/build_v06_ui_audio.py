# SPDX-License-Identifier: CC0-1.0
"""Original code-native UI glyphs and synthesized music/SFX, no sampled game media."""
import json
import math
import struct
import wave
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'docs/art/v06'
INK='#293A40'; ACCENT='#A83B48'; WHITE='#F5F6F8'; BLUE='#718CA0'
SYMBOLS={
 'wind': [('line',[(18,42),(82,42),(94,32),(86,24)]),('line',[(18,60),(104,60),(111,70),(100,80)]),('line',[(25,80),(71,80)])],
 'gap': [('ellipse',[24,12,104,116]),('line',[(42,31),(85,96)])],
 'spirit': [('polygon',[(64,13),(98,69),(88,99),(64,113),(36,100),(28,69)])],
 'luck': [('polygon',[(64,10),(79,44),(116,47),(88,73),(96,110),(64,91),(31,110),(39,74),(12,47),(48,44)])],
 'shield': [('polygon',[(24,24),(64,12),(104,24),(97,77),(64,114),(31,77)])],
 'spark': [('line',[(64,8),(64,120)]),('line',[(8,64),(120,64)]),('line',[(24,24),(104,104)]),('line',[(104,24),(24,104)])],
 'permit': [('rect',[27,15,101,111]),('line',[(40,38),(87,38)]),('line',[(40,57),(87,57)]),('ellipse',[56,74,88,106])],
 'tools': [('line',[(30,104),(91,37)]),('ellipse',[72,13,112,53]),('ellipse',[18,92,38,112])],
 'news': [('rect',[20,24,108,105]),('rect',[30,36,55,64]),('line',[(67,40),(96,40)]),('line',[(67,57),(96,57)]),('line',[(32,80),(96,80)])],
 'coin': [('ellipse',[17,17,111,111]),('ellipse',[30,30,98,98]),('line',[(64,40),(64,88)])],
 'investigate': [('ellipse',[20,15,85,80]),('line',[(76,76),(111,111)])],
 'clock': [('ellipse',[17,17,111,111]),('line',[(64,35),(64,64),(84,77)])],
 'ice': [('line',[(64,8),(64,120)]),('line',[(16,36),(112,92)]),('line',[(16,92),(112,36)])],
 'sword': [('polygon',[(94,12),(107,24),(60,84),(43,68)]),('line',[(31,57),(75,97)]),('line',[(46,83),(22,108)])],
 'flower': [('ellipse',[44,44,84,84])]+[('ellipse',[int(49+30*math.cos(i*math.pi/3)),int(49+30*math.sin(i*math.pi/3)),int(79+30*math.cos(i*math.pi/3)),int(79+30*math.sin(i*math.pi/3))]) for i in range(6)],
 'moon': [('ellipse',[22,13,107,115]),('line',[(75,19),(52,53),(61,89),(89,106)])],
 'book': [('polygon',[(16,27),(58,35),(64,44),(70,35),(112,27),(112,99),(70,108),(64,102),(58,108),(16,99)]),('line',[(64,44),(64,102)])],
 'earthquake': [('polygon',[(21,38),(53,16),(75,32),(109,20),(104,101),(69,111),(47,92),(20,106)]),('line',[(69,32),(52,59),(74,71),(52,98)])],
 'broom': [('line',[(100,16),(50,76)]),('polygon',[(50,65),(72,82),(53,112),(14,90)])],
 'question': [('line',[(36,37),(47,23),(79,23),(92,38),(87,54),(64,70),(64,82)]),('ellipse',[60,99,68,107])],
 'potion': [('rect',[49,15,79,39]),('polygon',[(49,39),(30,67),(27,98),(40,111),(88,111),(101,98),(98,67),(79,39)])],
 'food': [('ellipse',[17,70,111,108]),('line',[(26,72),(38,41),(65,26),(91,44),(104,72)])],
 'festival': [('line',[(17,26),(111,26)]),('polygon',[(27,26),(43,56),(58,26)]),('polygon',[(72,26),(87,56),(102,26)]),('ellipse',[49,72,79,105])],
 'flag': [('line',[(28,14),(28,116)]),('polygon',[(28,18),(106,18),(88,43),(106,66),(28,66)])],
 'skip': [('polygon',[(29,24),(88,64),(29,104)]),('line',[(101,24),(101,104)])],
 'volume': [('polygon',[(17,49),(40,49),(67,25),(67,103),(40,79),(17,79)]),('line',[(84,40),(99,64),(84,88)])],
 'freeze': [('ellipse',[12,12,116,116]),('line',[(30,98),(98,30)])],
}
CARDS=['wind','gap','spirit','luck','shield','shield','spark','permit','tools','news','coin','investigate']
EVENTS=['coin','broom','news','question','potion','tools','flower','food','gap','festival','book','earthquake']
INCIDENTS=['scarlet-mist','spring-snow','eternal-night']

def supplement():
    # Original vector-backed assets for already specified future abilities/effects.
    for character,key in zip(['reimu','marisa','sakuya','cirno','sanae','youmu','nitori','yukari'],['spirit','spark','clock','ice','wind','sword','tools','gap']):
        glyph(key,'abilities/'+character)
    font=ImageFont.truetype(str(OUT/'fonts/SourceHanSansSC-Regular.otf'),64)
    for identifier,title,color in zip(INCIDENTS,['红雾异变','春雪异变','永夜异变'],['#A46B7C','#668B9E','#7B7298']):
        path=OUT/'icons/banners'/identifier;path.parent.mkdir(parents=True,exist_ok=True)
        image=Image.new('RGBA',(1024,256));draw=ImageDraw.Draw(image)
        draw.rounded_rectangle((8,8,1016,248),24,fill=WHITE,outline=color,width=4)
        draw.rounded_rectangle((36,42,50,214),5,fill=color)
        draw.text((86,66),title,font=font,fill=INK)
        draw.line((86,192,938,192),fill=color,width=3)
        image.save(path.with_suffix('.png'))
        path.with_suffix('.svg').write_text(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1024 256"><rect x="8" y="8" width="1008" height="240" rx="24" fill="{WHITE}" stroke="{color}" stroke-width="4"/><rect x="36" y="42" width="14" height="172" rx="5" fill="{color}"/><text x="86" y="154" fill="{INK}" font-size="64" font-family="Source Han Sans SC">{title}</text><path d="M86 192H938" stroke="{color}" stroke-width="3"/></svg>',encoding='utf8')
    effects=OUT/'icons/effects';effects.mkdir(parents=True,exist_ok=True)
    mist=Image.new('RGBA',(128,128));pixels=mist.load()
    for y in range(128):
        for x in range(128):
            radius=math.sqrt((x-63.5)**2+(y-63.5)**2)/64
            alpha=int(max(0,1-radius)**2*220)
            pixels[x,y]=(255,255,255,alpha)
    mist.save(effects/'mist.png')
    (effects/'mist.svg').write_text('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 128 128"><defs><radialGradient id="fade"><stop stop-color="white" stop-opacity=".86"/><stop offset="1" stop-color="white" stop-opacity="0"/></radialGradient></defs><circle cx="64" cy="64" r="64" fill="url(#fade)"/></svg>',encoding='utf8')
    # White particle glyphs are redrawn from source primitives, not edited bitmap art.
    for key,name in [('ice','snowflake'),('spark','star')]:
        image=Image.new('RGBA',(128,128));draw=ImageDraw.Draw(image)
        for shape,points in SYMBOLS[key]:draw.line(points,fill='white',width=7)
        image.save(effects/(name+'.png'))
        paths=''.join('<polyline points="'+' '.join(f'{x},{y}' for x,y in points)+'"/>' for _,points in SYMBOLS[key])
        (effects/(name+'.svg')).write_text('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 128 128"><g fill="none" stroke="white" stroke-width="7">'+paths+'</g></svg>',encoding='utf8')
    print(json.dumps({'supplementPngs':14,'abilityIcons':8,'incidentBanners':3,'particleTextures':3}))

def glyph(key,filename):
    image=Image.new('RGBA',(128,128)); draw=ImageDraw.Draw(image)
    svg=[]
    for shape,points in SYMBOLS[key]:
        if shape=='line':
            draw.line(points,fill=INK,width=6,joint='curve')
            svg.append('<polyline points="'+' '.join(f'{x},{y}' for x,y in points)+'"/>')
        elif shape=='ellipse':
            draw.ellipse(points,outline=INK,width=6)
            x0,y0,x1,y1=points;svg.append(f'<ellipse cx="{(x0+x1)/2}" cy="{(y0+y1)/2}" rx="{(x1-x0)/2}" ry="{(y1-y0)/2}"/>')
        elif shape=='rect':
            draw.rounded_rectangle(points,4,outline=INK,width=6)
            x0,y0,x1,y1=points;svg.append(f'<rect x="{x0}" y="{y0}" width="{x1-x0}" height="{y1-y0}" rx="4"/>')
        else:
            draw.polygon(points,outline=INK,width=6)
            svg.append('<polygon points="'+' '.join(f'{x},{y}' for x,y in points)+'"/>')
    path=OUT/'icons'/filename;path.parent.mkdir(parents=True,exist_ok=True)
    image.save(path.with_suffix('.png'))
    path.with_suffix('.svg').write_text('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 128 128"><g fill="none" stroke="'+INK+'" stroke-width="6" stroke-linecap="round" stroke-linejoin="round">'+''.join(svg)+'</g></svg>',encoding='utf8')

def audio(name,notes,duration=.13,volume=.25):
    rate=22050;data=[]
    for midi,length in notes:
        n=int(rate*length)
        for i in range(n):
            t=i/rate;env=min(1,t/.012)*math.exp(-t/(max(.03,length*.40)))
            f=440*2**((midi-69)/12) if midi else 0
            sample=(math.sin(2*math.pi*f*t)+.2*math.sin(4*math.pi*f*t))*.65*env if midi else 0
            data.append(int(max(-1,min(1,sample*volume))*32767))
    path=OUT/'audio'/(name+'.wav');path.parent.mkdir(parents=True,exist_ok=True)
    with wave.open(str(path),'wb') as wav:
        wav.setparams((1,2,rate,len(data),'NONE','not compressed'))
        wav.writeframes(struct.pack('<'+'h'*len(data),*data))

def main():
    for key in SYMBOLS:glyph(key,'ui/'+key)
    for i,key in enumerate(CARDS):glyph(key,f'cards/card-{i+1:02}')
    for i,key in enumerate(EVENTS):glyph(key,f'events/event-{i+1:02}')
    for id,key in zip(INCIDENTS,['spark','flower','moon']):glyph(key,'incidents/'+id)
    for number in range(1,7):
        im=Image.new('RGBA',(128,128));d=ImageDraw.Draw(im);d.rounded_rectangle((5,5,123,123),18,fill=WHITE,outline=INK,width=4)
        positions={1:[(64,64)],2:[(35,35),(93,93)],3:[(35,35),(64,64),(93,93)],4:[(35,35),(93,35),(35,93),(93,93)],5:[(35,35),(93,35),(64,64),(35,93),(93,93)],6:[(35,32),(93,32),(35,64),(93,64),(35,96),(93,96)]}[number]
        for x,y in positions:d.ellipse((x-8,y-8,x+8,y+8),fill=INK)
        path=OUT/'icons/ui'/f'dice-{number}.png';im.save(path)
    fx={'click':[76],'roll':[60,67,64,72],'move':[79],'purchase':[72,76,79],'rent':[64,60], 'upgrade':[72,79,84], 'skill':[76,83,88], 'event':[67,74,71], 'warning':[72,72], 'victory':[72,76,79,84,79,84]}
    for name,notes in fx.items():audio(name,[(n,.12) for n in notes])
    # Original pentatonic miniature-board motif; no quotation of Touhou music.
    melody=[72,76,79,81,79,76,74,0,72,74,76,79,76,74,72,0,79,81,84,86,84,81,79,0,76,79,81,79,76,74,72,0]
    audio('board-daylight-loop',[(n,.34) for n in melody]*2,volume=.11)
    print(json.dumps({'icons':len(list((OUT/'icons').rglob('*.png'))),'svgSources':len(list((OUT/'icons').rglob('*.svg'))),'audio':len(list((OUT/'audio').glob('*.wav')))}))

if __name__=='__main__':
    import sys
    supplement() if '--supplement' in sys.argv else main()
