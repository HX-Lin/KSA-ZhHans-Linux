#!/usr/bin/env python3
"""Validate KSA-ZhHans RESX translations, KSA.dll LStrings parity, and TTF glyph coverage."""

from __future__ import annotations

import argparse
import json
import os
import re
import struct
import sys
import xml.etree.ElementTree as ET
from collections import Counter

from fontTools.ttLib import TTFont

PLACEHOLDER_RE = re.compile(r"\{[A-Za-z0-9_]+\}")


def parse_resx(path: str) -> dict[str, tuple[str, str | None]]:
    tree = ET.parse(path)
    root = tree.getroot()
    entries: dict[str, tuple[str, str | None]] = {}
    for elem in root.findall("data"):
        name = elem.attrib.get("name")
        if not name:
            raise ValueError(f"{path}: <data> element missing 'name' attribute")
        if name in entries:
            raise ValueError(f"{path}: duplicate <data> key '{name}'")
        value = elem.findtext("value")
        if value is None:
            raise ValueError(f"{path}: key '{name}' missing <value> element")
        comment_elem = elem.find("comment")
        comment = comment_elem.text if comment_elem is not None else None
        entries[name] = (value, comment)
    return entries


def extract_ksa_lstrings(dll_path: str) -> dict[str, str]:
    with open(dll_path, "rb") as f:
        data = f.read()

    pe_off = struct.unpack_from("<I", data, 0x3C)[0]
    num_sec = struct.unpack_from("<H", data, pe_off + 6)[0]
    opt_size = struct.unpack_from("<H", data, pe_off + 20)[0]
    opt_off = pe_off + 24
    magic = struct.unpack_from("<H", data, opt_off)[0]
    dd_off = opt_off + (112 if magic == 0x20B else 96)
    cli_rva, _ = struct.unpack_from("<II", data, dd_off + 14 * 8)
    sec_off = opt_off + opt_size
    secs = [struct.unpack_from("<IIII", data, sec_off + i * 40 + 8) for i in range(num_sec)]

    def r2o(rva: int) -> int:
        for vs, vr, rs, ro in secs:
            if vr <= rva < vr + max(vs, rs):
                return ro + (rva - vr)
        raise ValueError(f"Bad RVA {hex(rva)}")

    cli_off = r2o(cli_rva)
    meta_rva, _ = struct.unpack_from("<II", data, cli_off + 8)
    base = r2o(meta_rva)
    ver_len = struct.unpack_from("<I", data, base + 12)[0]
    pos = base + 16 + ver_len + 2
    nstr = struct.unpack_from("<H", data, pos)[0]
    pos += 2
    streams: dict[str, tuple[int, int]] = {}
    for _ in range(nstr):
        off, sz = struct.unpack_from("<II", data, pos)
        pos += 8
        end = data.index(b"\x00", pos)
        streams[data[pos:end].decode()] = (base + off, sz)
        pos = (end + 4) & ~3

    str_off, _ = streams["#Strings"]
    us_off, _ = streams["#US"]

    def gstr(idx: int) -> str:
        o = str_off + idx
        return data[o : data.index(b"\x00", o)].decode("utf-8", "replace")

    def gus(idx: int) -> str:
        o = us_off + idx
        b0 = data[o]
        if (b0 & 0x80) == 0:
            length, hdr = b0, 1
        elif (b0 & 0xC0) == 0x80:
            length, hdr = ((b0 & 0x3F) << 8) | data[o + 1], 2
        else:
            length, hdr = (
                ((b0 & 0x1F) << 24) | (data[o + 1] << 16) | (data[o + 2] << 8) | data[o + 3],
                4,
            )
        return data[o + hdr : o + hdr + length - 1].decode("utf-16le", "replace")

    off, _ = streams["#~"]
    hs = data[off + 6]
    valid = struct.unpack_from("<Q", data, off + 8)[0]
    pos = off + 24
    counts: dict[int, int] = {}
    for t in range(64):
        if valid & (1 << t):
            counts[t] = struct.unpack_from("<I", data, pos)[0]
            pos += 4

    ss = 4 if hs & 1 else 2
    gs = 4 if hs & 2 else 2
    bs = 4 if hs & 4 else 2

    def tidx(t: int) -> int:
        return 4 if counts.get(t, 0) >= 65536 else 2

    def coded(ts: list[int], b: int) -> int:
        return 4 if max(counts.get(t, 0) for t in ts) >= (1 << (16 - b)) else 2

    rs = {
        0: 2 + ss + 3 * gs,
        1: coded([0, 0x1A, 0x23, 1], 2) + 2 * ss,
        2: 4 + 2 * ss + coded([2, 1, 0x1B], 2) + tidx(4) + tidx(6),
        4: 2 + ss + bs,
        6: 4 + 2 + 2 + ss + bs + tidx(8),
    }
    tables: dict[int, tuple[int, int, int]] = {}
    for t in sorted(counts):
        if t not in rs:
            break
        tables[t] = (pos, counts[t], rs[t])
        pos += counts[t] * rs[t]

    def rint(o: int, s: int) -> int:
        return struct.unpack_from("<I" if s == 4 else "<H", data, o)[0]

    to, tc, tr = tables[2]
    mo, mc, mr = tables[6]
    tdor = coded([2, 1, 0x1B], 2)
    fls = tidx(4)
    mls = tidx(6)

    ksa_create_tok = None
    cctor_il = None
    for i in range(tc):
        o = to + i * tr
        nm = gstr(rint(o + 4, ss))
        ns = gstr(rint(o + 4 + ss, ss))
        if (ns, nm) != ("KSA", "LStrings"):
            continue
        ml = rint(o + 4 + 2 * ss + tdor + fls, mls)
        nml = rint(to + (i + 1) * tr + 4 + 2 * ss + tdor + fls, mls) if i + 1 < tc else mc + 1
        for mi in range(ml, nml):
            mn = gstr(rint(mo + (mi - 1) * mr + 8, ss))
            if mn == "Create":
                ksa_create_tok = 0x06000000 | mi
            elif mn == ".cctor":
                rva = struct.unpack_from("<I", data, mo + (mi - 1) * mr)[0]
                bo = r2o(rva)
                hdr = data[bo]
                if (hdr & 3) == 2:
                    il_off, il_len = bo + 1, hdr >> 2
                else:
                    hdr_sz = (struct.unpack_from("<H", data, bo)[0] >> 12) * 4
                    il_len = struct.unpack_from("<I", data, bo + 4)[0]
                    il_off = bo + hdr_sz
                cctor_il = data[il_off : il_off + il_len]

    if ksa_create_tok is None or cctor_il is None:
        raise RuntimeError(f"Could not locate KSA.LStrings.Create/.cctor in {dll_path}")

    entries: dict[str, str] = {}
    stack: list[str] = []
    p = 0
    while p < len(cctor_il):
        op = cctor_il[p]
        if op == 0x72:
            tok = struct.unpack_from("<I", cctor_il, p + 1)[0]
            stack.append(gus(tok & 0xFFFFFF))
            p += 5
        elif op == 0x28:
            tok = struct.unpack_from("<I", cctor_il, p + 1)[0]
            if tok == ksa_create_tok:
                val = stack.pop()
                key = stack.pop()
                entries[key] = val
            p += 5
        elif op in (0x80, 0x73, 0x8D, 0x6F, 0x7E, 0x20):
            p += 5
        elif op == 0xFE:
            p += 2
        elif op in (0x1F, 0x11, 0x12, 0x13, 0x2B, 0x2C, 0x2D):
            p += 2
        else:
            p += 1
    return entries


