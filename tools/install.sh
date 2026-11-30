#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd -- "${SCRIPT_DIR}/.." && pwd)"
KSA_DIR="${KSA_DIR:-${HOME}/Games/Ahwoo/Kitten Space Agency}"
KSA_USER_DIR="${KSA_USER_DIR:-${HOME}/Documents/My Games/Kitten Space Agency}"
KSA_MODS_DIR="${KSA_MODS_DIR:-${KSA_USER_DIR}/mods}"
TARGET_MOD_DIR="${KSA_MODS_DIR}/KSA-ZhHans"
MANIFEST_FILE="${KSA_USER_DIR}/manifest.toml"
CREATE_DESKTOP=0
PATCH_RUNTIMECONFIG=0

while [[ $# -gt 0 ]]; do
    case "$1" in
        --desktop)
            CREATE_DESKTOP=1
            shift
            ;;
        --runtimeconfig)
            PATCH_RUNTIMECONFIG=1
            shift
            ;;
        -h|--help)
            cat <<'EOF'
Usage: ./tools/install.sh [--desktop] [--runtimeconfig]

Options:
  --desktop          Create ~/.local/share/applications/ksa-zh-hans.desktop
  --runtimeconfig    Configure STARTUP_HOOKS in KSA.runtimeconfig.json so Ahwoo / direct KSA launches load the mod automatically
EOF
            exit 0
            ;;
        *)
            echo "Unknown option: $1" >&2
            exit 1
            ;;
    esac
done

RUNTIME_FILES=(
    "KSA-ZhHans.Loader.dll"
    "0Harmony.dll"
    "launch-ksa-zh.sh"
    "mod.toml"
    "Languages.xml"
    "Languages/zh-CN.resx"
    "Languages/ui-zh-CN.json"
    "NotoSansSC-Regular.ttf"
    "README.md"
    "CHANGELOG.md"
    "LICENSE.txt"
    "FONT-LICENSE.txt"
    "FONT-SOURCE.md"
    "VERSION"
)

for rel in "${RUNTIME_FILES[@]}"; do
    if [[ ! -f "${PROJECT_ROOT}/${rel}" ]]; then
        echo "Error: missing required runtime file '${PROJECT_ROOT}/${rel}'." >&2
        echo "Run ./tools/build.sh first if KSA-ZhHans.Loader.dll has not been built." >&2
        exit 1
    fi
done

mkdir -p "${TARGET_MOD_DIR}"
SRC_REAL="$(cd -- "${PROJECT_ROOT}" && pwd -P)"
DST_REAL="$(cd -- "${TARGET_MOD_DIR}" && pwd -P)"

if [[ "${SRC_REAL}" != "${DST_REAL}" ]]; then
    for rel in "${RUNTIME_FILES[@]}"; do
        dest="${TARGET_MOD_DIR}/${rel}"
        mkdir -p "$(dirname -- "${dest}")"
        cp -f "${PROJECT_ROOT}/${rel}" "${dest}"
    done
    chmod +x "${TARGET_MOD_DIR}/launch-ksa-zh.sh"
    echo "Installed mod files to: ${TARGET_MOD_DIR}"
else
    chmod +x "${TARGET_MOD_DIR}/launch-ksa-zh.sh"
    echo "Running from target mod directory: ${TARGET_MOD_DIR}"
fi

mkdir -p "${KSA_USER_DIR}"
if [[ ! -f "${MANIFEST_FILE}" ]]; then
    cat > "${MANIFEST_FILE}" <<'EOF'
[[mods]]
id = "Core"
enabled = true
EOF
fi

python3 - "${MANIFEST_FILE}" <<'PYEOF'
import re
import sys

path = sys.argv[1]
with open(path, "r", encoding="utf-8") as f:
    text = f.read()

pattern = re.compile(
    r'(\[\[mods\]\]\s*\r?\nid\s*=\s*"KSA-ZhHans"\s*\r?\nenabled\s*=\s*)(true|false)',
    re.MULTILINE,
)
if pattern.search(text):
    new_text = pattern.sub(r"\1true", text, count=1)
    status = "updated existing entry to enabled = true"
else:
    sep = "" if (not text or text.endswith("\n")) else "\n"
    new_text = f'{text}{sep}\n[[mods]]\nid = "KSA-ZhHans"\nenabled = true\n'
    status = "appended KSA-ZhHans entry"

with open(path, "w", encoding="utf-8", newline="") as f:
    f.write(new_text)

print(f"Manifest ({path}): {status}.")
PYEOF

if [[ "${PATCH_RUNTIMECONFIG}" -eq 1 ]]; then
    RUNTIMECONFIG_FILE="${KSA_DIR}/KSA.runtimeconfig.json"
    LOADER_DLL="${TARGET_MOD_DIR}/KSA-ZhHans.Loader.dll"
    if [[ ! -f "${RUNTIMECONFIG_FILE}" ]]; then
        echo "Error: KSA.runtimeconfig.json not found at '${RUNTIMECONFIG_FILE}'." >&2
        echo "Set KSA_DIR=/path/to/Kitten\\ Space\\ Agency and try again." >&2
        exit 1
    fi

    if [[ ! -f "${RUNTIMECONFIG_FILE}.bak" ]]; then
        cp -p "${RUNTIMECONFIG_FILE}" "${RUNTIMECONFIG_FILE}.bak"
        echo "Backed up original runtimeconfig to: ${RUNTIMECONFIG_FILE}.bak"
    fi

    python3 - "${RUNTIMECONFIG_FILE}" "${LOADER_DLL}" <<'PYEOF'
import json
import os
import sys

cfg_path, loader_path = sys.argv[1], os.path.abspath(sys.argv[2])
with open(cfg_path, "r", encoding="utf-8-sig") as f:
    data = json.load(f)

props = data.setdefault("runtimeOptions", {}).setdefault("configProperties", {})
existing = props.get("STARTUP_HOOKS", "")
hooks = [h for h in existing.split(":") if h] if isinstance(existing, str) and existing else []
if not any(os.path.abspath(h) == loader_path or os.path.basename(h) == "KSA-ZhHans.Loader.dll" for h in hooks):
    hooks.append(loader_path)
else:
    hooks = [loader_path if os.path.basename(h) == "KSA-ZhHans.Loader.dll" else h for h in hooks]

props["STARTUP_HOOKS"] = ":".join(hooks)

with open(cfg_path, "w", encoding="utf-8", newline="\n") as f:
    json.dump(data, f, indent=2)
    f.write("\n")

print(f"Updated STARTUP_HOOKS in {cfg_path}")
PYEOF
fi

if [[ "${CREATE_DESKTOP}" -eq 1 ]]; then
    DESKTOP_DIR="${HOME}/.local/share/applications"
    DESKTOP_FILE="${DESKTOP_DIR}/ksa-zh-hans.desktop"
    mkdir -p "${DESKTOP_DIR}"
    cat > "${DESKTOP_FILE}" <<EOF
[Desktop Entry]
Type=Application
Name=Kitten Space Agency (简体中文)
Comment=Launch Kitten Space Agency with KSA-ZhHans localization
Exec="${TARGET_MOD_DIR}/launch-ksa-zh.sh"
Terminal=false
Categories=Game;
StartupNotify=true
EOF
    echo "Created desktop entry: ${DESKTOP_FILE}"
fi

echo "Done. Launch the game via: \"${TARGET_MOD_DIR}/launch-ksa-zh.sh\""
