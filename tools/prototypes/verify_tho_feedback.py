# SPDX-License-Identifier: CC0-1.0
"""Exercise six real stage event types, source gains and the six-second response timeout."""
import json
import pathlib
import sys
import time
import urllib.error
import urllib.request

ipc = pathlib.Path(sys.argv[1]).resolve()
output = pathlib.Path(sys.argv[2]).resolve()
output.mkdir(parents=True, exist_ok=True)
baseline = '--baseline' in sys.argv
report = {'passed': False, 'baseline': baseline, 'kind': 'Native Windows Unity Player; real UI callbacks and shared authority', 'captures': [], 'volume': []}
serial = 0


def until(read, label, seconds=25):
    stop = time.monotonic() + seconds
    while time.monotonic() < stop:
        try:
            result = read()
            if result:
                return result
        except (PermissionError, json.JSONDecodeError):
            pass
        time.sleep(.04)
    raise RuntimeError('Timed out: ' + label)


def command(value):
    target = ipc / 'control.txt'
    until(lambda: not target.exists(), 'control idle')
    pending = ipc / 'control.pending'
    pending.write_text(value, encoding='utf-8')
    pending.replace(target)
    until(lambda: not target.exists(), value)
    time.sleep(.06)


def public():
    with urllib.request.urlopen('http://127.0.0.1:8181/api/portrait/public', timeout=8) as response:
        view = json.load(response)
    assert not view['state']['hand'] and not view['state']['actions'] and not view['state']['token'], 'Private data on public projection'
    return view


def layout(name):
    prefix = (output / name).as_posix()
    command('layout:' + prefix)
    return json.loads((output / (name + '-layout.json')).read_text('utf-8'))


def choose(prefix):
    global serial
    serial += 1
    data = layout('actions-' + str(serial))
    more = next((b for b in data['buttons'] if b['text'].startswith('更多 ')), None)
    pages = int(more['text'].split('/')[-1]) if more else 1
    for page in range(pages):
        button = next((b for b in data['buttons'] if b['text'].startswith(prefix) and b['interactable']), None)
        if button:
            command('ui:' + button['text'])
            return button['text']
        if page + 1 < pages:
            command('ui:' + next(b['text'] for b in data['buttons'] if b['text'].startswith('更多 ')))
            serial += 1
            data = layout('actions-' + str(serial))
    raise AssertionError((prefix, [b['text'] for b in data['buttons']]))


def snapshot(name):
    prefix = (output / name).as_posix()
    effect = None
    if baseline:
        command('capture:' + prefix)
        data = layout(name)
    else:
        command('effect:' + prefix)
        data = json.loads((output / (name + '-layout.json')).read_text('utf-8'))
        effect = json.loads((output / (name + '-effect.json')).read_text('utf-8'))
    until(lambda: (output / (name + '.png')).exists(), name)
    assert not data['overflow'], (name, data['overflow'])
    assert not any(r['name'] == 'StageEvent' for r in data['regions']), 'Producer removed the full-width event strip'
    report['captures'].append(name + '.png')
    print(name, flush=True)
    return effect


def fresh():
    command('restart')
    command('tempo:normal')
    command('start')
    if not any(b['text'].startswith('掷骰') for b in layout('entry')['buttons']):
        command('host:local')


