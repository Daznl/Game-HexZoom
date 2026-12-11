"""Checks the Godot game and the hexzoom command agree on where every hex is and what's there: its land, the height of
its surface, its river, how much it carries and which way, its resource and what the waves do there.

    py godot/tests/parity.py [--source new|old|both]

The game gets its planet from the .NET version (the new source, through WorldBridge.cs), so this checks the bridge: the
copying, the edits, the heights. Until the GDScript copy of the generator is deleted, it also checks that copy (the old
source), which must make exactly the same worlds. Builds Release hexzoom and the game's C# first. Runs the .NET Godot at
GODOT_DOTNET, or C:\\Tools\\Godot-dotnet.
"""
import math
import os
import pathlib
import subprocess
import sys
import tempfile

ROOT = pathlib.Path(__file__).resolve().parents[2]
HEXZOOM = ROOT / "dotnet/HexZoom.Cli/bin/Release/net9.0/hexzoom.exe"
GODOT = os.environ.get("GODOT_DOTNET",
                       r"C:\Tools\Godot-dotnet\Godot_v4.6.3-stable_mono_win64\Godot_v4.6.3-stable_mono_win64_console.exe")
EDITS = [["9", "biome=Water"], ["9-2", "land=Peak"], ["9-21", "biome=Desert"], ["3", "altitude=High"],
         ["4-1", "highlow=Low"], ["6-366", "land=IceCap"], ["7-12", "biome=Plains", "altitude=Low"], ["0", "biome=Plains"],
         ["8-3", "biome=Swamp"], ["8-34", "land=Forest"]]
SOURCES = {"new": ["new"], "old": ["old"], "both": ["new", "old"]}[sys.argv[sys.argv.index("--source") + 1] if "--source" in sys.argv else "both"]


def run(*command):
    return subprocess.run([str(c) for c in command], capture_output=True, text=True, encoding="utf-8", check=True).stdout


def from_hexzoom(world):
    rows = [line.split("\t") for level in "1234" for line in run(HEXZOOM, "list", "--level", level, "--world", world).splitlines()]
    return {row[0]: ((float(row[1]), float(row[2])), tuple(row[3:10])) for row in rows}


def from_godot(world, source):
    text = run(GODOT, "--headless", "--path", ROOT / "godot", "-s", "tests/dump.gd", "--", world, "--source", source)
    assert "WRONG" not in text and "ERROR" not in text, text[:2000]
    print("   ", next(line for line in text.splitlines() if line.startswith("LOADED")))
    rows = [line.split()[1:] for line in text.splitlines() if line.startswith("HEX")]
    return {row[0]: ((float(row[1]), float(row[2])), tuple(row[3:10])) for row in rows}


run("dotnet", "build", ROOT / "dotnet/HexZoom.Net.sln", "-c", "Release")
run("dotnet", "build", ROOT / "godot/HexZoomGame.sln")
with tempfile.TemporaryDirectory() as folder:
    for radius, seed, edits in ((1, 0, []), (3, 42, []), (3, 999999, EDITS), (5, 2147483647, EDITS), (20, 42, EDITS), (30, 42, []), (30, 99, EDITS)):
        world = pathlib.Path(folder) / f"{radius}-{seed}.json"
        run(HEXZOOM, "new", "--radius", radius, "--seed", seed, "--world", world)
        for edit in edits:
            run(HEXZOOM, "set", *edit, "--world", world)
        a = from_hexzoom(world)
        for source in SOURCES:
            b = from_godot(world, source)
            assert a.keys() == b.keys(), f"different hexes: {sorted(a.keys() ^ b.keys())[:10]}"
            for address in a:
                assert a[address][1] == b[address][1], f"{address} is {a[address][1]} in hexzoom but {b[address][1]} in Godot ({source})"
                assert math.dist(a[address][0], b[address][0]) < 0.003, f"{address} is in different places ({source})"
            print(f"radius {radius}, seed {seed}, {source} source: all {len(a)} hexes match")
