#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd -- "${SCRIPT_DIR}/.." && pwd)"
FONT_SOURCE_DIR="${SCRIPT_DIR}/font-source"
VARIABLE_FONT="${FONT_SOURCE_DIR}/NotoSansSC[wght].ttf"
FULL_STATIC_FONT="${FONT_SOURCE_DIR}/NotoSansSC-Regular.full.ttf"
TARGET_FONT="${PROJECT_ROOT}/NotoSansSC-Regular.ttf"
TMP_FONT="${PROJECT_ROOT}/NotoSansSC-Regular.subset.ttf"
FONT_URL="https://raw.githubusercontent.com/google/fonts/main/ofl/notosanssc/NotoSansSC%5Bwght%5D.ttf"

if ! command -v pyftsubset >/dev/null 2>&1; then
    echo "Error: pyftsubset not found. Install fonttools (e.g. python-fonttools)." >&2
    exit 1
fi

if ! command -v python3 >/dev/null 2>&1; then
    echo "Error: python3 not found." >&2
    exit 1
fi

mkdir -p "${FONT_SOURCE_DIR}"

if [[ ! -f "${VARIABLE_FONT}" ]]; then
    echo "Downloading Noto Sans SC variable font from Google Fonts..."
    curl -fsSL "${FONT_URL}" -o "${VARIABLE_FONT}.tmp"
    mv -f "${VARIABLE_FONT}.tmp" "${VARIABLE_FONT}"
fi

echo "Instantiating static 400-weight TrueType font..."
python3 - "${VARIABLE_FONT}" "${FULL_STATIC_FONT}" <<'PYEOF'
import sys
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

var_path, out_path = sys.argv[1], sys.argv[2]
font = TTFont(var_path)
static_font = instantiateVariableFont(font, {"wght": 400})

name_table = static_font["name"]
replacements = {
    1: "Noto Sans SC",
    2: "Regular",
    4: "Noto Sans SC Regular",
    6: "NotoSansSC-Regular",
    16: "Noto Sans SC",
    17: "Regular",
}

for name_id, text in replacements.items():
    name_table.setName(text, name_id, 3, 1, 0x0409)
    name_table.setName(text, name_id, 1, 0, 0)

# Keep only clean English/Mac name records for IDs we updated to avoid stale variable names
kept = []
for rec in name_table.names:
    if rec.nameID in replacements:
        if (rec.platformID, rec.platEncID, rec.langID) in ((3, 1, 0x0409), (1, 0, 0)):
            kept.append(rec)
    else:
        kept.append(rec)
name_table.names = kept

static_font.save(out_path)
print(f"Saved static font: {out_path}")
PYEOF

KSA_DIR="${KSA_DIR:-${HOME}/Games/Ahwoo/Kitten Space Agency}"
echo "Collecting Unicode code points from Languages/*.resx, Languages/*.json, and KSA base fonts..."
UNICODES_FILE="${FONT_SOURCE_DIR}/unicodes.txt"
python3 - "${PROJECT_ROOT}/Languages" "${UNICODES_FILE}" "${FULL_STATIC_FONT}" "${KSA_DIR}" <<'PYEOF'
import glob
import json
import os
import sys
import xml.etree.ElementTree as ET
from fontTools.ttLib import TTFont

lang_dir, out_file, full_font_path, ksa_dir = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4]
codepoints = set()

ranges = [
    (0x0020, 0x007E),
    (0x00A0, 0x024F),
    (0x0370, 0x03FF),
    (0x2000, 0x209F),
    (0x2100, 0x214F),
    (0x2190, 0x21FF),
    (0x2200, 0x22FF),
    (0x2300, 0x23FF),
    (0x2500, 0x259F),
    (0x25A0, 0x25FF),
    (0x2600, 0x27BF),
    (0x3000, 0x303F),
    (0xFF01, 0xFF60),
]

for start, end in ranges:
    codepoints.update(range(start, end + 1))

resx_files = sorted(glob.glob(os.path.join(lang_dir, "*.resx")))
if not resx_files:
    raise SystemExit(f"No .resx files found in {lang_dir}")

for resx in resx_files:
    tree = ET.parse(resx)
    for data in tree.getroot().findall("data"):
        val = data.findtext("value") or ""
        for ch in val:
            codepoints.add(ord(ch))

json_files = sorted(glob.glob(os.path.join(lang_dir, "ui-*.json")))
for jf in json_files:
    with open(jf, encoding="utf-8") as f:
        payload = json.load(f)
    for val in payload.get("exact", {}).values():
        if isinstance(val, str):
            for ch in val:
                codepoints.add(ord(ch))
    for section in ("prefixes", "suffixes", "replaces"):
        for pair in payload.get(section, []):
            if isinstance(pair, list) and len(pair) >= 2 and isinstance(pair[1], str):
                for ch in pair[1]:
                    codepoints.add(ord(ch))

full_cmap = TTFont(full_font_path).getBestCmap() or {}
union_added = 0
for font_name in ("JetBrainsMono-Regular.ttf", "3270-Regular.ttf"):
    base_ttf = os.path.join(ksa_dir, "Content", "Core", font_name)
    if os.path.exists(base_ttf):
        for cp in (TTFont(base_ttf).getBestCmap() or {}):
            if cp in full_cmap and cp not in codepoints:
                codepoints.add(cp)
                union_added += 1

spec = ",".join(f"U+{cp:04X}" for cp in sorted(codepoints))
with open(out_file, "w", encoding="utf-8") as f:
    f.write(spec)

print(f"Collected {len(codepoints)} unique code points (including {union_added} symbol/glyph points from KSA base fonts).")
PYEOF

rm -f "${TMP_FONT}"
pyftsubset "${FULL_STATIC_FONT}" \
    "--output-file=${TMP_FONT}" \
    "--unicodes-file=${UNICODES_FILE}" \
    "--layout-features=*" \
    "--glyph-names" \
    "--symbol-cmap" \
    "--legacy-cmap" \
    "--notdef-glyph" \
    "--notdef-outline" \
    "--recommended-glyphs" \
    "--name-IDs=*" \
    "--name-legacy" \
    "--name-languages=*"

mv -f "${TMP_FONT}" "${TARGET_FONT}"

python3 - "${TARGET_FONT}" <<'PYEOF'
import hashlib
import os
import sys
from fontTools.ttLib import TTFont

path = sys.argv[1]
font = TTFont(path)
assert "glyf" in font, "Expected glyf table in TrueType subset font"
assert "fvar" not in font, "Unexpected fvar table in static subset font"
assert "CFF " not in font, "Unexpected CFF table in TrueType subset font"

size = os.path.getsize(path)
sha256 = hashlib.sha256(open(path, "rb").read()).hexdigest()
print(f"Built {os.path.basename(path)}: {size} bytes (glyf=True, fvar=False, CFF=False)")
print(f"SHA256: {sha256}")
PYEOF
