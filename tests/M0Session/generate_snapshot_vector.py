# SPDX-License-Identifier: CC0-1.0
"""Independently encode the fixed mid-turn case in ReplayAfterRestore."""
import hashlib
import hmac
import json
from pathlib import Path
import struct


def i32(value):
    return struct.pack(">i", value)


def i64(value):
    return struct.pack(">q", value)


def string(value):
    if value is None:
        return i32(-1)
    encoded = value.encode("utf-8")
    return i32(len(encoded)) + encoded


board = json.loads((Path(__file__).parent / "../M0Graph/board-v1.json").read_text())
nodes = sorted(board["nodes"])
edges = sorted(board["edges"], key=lambda edge: edge["id"])
topology = (
    string("board-v1")
    + i32(len(nodes))
    + b"".join(map(string, nodes))
    + i32(len(edges))
    + b"".join(
        string(edge["id"]) + string(edge["from"]) + string(edge["to"])
        + i32({"main": 0, "shortcut": 1}[edge["kind"]])
        for edge in edges
    )
)

seed = bytes(range(32))
word = int.from_bytes(hmac.digest(seed, bytes(8), "sha256")[:4], "big")
assert word < 2**32 - (2**32 % 6)
dice = word % 6 + 1
assert dice == 4

header = (
    string("session-snapshot-v1") + string("content")
    + string(hashlib.sha256(topology).hexdigest()) + string("match") + b"\x01"
)


def event(kind, seat, node, edge=None, dice=0):
    return i32(kind) + string(seat) + string(node) + string(edge) + i32(dice)


def command(manual, offset, turn, revision, events, intent=b""):
    return (
        bytes([manual]) + i64(offset) + i64(turn) + i64(revision) + intent
        + i32(len(events)) + b"".join(events)
    )


def intent(action_id, action, edge=None):
    return string("a") + i32(1) + string(action_id) + i32(action) + string(edge)


def snapshot(revision, turn, steps, a_node, b_node, remaining_ms, counter, commands):
    return (
        header + i64(revision) + i64(turn) + i32(0) + i32(steps)
        + i32(2) + string("a") + string(a_node) + string("b") + string(b_node)
        + i64(remaining_ms) + string("hmac256-counter-v1") + seed + i64(counter)
        + i32(len(commands)) + b"".join(commands)
    )


roll = command(True, -29900, 1, 0, [
    event(0, "a", "02", dice=dice),
    event(1, "a", "03", "e02_03"),
], intent("r", 0))
choice = command(True, -29700, 1, 1, [
    event(1, "a", "06", "e03_06"),
    event(1, "a", "07", "e06_07"),
    event(1, "a", "08", "e07_08"),
    event(2, "a", "08"),
    event(3, "b", "23"),
], intent("c", 1, "e03_06"))
word = int.from_bytes(hmac.digest(seed, i64(1), "sha256")[:4], "big")
assert word < 2**32 - (2**32 % 6) and word % 6 + 1 == 2
timeout = command(False, -2000, 2, 2, [
    event(0, "b", "23", dice=2),
    event(1, "b", "00", "e23_00"),
    event(1, "b", "01", "e00_01"),
    event(2, "b", "01"),
    event(3, "a", "08"),
])
print("mid-turn=" + hashlib.sha256(snapshot(1, 1, 3, "03", "23", 29800, 1, [roll])).hexdigest())
print("final=" + hashlib.sha256(snapshot(3, 3, 0, "08", "01", 30000, 2, [roll, choice, timeout])).hexdigest())
