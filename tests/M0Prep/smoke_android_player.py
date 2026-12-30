# SPDX-License-Identifier: CC0-1.0
"""Install and exercise only a fresh internal M0 Android application."""
import argparse
import json
from pathlib import Path
import re
import subprocess
import time

from PIL import Image, ImageChops


PACKAGE = "com.gensokyoparty.m0"
FIXTURE_MARKER = "GP M0 fixture PASS"


def control_position(frame, index):
    width, height = frame.size
    if width * 1.05 < height:
        return round(width * 0.755), round(height * 0.65 + width / 720 * (100 + 63 * index))
    return round(width * 0.115), round(height / 720 * (406 + 63 * index))


def shortcut_is_visible(frame):
    _, y = control_position(frame, 1)
    width, height = frame.size
    x = width * 0.51 + width / 720 * 32 if width * 1.05 < height else width * 0.04
    red, green, blue = frame.getpixel((round(x), y))[:3]
    return green >= 140 and blue >= 120 and green >= red + 50


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("adb", type=Path)
    parser.add_argument("apk", type=Path)
    parser.add_argument("evidence", type=Path)
    parser.add_argument("--replace-test-apk", action="store_true")
    parser.add_argument("--require-clean-input", action="store_true")
    parser.add_argument("--require-route", action="store_true")
    args = parser.parse_args()
    adb = args.adb.resolve(strict=True)
    apk = args.apk.resolve(strict=True)
    evidence = args.evidence.resolve(strict=True)

    def call(*values, timeout=15, check=True, binary=False):
        return subprocess.run([str(adb), *values], capture_output=True, check=check,
                              text=not binary, timeout=timeout).stdout

    listed = call("devices", "-l").splitlines()[1:]
    connected = [line for line in listed if "\tdevice " in line or " device " in line]
    if len(connected) != 1 or len([line for line in listed if line.strip()]) != 1:
        parser.error("A single USB-debug authorized Android device is required.")

    def shell(*values, **options):
        return call("-d", "shell", *values, **options).strip()

    def capture(name):
        app = shell(f"dumpsys activity activities | grep -F {PACKAGE} | grep -E 'ResumedActivity|topResumedActivity'")
        if PACKAGE not in app:
            raise RuntimeError("The test app is not resumed. Screenshot withheld.")
        target = evidence / f"android-{name}.png"
        target.write_bytes(call("-d", "exec-out", "screencap", "-p", binary=True))
        with Image.open(target) as frame:
            return frame.convert("RGB")

    installed = bool(shell("pm", "path", PACKAGE, check=False))
    if installed and not args.replace_test_apk:
        parser.error(f"{PACKAGE} is already installed. Existing application was preserved.")
    if args.replace_test_apk and not installed:
        parser.error(f"{PACKAGE} is not installed. Replacement requires the known test application.")
    report = {
        "package": PACKAGE,
        "model": shell("getprop", "ro.product.model"),
        "android": shell("getprop", "ro.build.version.release"),
        "api": shell("getprop", "ro.build.version.sdk"),
        "apk": str(apk),
    }
    try:
        if installed:
            shell("am", "force-stop", PACKAGE)
        options = ["-r"] if installed else []
        report["installation"] = call("-d", "install", *options, str(apk), timeout=90).strip()
        if "Success" not in report["installation"]:
            raise RuntimeError("Installation result did not confirm success.")
        launch = shell("cmd", "package", "resolve-activity", "--brief", "-a", "android.intent.action.MAIN", PACKAGE)
        activity = launch.splitlines()[-1]
        if re.fullmatch(r"com\.gensokyoparty\.m0/[\w.$]+", activity) is None:
            raise RuntimeError("The installed activity could not be resolved.")
        report["launch"] = shell("am", "start", "-W", "-n", activity)
        if "LaunchState: COLD" not in report["launch"]:
            raise RuntimeError("The test application did not cold start.")
        time.sleep(6)
        before = capture("start")
        width, height = before.size
        portrait = width * 1.05 < height
        def tap_control(frame, index):
            x, y = control_position(frame, index)
            shell("input", "tap", str(x), str(y))

        tap_control(before, 0)
        time.sleep(2)
        after = capture("after-touch")
        bounds = (0, 0, width, round(height * 0.6)) if portrait else (round(width * 0.3), 0, width, height)
        report["board_changed_after_touch"] = ImageChops.difference(before.crop(bounds), after.crop(bounds)).getbbox() is not None

        if args.require_route:
            rendered = after
            for _ in range(9):
                if shortcut_is_visible(rendered):
                    break
                tap_control(rendered, 0)
                time.sleep(2)
                rendered = capture("route-search")
            if not shortcut_is_visible(rendered):
                raise RuntimeError("No touch route choice appeared within the bounded Roll attempts.")
            capture("before-route")
            tap_control(rendered, 1)
            time.sleep(2)
            after_route = capture("after-route")
            report["board_changed_after_route"] = ImageChops.difference(rendered.crop(bounds), after_route.crop(bounds)).getbbox() is not None
            report["shortcut_consumed"] = not shortcut_is_visible(after_route)
            if not (report["board_changed_after_route"] and report["shortcut_consumed"]):
                raise RuntimeError("A touch shortcut choice did not change the board and resolve the route window.")

        pid = shell("pidof", PACKAGE)
        if re.fullmatch(r"\d+", pid) is None:
            raise RuntimeError("Could not identify the test app process.")
        shell("input", "keyevent", "KEYCODE_HOME")
        time.sleep(2)
        report["resume"] = shell("am", "start", "-W", "-n", activity)
        time.sleep(2)
        capture("resumed")
        report["same_process_after_resume"] = pid == shell("pidof", PACKAGE)

        logs = call("-d", "logcat", "-d", f"--pid={pid}", "-s", "Unity:I")
        (evidence / "android-player.log").write_text(logs, encoding="utf-8")
        report["fixture_verified"] = FIXTURE_MARKER in logs
        report["input_device_exception"] = "InputUpdateType.None' is not a valid update mask" in logs
        if args.require_clean_input and report["input_device_exception"]:
            raise RuntimeError("Input System still logged an invalid device-update mask.")
        if not all(report[key] for key in ("board_changed_after_touch", "same_process_after_resume", "fixture_verified")):
            raise RuntimeError("A device verification step did not match the expected result.")
    finally:
        (evidence / "android-player-smoke.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
