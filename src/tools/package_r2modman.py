#!/usr/bin/env python3
"""
package_r2modman.py - Build and package GTFO-ModL10n (Plan A) and upstream forks (Plan B)
as r2modman / Thunderstore local-import .zip packages.

Usage:
  python src/tools/package_r2modman.py
"""
import json
import os
import struct
import sys
import zipfile
import zlib

sys.stdout.reconfigure(encoding="utf-8")

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
VERSION = "1.0.1"


def make_png_256(path: str):
    """Generate a clean 256x256 GTFO-styled RGBA icon (dark slate + crimson frame + 'L10N' glyphs)."""
    w, h = 256, 256
    bg = (16, 20, 26, 255)
    inner_bg = (22, 28, 36, 255)
    crimson = (168, 21, 43, 255)
    bright_red = (210, 26, 54, 255)
    gold = (255, 200, 61, 255)
    white = (232, 238, 244, 255)
    muted = (138, 144, 153, 255)

    # 5x7 pixel font for crisp vector-like block letters
    FONT = {
        "G": ["01110", "10001", "10000", "10111", "10001", "10001", "01110"],
        "T": ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
        "F": ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
        "O": ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
        "L": ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
        "1": ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
        "0": ["01110", "10001", "10011", "10101", "11001", "10001", "01110"],
        "N": ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
        "M": ["10001", "11011", "10101", "10001", "10001", "10001", "10001"],
        "D": ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
        "2": ["01110", "10001", "00001", "00110", "01000", "10000", "11111"],
        " ": ["00000"] * 7,
    }

    pixels = [bytearray(w * 4) for _ in range(h)]

    def put(x, y, c):
        if 0 <= x < w and 0 <= y < h:
            row = pixels[y]
            i = x * 4
            row[i : i + 4] = bytes(c)

    def fill_rect(x0, y0, x1, y1, c):
        for yy in range(max(0, y0), min(h, y1)):
            row = pixels[yy]
            b = bytes(c)
            for xx in range(max(0, x0), min(w, x1)):
                row[xx * 4 : xx * 4 + 4] = b

    def draw_text(text, cx, y0, scale, color):
        char_w = 5 * scale
        gap = scale * 2
        total_w = len(text) * char_w + max(0, len(text) - 1) * gap
        x = cx - total_w // 2
        for ch in text:
            glyph = FONT.get(ch, FONT[" "])
            for gy, line in enumerate(glyph):
                for gx, bit in enumerate(line):
                    if bit == "1":
                        fill_rect(x + gx * scale, y0 + gy * scale, x + (gx + 1) * scale, y0 + (gy + 1) * scale, color)
            x += char_w + gap

    # Background + subtle scanlines
    fill_rect(0, 0, w, h, bg)
    fill_rect(14, 14, w - 14, h - 14, inner_bg)
    for y in range(14, h - 14, 4):
        fill_rect(14, y, w - 14, y + 1, (19, 24, 31, 255))

    # Outer tactical border + corner brackets
    fill_rect(10, 10, w - 10, 14, crimson)
    fill_rect(10, h - 14, w - 10, h - 10, crimson)
    fill_rect(10, 10, 14, h - 10, crimson)
    fill_rect(w - 14, 10, w - 10, h - 10, crimson)

    # Top accent bar
    fill_rect(26, 26, w - 26, 32, bright_red)
    # Corner ticks
    for cx, cy, dx, dy in [(10, 10, 1, 1), (w - 10, 10, -1, 1), (10, h - 10, 1, -1), (w - 10, h - 10, -1, -1)]:
        fill_rect(min(cx, cx + dx * 28), min(cy, cy + dy * 6), max(cx, cx + dx * 28), max(cy, cy + dy * 6), gold)
        fill_rect(min(cx, cx + dx * 6), min(cy, cy + dy * 28), max(cx, cx + dx * 6), max(cy, cy + dy * 28), gold)

    # Text: "GTFO" top, "L10N" big center, "MOD" bottom
    draw_text("GTFO", w // 2, 50, 4, muted)
    draw_text("L10N", w // 2, 102, 8, white)
    fill_rect(44, 174, w - 44, 178, gold)
    draw_text("MOD 12", w // 2, 194, 4, bright_red)

    raw = b"".join(b"\x00" + bytes(row) for row in pixels)

    def chunk(ctype: bytes, payload: bytes) -> bytes:
        crc = zlib.crc32(ctype + payload) & 0xFFFFFFFF
        return struct.pack(">I", len(payload)) + ctype + payload + struct.pack(">I", crc)

    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(png)


def verify_png_256(path: str):
    with open(path, "rb") as f:
        hdr = f.read(24)
    assert hdr[:8] == b"\x89PNG\r\n\x1a\n", f"Invalid PNG signature: {path}"
    w, h = struct.unpack(">II", hdr[16:24])
    assert (w, h) == (256, 256), f"Icon must be 256x256, got {w}x{h}: {path}"


def write_zip(zip_path: str, entries: list[tuple[str, bytes]]):
    os.makedirs(os.path.dirname(zip_path), exist_ok=True)
    with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        for arcname, data in entries:
            zf.writestr(arcname, data)


def read_bytes(path: str) -> bytes:
    with open(path, "rb") as f:
        return f.read()


def package_plan_a():
    icon_path = os.path.join(ROOT, "assets", "icon.png")
    make_png_256(icon_path)
    verify_png_256(icon_path)

    core_dll = os.path.join(ROOT, "src", "ModL10n.Core", "bin", "Release", "net6.0", "ModL10n.Core.dll")
    plugin_dll = os.path.join(ROOT, "src", "ModL10n.Plugin", "bin", "Release", "net6.0", "ModL10n.Plugin.dll")
    for p in (core_dll, plugin_dll):
        if not os.path.exists(p):
            raise FileNotFoundError(f"Missing built DLL (run dotnet build first): {p}")

    manifest = {
        "name": "GTFO_ModL10n",
        "version_number": VERSION,
        "website_url": "https://github.com/djkcyl/GTFO-ModL10n",
        "description": "Universal 12-language localization framework for GTFO mods using official GameData translations. Currently supports mirr-Boosters (v0.6.x & v0.7.x).",
        "dependencies": [
            "BepInEx-BepInExPack_GTFO-3.2.4",
        ],
    }

    zip_path = os.path.join(ROOT, "dist", "PlanA_Universal", f"A60-GTFO_ModL10n-{VERSION}.zip")
    entries = [
        ("manifest.json", json.dumps(manifest, indent=2, ensure_ascii=False).encode("utf-8")),
        ("icon.png", read_bytes(icon_path)),
        ("README.md", read_bytes(os.path.join(ROOT, "README.md"))),
        ("CHANGELOG.md", read_bytes(os.path.join(ROOT, "CHANGELOG.md"))),
        ("BepInEx/plugins/ModL10n.Core.dll", read_bytes(core_dll)),
        ("BepInEx/plugins/ModL10n.Plugin.dll", read_bytes(plugin_dll)),
    ]
    write_zip(zip_path, entries)
    print(f"[Plan A] Packaged: {zip_path} ({os.path.getsize(zip_path):,} bytes)")
    return zip_path


def package_plan_b_boosters():
    b_dir = os.path.join(ROOT, "upstream", "GTFOMods", "Boosters")
    b_dll = os.path.join(b_dir, "bin", "Release", "net6.0", "Boosters.dll")
    b_icon = os.path.join(b_dir, "icon.png")
    if not os.path.exists(b_dll):
        print(f"[Plan B] Skipped (missing {b_dll})")
        return None
    verify_png_256(b_icon)

    manifest = {
        "name": "Boosters",
        "version_number": "0.7.2",
        "website_url": "https://codeberg.org/dark_mirror/GTFOMods/src/branch/main/Boosters",
        "description": "Boosters that are never used up, perfect stats and every booster unlocked, each one optional. Sorted + favourites custom menu. (12-language localization build)",
        "dependencies": [
            "BepInEx-BepInExPack_GTFO-3.2.4",
        ],
    }

    zip_path = os.path.join(ROOT, "dist", "PlanB_Upstream", "mirr-Boosters", "mirr-Boosters-0.7.2.zip")
    entries = [
        ("manifest.json", json.dumps(manifest, indent=2, ensure_ascii=False).encode("utf-8")),
        ("icon.png", read_bytes(b_icon)),
        ("README.md", read_bytes(os.path.join(b_dir, "README.md"))),
        ("CHANGELOG.md", read_bytes(os.path.join(b_dir, "CHANGELOG.md"))),
        ("BepInEx/plugins/Boosters.dll", read_bytes(b_dll)),
    ]
    write_zip(zip_path, entries)
    print(f"[Plan B] Packaged: {zip_path} ({os.path.getsize(zip_path):,} bytes)")
    return zip_path


def inspect_zip(zip_path: str):
    if not zip_path:
        return
    print(f"  Contents of {os.path.basename(zip_path)}:")
    with zipfile.ZipFile(zip_path, "r") as zf:
        for info in zf.infolist():
            print(f"    - {info.filename:42s} {info.file_size:>8,} bytes")


def main():
    za = package_plan_a()
    inspect_zip(za)
    zb = package_plan_b_boosters()
    inspect_zip(zb)


if __name__ == "__main__":
    main()
