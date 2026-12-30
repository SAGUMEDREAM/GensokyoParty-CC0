# SPDX-License-Identifier: CC0-1.0
"""Exercise the real Windows stage UI; the Player must use -gp-stage-proof."""
import json
import pathlib
import sys
import time
import urllib.request
import urllib.error

folder = pathlib.Path(sys.argv[1]).resolve()
folder.mkdir(parents=True, exist_ok=True)
check_layout = '--check' in sys.argv
report = {'kind': 'Native Windows Player, seeded shared authority, actual UI callbacks',
          'passed': False, 'captures': [], 'checks': []}


def until(read, label, seconds=20):
    end = time.monotonic() + seconds
    while time.monotonic() < end:
        value = read()
        if value:
            return value
        time.sleep(.05)
    raise RuntimeError('Timed out: ' + label)


def state(seconds=20):
    def read():
        try:
            with urllib.request.urlopen('http://127.0.0.1:8181/api/portrait/public', timeout=8) as response:
                view = json.load(response)
            public = view['state']
            return {**public, 'url': 'http://127.0.0.1:8181/', 'turn': view['turn'],
                    'cash': [s['cash'] for s in public['seats']]}
        except (urllib.error.URLError, ConnectionError):
            return None
    return until(read, 'native HTTP projection', seconds=seconds)


def command(value):
    if '--mouse' in sys.argv and value.startswith('ui:'):
        mouse_click(value[3:])
        return
    target = folder / 'control.txt'
    until(lambda: not target.exists(), 'control idle')
    pending = folder / 'control.pending'
    pending.write_text(value, encoding='utf-8')
    pending.replace(target)
    until(lambda: not target.exists(), value)
    time.sleep(.2)


def player_window():
    """Restore the owned interactive Player so Windows renders and accepts input."""
    import ctypes
    from ctypes import wintypes
    ctypes.windll.shcore.SetProcessDpiAwareness(2)
    pid = int(next(a.split('=', 1)[1] for a in sys.argv if a.startswith('--pid=')))
    user = ctypes.windll.user32
    windows = []
    callback_type = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    @callback_type
    def visit(hwnd, _):
        found = wintypes.DWORD()
        user.GetWindowThreadProcessId(hwnd, ctypes.byref(found))
        name = ctypes.create_unicode_buffer(128)
        user.GetClassNameW(hwnd, name, len(name))
        if found.value == pid and name.value == 'UnityWndClass':
            windows.append(hwnd)
        return True
    user.EnumWindows(visit, 0)
    assert len(windows) == 1, windows
    hwnd = windows[0]
    user.ShowWindow(hwnd, 9)
    foreground_thread = user.GetWindowThreadProcessId(user.GetForegroundWindow(), None)
    current_thread = ctypes.windll.kernel32.GetCurrentThreadId()
    attached = foreground_thread != current_thread and user.AttachThreadInput(current_thread, foreground_thread, True)
    try:
        user.BringWindowToTop(hwnd)
        user.SetForegroundWindow(hwnd)
    finally:
        if attached:
            user.AttachThreadInput(current_thread, foreground_thread, False)
    return hwnd


def mouse_click(caption):
    """Use Windows input on this run's Player window, with coordinates from its actual UI."""
    import ctypes
    from ctypes import wintypes
    hwnd = player_window()
    user = ctypes.windll.user32
    command('layout:mouse-target')
    layout = json.loads((folder / 'mouse-target-layout.json').read_text(encoding='utf-8'))
    rect = next(b['rect'] for b in layout['buttons'] if b['text'] == caption and b['interactable'])
    pid = int(next(a.split('=', 1)[1] for a in sys.argv if a.startswith('--pid=')))
    assert user.GetForegroundWindow() == hwnd, 'Player did not receive Windows focus'
    point = wintypes.POINT(round(rect['x'] + rect['width'] / 2), round(layout['height'] - rect['y'] - rect['height'] / 2))
    user.ClientToScreen(hwnd, ctypes.byref(point))
    user.SetCursorPos(point.x, point.y)
    time.sleep(.15)
    user.mouse_event(2, 0, 0, 0, 0)
    time.sleep(.1)
    user.mouse_event(4, 0, 0, 0, 0)
    report.setdefault('windowsMouseClicks', []).append({'caption': caption, 'pid': pid, 'x': point.x, 'y': point.y})
    time.sleep(.3)


