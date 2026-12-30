# SPDX-License-Identifier: CC0-1.0
"""Native stage board evidence, with real legal transactions and normal animation speed."""
import json
import pathlib
import re
import subprocess
import sys
import time
import urllib.request
import urllib.error

folder = pathlib.Path(sys.argv[1]).resolve()
folder.mkdir(parents=True, exist_ok=True)
baseline = '--baseline' in sys.argv
report = {'kind': 'Real Windows Unity Player; shared seed 21; native UI callbacks; normal speed',
          'passed': False, 'baseline': baseline, 'checks': [], 'transactions': []}
samples = []
last_frame = 0
recording = False
layout_serial = 0


def until(read, label, seconds=20):
    end = time.monotonic() + seconds
    while time.monotonic() < end:
        value = read()
        if value:
            return value
        time.sleep(.05)
    raise RuntimeError('Timed out: ' + label)


def command(value):
    target = folder / 'control.txt'
    until(lambda: not target.exists(), 'control idle')
    pending = folder / 'control.pending'
    pending.write_text(value, encoding='utf-8')
    pending.replace(target)
    until(lambda: not target.exists(), value)


def public():
    with urllib.request.urlopen('http://127.0.0.1:8181/api/portrait/public', timeout=8) as response:
        return json.load(response)


def capture(name, board=True):
    command('capture:' + name)
    until(lambda: (folder / (name + '.png')).exists(), name)
    if board and not baseline:
        command('board:' + name)
        path = folder / (name + '-board.json')
        until(path.exists, 'board ' + name)
        data = json.loads(path.read_text(encoding='utf-8'))
        assert not any(mark['overflow'] for mark in data['marks']), data
        for index, owner in enumerate(data['owners']):
            if owner < 0:
                continue
            mark = next(m for m in data['marks'] if m['name'] == 'Shop badge ' + data['ids'][index])
            assert mark['text'] == chr(65 + owner) + ' Lv.' + str(data['levels'][index]), mark
        if data['overview']:
            visible = [m for m in data['marks'] if data['camera']['x'] < m['screen']['x'] < data['camera']['x'] + data['camera']['width']
                       and data['camera']['y'] < m['screen']['y'] < data['camera']['y'] + data['camera']['height']]
            for i, left in enumerate(visible):
                for right in visible[i + 1:]:
                    a, b = left['bounds'], right['bounds']
                    assert min(a['x'] + a['width'], b['x'] + b['width']) <= max(a['x'], b['x']) or min(a['y'] + a['height'], b['y'] + b['height']) <= max(a['y'], b['y']), (left, right)
        return data


def frame():
    global last_frame
    now = time.monotonic()
    if not recording or now - last_frame < .35:
        return
    (folder / 'video').mkdir(exist_ok=True)
    name = 'video/frame' + str(len(samples)).zfill(4)
    capture(name, board=False)
    samples.append((name + '.png', now))
    last_frame = now


def buttons():
    global layout_serial
    layout_serial += 1
    name = 'actions-' + str(layout_serial)
    command('layout:' + name)
    path = folder / (name + '-layout.json')
    until(path.exists, name)
    return json.loads(path.read_text(encoding='utf-8'))['buttons']


def find_action(prefixes, pages=False):
    options = buttons()
    more = next((b for b in options if b['text'].startswith('更多 ')), None)
    count = int(more['text'].split('/')[-1]) if pages and more else 1
    for page in range(count):
        selected = next((b for b in options if b['text'].startswith(prefixes)), None)
        if selected:
            return selected
        if page + 1 < count:
            more = next(b for b in options if b['text'].startswith('更多 '))
            command('ui:' + more['text'])
            options = buttons()


def click(prefix):
    selected = find_action(prefix)
    assert selected, (prefix, buttons())
    assert selected['interactable'], selected
    command('ui:' + selected['text'])
    return selected['text']


