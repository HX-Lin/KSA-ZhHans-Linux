# 变更记录

本项目采用语义化版本风格；预览 / 早期版本不保证直接兼容未来的 KSA 大版本更新。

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