def main() -> int:
    script_dir = os.path.dirname(os.path.abspath(__file__))
    project_root = os.path.dirname(script_dir)

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--en-resx",
        default=os.path.expanduser(
            "~/Games/Ahwoo/Kitten Space Agency/Content/Core/Languages/en-US.resx"
        ),
        help="Path to the reference en-US.resx file",
    )
    parser.add_argument(
        "--ksa-dll",
        default=os.path.expanduser(
            "~/Games/Ahwoo/Kitten Space Agency/KSA.dll"
        ),
        help="Path to KSA.dll for full KSA.LStrings parity verification",
    )
    parser.add_argument(
        "--zh-resx",
        default=os.path.join(project_root, "Languages", "zh-CN.resx"),
        help="Path to the translated zh-CN.resx file",
    )
    parser.add_argument(
        "--ui-json",
        default=os.path.join(project_root, "Languages", "ui-zh-CN.json"),
        help="Path to the Harmony UI translation JSON file",
    )
    parser.add_argument(
        "--font",
        default=os.path.join(project_root, "NotoSansSC-Regular.ttf"),
        help="Path to the subset TTF font file",
    )
    args = parser.parse_args()

    zh_entries = parse_resx(args.zh_resx)
    errors: list[str] = []

    ui_values: list[tuple[str, str]] = []
    if args.ui_json and os.path.exists(args.ui_json):
        dup_keys: list[str] = []

        def reject_dup_hook(pairs: list[tuple[str, object]]) -> dict[str, object]:
            d: dict[str, object] = {}
            for k, v in pairs:
                if k in d:
                    dup_keys.append(k)
                d[k] = v
            return d

        with open(args.ui_json, encoding="utf-8") as f:
            ui_data = json.load(f, object_pairs_hook=reject_dup_hook)

        if dup_keys:
            errors.append(f"{args.ui_json}: duplicate keys found: {dup_keys[:10]}")

        for k, v in ui_data.get("exact", {}).items():
            if not isinstance(v, str) or not v.strip():
                errors.append(f"{args.ui_json}: exact key '{k}' has empty/non-string value")
            else:
                if "\u2082" in v:
                    errors.append(f"{args.ui_json}: exact key '{k}' contains forbidden U+2082")
                ui_values.append((f"exact:{k}", v))

        for section in ("prefixes", "suffixes", "replaces"):
            for idx, pair in enumerate(ui_data.get(section, [])):
                if not isinstance(pair, list) or len(pair) < 2 or not all(isinstance(x, str) for x in pair[:2]):
                    errors.append(f"{args.ui_json}: {section}[{idx}] must be a 2-string array")
                    continue
                if not pair[0] or not pair[1]:
                    errors.append(f"{args.ui_json}: {section}[{idx}] contains empty string")
                    continue
                if "\u2082" in pair[1]:
                    errors.append(f"{args.ui_json}: {section}[{idx}] contains forbidden U+2082")
                ui_values.append((f"{section}[{idx}]", pair[1]))
    else:
        errors.append(f"UI translation dictionary missing: {args.ui_json}")

    reference: dict[str, str] = {}
    if os.path.exists(args.en_resx):
        for k, (v, _) in parse_resx(args.en_resx).items():
            reference[k] = v
    if args.ksa_dll and os.path.exists(args.ksa_dll):
        for k, v in extract_ksa_lstrings(args.ksa_dll).items():
            reference.setdefault(k, v)

    if reference:
        ref_keys = set(reference.keys())
        zh_keys = set(zh_entries.keys())

        missing = sorted(ref_keys - zh_keys)
        extra = sorted(zh_keys - ref_keys)
        if missing:
            errors.append(f"Missing keys compared to reference ({len(missing)}): {missing[:15]}")
        if extra:
            errors.append(f"Extra keys not in reference ({len(extra)}): {extra[:15]}")

        for key in sorted(ref_keys & zh_keys):
            ref_val = reference[key]
            zh_val, _ = zh_entries[key]
            if not zh_val.strip():
                errors.append(f"Key '{key}' has empty translation value")
            ref_ph = Counter(PLACEHOLDER_RE.findall(ref_val))
            zh_ph = Counter(PLACEHOLDER_RE.findall(zh_val))
            if ref_ph != zh_ph:
                errors.append(
                    f"Placeholder mismatch in '{key}': expected {dict(ref_ph)}, got {dict(zh_ph)}"
                )
        print(f"RESX parity check: {len(zh_keys)}/{len(ref_keys)} keys against reference")
    else:
        print(
            "Warning: neither en-US.resx nor KSA.dll found; skipping parity check.",
            file=sys.stderr,
        )
        for key, (zh_val, _) in zh_entries.items():
            if not zh_val.strip():
                errors.append(f"Key '{key}' has empty translation value")

    font = TTFont(args.font)
    if "glyf" not in font:
        errors.append(f"Font '{args.font}' is missing 'glyf' TrueType outline table")
    if "fvar" in font:
        errors.append(f"Font '{args.font}' still contains 'fvar' variable font table")
    if "CFF " in font:
        errors.append(f"Font '{args.font}' contains 'CFF ' table (unsupported by stb_truetype)")

    cmap = font.getBestCmap() or {}
    missing_chars: dict[str, list[str]] = {}
    all_chars: set[str] = set()
    for key, (val, _) in zh_entries.items():
        for ch in val:
            if ord(ch) < 0x20:
                continue
            all_chars.add(ch)
            if ord(ch) not in cmap:
                missing_chars.setdefault(ch, []).append(key)

    for key, val in ui_values:
        for ch in val:
            if ord(ch) < 0x20:
                continue
            all_chars.add(ch)
            if ord(ch) not in cmap:
                missing_chars.setdefault(ch, []).append(key)

    if missing_chars:
        sample = ", ".join(
            f"{ch!r} (U+{ord(ch):04X}) in {keys[0]}"
            for ch, keys in sorted(missing_chars.items(), key=lambda x: ord(x[0]))[:10]
        )
        errors.append(
            f"Font '{args.font}' is missing {len(missing_chars)} glyph(s): {sample}"
        )

    if errors:
        for err in errors:
            print(f"ERROR: {err}", file=sys.stderr)
        return 1

    print(
        f"Validation PASSED: {len(zh_entries)} RESX entries, {len(ui_values)} UI JSON entries, "
        f"{len(all_chars)} unique characters all covered in {os.path.basename(args.font)}."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
