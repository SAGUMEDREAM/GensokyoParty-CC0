# SPDX-License-Identifier: CC0-1.0
"""Ten native stage situations; explicit fixtures only for forced sale and bankruptcy."""
import json
import os
import pathlib
import re
import sys
import time
import urllib.error
import urllib.request

folder = pathlib.Path(sys.argv[1]).resolve()
baseline = '--baseline' in sys.argv
sizes = [(1920, 1080)] if baseline else [(1280, 720), (1920, 1080), (2560, 1440)]
report = {'passed': False, 'kind': 'Actual Windows Unity Player and its authoritative gateway; UI callbacks and private claim/ready API',
          'baseline': baseline, 'captures': [], 'checks': [], 'fieldScreen': 'NOT RUN: venue not determined'}
serial = 0


def until(read, label, seconds=20):
    stop = time.monotonic() + seconds
    while time.monotonic() < stop:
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
    time.sleep(.08)


def request(route='/public', body=None, token=None):
    req = urllib.request.Request('http://127.0.0.1:8181/api/portrait' + route,
                                 data=json.dumps(body).encode() if body else None,
                                 headers={'Content-Type': 'application/json', **({'Authorization': 'Bearer ' + token} if token else {})})
    with urllib.request.urlopen(req, timeout=8) as response:
        return json.load(response)


def public():
    result = request()
    assert result['state']['hand'] == [] and result['state']['actions'] == [] and not result['state']['token'], 'Private data on public projection'
    return result


def paused(value):
    if public()['state']['paused'] != value:
        command('host:pause')
    until(lambda: public()['state']['paused'] == value, 'pause ' + str(value))


def layout(name):
    command('layout:' + name)
    path = folder / (name + '-layout.json')
    until(path.exists, name)
    return json.loads(path.read_text(encoding='utf-8'))


def choose(prefix, pages=True):
    global serial
    serial += 1
    data = layout('actions-' + str(serial))
    more = next((b for b in data['buttons'] if b['text'].startswith('更多 ')), None)
    count = int(more['text'].split('/')[-1]) if more and pages else 1
    for page in range(count):
        selected = next((b for b in data['buttons'] if b['text'].startswith(prefix) and b['interactable']), None)
        if selected:
            command('ui:' + selected['text'])
            return selected['text']
        if page + 1 < count:
            command('ui:' + next(b['text'] for b in data['buttons'] if b['text'].startswith('更多 ')))
            serial += 1
            data = layout('actions-' + str(serial))
    raise AssertionError(('Missing legal UI action', prefix, [b['text'] for b in data['buttons']]))


def inside(point, rect):
    return rect['x'] + 2 < point['x'] < rect['x'] + rect['width'] - 2 and rect['y'] + 2 < point['y'] < rect['y'] + rect['height'] - 2


def snapshot(name, geometry=True):
    view = public()
    playing = view['state']['phase'] != 'lobby' and not view['state']['finished']
    if playing:
        paused(True)
    for width, height in sizes:
        output = folder / str(height)
        output.mkdir(exist_ok=True)
        prefix = str(height) + '/' + ('resume-' if '--rehearsals-only' in sys.argv else '') + name
        command('size:' + str(width) + 'x' + str(height))
        time.sleep(1.1)
        data = layout(prefix)
        assert (data['width'], data['height']) == (width, height), data
        assert not data['overflow'], (name, data['overflow'])
        regions = {r['name']: r['rect'] for r in data['regions']}
        assert 'StageEvent' not in regions, 'Producer removed the full-width event strip'
        if playing:
            assert data['seatCards'] == 4 and 'StageBoard' in regions, (name, regions)
            assert abs(data['camera']['width'] - width) < 1 and abs(data['camera']['y']) < 1, data
            if 'StageControls' in regions:
                rect = regions['StageControls']
                assert rect['x'] + rect['width'] <= width * .25 and rect['y'] <= height * .05, rect
            command('board:' + prefix)
            proof = json.loads((folder / (prefix + '-board.json')).read_text(encoding='utf-8'))
            if not baseline and geometry:
                subjects = {s['id']: s for s in proof['subjects']}
                seat = view['state']['decisionSeat']
                active = subjects[chr(65 + seat)]
                assert inside(active['pixel'], proof['camera']) and not active['blockers'], (name, active)
                if 'StageControls' in regions:
                    assert not inside(active['pixel'], regions['StageControls']), (name, 'Current actor covered by action panel')
                if view['state']['phase'] == 'response':
                    attacker = subjects[chr(65 + view['state']['active'])]
                    assert inside(attacker['pixel'], proof['camera']) and not attacker['blockers'], attacker
                    assert any('追讨60币' in t for t in data['texts']), data['texts']
                elif not view['state']['busy']:
                    assert len(proof['ahead']) == 6
                    assert all(inside(p['pixel'], proof['camera']) and not p['blockers'] for p in proof['ahead']), (name, proof['ahead'])
        command('capture:' + prefix)
        until(lambda: (folder / (prefix + '.png')).exists(), prefix)
        report['captures'].append(prefix + '.png')
    print(name, flush=True)


def native_status():
    try:
        return json.loads((folder / 'status.json').read_text(encoding='utf-8'))
    except PermissionError:
        return None


