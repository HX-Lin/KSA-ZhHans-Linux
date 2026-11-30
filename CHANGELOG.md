# 变更记录

本项目采用语义化版本风格；预览 / 早期版本不保证直接兼容未来的 KSA 大版本更新。

## 0.2.0-linux.2 - 2026-11-30

- 修复 `IsFontListedInCombo` 未调用 `KSA.ComboString.GetName()`/`GetKey()` 导致重复调用 `FontManager.RegisterFont` 的问题。
- 新增 `WaitForLiveFrames(5)`：等待主渲染循环实际推进至 `FrameNumber >= 5`（离开 `"Loading Complete"` 过渡界面）后再设置字体并触发 `ScheduleFontRebuild()`，并在 `logs/KSA-ZhHans.log` 中记录帧号与重建状态。

## 0.2.0-linux.1 - 2026-11-30

- 扩展翻译范围至 `KSA.dll` 内置全部 **389 条** `KSA.LStrings`（原 `en-US.resx` 仅导出 144 条，补全其余 245 条隐藏条目）：完整覆盖 **Settings（设置）窗口全部选项卡**、**航天器编辑器部件设置与撤销历史**、额外状态提示（`Alert*`）与飞行计算机提示（`FlightComputerTooltip*`）。
- 为加载器新增持久化日志文件 `~/Documents/My Games/Kitten Space Agency/logs/KSA-ZhHans.log`，方便在 Ahwoo 启动器下排查字体和语言加载状态。
- 更新 `tools/validate-resx.py` 以支持对照 `KSA.dll` 校验全部 389 条 `LStrings`，并同步重新生成覆盖全部译文字符的 `NotoSansSC-Regular.ttf`。

## 0.1.0-linux.2 - 2026-11-30

- 修复注入线程在 `KSA.Program..ctor` 之前访问 `KSA.Program` 导致 `KSA.Program.MainThreadId` 被设为后台线程 ID、游戏启动卡死在主线程无界面（100% CPU）的问题。
- 改由 `StartupHook.Initialize()` 记录真实主线程 ID，后台线程先等待 `FontManager._fontFiles` 与 `ModLibrary._manifestPrepared` 初始化完成再访问 `KSA.Program`。
- 移除进入主界面的 120 秒等待上限，停留在星系选择弹窗超过 2 分钟仍可正常激活中文字体。

## 0.1.0-linux.1 - 2026-11-30

- 面向 Linux 原生版 `KSA v2026.11.25.5949` 发布首个简体中文汉化 Mod。
- 完成官方 `Content/Core/Languages/en-US.resx` 中全部 144 条可本地化文本的简体中文翻译。
- 实现基于 `.NET 10 DOTNET_STARTUP_HOOKS` 的原生 Linux 加载器（无需 Windows 版 StarMap），并在 `StartupHook` 中加入主程序集检查，避免影响子进程。
- 读取 `manifest.toml` 中的 Mod 启用状态，自动注册 `LStrings` 简体中文提供器。
- 修复 `FontManager._fontFiles` 未包含 Mod 字体路径的问题，调度字体重建并在异常时安全回退至 `JetBrainsMono-Regular`。
- 将 Google Fonts `NotoSansSC[wght].ttf` 实例化为静态 400 字重 TrueType（`glyf`）字体并生成字符子集，兼容 `libimgui.so` 的 `stb_truetype` 光栅化器。
- 提供 `tools/build.sh`、`tools/build-font-subset.sh`、`tools/validate-resx.py`、`tools/install.sh`（支持 `--runtimeconfig` 适配 Ahwoo 启动器）、`tools/uninstall.sh`、`tools/package-release.sh` 与 `launch-ksa-zh.sh`。
