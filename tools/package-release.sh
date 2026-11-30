#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd -- "${SCRIPT_DIR}/.." && pwd)"
DIST_ROOT="${PROJECT_ROOT}/dist"
VERSION="${1:-$(tr -d '[:space:]' < "${PROJECT_ROOT}/VERSION")}"

if [[ ! "${VERSION}" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$ ]]; then
    echo "Error: invalid release version '${VERSION}'." >&2
    exit 1
fi

rm -rf "${DIST_ROOT}"
RUNTIME_STAGE="${DIST_ROOT}/stage-runtime/KSA-ZhHans"
SOURCE_STAGE="${DIST_ROOT}/stage-source/KSA-ZhHans-Linux-${VERSION}-source"
mkdir -p "${RUNTIME_STAGE}" "${SOURCE_STAGE}"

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

SOURCE_FILES=(
    ".gitattributes"
    ".gitignore"
    "CHANGELOG.md"
    "CONTRIBUTING.md"
    "FONT-LICENSE.txt"
    "FONT-SOURCE.md"
    "LICENSE.txt"
    "README.md"
    "VERSION"
    "launch-ksa-zh.sh"
    "mod.toml"
    "Languages.xml"
    "Languages/zh-CN.resx"
    "Languages/ui-zh-CN.json"
    "NotoSansSC-Regular.ttf"
    "src/KSA-ZhHans.Loader/ImGuiPatches.cs"
    "src/KSA-ZhHans.Loader/KSA-ZhHans.Loader.csproj"
    "src/KSA-ZhHans.Loader/LocalizationLoader.cs"
    "src/KSA-ZhHans.Loader/StartupHook.cs"
    "src/KSA-ZhHans.Loader/UiTranslator.cs"
    "tools/build.sh"
    "tools/build-font-subset.sh"
    "tools/install.sh"
    "tools/package-release.sh"
    "tools/uninstall.sh"
    "tools/validate-resx.py"
)

copy_required() {
    local rel="$1"
    local dst_root="$2"
    local src="${PROJECT_ROOT}/${rel}"
    if [[ ! -f "${src}" ]]; then
        echo "Error: required file is missing: ${rel}" >&2
        exit 1
    fi
    local dst="${dst_root}/${rel}"
    mkdir -p "$(dirname -- "${dst}")"
    cp -p "${src}" "${dst}"
}

for rel in "${RUNTIME_FILES[@]}"; do
    copy_required "${rel}" "${RUNTIME_STAGE}"
done

for rel in "${SOURCE_FILES[@]}"; do
    copy_required "${rel}" "${SOURCE_STAGE}"
done

chmod +x "${RUNTIME_STAGE}/launch-ksa-zh.sh"
chmod +x "${SOURCE_STAGE}/launch-ksa-zh.sh" \
    "${SOURCE_STAGE}/tools/build.sh" \
    "${SOURCE_STAGE}/tools/build-font-subset.sh" \
    "${SOURCE_STAGE}/tools/install.sh" \
    "${SOURCE_STAGE}/tools/package-release.sh" \
    "${SOURCE_STAGE}/tools/uninstall.sh" \
    "${SOURCE_STAGE}/tools/validate-resx.py"

if find "${DIST_ROOT}" -type f \( -name "KSA.dll" -o -name "Brutal.*.dll" -o -name "StarMap*.dll" -o -name "*.pdb" \) | grep -q .; then
    echo "Error: forbidden game/debug file entered staging!" >&2
    exit 1
fi

RUNTIME_TAR="${DIST_ROOT}/KSA-ZhHans-Linux-${VERSION}.tar.gz"
RUNTIME_ZIP="${DIST_ROOT}/KSA-ZhHans-Linux-${VERSION}.zip"
SOURCE_TAR="${DIST_ROOT}/KSA-ZhHans-Linux-${VERSION}-source.tar.gz"

tar -C "${DIST_ROOT}/stage-runtime" -czf "${RUNTIME_TAR}" "KSA-ZhHans"
(cd "${DIST_ROOT}/stage-runtime" && zip -qr "${RUNTIME_ZIP}" "KSA-ZhHans")
tar -C "${DIST_ROOT}/stage-source" -czf "${SOURCE_TAR}" "KSA-ZhHans-Linux-${VERSION}-source"

(
    cd "${DIST_ROOT}"
    sha256sum \
        "$(basename -- "${RUNTIME_TAR}")" \
        "$(basename -- "${RUNTIME_ZIP}")" \
        "$(basename -- "${SOURCE_TAR}")" > "SHA256SUMS.txt"
)

rm -rf "${DIST_ROOT}/stage-runtime" "${DIST_ROOT}/stage-source"

echo "Created release artifacts in ${DIST_ROOT}:"
ls -lh "${DIST_ROOT}"
