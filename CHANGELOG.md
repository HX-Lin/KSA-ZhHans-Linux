# 变更记录

本项目采用语义化版本风格；预览 / 早期版本不保证直接兼容未来的 KSA 大版本更新。

## 0.6.4-linux.1 - 2026-12-04

- **彻底修复欢迎界面等弹窗停留在地球上方时“确定”按钮无法点击的 Bug**：
  - **定位真实根因**：`KSA.Program.OnFrameHoveredOrbiters` 在对 3D 天体（如 `Earth`）做射线悬停检测并调用 `KSA.CursorTarget.Resolve()` 时，未检查 `Popup.AnyOpen`、模态弹窗或 `ImGui.GetIO().WantCaptureMouse`（不同于 `PartPicking.OnDrawUi`），导致鼠标悬停在位于地球上方的欢迎弹窗“确定”按钮时，`CursorTarget.Current` 仍被设为 `Earth`，使 `KSA.IOrbiter.OnDrawUi`（位于 `KSA.Universe.OnDrawUi` 中）在弹窗之上绘制 `Earth\nDouble click to focus camera\nShift + Click to set/unset target` 工具提示并抢占悬停与点击。
  - **修复实现（`LocalizationLoader.cs`）**：新增 `KSA.CursorTarget.Resolve` 与 `KSA.Universe.OnDrawUi` 前置钩子，当存在打开的弹窗/模态框或 `ImGui.GetIO().WantCaptureMouse` 为 `true` 时抑制世界天体悬停目标解析并清空 `CursorTarget.Current`。
- **汉化天体/飞行器 3D 悬停提示**：
  - 在 `UiTranslator.ApplySuffix` 中支持同时翻译前缀主体词（如 `Earth` -> `地球`），并在 [ui-zh-CN.json](Languages/ui-zh-CN.json) 补充 `\nDouble click to focus camera\nShift + Click to set/unset target` -> `\n双击聚焦相机\nShift + 单击设置/取消目标`（总计 `3,073` 条规则）。

## 0.6.3-linux.1 - 2026-12-04

- **实现游戏内全部 `Core*` 标识 100% 全覆盖翻译（[ui-zh-CN.json](Languages/ui-zh-CN.json) 扩充至 3,072 条规则）**：
  - 扫描全部 `Content/Core/*.xml`，补全其余 **644 条** `Core*` 基础标识，涵盖 `CoreCommand*`、`CoreCoupling*`、`CoreElectrical*`、`CoreFairing*`、`CoreFuelTank*`、`CoreIVAProp*`、`CoreIVASpace*`、`CoreLanding*`、`CoreLaunchPad*`、`CoreLifeSupport*`、`CorePassage*`、`CorePropulsion*`、`CoreServiceModule*`、`CoreStructural*`、`CoreSurfaces*`、`CoreThermal*`、`CoreUtility*` 下的全部 `SubPart`、静态建筑/发射台（`CoreLaunchPadA_Prefab_LaunchPadA` 等）、IVA 座椅（`IVASeat`/`EVADoor`）及 `Core_Misc_ShrapnelA..D`。
- **增强 `UiTranslator` 编号实例、资源后缀与引擎树节点匹配（[UiTranslator.cs](src/KSA-ZhHans.Loader/UiTranslator.cs)）**：
  - 支持带尾部数字编号的 `SubPart.Key`（如 `CoreCommandA_Subpart_MediumCapsuleCrewDoorA1` -> `中型指令舱乘员舱门 A #1`）与 `_Model` / `_Anim` 后缀（`模型` / `动画`）。
  - 支持 `KSA.Vehicle` 引擎与推力器树形节点的 `"<InstanceId>: <DisplayName>/<TemplateId>"` 格式拆分翻译。

## 0.6.2-linux.1 - 2026-12-04

- **补全全部 274 个内置 `PartTemplate` 部件 ID 翻译（[ui-zh-CN.json](Languages/ui-zh-CN.json) 扩充至 2,428 条规则）**：
  - 完整覆盖 `Content/Core/*.xml` 中全部 **274 个**无 `DisplayName` 或使用原始 ID 展示的部件：`CoreFairing*`（37 个，整流罩/级间段/变径过渡段/鼻锥/固推前裙段）、`CorePropulsion*`（62 个，发动机/固体助推器/逃逸塔/各型喷口 RCS）、`CoreCommand*`（6 个，指令舱/着陆器/探测器核心）、`CoreCoupling*`（11 个，级间分离器/对接口）、`CoreElectrical*`（11 个，电池/太阳能板/燃料电池/照明灯）、`CoreFuelTank*`（38 个，液态/单组元/舱内/径向燃料箱）、`CoreStructural*`（79 个，结构面板/桁架/安装板/变径适配器/挂架）、`CoreThermal*`（9 个，隔热罩与整流壳）、`CoreUtility*`（7 个，降落伞/扶手/梯子）、`CoreLifeSupport*` / `CoreServiceModule*` / `CoreLanding*` / `CoreIVASpace*` 及 4 个杂项部件。
