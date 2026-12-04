#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd -- "${SCRIPT_DIR}/.." && pwd)"
CSPROJ="${PROJECT_ROOT}/src/KSA-ZhHans.Loader/KSA-ZhHans.Loader.csproj"
KSA_DIR="${KSA_DIR:-${HOME}/Games/Ahwoo/Kitten Space Agency}"
CONFIGURATION="${CONFIGURATION:-Release}"

resolve_dotnet() {
    if command -v dotnet >/dev/null 2>&1; then
        command -v dotnet
        return 0
    fi
    if [[ -x "${HOME}/.dotnet/dotnet" ]]; then
        printf '%s\n' "${HOME}/.dotnet/dotnet"
        return 0
    fi
    return 1
}

DOTNET_BIN="$(resolve_dotnet)" || {
    echo "Error: dotnet SDK not found. Install .NET 10 SDK or add it to PATH." >&2
    exit 1
}

if [[ ! -f "${KSA_DIR}/KSA.dll" ]]; then
    echo "Error: KSA.dll not found under '${KSA_DIR}'." >&2
    echo "Set KSA_DIR=/path/to/Kitten\\ Space\\ Agency and try again." >&2
    exit 1
fi

echo "Building KSA-ZhHans.Loader (${CONFIGURATION}) using ${DOTNET_BIN}..."
"${DOTNET_BIN}" build "${CSPROJ}" \
    -c "${CONFIGURATION}" \
    -p:KsaDir="${KSA_DIR}" \
    --nologo

BUILT_DIR="${PROJECT_ROOT}/src/KSA-ZhHans.Loader/bin/${CONFIGURATION}/net10.0"
BUILT_DLL="${BUILT_DIR}/KSA-ZhHans.Loader.dll"
HARMONY_DLL="${BUILT_DIR}/0Harmony.dll"
if [[ ! -f "${BUILT_DLL}" ]]; then
    echo "Error: expected build output not found: ${BUILT_DLL}" >&2
    exit 1
fi
if [[ ! -f "${HARMONY_DLL}" ]]; then
    echo "Error: expected Harmony runtime DLL not found: ${HARMONY_DLL}" >&2
    exit 1
fi

cp -f "${BUILT_DLL}" "${PROJECT_ROOT}/KSA-ZhHans.Loader.dll.tmp"
mv -f "${PROJECT_ROOT}/KSA-ZhHans.Loader.dll.tmp" "${PROJECT_ROOT}/KSA-ZhHans.Loader.dll"
cp -f "${HARMONY_DLL}" "${PROJECT_ROOT}/0Harmony.dll.tmp"
mv -f "${PROJECT_ROOT}/0Harmony.dll.tmp" "${PROJECT_ROOT}/0Harmony.dll"
echo "Copied loader to: ${PROJECT_ROOT}/KSA-ZhHans.Loader.dll"
echo "Copied Harmony to: ${PROJECT_ROOT}/0Harmony.dll"
