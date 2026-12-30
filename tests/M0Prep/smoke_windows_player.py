# SPDX-License-Identifier: CC0-1.0
"""Launch and capture only the explicitly supplied M0 Windows player."""
import argparse
import ctypes as win
from ctypes import wintypes
import json
from pathlib import Path
import subprocess
import time

from PIL import ImageChops, ImageGrab


user = win.windll.user32
user.GetForegroundWindow.restype = wintypes.HWND
user.SetForegroundWindow.argtypes = [wintypes.HWND]
user.GetWindowThreadProcessId.argtypes = [wintypes.HWND, win.POINTER(wintypes.DWORD)]
user.GetWindowTextLengthW.argtypes = [wintypes.HWND]
user.GetClassNameW.argtypes = [wintypes.HWND, wintypes.LPWSTR, win.c_int]
user.IsWindowVisible.argtypes = [wintypes.HWND]
user.GetClientRect.argtypes = [wintypes.HWND, win.POINTER(wintypes.RECT)]
user.ClientToScreen.argtypes = [wintypes.HWND, win.POINTER(wintypes.POINT)]
user.GetCursorPos.argtypes = [win.POINTER(wintypes.POINT)]
user.PostMessageW.argtypes = [wintypes.HWND, wintypes.UINT, wintypes.WPARAM, wintypes.LPARAM]
user.AttachThreadInput.argtypes = [wintypes.DWORD, wintypes.DWORD, wintypes.BOOL]
callback_type = win.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)


def find_window(pid):
    matches = []

    @callback_type
    def inspect(hwnd, _):
        owner = wintypes.DWORD()
        user.GetWindowThreadProcessId(hwnd, win.byref(owner))
        if owner.value == pid and user.IsWindowVisible(hwnd) and user.GetWindowTextLengthW(hwnd) > 0:
            window_class = win.create_unicode_buffer(256)
            user.GetClassNameW(hwnd, window_class, len(window_class))
            if window_class.value == "UnityWndClass":
                matches.append(hwnd)
        return True

    user.EnumWindows(inspect, 0)
    return matches[0] if matches else None


def focus_player(hwnd):
    active = user.GetForegroundWindow()
    if active == hwnd:
        return
    active_thread = user.GetWindowThreadProcessId(active, None)
    current_thread = win.windll.kernel32.GetCurrentThreadId()
    attached = bool(active_thread and current_thread != active_thread
                    and user.AttachThreadInput(current_thread, active_thread, True))
    try:
        user.SetForegroundWindow(hwnd)
    finally:
        if attached:
            user.AttachThreadInput(current_thread, active_thread, False)


def grab_foreground_client(hwnd):
    if user.GetForegroundWindow() != hwnd:
        raise RuntimeError("The launched player is not the foreground window.")
    rect = wintypes.RECT()
    origin = wintypes.POINT()
    if not user.GetClientRect(hwnd, win.byref(rect)) or not user.ClientToScreen(hwnd, win.byref(origin)):
        raise RuntimeError("Could not locate the launched player's client area.")
    return ImageGrab.grab(
        bbox=(origin.x, origin.y, origin.x + rect.right, origin.y + rect.bottom),
        all_screens=True,
    )


def click_control(hwnd, frame, height_fraction):
    if user.GetForegroundWindow() != hwnd:
        raise RuntimeError("The launched player is not the foreground window.")
    point = wintypes.POINT(round(frame.width * 0.115), round(frame.height * height_fraction))
    previous = wintypes.POINT()
    user.GetCursorPos(win.byref(previous))
    user.ClientToScreen(hwnd, win.byref(point))
    try:
        user.SetCursorPos(point.x, point.y)
        time.sleep(0.15)
        if user.GetForegroundWindow() != hwnd:
            raise RuntimeError("The player lost focus before clicking.")
        user.mouse_event(0x0002, 0, 0, 0, 0)
        time.sleep(0.15)
        user.mouse_event(0x0004, 0, 0, 0, 0)
    finally:
        user.SetCursorPos(previous.x, previous.y)


