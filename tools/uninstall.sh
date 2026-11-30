#!/usr/bin/env bash
set -euo pipefail

KSA_DIR="${KSA_DIR:-${HOME}/Games/Ahwoo/Kitten Space Agency}"
KSA_USER_DIR="${KSA_USER_DIR:-${HOME}/Documents/My Games/Kitten Space Agency}"
KSA_MODS_DIR="${KSA_MODS_DIR:-${KSA_USER_DIR}/mods}"
TARGET_MOD_DIR="${KSA_MODS_DIR}/KSA-ZhHans"
MANIFEST_FILE="${KSA_USER_DIR}/manifest.toml"
RUNTIMECONFIG_FILE="${KSA_DIR}/KSA.runtimeconfig.json"
DESKTOP_FILE="${HOME}/.local/share/applications/ksa-zh-hans.desktop"
PURGE=0

while [[ $# -gt 0 ]]; do
    case "$1" in
        --purge)
            PURGE=1
            shift
            ;;
        -h|--help)
            cat <<'EOF'
Usage: ./tools/uninstall.sh [--purge]

Options:
  --purge    Also remove the installed KSA-ZhHans mod directory
EOF
            exit 0
            ;;
        *)
            echo "Unknown option: $1" >&2
            exit 1
            ;;
    esac
done

if [[ -f "${MANIFEST_FILE}" ]]; then
    python3 - "${MANIFEST_FILE}" <<'PYEOF'
import re
import sys

path = sys.argv[1]
with open(path, "r", encoding="utf-8") as f:
    text = f.read()

pattern = re.compile(
    r'\r?\n?\[\[mods\]\]\s*\r?\nid\s*=\s*"KSA-ZhHans"\s*\r?\nenabled\s*=\s*(?:true|false)\s*\r?\n?',
    re.MULTILINE,
)
new_text, count = pattern.subn("\n", text)
if count:
    new_text = new_text.strip() + "\n"
    with open(path, "w", encoding="utf-8", newline="") as f:
        f.write(new_text)
    print(f"Removed KSA-ZhHans from {path}.")
else:
    print(f"KSA-ZhHans was not present in {path}.")
PYEOF
fi

if [[ -f "${RUNTIMECONFIG_FILE}" ]]; then
    python3 - "${RUNTIMECONFIG_FILE}" <<'PYEOF'
import json
import os
import sys

cfg_path = sys.argv[1]
with open(cfg_path, "r", encoding="utf-8-sig") as f:
    data = json.load(f)

props = data.get("runtimeOptions", {}).get("configProperties", {})
existing = props.get("STARTUP_HOOKS")
if isinstance(existing, str) and existing:
    hooks = [h for h in existing.split(":") if h]
    filtered = [h for h in hooks if os.path.basename(h) != "KSA-ZhHans.Loader.dll"]
    if len(filtered) != len(hooks):
        if filtered:
            props["STARTUP_HOOKS"] = ":".join(filtered)
        else:
            props.pop("STARTUP_HOOKS", None)
        with open(cfg_path, "w", encoding="utf-8", newline="\n") as f:
            json.dump(data, f, indent=2)
            f.write("\n")
        print(f"Removed KSA-ZhHans.Loader.dll from {cfg_path}.")
    else:
        print(f"KSA-ZhHans.Loader.dll was not present in {cfg_path}.")
else:
    print(f"No STARTUP_HOOKS entry in {cfg_path}.")
PYEOF
fi

if [[ -f "${DESKTOP_FILE}" ]]; then
    rm -f "${DESKTOP_FILE}"
    echo "Removed desktop entry: ${DESKTOP_FILE}"
fi

if [[ "${PURGE}" -eq 1 && -d "${TARGET_MOD_DIR}" ]]; then
    rm -rf "${TARGET_MOD_DIR}"
    echo "Removed mod directory: ${TARGET_MOD_DIR}"
fi

echo "Note: if settings.toml still has font = \"NotoSansSC-Regular\", reset it to \"JetBrainsMono-Regular\" in game Interface settings."
