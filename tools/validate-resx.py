#!/usr/bin/env python3
"""Validate KSA-ZhHans RESX translations, placeholder parity, and TTF glyph coverage."""

from __future__ import annotations

import argparse
import os
import re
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
        "--zh-resx",
        default=os.path.join(project_root, "Languages", "zh-CN.resx"),
        help="Path to the translated zh-CN.resx file",
    )
    parser.add_argument(
        "--font",
        default=os.path.join(project_root, "NotoSansSC-Regular.ttf"),
        help="Path to the subset TTF font file",
    )
    args = parser.parse_args()

    zh_entries = parse_resx(args.zh_resx)
    errors: list[str] = []

    if os.path.exists(args.en_resx):
        en_entries = parse_resx(args.en_resx)
        en_keys = set(en_entries.keys())
        zh_keys = set(zh_entries.keys())

        missing = sorted(en_keys - zh_keys)
        extra = sorted(zh_keys - en_keys)
        if missing:
            errors.append(f"Missing keys compared to en-US.resx ({len(missing)}): {missing}")
        if extra:
            errors.append(f"Extra keys not in en-US.resx ({len(extra)}): {extra}")

        for key in sorted(en_keys & zh_keys):
            en_val, _ = en_entries[key]
            zh_val, _ = zh_entries[key]
            if not zh_val.strip():
                errors.append(f"Key '{key}' has empty translation value")
            en_ph = Counter(PLACEHOLDER_RE.findall(en_val))
            zh_ph = Counter(PLACEHOLDER_RE.findall(zh_val))
            if en_ph != zh_ph:
                errors.append(
                    f"Placeholder mismatch in '{key}': expected {dict(en_ph)}, got {dict(zh_ph)}"
                )
        print(
            f"RESX parity check: {len(zh_keys)}/{len(en_keys)} keys against {args.en_resx}"
        )
    else:
        print(
            f"Warning: reference en-US.resx not found at {args.en_resx}; skipping parity check.",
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
        f"Validation PASSED: {len(zh_entries)} RESX entries, "
        f"{len(all_chars)} unique characters all covered in {os.path.basename(args.font)}."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
