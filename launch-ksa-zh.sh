#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
KSA_DIR="${KSA_DIR:-${HOME}/Games/Ahwoo/Kitten Space Agency}"
KSA_BIN="${KSA_DIR}/KSA"

if [[ -n "${KSA_ZHHANS_LOADER:-}" ]]; then
    LOADER_DLL="${KSA_ZHHANS_LOADER}"
elif [[ -f "${SCRIPT_DIR}/KSA-ZhHans.Loader.dll" ]]; then
    LOADER_DLL="${SCRIPT_DIR}/KSA-ZhHans.Loader.dll"
else
    LOADER_DLL="${HOME}/Documents/My Games/Kitten Space Agency/mods/KSA-ZhHans/KSA-ZhHans.Loader.dll"
fi

if [[ ! -x "${KSA_BIN}" ]]; then
    echo "Error: KSA executable not found or not executable at '${KSA_BIN}'." >&2
    echo "Set KSA_DIR=/path/to/Kitten\\ Space\\ Agency if installed elsewhere." >&2
    exit 1
fi

if [[ ! -f "${LOADER_DLL}" ]]; then
    echo "Error: KSA-ZhHans.Loader.dll not found at '${LOADER_DLL}'." >&2
    echo "Run ./tools/build.sh first or download a release archive." >&2
    exit 1
fi

if [[ -n "${DOTNET_STARTUP_HOOKS:-}" ]]; then
    export DOTNET_STARTUP_HOOKS="${LOADER_DLL}:${DOTNET_STARTUP_HOOKS}"
else
    export DOTNET_STARTUP_HOOKS="${LOADER_DLL}"
fi

cd "${KSA_DIR}"
exec "${KSA_BIN}" "$@"