- **补全部件提示卡、`VehicleEditor`、`SequenceList` 与 `ConsumerRole`/`EngineCycle` 词条**：
  - 新增 `Power Generated`、`Battery Capacity`、`Power Used`、`Per Thruster`、`Role Affinity`、`Decoupler Force`、`├─ Thrust (SL)/(Vac)`、`├─ Isp (SL)/(Vac)`、`├─ Engine Cycle`、`├─ Propellant`、`Pressure-Fed`、`Gas Generator`、`BIN`、`Mixed`、`VTR-10`、`Interstage`、`Radial` 等 25 条精确词条及 `SEQUENCE `、`Grain shared with `、`< > or `、` to change variant`、` Tank Pressure`、` (grain cross-section: ` 等前缀/后缀/局部替换规则。
- **增强 `UiTranslator` 组合匹配与安全构建**：
  - 新增 `VehicleEditor.PartWindow.VariantLabelText` 格式（`"<PartId>  <N>/<M>"`）的部件变体名称拆分翻译支持，并在前缀匹配后优先尝试 `_exact`/`_exactIgnoreCase` 精确查找余下文本（如 `Grain shared with <PartId>`）。
  - 更新 [tools/build.sh](tools/build.sh) 使用临时文件原子替换（`mv -f`）部署 `KSA-ZhHans.Loader.dll` 与 `0Harmony.dll`，避免游戏运行中直接覆盖映射中的 DLL。

## 0.6.1-linux.1 - 2026-12-04

- **修复欢迎弹窗（`WelcomePopup`）“确定”按钮无法点击的 Bug**：
  - 排查确认在 `2560×1440` 分辨率与多视口开启（`AllowMultipleWindows=true`）下，`WelcomePopup` 底部的“确定”按钮（`1525..1577, 1141..1169`）落入后绘制的 `AutopilotSettings` `GaugeCanvas`（`1498..2534, 1094..1414`）矩形区域内，且 `ConsoleStyle.BeginModalCore` 未将模态窗口固定至主视口（`MainViewport`），导致右下角 HUD 仪表窗口拦截鼠标悬停与点击，而上方的“总是显示”复选框不受影响。
  - 在 `ImGuiPatches` 与 `LocalizationLoader` 中：为 `ImGui.BeginPopupModal` 注入主视口固定（`ImGui.SetNextWindowViewport(MainViewport.ID)`），并在 `KSA.Popup.AnyOpen` 为 `true` 时为 `KSA.GaugeCanvas.OnDrawUi` 的 `ImGui.Begin(title, ImGuiWindowFlags)` 临时附加 `ImGuiWindowFlags.NoMouseInputs`（通过 `Finalizer` 确保异常安全复位），同时在 `WelcomePopup.OnDrawUi` 首帧输出一次诊断日志以便验证。
- **补充 `ConfigOnStartPopup` 及全程序集有符号基元 `u8` 字面量翻译（[ui-zh-CN.json](Languages/ui-zh-CN.json) 扩充至 2,123 条规则）**：
  - 修复此前仅扫描无符号原始类型遗漏的 1–8 字节 C# `u8` 字符串（`Int64`/`Int32`/`Int16`/`SByte`），补全启动配置界面的 **`Vessels`（飞行器）**、**`Terrain`（地形）**、**`Shadows`（阴影）**、**`Casters`（投射源）**、**`Enabled`（已启用）**，以及 `Staging`、`Delta-V`、`Outward`、`Arm`、`Un-reef`、`Battery`、`Stored`、`Volume`、`Sunrise`、`Azimuth`、`Gravity`、`Density`、`Running` 等 70 条界面短标签。
- **全面将“Kitten Space Agency”汉化为“小猫航空局”**：
  - 更新欢迎弹窗正文与启动按钮（`启动小猫航空局`），并在 [ui-zh-CN.json](Languages/ui-zh-CN.json) 新增精确与 `replaces` 规则。
  - 新增 `Brutal.GlfwApi.GlfwWindow.set_Title` / `Glfw.CreateWindow` / 主窗口初始化钩子，将游戏窗口标题栏替换为`小猫航空局 (KSA)`，同时严格保持 `KSA.Constants.DocumentsFolderPath` 等文件系统路径不变。

## 0.6.0-linux.1 - 2026-12-04

