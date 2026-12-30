# SPDX-License-Identifier: CC0-1.0
"""Generate or verify fixtures and check M0 package metadata and graybox layout."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys


ROOT = Path(__file__).resolve().parents[2]
PACKAGE = ROOT / "Shared/com.gensokyo.gamecore"
SAMPLE = PACKAGE / "Samples~/Graybox"
FIXTURES = PACKAGE / "Fixtures"
BOARD_SOURCE = ROOT / "tests/M0Graph/board-v1.json"


def check(condition, message):
    if not condition:
        raise ValueError(message)


def digest(data):
    return hashlib.sha256(data).hexdigest()


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--refresh-fixtures", action="store_true")
    args = parser.parse_args()

    vector_lines = subprocess.check_output(
        [sys.executable, str(ROOT / "tests/M0Session/generate_snapshot_vector.py")],
        text=True,
    ).splitlines()
    vectors = dict(line.split("=", 1) for line in vector_lines)
    vector_bytes = (json.dumps({"midTurn": vectors["mid-turn"], "final": vectors["final"]}, indent=2) + "\n").encode()
    for path, expected in ((FIXTURES / "board-v1.json", BOARD_SOURCE.read_bytes()), (FIXTURES / "session-v1.json", vector_bytes)):
        if args.refresh_fixtures:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(expected)
        check(digest(path.read_bytes()) == digest(expected), f"{path.name} has diverged from its source")
        print(f"PASS {path.name} {digest(expected)}")

    manifest = read(PACKAGE / "package.json")
    check(manifest["name"] == PACKAGE.name and manifest["unity"] == "6000.3", "package identity")
    locked = read(ROOT / "Packages/manifest.json")["dependencies"]
    check(manifest.get("dependencies") == {name: locked[name] for name in ("com.unity.inputsystem", "com.unity.ugui")},
          "graybox dependency versions must match the existing project")
    check(PACKAGE / manifest["samples"][0]["path"] == SAMPLE, "sample registration")
    check((SAMPLE / "Editor/GrayboxGenerator.cs").is_file(), "sample generator is missing")
    for name, references in (("Domain", []), ("Contracts", []), ("Session", ["GP.Domain", "GP.Contracts"])):
        definition = read(PACKAGE / f"Runtime/{name}/GP.{name}.asmdef")
        check(definition["name"] == f"GP.{name}" and definition["noEngineReferences"] is True
              and definition["references"] == references, f"wrong assembly boundary for {name}")
    for path, name, references in (
        (PACKAGE / "Editor", "GP.BoardAuthoring.Editor", ["GP.Domain", "GP.Graybox"]),
        (PACKAGE / "Tests/Editor", "GP.GameCore.EditModeTests", ["GP.Domain", "GP.Contracts", "GP.Session", "GP.BoardAuthoring.Editor"]),
        (SAMPLE / "Editor", "GP.Graybox.Editor", ["GP.Domain", "GP.BoardAuthoring.Editor"]),
    ):
        definition = read(path / f"{name}.asmdef")
        check(definition["name"] == name and definition["includePlatforms"] == ["Editor"]
              and definition["references"] == references, f"wrong Editor assembly boundary for {name}")
        if name.endswith("Tests"):
            check(definition["optionalUnityReferences"] == ["TestAssemblies"], "assembly is not an EditMode test assembly")
    print("PASS package metadata and six assembly boundaries")

    board = read(FIXTURES / "board-v1.json")
    node_ids = [f"{index:02}" for index in range(24)]
    check(board["nodes"] == node_ids, "expected 00–23 stable node IDs")
    check([(edge["from"], edge["to"]) for edge in board["edges"] if edge["kind"] == "main"]
          == list(zip(node_ids, node_ids[1:] + node_ids[:1])), "main ring")
    check([(edge["from"], edge["to"]) for edge in board["edges"] if edge["kind"] == "shortcut"]
          == [("03", "06"), ("09", "12"), ("15", "18")], "shortcut endpoints")
    check(len(board["edges"]) == len({edge["id"] for edge in board["edges"]}) == 27, "edge IDs and counts")
    layout = read(SAMPLE / "graybox-layout.json")
    regions = layout["regions"]
    check(len(regions) == len({region["id"] for region in regions}) == 8, "region count and IDs")
    check([region["nodes"] for region in regions] == [
        ["01", "02"], ["04", "05"], ["07", "08"], ["10", "11"],
        ["13", "14"], ["16", "17"], ["19", "20"], ["21", "22"],
    ], "region-to-node bindings")
    check(sum(region["props"] for region in regions) == 30 and all(region["props"] in (3, 4) for region in regions),
          "prop counts")
    seats = layout["seats"]
    check([seat["id"] for seat in seats] == [f"seat-{number}" for number in range(1, 7)], "seat IDs")
    check(all(re.fullmatch(r"#[0-9A-F]{6}", row["color"]) for row in regions + seats), "color data")
    print("PASS 24 nodes, 3 shortcuts, 8 region bindings, 30 prop instances and 6 seat specifications")


if __name__ == "__main__":
    main()