try:
    until(lambda: (folder / 'status.json').exists(), 'native ready')
    def gateway_ready():
        try:
            return public()['kind']
        except urllib.error.URLError:
            return None
    until(gateway_ready, 'gateway', seconds=90)
    command('restart')
    command('tempo:normal')
    command('start')
    command('layout:entry')
    entry = json.loads((folder / 'entry-layout.json').read_text(encoding='utf-8'))
    if not any(b['text'].startswith('掷骰') for b in entry['buttons']):
        command('host:local')
    command('host:pause')
    time.sleep(1.5)
    group = capture('four-same-node-follow')
    if not baseline:
        seats = sorted([m for m in group['marks'] if m['name'].startswith('Seat badge ')], key=lambda m: m['screen']['x'])
        assert len(seats) == 4 and {m['text'] for m in seats} == set('ABCD'), seats
        assert len(set(group['nodes'])) == 1, group
        for left, right in zip(seats, seats[1:]):
            assert left['bounds']['x'] + left['bounds']['width'] < right['bounds']['x'], seats
        report['checks'].append('Four same-node seat letters A-D have disjoint native screen bounds')
    command('overview')
    time.sleep(1.5)
    group = capture('four-same-node-overview')
    if not baseline:
        seats = [m for m in group['marks'] if m['name'].startswith('Seat badge ')]
        assert len(seats) == 4 and all(abs(m['bounds']['height'] - 28) < 1 for m in seats), seats
        report['checks'].append('Overview preserves screen-sized seat badges')
    command('follow')
    command('host:pause')
    route_seen = False
    purchase_seen = False
    upgrade_seen = False
    started = time.monotonic()
    while time.monotonic() - started < 360:
        view = public()
        state = view['state']
        frame()
        if state['busy']:
            time.sleep(.07)
            continue
        if state['finished']:
            break
        phase = state['phase']
        seat = state['decisionSeat']
        node = state['seats'][seat]['node']
        if phase == 'route' and not route_seen:
            command('host:pause')
            time.sleep(.7)
            route = capture('route-endpoints')
            if not baseline:
                for branch, name in enumerate(['Main destination', 'Shortcut destination']):
                    destination = node
                    for step in range(view['remaining']):
                        destination = view['board'][destination]['shortcut' if branch == 1 and step == 0 else 'next']
                    mark = next(m for m in route['marks'] if m['name'] == name)
                    assert mark['text'].endswith(' ' + view['board'][destination]['id']), (mark, destination)
                report['checks'].append('Both endpoint IDs follow the authoritative graph prediction')
            route_seen = True
            command('host:pause')
        if phase == 'buy' and not purchase_seen:
            recording = True
            frame()
            before = view['board'][node]
            cash = state['seats'][seat]['cash']
            action = click('购入')
            changed = until(lambda: v if (v := public())['board'][node]['owner'] == seat else None, 'purchased owner')
            assert changed['state']['seats'][seat]['cash'] == cash - before['price'], changed
            command('host:pause')
            time.sleep(.6)
            capture('purchase-updated')
            report['transactions'].append({'kind': 'purchase', 'turn': view['turn'], 'seat': seat, 'node': before['id'],
                                           'price': before['price'], 'cashBefore': cash,
                                           'cashAfter': changed['state']['seats'][seat]['cash'], 'action': action})
            frame()
            command('host:pause')
            purchase_seen = True
            continue
        upgrade = find_action(('扩建', '升级至'), pages=True) if purchase_seen and phase in ('roll', 'upgrade') else None
        if upgrade:
            cash = state['seats'][seat]['cash']
            action = upgrade['text']
            cost = int(re.search(r'(\d+)\s*币', action).group(1))
            command('ui:' + action)
            def upgraded():
                value = public()
                return value if any(a['level'] > b['level'] for a, b in zip(value['board'], view['board'])) else None
            changed = until(upgraded, 'upgraded level')
            node = next(i for i, (a, b) in enumerate(zip(changed['board'], view['board'])) if a['level'] > b['level'])
            before = view['board'][node]
            assert changed['board'][node]['owner'] == seat and changed['state']['seats'][seat]['cash'] == cash - cost, changed
            command('host:pause')
            time.sleep(.6)
            capture('upgrade-updated')
            report['transactions'].append({'kind': 'upgrade', 'turn': view['turn'], 'seat': seat, 'node': before['id'],
                                           'levelBefore': before['level'], 'levelAfter': changed['board'][node]['level'],
                                           'cashBefore': cash, 'cashAfter': changed['state']['seats'][seat]['cash'], 'action': action})
            command('overview')
            time.sleep(1.5)
            capture('ownership-overview')
            frame()
            recording = False
            command('follow')
            time.sleep(1.5)
            capture('ownership-follow')
            upgrade_seen = True
            break
        command('auto')
    assert route_seen and purchase_seen and upgrade_seen, report
    if samples:
        manifest = folder / 'video-frames.txt'
        manifest.write_text(''.join("file '" + name + "'\nduration " + str(samples[i + 1][1] - stamp if i + 1 < len(samples) else .4) + '\n'
                                    for i, (name, stamp) in enumerate(samples)), encoding='utf-8')
        result = subprocess.run(['E:/Program Files/ffmpeg/bin/ffmpeg.exe', '-y', '-hide_banner', '-loglevel', 'warning',
                                 '-f', 'concat', '-safe', '0', '-i', str(manifest), '-vf', 'scale=1280:-2',
                                 '-r', '15', '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '22', '-pix_fmt', 'yuv420p',
                                 str(folder / 'purchase-and-upgrade.mp4')], capture_output=True, text=True)
        (folder / 'recording.txt').write_text(result.stderr, encoding='utf-8')
        assert result.returncode == 0, result.stderr
        report['recording'] = {'source': 'Continuous same seeded native match, real ScreenCapture timestamps, no rehearsed state insertion',
                               'frames': len(samples), 'seconds': samples[-1][1] - samples[0][1] + .4,
                               'sampling': 'About 2 fps native PNG; encoded 15 fps; not a performance proof'}
    report['passed'] = True
    print('PASS native board: same-node seats, graph endpoints, legal purchase and upgrade, overview/follow, continuous recording')
except Exception as error:
    report['error'] = repr(error)
    raise
finally:
    (folder / 'board-verification.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