def shot(name):
    command('capture:' + name)
    until(lambda: (folder / (name + '.png')).exists(), name)
    report['captures'].append(name + '.png')
    if check_layout:
        command('layout:' + name)
        path = folder / (name + '-layout.json')
        until(path.exists, 'layout ' + name)
        layout = json.loads(path.read_text(encoding='utf-8'))
        regions = {r['name']: r for r in layout['regions']}
        for key in ['StageSeats', 'StageStatus', 'StageBoard']:
            assert key in regions, (key, regions)
        assert all(abs(regions['StageBoard']['rect'][key] - layout['camera'][key]) < 1 for key in ['x', 'y', 'width', 'height']), layout
        assert 'StageEvent' not in regions, 'Producer removed the full-width lower event bar'
        assert abs(layout['camera']['x']) < 1 and abs(layout['camera']['y']) < 1, layout
        assert abs(layout['camera']['width'] - layout['width']) < 1, layout
        assert abs(layout['camera']['height'] - layout['height'] * 732 / 900) < 1, layout
        for a, b in [('StageSeats', 'StageStatus'), ('StageSeats', 'StageBoard'),
                     ('StageStatus', 'StageBoard')]:
            ra, rb = regions[a]['rect'], regions[b]['rect']
            overlap = min(ra['x'] + ra['width'], rb['x'] + rb['width']) > max(ra['x'], rb['x']) + 1 and min(ra['y'] + ra['height'], rb['y'] + rb['height']) > max(ra['y'], rb['y']) + 1
            assert not overlap, (a, b, ra, rb)
        if 'StageControls' in regions:
            controls = regions['StageControls']['rect']
            assert controls['x'] + controls['width'] <= layout['width'] * .25, controls
            assert controls['y'] <= layout['height'] * .05 and controls['height'] <= layout['height'] * .32, controls
        for rect in [r['rect'] for r in regions.values()]:
            assert rect['x'] >= -1 and rect['y'] >= -1, rect
            assert rect['x'] + rect['width'] <= layout['width'] + 1, rect
            assert rect['y'] + rect['height'] <= layout['height'] + 1, rect
        assert not layout['overflow'], layout['overflow']
        assert layout['seatCards'] == 4, layout
        report['checks'].append(name + ': four seats, map reaches both sides and bottom, no event bar, compact bottom-left controls, no text overflow')
    print(name, flush=True)


try:
    if '--mouse' in sys.argv:
        player_window()
    until(lambda: (state(90) or {}).get('url'), 'native gateway ready')
    command('restart')
    command('tempo:normal')
    command('start')  # seed 21; normal random deck, no fixture money or dice
    command('layout:entry')
    entry = json.loads((folder / 'entry-layout.json').read_text(encoding='utf-8'))
    if not any(b['text'].startswith('掷骰') for b in entry['buttons']):
        command('host:local')
    if '--states' in sys.argv:
        caption = '掷骰  D6'
        command('host:pause')
        shot('button-disabled')
        command('host:pause')
        for action in ['normal', 'select', 'press']:
            command('button:' + action + ':' + caption)
            shot('button-' + action)
        command('button:normal:' + caption)
        report['buttonStates'] = {}
        for name, expected in [('disabled', 'StageDisabled'), ('normal', 'StagePrimary'),
                               ('select', 'StagePrimarySelected'), ('press', 'StagePrimaryPressed')]:
            layout = json.loads((folder / ('button-' + name + '-layout.json')).read_text(encoding='utf-8'))
            button = next(b for b in layout['buttons'] if b['text'] == caption)
            assert button['transition'] == 'SpriteSwap' and button['shown'] == expected, (name, button)
            assert button['interactable'] == (name != 'disabled'), (name, button)
            report['buttonStates'][name] = button
    command('host:pause')
    time.sleep(1.5)
    shot('follow-start')
    command('overview')
    time.sleep(1.5)
    shot('overview')
    command('follow')
    command('host:pause')
    command('ui:掷骰  D6')
    shot('roll')
    end = time.monotonic() + 40
    while time.monotonic() < end:
        s = state()
        if s['busy']:
            time.sleep(.08)
            continue
        if s['phase'] in ['route', 'buy']:
            break
        command('auto')
    s = state()
    assert s['phase'] in ['route', 'buy'], s
    command('host:pause')
    time.sleep(1.5)
    shot(s['phase'])
    command('host:pause')
    if s['phase'] == 'route':
        if check_layout:
            buttons = json.loads((folder / 'route-layout.json').read_text(encoding='utf-8'))['buttons']
            command('ui:' + next(b['text'] for b in buttons if b['text'].startswith('捷径')))
        else:
            command('auto')
        until(lambda: (s := state()) and not s['busy'] and s['phase'] == 'buy', 'purchase after route')
        command('host:pause')
        time.sleep(1.5)
        shot('buy')
        command('host:pause')
    with urllib.request.urlopen('http://127.0.0.1:8181/api/portrait/public', timeout=8) as response:
        public = json.load(response)
    seat = public['state']['decisionSeat']
    price = public['board'][public['state']['seats'][seat]['node']]['price']
    before = state()['cash'][seat]
    if check_layout:
        buttons = json.loads((folder / 'buy-layout.json').read_text(encoding='utf-8'))['buttons']
        command('ui:' + next(b['text'] for b in buttons if b['text'].startswith('购入')))
    else:
        command('auto')
    until(lambda: state()['cash'][seat] == before - price, 'actual purchase')
    assert state()['cash'][seat] == before - price, (seat, before, price, state())
    report['purchase'] = {'seat': seat, 'cashBefore': before, 'price': price, 'after': state()}
    # The next turn is held for an unobstructed purchase result.
    command('host:pause')
    shot('purchase-result')
    command('host:pause')
    while (state() or {})['turn'] < 4:
        if not state()['busy']:
            command('auto')
        else:
            time.sleep(.08)
    until(lambda: not state()['busy'], 'round two arrival')
    command('host:pause')
    time.sleep(1.5)
    shot('mist')
    report['final'] = state()
    report['passed'] = True
finally:
    (folder / 'layout-verification.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
