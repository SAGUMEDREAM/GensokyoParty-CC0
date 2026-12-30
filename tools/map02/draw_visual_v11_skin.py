from pathlib import Path
from PIL import Image, ImageDraw
import random

path = Path('Assets/GensokyoPartyMap02/Art/VisualV11/Resources/Paper11')
for name, base, rims in (
    ('Indigo', (31,52,54), [(25,39,39), (177,137,77), (227,187,115), (59,82,77)]),
    ('Crimson', (148,48,42), [(84,36,32), (184,125,65), (248,190,104), (167,67,49)]),
    ('Ivory', (238,215,170), [(99,73,56), (177,132,81), (249,227,176), (214,183,127)]),
):
    im = Image.new('RGBA', (112,112))
    draw = ImageDraw.Draw(im)
    for i, rim in enumerate(rims):
        draw.rounded_rectangle((2+i*2,2+i*2,109-i*2,109-i*2), radius=17-i*2, fill=rim + (255,))
    draw.rounded_rectangle((10,10,101,101), radius=10, fill=base + (255,))
    rng = random.Random(180)
    for _ in range(650):
        x,y = rng.randrange(11,101),rng.randrange(12,100)
        if 18 < x < 95 or 18 < y < 95:
            delta = rng.randrange(-9,10)
            draw.line((x,y,min(101,x+rng.randrange(1,4)),y),fill=tuple(max(0,min(255,c+delta)) for c in base)+(255,))
    im.save(path/(name+'.png'))