try:
    until(lambda: (ipc / 'status.json').exists(), 'Player status', 90)
    def ready():
        try:
            return public()
        except urllib.error.URLError:
            return None
    until(ready, 'native gateway', 90)
    command('size:1920x1080')
    time.sleep(.7)
    fresh()
    if not baseline:
        choose('主持 / 暂停')
        for gain in [0, .25, .5, .75, 1]:
            choose('声音 ')
            effect = snapshot('volume-' + str(int(gain * 100)))
            for source in effect['audio']:
                base = {'music': .27, 'sound': .44, 'ambience': .32}[source['name']]
                assert abs(source['volume'] - base * gain) < .0001, source
                assert source['muted'] == (gain == 0), source
            assert next(a for a in effect['audio'] if a['name'] == 'music')['playing']
            report['volume'].append({'gain': gain, 'sources': effect['audio']})
        choose('收起主持面板')
    before = public()['state']
    choose('追讨 B')
    assert public()['state']['phase'] == 'response'
    effect = snapshot('01-demand')
    if not baseline:
        assert effect['burstStyle'] == 9 and effect['particles'] == 16, effect
        assert 'A → B' in effect['caption'] and '60币' in effect['caption']
        assert next(a for a in effect['audio'] if a['name'] == 'sound')['playing']
    choose('折半结界')
    after = public()['state']
    assert after['seats'][0]['cash'] == before['seats'][0]['cash'] + 30
    assert after['seats'][1]['cash'] == before['seats'][1]['cash'] - 30
    effect = snapshot('02-barrier')
    if not baseline:
        assert effect['burstStyle'] == 8 and effect['particles'] == 16, effect
        assert '60→30币' in effect['caption'] and effect['cashChanges'][:2] == [30, -30], effect
    choose('掷骰')
    effect = snapshot('03-dice')
    if not baseline:
        assert effect['dieVisible'] and 1 <= effect['raw'] <= 6, effect
        assert '原骰' in effect['caption'], effect
        view = public()
        assert effect['raw'] == 2 and effect['steps'] == 2, effect
        assert view['diceBonus'] == 0 and view['state']['rules'] == 'stage36-v2.8', view['state']['rules']
        assert view['motion']['from'] == 0 and view['motion']['path'] == [1, 2], view['motion']
        assert view['state']['seats'][0]['node'] == 2, view['state']['seats'][0]
        report['ordinaryDice'] = {'raw': effect['raw'], 'steps': effect['steps'], 'motion': view['motion'], 'destination': 2}
    saw_purchase = saw_mist = shortened = saw_later_demand = False
    stop = time.monotonic() + 650
    while time.monotonic() < stop:
        view = public()
        state = view['state']
        if state['busy']:
            time.sleep(.04)
            continue
        if state['finished']:
            break
        if state['phase'] == 'response' and view['turn'] >= 4 and not saw_later_demand:
            snapshot('01-later-demand')
            saw_later_demand = True
        if state['phase'] == 'buy' and not saw_purchase:
            seat = state['decisionSeat']
            node = state['seats'][seat]['node']
            price = view['board'][node]['price']
            cash_before = state['seats'][seat]['cash']
            choose('购入')
            assert public()['state']['seats'][seat]['cash'] == cash_before - price
            effect = snapshot('04-purchase')
            if not baseline:
                assert '购入' in effect['caption'] and effect['cashChanges'][seat] == -price, effect
                assert effect['particles'] == 16, effect
            saw_purchase = True
            continue
        if view['mist'] and not saw_mist:
            effect = snapshot('05-mist')
            if not baseline:
                assert effect['burstStyle'] == 10 and effect['particles'] == 16, effect
                assert '红雾' in effect['caption'], effect
            saw_mist = True
        if baseline and saw_mist and not shortened:
            command('finish-round')
            shortened = True
        command('auto')
    final = until(lambda: s if (s := public()['state'])['finished'] and not s['busy'] else None, 'normal result')
    assert saw_purchase and saw_mist
    if not baseline:
        assert public()['turn'] == 48, public()['turn']
    effect = snapshot('06-result')
    if not baseline:
        assert next(a for a in effect['audio'] if a['name'] == 'sound')['playing'], effect
    report['final'] = {'turn': public()['turn'], 'ranks': [s['rank'] for s in final['seats']], 'scores': [s['score'] for s in final['seats']]}
    report['baselineHostFinish'] = shortened
    if not baseline:
        fresh()
        before = public()['state']
        choose('追讨 B')
        started = time.monotonic()
        until(lambda: public()['state']['phase'] != 'response', 'actual response timeout', 8)
        elapsed = time.monotonic() - started
        after = public()['state']
        assert 5 < elapsed < 8, elapsed
        assert after['seats'][0]['cash'] == before['seats'][0]['cash'] + 60
        assert after['seats'][1]['cash'] == before['seats'][1]['cash'] - 60
        effect = snapshot('07-response-timeout')
        assert '支付60币' in effect['caption'] and effect['cashChanges'][:2] == [60, -60], effect
        report['timeoutSeconds'] = elapsed
    report['passed'] = True
except Exception as error:
    report['error'] = str(error)
    raise
finally:
    (output / 'feedback-verification.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
