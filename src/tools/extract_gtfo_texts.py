#!/usr/bin/env python3
"""
extract_gtfo_texts.py - Extract official 12-language strings from GTFO's local resources.assets.

Usage examples:
  python src/tools/extract_gtfo_texts.py --search "booster"
  python src/tools/extract_gtfo_texts.py --ids 22 484 571 1206498859
  python src/tools/extract_gtfo_texts.py --block BoosterImplantEffectDataBlock
  python src/tools/extract_gtfo_texts.py --list-blocks
"""
import argparse
import json
import os
import re
import struct
import sys

sys.stdout.reconfigure(encoding="utf-8")

M = 0xFFFFFFFF
LANGS = [
    "English", "French", "Italian", "German", "Spanish", "Russian",
    "Portuguese_Brazil", "Polish", "Japanese", "Korean",
    "Chinese_Traditional", "Chinese_Simplified",
]

DEFAULT_PATHS = [
    r"D:\SteamLibrary\steamapps\common\GTFO\GTFO_Data\resources.assets",
    r"C:\Program Files (x86)\Steam\steamapps\common\GTFO\GTFO_Data\resources.assets",
    r"E:\SteamLibrary\steamapps\common\GTFO\GTFO_Data\resources.assets",
]


class UnityRandom:
    def __init__(self, seed):
        self.x = seed & M
        self.y = (self.x * 1812433253 + 1) & M
        self.z = (self.y * 1812433253 + 1) & M
        self.w = (self.z * 1812433253 + 1) & M

    def range(self, lo, hi):
        t = (self.x ^ (self.x << 11)) & M
        self.x, self.y, self.z = self.y, self.z, self.w
        self.w = (self.w ^ (self.w >> 19) ^ t ^ (t >> 8)) & M
        return lo + self.w % (hi - lo)


def decode_bin(raw: bytes):
    r = UnityRandom(0xF921568)
    size, top = r.range(50, 70), r.range(47, 50)
    codes = [r.range(2, top) for _ in range(size)]
    b = bytearray(raw)
    last = len(b) - 1
    for i in range(last, -1, -1):
        j = min(codes[i % size] + i, last)
        b[i], b[j] = b[j], b[i]
    return json.loads(b.decode("utf-8"))


def find_assets(explicit):
    if explicit and os.path.exists(explicit):
        return explicit
    for p in DEFAULT_PATHS:
        if os.path.exists(p):
            return p
    raise FileNotFoundError("Could not locate GTFO_Data/resources.assets; pass --assets PATH.")


def extract_block(data: bytes, block_name: str):
    asset_name = block_name if block_name.startswith("GameData.") else f"GameData.{block_name}_bin"
    nb = asset_name.encode("ascii")
    pos = data.find(struct.pack("<I", len(nb)) + nb)
    if pos == -1:
        raise ValueError(f"Asset not found in resources.assets: {asset_name}")
    aligned = (pos + 4 + len(nb) + 3) & ~3
    slen = struct.unpack_from("<I", data, aligned)[0]
    return decode_bin(data[aligned + 4 : aligned + 4 + slen])


def lang_val(entry, lang):
    v = entry.get(lang)
    if isinstance(v, dict):
        return v.get("Translation", "")
    return str(v or "")


def main():
    ap = argparse.ArgumentParser(description="Inspect official GTFO 12-language GameData/TextDataBlock entries.")
    ap.add_argument("--assets", help="Path to GTFO_Data/resources.assets")
    ap.add_argument("--list-blocks", action="store_true", help="List all GameData.*_bin blocks in resources.assets")
    ap.add_argument("--ids", type=int, nargs="+", help="Print all 12 languages for given TextDataBlock persistentIDs")
    ap.add_argument("--search", help="Case-insensitive substring search in TextDataBlock English text or key name")
    ap.add_argument("--block", help="Dump a GameData block (e.g. BoosterImplantEffectDataBlock) with resolved CN/EN texts")
    ap.add_argument("--limit", type=int, default=40, help="Max search results (default 40)")
    args = ap.parse_args()

    assets_path = find_assets(args.assets)
    with open(assets_path, "rb") as f:
        data = f.read()

    if args.list_blocks:
        found = sorted(set(m.decode("ascii") for m in re.findall(rb"GameData\.[A-Za-z0-9_]+_bin", data)))
        for name in found:
            print(name)
        return

    texts = {b["persistentID"]: b for b in extract_block(data, "TextDataBlock")["Blocks"]}

    if args.ids:
        for pid in args.ids:
            b = texts.get(pid)
            if not b:
                print(f"[{pid}] NOT FOUND")
                continue
            print(f"=== [{pid}] {b.get('name')} ===")
            for lang in LANGS:
                print(f"  {lang:20s}: {lang_val(b, lang)!r}")

    if args.search:
        q = args.search.lower()
        shown = 0
        for pid, b in texts.items():
            en = (b.get("English") or "").strip()
            nm = b.get("name") or ""
            if q in en.lower() or q in nm.lower():
                cn = lang_val(b, "Chinese_Simplified")
                tw = lang_val(b, "Chinese_Traditional")
                ja = lang_val(b, "Japanese")
                print(f"[{pid}] {nm}: EN={en!r} | CN={cn!r} | TW={tw!r} | JA={ja!r}")
                shown += 1
                if shown >= args.limit:
                    break

    if args.block:
        blk = extract_block(data, args.block)
        for item in blk.get("Blocks", []):
            if not item.get("internalEnabled", True):
                continue
            pid = item.get("persistentID")
            print(f"[{pid}] {item.get('name')}")
            for k in ("PublicName", "PublicShortName", "Description", "DescriptionNegative"):
                if k in item and isinstance(item[k], int) and item[k] in texts:
                    tb = texts[item[k]]
                    print(f"  {k:20s} ({item[k]}): EN={tb.get('English','')!r} | CN={lang_val(tb,'Chinese_Simplified')!r}")


if __name__ == "__main__":
    main()