- **全面覆盖飞行 HUD 仪表盘、全大写标题/导航栏/分类按钮与全部核心 XML 数据（[ui-zh-CN.json](Languages/ui-zh-CN.json) 扩充至 2,048 条规则）**：
  - **大小写不敏感精确回退（`UiTranslator.cs`）**：新增 `_exactIgnoreCase` 回退查找（含带冒号后缀），全面覆盖 KSA 经 `ToUpperInvariant()` 转换后送入 ImGui 的文本，包括 `Settings` 左侧导航栏（`DISPLAY`/`GRAPHICS`/`AUDIO`/`INTERFACE`/`CONTROLS`/`SIMULATION`/`CONSOLE`/`MODS`）、`ConsoleWidgets.RegionHeader` 区块标题、飞行器编辑器 16 个部件分类按钮（`FUEL TANKS`/`CAPSULES`/`ENGINES` 等）、天体窗口标题以及全大写属性名。
  - **飞行 HUD 仪表盘（`Gauges.xml`）完整汉化**：确认 `Gauges.xml` 文本已由游戏通过 `GaugeCanvas.DrawFittedText` -> ImGui 渲染，补全全部 **88 个**驾驶舱仪表按钮/短标签（`IGNITE`/`SHUTDN`/`THROTTLE`/`PROGDE`/`RETRO`/`START BURN IN` 等）及 **113 条**仪表盘提示与面板标题。
  - **天体与恒星面板（`KSA.Astronomical` / `Celestial` / `StellarBody`）**：补全 `SPHERE OF INFLUENCE`、`AXIAL TILT`、`HELIOSPHERE`、`CME RATE` 等全部字段。
  - **核心 XML 数据与 18 个二级调试/调校窗口**：补全 `Reactions.xml`、`GrainGeometries.xml`、`Materials.xml`、`Atmospheres.xml`、`ParachuteAssets.xml`、`LifeSupport.xml`、`GroundClutter/_Materials.xml`、`TestContent.xml`、游戏模式/飞行状态/特殊按键，以及 `EngineDesigner`、`ChuteTuningWindow`、`KittenTuningWindow`、`ProfilerWindow`、`MeshDeformationEditor`、`GaugeHierarchy`/`Inspector` 等界面主要词条。

## 0.5.0-linux.1 - 2026-11-30

- **彻底修复中文界面乱码与 `????` 缺失字形**：
  - **修复 Tooltip 与 `SmallFont` 乱码**：`KSA.FontManager.RegenerateFonts()` 会将 `_fontFiles[0]` 与目标字体位置对调并从下标加载 `SmallFont`（工具提示及 `TargetTrackWindow`/`GroundTrackWindow` 等小号文字）。`RegenerateFontsPrefix` 现将 `NotoSansSC-Regular.ttf` 固定置于 `_fontFiles[0]`，使小号字体与全部悬停提示原生加载中文字体；同时将 `FontManager.ConsoleFont` 与 `Program.ConsoleWindow.FontPtr` 一并指向 `NotoSansSC-Regular`。
  - **消除 `ImString.SharedStorage` 环形缓冲区覆写乱码**：`UiTranslator` 改用持久不可变以 `\0` 结尾的 UTF-8 `byte[]` 缓存构造 `ImString`（`ToSafeImString`），彻底杜绝在多字符串控件（`MenuItem`、`BeginCombo`、`InputTextWithHint`、`LabelText`）中覆盖共享环形缓冲区导致的乱码。
  - **补全希腊字母、制表符与原版符号字形**：`tools/build-font-subset.sh` 现同步收入 `replaces` 译文、希腊字母 / 制表符 / 符号区段以及原版 `JetBrainsMono-Regular.ttf` 与 `3270-Regular.ttf` 中受 `NotoSansSC` 支持的全部符号。
- **补全多行动态拼装语句与 XML 数据汉化（[ui-zh-CN.json](Languages/ui-zh-CN.json) 扩充至 1,592 条规则）**：
  - 新增 `replaces` 短语级局部替换引擎，覆盖 `ConfigOnStartPopup` 显存提示、`CrewPortraitPanel` 宇航服与辐射剂量多行提示、`LifeSupportWindow` / `LifeSupportForecast`、`SpaceWeatherWindow`、`KittenRosterWindow` 辐射提示、`VehicleEditor` 居住舱储物说明以及 `MissionPicker` 等动态拼接长句。
  - 新增 `Volatiles.xml`（43 条推进剂与挥发物说明）、`SolidPropellants.xml`（6 条固体推进剂说明）、`Destinations.xml` 以及剩余玩家可见 `u8` 词条（`Program`、`Vehicle`、`GameAudio`、`IOrbiter`、`kFS` IDE 等）。

