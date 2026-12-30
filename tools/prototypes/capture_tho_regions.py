# SPDX-License-Identifier: CC0-1.0
"""Capture the five existing region cameras in an opted-in native stage Player."""
import json
import pathlib
import sys
import time
import urllib.error
import urllib.request

ipc = pathlib.Path(sys.argv[1]).resolve()
output = pathlib.Path(sys.argv[2]).resolve()
output.mkdir(parents=True, exist_ok=True)


def until(read, label, seconds=25):
    stop = time.monotonic() + seconds
    while time.monotonic() < stop:
        try:
            value = read()
            if value:
                return value
        except (PermissionError, json.JSONDecodeError):
            pass
        time.sleep(.05)
    raise RuntimeError('Timed out: ' + label)


def command(value):
    target = ipc / 'control.txt'
    until(lambda: not target.exists(), 'control idle')
    pending = ipc / 'control.pending'
    pending.write_text(value, encoding='utf-8')
    pending.replace(target)
    until(lambda: not target.exists(), value)
    time.sleep(.1)


def public():
    with urllib.request.urlopen('http://127.0.0.1:8181/api/portrait/public', timeout=8) as response:
        return json.load(response)['state']


until(lambda: (ipc / 'status.json').exists(), 'Player ready', 90)
def gateway_ready():
    try:
        return public()
    except urllib.error.URLError:
        return None


until(gateway_ready, 'native gateway listening', 90)
command('restart')
command('tempo:normal')
command('start')
until(lambda: public()['phase'] == 'roll', 'normal seeded game')
if not public()['paused']:
    command('host:pause')
command('size:1920x1080')
time.sleep(1.2)
local_prefix = (output / 'entry').as_posix()
command('layout:' + local_prefix)
entry = json.loads((output / 'entry-layout.json').read_text('utf-8'))
if not any(b['text'].startswith('掷骰') for b in entry['buttons']):
    command('host:local')
if '--materials' in sys.argv:
    command('materials:' + (output / 'scene').as_posix())
    art = json.loads((output / 'scene-materials.json').read_text('utf-8'))
    assert not art['defaults'], art['defaults']
    assert all(m['supported'] for m in art['materials']), 'Unsupported runtime shader'
    assert all(any(m['name'] == name and m['texture'] == name for m in art['materials'])
               for name in ['StoryRoof', 'StoryTimber', 'StoryStone', 'StoryBrick']), 'Missing original district surface'
report = {'passed': False, 'kind': 'Unity ScreenCapture, native Windows Player, fixed manual region cameras', 'regions': []}
for region in ['shrine', 'village', 'manor', 'forest', 'bamboo']:
    prefix = (output / region).as_posix()
    command('inspect:' + region)
    time.sleep(1.3)
    command('board:' + prefix)
    command('layout:' + prefix)
    command('capture:' + prefix)
    until(lambda: (output / (region + '.png')).exists(), region)
    data = json.loads((output / (region + '-board.json')).read_text('utf-8'))
    layout = json.loads((output / (region + '-layout.json')).read_text('utf-8'))
    assert (layout['width'], layout['height']) == (1920, 1080), layout
    assert not layout['overflow'], (region, layout['overflow'])
    assert all(r['name'] != 'StageEvent' for r in layout['regions']), region
    assert abs(data['ortho'] - 13) < .001, data['ortho']
    report['regions'].append({'name': region, 'image': region + '.png', **{k: data[k] for k in ['camera', 'ortho', 'position', 'rotation']}})
    print(region, flush=True)
report['passed'] = True
(output / 'regions-verification.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
