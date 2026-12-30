# SPDX-License-Identifier: CC0-1.0
"""Keep the installed internal Android player active and sample bounded diagnostics."""
import argparse
from io import BytesIO
import json
from pathlib import Path
import subprocess
import time

from PIL import Image, ImageChops

from smoke_android_player import PACKAGE


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('adb', type=Path)
    parser.add_argument('evidence', type=Path)
    args = parser.parse_args()
    adb = args.adb.resolve(strict=True)
    evidence = args.evidence.resolve(strict=True)

    def call(*command):
        return subprocess.check_output([str(adb), '-d', *command], timeout=15)

    def shell(*command):
        return call('shell', *command).decode().strip()

    def capture():
        activity = shell(f"dumpsys activity activities | grep -F {PACKAGE} | grep -E 'ResumedActivity|topResumedActivity'")
        if PACKAGE not in activity:
            raise RuntimeError('Test app is no longer in the foreground.')
        with Image.open(BytesIO(call('exec-out', 'screencap', '-p'))) as frame:
            return frame.convert('RGB')

    launch = shell('cmd', 'package', 'resolve-activity', '--brief', '-a', 'android.intent.action.MAIN', PACKAGE).splitlines()[-1]
    if not launch.startswith(PACKAGE + '/'):
        raise RuntimeError('Internal test app is not installed.')
    shell('am', 'start', '-W', '-n', launch)
    time.sleep(2)
    pid = shell('pidof', PACKAGE)
    if not pid.isdecimal():
        raise RuntimeError('No unique application PID.')
    started = time.monotonic()
    report = {'package': PACKAGE, 'samples': [], 'touches': 0, 'board_visual_changes': 0}
    try:
        before = capture()
        before.save(evidence / 'android-soak-start.png')
        width, height = before.size
        portrait = width * 1.05 < height
        x = round(width * (0.755 if portrait else 0.115))
        y = round(height * 0.65 + width / 720 * 100 if portrait else height * 406 / 720)
        bounds = (0, 0, width, round(height * 0.6)) if portrait else (round(width * 0.3), 0, width, height)
        next_sample = 0
        while time.monotonic() - started < 600:
            elapsed = time.monotonic() - started
            if elapsed >= next_sample:
                if pid != shell('pidof', PACKAGE):
                    raise RuntimeError('Application PID changed during the soak.')
                memory = shell(f"dumpsys meminfo {PACKAGE} | grep -E 'TOTAL PSS:|TOTAL RSS:| TOTAL ' | head -n 3")
                frames = shell(f"dumpsys gfxinfo {PACKAGE} | grep -E 'Total frames rendered|50th percentile|95th percentile' | head -n 3")
                report['samples'].append({'elapsed_s': round(elapsed, 1), 'meminfo': memory, 'android_hwui': frames})
                next_sample += 60
            shell('input', 'tap', str(x), str(y))
            report['touches'] += 1
            time.sleep(2.5)
            after = capture()
            if after.size != before.size:
                raise RuntimeError('Device orientation changed during the soak.')
            if ImageChops.difference(before.crop(bounds), after.crop(bounds)).getbbox() is not None:
                report['board_visual_changes'] += 1
            before = after
            time.sleep(4)
        before.save(evidence / 'android-soak-final.png')
        report['same_process'] = pid == shell('pidof', PACKAGE)
        if not report['same_process']:
            raise RuntimeError('The application process did not survive the soak.')
    finally:
        report['foreground_elapsed_s'] = round(time.monotonic() - started, 1)
        (evidence / 'android-soak.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')


if __name__ == '__main__':
    main()