## 0.4.0-linux.1 - 2026-11-30

- **覆盖所有未汉化文字来源（UTF-8 `u8` 字面量 + `EnumCollections` + 游戏数据名称 + 辅助字体别名）**：
  - 修复原版本未提取 C# UTF-8 `u8`（`<PrivateImplementationDetails>`）字面量以及 `ImGuiHelper.DrawMenuItem` 前导 `"   "` 空格导致顶部菜单栏等文本漏翻的问题：`UiTranslator` 现自动剥离并保留前导/尾随空格与尾随冒号（如 `"   Frame Statistics"` -> `"   帧率统计"`、`"Battery Capacity:"` -> `"电池容量："`），并扩展 [ui-zh-CN.json](Languages/ui-zh-CN.json) 至 **1,407 条**规则（1,317 条精确匹配 + 58 条前缀 + 32 条后缀）。
  - 完整补充 `KSA.Program` 顶部菜单栏（`File` / `Editor` / `Universe` / `View` / `Debug` / `Lighting` / `Gauge UI` / 统计面板）、`ConfigOnStartPopup`（选择星系、游戏模式、辐射、生命维持、纹理/阴影设置）、全部 110 项 `InputActions` 控制按键名称与画质/相机/单位下拉选项（`KSA.EnumCollections`），以及飞行器/部件右键菜单、降落伞/航电/太阳能板/固推/对接/生命维持/花名册/kFS IDE 等界面文本。
  - 同步在渲染层为官方 XML 数据（6 套星系名称、28 个部件名称、编辑器部件分类标签、太阳系主要天体及邻近恒星名称）提供无侵入中文翻译，仍不改动游戏 `Content/Core/` 或二进制文件。
  - 修复 `KSA.ConsoleStyle` 强制使用 `MilSpec33558` / `3270-Regular` 等辅助字体导致部分标签或导航栏无法显示汉字的问题：`RegenerateFontsPostfix` 现将 `MilSpec33558`、`3270-Regular` 与 `BrutalDefault` 别名为 `NotoSansSC-Regular` 并重置 `ConsoleStyle._fontCacheFrame`。
- 同步升级 `NotoSansSC-Regular.ttf` 字符子集与发布版本至 `0.4.0-linux.1`（注：`Gauges.xml` 仪表盘 16 字节着色的硬件像素字体标签暂保持原版英文）。

## 0.3.0-linux.1 - 2026-11-30

- **新增基于 `Lib.Harmony 2.4.3` 的全界面汉化（`Languages/ui-zh-CN.json`）**：
  - 通过 Harmony IL Transpiler 拦截 `Brutal.ImGuiApi.ImGui`、`ImDrawListExtensions.AddText`、`ImFontExtensions` 与 `KSA.StringTokenParser.Parse`，覆盖游戏内未接入 `KSA.LStrings` 的硬编码界面文本。
  - 新增汉化区域包括：初始星系/显存启动配置弹窗（`CONFIGURATION`、`Start KSA`、`Always Show`）、欢迎弹窗长文本（保留 `<Action:.../>` 键位提示）、暂停菜单（`PAUSED`、`RESUME`、`SETTINGS`、`QUIT` 等）、设置弹窗页脚与工具提示、星图控制、轨道转移规划器、飞行器编辑器、生命维持与小猫花名册、存档/布局窗口、太空天气与对接面板。
  - 控件文本自动保留 ImGui 原始 ID 后缀（`###OriginalId` / `##id`），确保窗口布局保存与按键状态完全不受影响。
- **实现首帧（Frame-0）中文字体激活**：
  - `StartupHook` 改为在主线程同步挂载 Harmony 钩子并由 `KSA.FontManager.RegenerateFonts()` 前置钩子注入 `NotoSansSC-Regular.ttf`，在星系选择 / 启动配置 / 欢迎弹窗第一帧即显示完整汉字且保持 `MainThreadId=1`。
- **补全 `LStrings` 钩子与构建工具**：
  - 挂载 `KSA.Languages.OnApplicationStart` 与 `KSA.ModLibrary.PrepareAll` 后置钩子，持续保持 389 条 `zh-CN.resx` 本地化提供器激活。
  - 更新 `tools/build-font-subset.sh` 与 `tools/validate-resx.py`，将 `Languages/ui-zh-CN.json` 纳入字体子集裁剪与 100% 字形覆盖校验（避免使用 `NotoSansSC` 缺失的 `U+2082` `₂`）。
  - 发布运行时归档与 `tools/install.sh` 现同步包含 `0Harmony.dll`（MIT License）与 `Languages/ui-zh-CN.json`。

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
