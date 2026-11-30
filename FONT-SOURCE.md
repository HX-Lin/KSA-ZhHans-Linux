# Font source

- Family: Noto Sans SC
- Upstream: https://github.com/google/fonts/tree/main/ofl/notosanssc
- Source file: `NotoSansSC[wght].ttf`
- License: SIL Open Font License 1.1 (`FONT-LICENSE.txt`)
- Full local source: `tools/font-source/NotoSansSC-Regular.full.ttf`
- Game-loaded subset: `NotoSansSC-Regular.ttf`

The full local source is a static 400-weight TrueType (`glyf`) instance generated from the upstream variable font (`NotoSansSC[wght].ttf`) via `fontTools.varLib.instancer`. Its `name` table records are normalized to `Noto Sans SC Regular` (`NotoSansSC-Regular`) for predictable registration in KSA and compatibility with KSA's `stb_truetype`-based `libimgui.so`. The game-loaded copy is subset from that static source according to `Languages/*.resx` plus required UI/math/symbol Unicode ranges; no glyph outlines are altered.