def has_board_changed(before, after):
    bounds = (before.width // 3, 0, before.width, before.height)
    return ImageChops.difference(before.crop(bounds), after.crop(bounds)).getbbox() is not None


def shortcut_is_visible(frame):
    red, green, blue = frame.getpixel((round(frame.width * 0.04), round(frame.height * 0.65)))[:3]
    return green >= 140 and blue >= 120 and green >= red + 50


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("executable", type=Path)
    parser.add_argument("evidence", type=Path)
    parser.add_argument("--require-route", action="store_true")
    args = parser.parse_args()
    user.SetProcessDPIAware()
    executable = args.executable.resolve(strict=True)
    evidence = args.evidence.resolve(strict=True)
    player_log = evidence / "windows-player.log"
    process = subprocess.Popen([
        str(executable), "-screen-fullscreen", "0", "-screen-width", "1280",
        "-screen-height", "720", "-logFile", str(player_log),
    ], cwd=executable.parent)
    started = time.monotonic()
    hwnd = None
    report = {"started": True, "executable": str(executable), "pid": process.pid}
    try:
        while time.monotonic() - started < 20:
            if process.poll() is not None:
                raise RuntimeError(f"Player exited at startup: {process.returncode}")
            hwnd = find_window(process.pid)
            if hwnd is not None:
                break
            time.sleep(0.25)
        if hwnd is None:
            raise RuntimeError("Player did not create a visible window.")
        report["window_seconds"] = round(time.monotonic() - started, 3)
        time.sleep(5)
        hwnd = find_window(process.pid) or hwnd
        focus_player(hwnd)
        time.sleep(0.25)
        before = grab_foreground_client(hwnd)
        before.save(evidence / "windows-player-start.png")
        if max(high - low for low, high in before.getextrema()) < 30:
            raise RuntimeError("The player client area did not contain a rendered frame.")
        user.keybd_event(0, 0x39, 0x0008, 0)
        time.sleep(0.10)
        user.keybd_event(0, 0x39, 0x0008 | 0x0002, 0)
        time.sleep(2)
        after_space = grab_foreground_client(hwnd)
        after_space.save(evidence / "windows-player-after-space.png")
        report["space_sent_to_foreground_player"] = True
        report["board_changed_after_space"] = has_board_changed(before, after_space)
        if not report["board_changed_after_space"]:
            click_control(hwnd, before, 0.5625)
            time.sleep(2)
            after_click = grab_foreground_client(hwnd)
            after_click.save(evidence / "windows-player-after-click.png")
            report["board_changed_after_click"] = has_board_changed(before, after_click)
        rendered = after_click if "board_changed_after_click" in report else after_space
        if args.require_route:
            for _ in range(9):
                if shortcut_is_visible(rendered):
                    break
                click_control(hwnd, rendered, 0.5625)
                time.sleep(2)
                rendered = grab_foreground_client(hwnd)
        if shortcut_is_visible(rendered):
            rendered.save(evidence / "windows-player-before-route.png")
            click_control(hwnd, rendered, 0.65)
            time.sleep(2)
            after_route = grab_foreground_client(hwnd)
            after_route.save(evidence / "windows-player-after-route.png")
            report["board_changed_after_route"] = has_board_changed(rendered, after_route)
            report["shortcut_consumed"] = not shortcut_is_visible(after_route)
        if args.require_route and not (report.get("board_changed_after_route") and report.get("shortcut_consumed")):
            raise RuntimeError("A foreground shortcut click did not resolve the displayed route choice.")
        sockets = subprocess.check_output(["netstat", "-ano", "-p", "TCP"], text=True)
        report["player_tcp_listeners"] = [
            fields[1] for line in sockets.splitlines()
            if len(fields := line.split()) == 5
            and fields[-1] == str(process.pid) and fields[2] in ("0.0.0.0:0", "[::]:0")
        ]
        if not (report["board_changed_after_space"] or report.get("board_changed_after_click")):
            raise RuntimeError("The player board did not change after Space or the Roll click.")
    finally:
        if hwnd is not None:
            user.PostMessageW(hwnd, 0x0010, 0, 0)
            try:
                process.wait(timeout=10)
            except subprocess.TimeoutExpired:
                report["close_timed_out"] = True
        report["returncode"] = process.poll()
        (evidence / "windows-player-smoke.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