def normal_situations():
    def ready():
        try:
            return public()['kind']
        except urllib.error.URLError:
            return None
    until(ready, 'native gateway', 90)
    command('restart')
    command('tempo:normal')
    snapshot('01-wait')
    code_file = pathlib.Path(os.environ['USERPROFILE']) / 'AppData/LocalLow/DefaultCompany/GensokyoParty/stage-seat-codes.txt'
    codes = re.findall('[A-F0-9]{8}', code_file.read_text(encoding='utf-8-sig'))
    assert len(codes) == 4
    tokens = []
    for code in codes:
        claimed = request('/claim', {'code': code})['state']
        token = claimed['token']
        assert token
        tokens.append(token)
        ack = request('/action', {'token': token, 'version': claimed['version'], 'decisionId': claimed['decisionId'],
                                  'requestId': 'ready-' + str(len(tokens)), 'action': 'ready'}, token)
        assert ack['state']['accepted'], ack['state']['error']
    assert all(s['ready'] for s in public()['state']['seats'])
    snapshot('02-ready')
    command('start')
    if not any(b['text'].startswith('掷骰') for b in layout('entry')['buttons']):
        command('host:local')
    snapshot('03-normal')
    paused(False)
    choose('追讨 B')
    until(lambda: public()['state']['phase'] == 'response', 'normal demand')
    snapshot('07-response')
    paused(False)
    choose(('折半结界', '支付', '付款'))
    choose('掷骰')
    time.sleep(.8)
    snapshot('04-roll-move', geometry=False)
    if not baseline:
        for _, h in sizes:
            data = json.loads((folder / str(h) / '04-roll-move-layout.json').read_text(encoding='utf-8'))
            assert any('原骰' in t and ('行进' in t or '调整骰点' in t) for t in data['texts']), data['texts']
    paused(False)
    saw_route = saw_buy = saw_mist = False
    stop = time.monotonic() + 600
    while time.monotonic() < stop:
        current = public()
        s = current['state']
        if s['finished']:
            break
        if s['busy']:
            time.sleep(.06)
            continue
        if s['phase'] == 'route' and not saw_route:
            snapshot('05-route')
            paused(False)
            choose('捷径')
            saw_route = True
            continue
        if s['phase'] == 'buy' and not saw_buy:
            snapshot('06-purchase')
            paused(False)
            seat = s['decisionSeat']
            price = current['board'][s['seats'][seat]['node']]['price']
            before = s['seats'][seat]['cash']
            choose('购入')
            assert public()['state']['seats'][seat]['cash'] == before - price
            saw_buy = True
            continue
        if current['mist'] and not saw_mist:
            snapshot('08-mist')
            paused(False)
            saw_mist = True
        command('auto')
    final = until(lambda: s if (s := native_status()) and s['finished'] and not s['busy'] else None, 'normal twelve-round completion')
    assert final['turn'] == 48 and saw_route and saw_buy and saw_mist, final
    report['normalFinal'] = final
    snapshot('10-result', geometry=False)
    choose('再来一局')
    assert public()['turn'] == 0 and not public()['state']['finished']
    snapshot('10-rematch')
    report['checks'].append('Normal random-deck game: ready, legal demand/response, roll, route, purchase, mist, 12 rounds, result and rematch')

def rehearsal_situations():
    # Existing named rehearsal, excluded from normal-match statistics and captures labelled explicitly.
    command('scenario:economy')
    snapshot('06-upgrade-rehearsal')
    paused(False)
    choose('升级至')
    while public()['state']['decisionSeat'] != 1:
        if not public()['state']['busy']:
            command('auto')
        else:
            time.sleep(.06)
    choose('追讨 A')
    snapshot('09-forced-sale-response-rehearsal')
    paused(False)
    before = public()
    choose(('直接支付', '支付', '付款'))
    after = public()
    assert any(a['owner'] == 0 and b['owner'] != 0 for a, b in zip(before['board'], after['board'])), 'Expected forced sale'
    snapshot('09-forced-sale-result-rehearsal')
    command('scenario:last')
    paused(False)
    choose('追讨 A')
    snapshot('09-bankruptcy-response-rehearsal')
    paused(False)
    choose(('直接支付', '支付', '付款'))
    assert public()['state']['finished'] and public()['state']['seats'][0]['eliminated'] and public()['state']['seats'][1]['rank'] == 1
    snapshot('09-bankruptcy-result-rehearsal', geometry=False)
    command('restart')
    assert all(not s['claimed'] and not s['ready'] for s in public()['state']['seats'])
    snapshot('10-new-room', geometry=False)
    report['checks'].append('Explicit economy/last rehearsals: upgrade, forced sale, insufficient cash, elimination, surviving winner, fresh unclaimed lobby')


try:
    if '--rehearsals-only' not in sys.argv:
        normal_situations()
    rehearsal_situations()
    report['checks'].append('Every captured resolution: no text overflow or full-width bottom strip; real camera and compact current-player actions')
    if not baseline:
        report['checks'].append('Normal follow: six next nodes inside view and unobstructed; response: attacker and responder visible; visible subject rays unobstructed')
    report['passed'] = True
except Exception as error:
    report['error'] = repr(error)
    raise
finally:
    (folder / 'situations-verification.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
