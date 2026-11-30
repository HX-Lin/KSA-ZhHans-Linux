# KSA-ZhHans-Linux

《Kitten Space Agency》（KSA）Linux 原生非官方简体中文汉化 Mod。

本项目借鉴并致敬了面向 Windows 平台的 [GaiusCassiusLonginus/KSA-ZhHans](https://github.com/GaiusCassiusLonginus/KSA-ZhHans)（MIT License），并针对原生 Linux 版 KSA 与最新游戏本地化语言表做了完整适配与重写：

> [!IMPORTANT]
> 本 Mod 已覆盖 `KSA v2026.11.25.5949` 的全部 **389 条** `KSA.LStrings` 本地化文本，并通过 `Lib.Harmony 2.4.3` 运行时 IL 注入补充翻译游戏内 **1,400+ 条**文本（涵盖 C# UTF-8 `u8` 顶部菜单栏、`EnumCollections` 全部 110 项键位与下拉选项、启动配置、欢迎弹窗、暂停菜单、星图控制、轨道转移规划器、飞行器编辑器、生命维持、花名册，以及官方星系/部件/天体名称）。由 `Gauges.xml` 专用像素着色器绘制的仪表盘固定短标签暂保留原版英文。

## 兼容性

| 项目 | 版本 / 说明 |
| --- | --- |
| KSA | `v2026.11.25.5949`（Linux x86_64 原生版） |
| 注入方式 | `.NET 10 DOTNET_STARTUP_HOOKS` / `KSA.runtimeconfig.json` + `Lib.Harmony 2.4.3` |
| 目标框架 | `.NET 10.0` |
| Mod 版本 | `0.4.0-linux.1` |

## 特性与 Linux 适配说明

1. **零 StarMap、零修改游戏二进制文件**：
   `StarMap` 目前仅提供 Windows 发行版（`StarMap.exe`）。由于 Linux 版 KSA 基于 .NET 10 运行且支持 Startup Hooks，本项目直接加载 `KSA-ZhHans.Loader.dll` 与同目录的 `0Harmony.dll`（MIT License），不修改 `KSA.dll`、`Content/Core` 原始资源或存档。
2. **双层汉化引擎（389 条 `LStrings` + Harmony 全界面 ImGui 拦截）**：
   - **官方本地化层（`Languages/zh-CN.resx`）**：完整翻译官方 `en-US.resx` 已导出的 144 条与 `KSA.dll` 内置其余 245 条 `KSA.LStrings`，挂载于 `KSA.Languages.OnApplicationStart` 与 `KSA.ModLibrary.PrepareAll`。
   - **Harmony ImGui 运行时层（`Languages/ui-zh-CN.json`）**：通过 `ImGui`、`ImDrawListExtensions.AddText`、`ImFontExtensions` 与 `KSA.StringTokenParser.Parse` 补全顶部菜单栏、启动配置、欢迎弹窗、暂停菜单、全部 110 项键位名称与设置下拉选项、星图视图、轨道转移规划器、飞行器编辑器、生命维持、花名册与星系/部件/天体名称；自动保留前导空格及 ImGui `###id`/`##id` 以兼容窗口布局保存。
3. **首帧（Frame-0）中文字体激活与辅助字体别名**：
   - 主线程同步挂载 `KSA.FontManager.RegenerateFonts()` 前/后置钩子，在渲染器初始化第 0 帧即向 `FontManager._fontFiles` 与 `FontFiles` 注册 `NotoSansSC-Regular.ttf`，并将 `ConsoleStyle` 使用的 `MilSpec33558`、`3270-Regular` 与 `BrutalDefault` 别名为 `NotoSansSC-Regular` 并重置 `ConsoleStyle._fontCacheFrame`。
   - 若字体指针校验失败，自动回退到 `JetBrainsMono-Regular` 防止界面崩溃。
4. **子进程安全与清单开关**：
   - `StartupHook.Initialize()` 会检查入口程序集名称是否为 `KSA`，不会在 `Brutal.Monitor.Subprocess` 等子进程中误加载。
   - 会读取玩家目录 `manifest.toml` 中 `KSA-ZhHans` 的 `enabled` 状态，设为 `false` 时自动跳过注入。
5. **针对 ImGui `stb_truetype` 的字体适配**：
   Linux 版 `libimgui.so` 使用 `stb_truetype` 光栅化（不支持 CFF/OTF `.ttc` 或未实例化可变字体）。`NotoSansSC-Regular.ttf` 由 Google Fonts 的 `NotoSansSC[wght].ttf` 实例化为静态 400 字重 TrueType（`glyf`）字体并按译文字符集裁剪生成。

## 快速安装与启动

### 方式一：使用发布压缩包

1. 从本仓库 Releases 下载 `KSA-ZhHans-Linux-<version>.tar.gz`（或 `.zip`）。
2. 解压后将 `KSA-ZhHans` 文件夹放入玩家 Mod 目录：

   ```text
   ~/Documents/My Games/Kitten Space Agency/mods/KSA-ZhHans
   ```

3. 运行安装脚本启用 `manifest.toml`（可选加 `--desktop` 生成桌面启动器）：

   ```bash
   cd ~/Documents/My\ Games/Kitten\ Space\ Agency/mods/KSA-ZhHans
   ./tools/install.sh --desktop
   ```

   如果解压包仅包含运行时文件（无 `tools/install.sh`），也可以手动在 `~/Documents/My Games/Kitten Space Agency/manifest.toml` 末尾添加：

   ```toml
   [[mods]]
   id = "KSA-ZhHans"
   enabled = true
   ```

4. 启动游戏：

   ```bash
   ~/Documents/My\ Games/Kitten\ Space\ Agency/mods/KSA-ZhHans/launch-ksa-zh.sh
   ```

   如果你的游戏不在默认目录 `~/Games/Ahwoo/Kitten Space Agency`，可通过环境变量指定：

   ```bash
   KSA_DIR="/path/to/Kitten Space Agency" ./launch-ksa-zh.sh
   ```

### 方式二：从源码构建安装

需要本机已安装 **.NET 10 SDK**、**Python 3** 与 `fonttools`（仅需要重新生成字体子集时）。

```bash
git clone https://github.com/HX-Lin/KSA-ZhHans-Linux.git
cd KSA-ZhHans-Linux
./tools/build.sh
./tools/install.sh --desktop
```

### 在 Ahwoo 启动器中直接启用（推荐）

如果你平时通过 **Ahwoo** 启动游戏，可以运行以下命令自动在游戏目录的 `KSA.runtimeconfig.json` 中写入 `STARTUP_HOOKS`（脚本会自动创建 `KSA.runtimeconfig.json.bak` 备份）：

```bash
cd ~/Documents/My\ Games/Kitten\ Space\ Agency/mods/KSA-ZhHans
./tools/install.sh --runtimeconfig
```

配置完成后，直接从 **Ahwoo** 点击启动游戏（或直接运行 `KSA`）即可自动加载汉化 Mod，无需额外的启动脚本。  
注意：以后通过 Ahwoo 更新游戏版本时，`KSA.runtimeconfig.json` 可能会被覆盖还原，更新后重新执行一次 `./tools/install.sh --runtimeconfig` 即可。

### 在 Steam / 自定义启动器中使用

在启动命令中设置 `DOTNET_STARTUP_HOOKS` 环境变量即可（例如 Steam 启动选项）：

```bash
DOTNET_STARTUP_HOOKS="$HOME/Documents/My Games/Kitten Space Agency/mods/KSA-ZhHans/KSA-ZhHans.Loader.dll" %command%
```

启动后可在 `~/Documents/My Games/Kitten Space Agency/logs/KSA-ZhHans.log` 查看加载日志；看到 `Loaded 389 Simplified Chinese strings` 与 `Activated font 'NotoSansSC-Regular'.`，且打开 **Settings（设置）** 窗口、航天器编辑器或按空格暂停（显示“模拟已暂停”）时，即表示汉化生效。

## 卸载

1. 关闭游戏。
2. 运行卸载脚本（加 `--purge` 会同时删除 Mod 文件夹）：

   ```bash
   ./tools/uninstall.sh --purge
   ```

   或手动从 `~/Documents/My Games/Kitten Space Agency/manifest.toml` 中删除 `KSA-ZhHans` 条目并移除 `mods/KSA-ZhHans` 文件夹，之后使用原版启动方式启动即可。
3. 如 `settings.toml` 中仍保留 `font = "NotoSansSC-Regular"`，可在游戏 Interface 设置中改回 `JetBrainsMono-Regular`。

## 译文更新、字体子集与打包

- **校验译文与字体覆盖率**：

  ```bash
  python3 tools/validate-resx.py
  ```

- **重新生成字体子集**（会自动下载 Google Fonts `NotoSansSC[wght].ttf` 到 `tools/font-source/` 并实例化为静态 TrueType 字体）：

  ```bash
  ./tools/build-font-subset.sh
  ```

- **构建发布包**（在 `dist/` 生成 `.tar.gz`、`.zip`、源码包及 `SHA256SUMS.txt`，自动剔除游戏 DLL）：

  ```bash
  ./tools/package-release.sh
  ```

## 致谢与许可证

- 感谢 [GaiusCassiusLonginus/KSA-ZhHans](https://github.com/GaiusCassiusLonginus/KSA-ZhHans) 对 KSA 本地化提供器机制与 `FontManager._fontFiles` 问题的探索与开源参考。
- 本项目代码与文档采用 [MIT License](LICENSE.txt)。
- `NotoSansSC-Regular.ttf` 来自 Google Fonts Noto Sans SC，采用 [SIL Open Font License 1.1](FONT-LICENSE.txt)，详情见 [FONT-SOURCE.md](FONT-SOURCE.md)。
- 本项目不包含也不分发 KSA 游戏本体、游戏 DLL 或原始美术资源。

欢迎在提交译文或代码前阅读 [CONTRIBUTING.md](CONTRIBUTING.md)。
