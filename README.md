# GTA6lmb 中文可视化启动器

**KaJn · v1.3.2.0 · Windows x64 · C# / WPF**

这是一个面向 [larp-more-better v0.8.1](https://github.com/larp-more-better/larp-more-better/releases/tag/v0.8.1) 的社区启动器。官方通用与 Zen 5 引擎来自上游 0.8.1；中文适配引擎由同一份 0.8.1 源码应用 KaJn 中文/兼容补丁后重新编译，继续保留桌面中文界面、画质预设、键位、存档、缓存路径、预编译和模组管理，并内置 TrueKeys 0.6.2 汉化版组件入口。更改会自动保存。

当前源码版本为 **v1.3.2.0（LMB 0.8.1 基线，本地构建）**。v1.2.5.0 的完整安装包与跨版本增量更新说明仍见 [发布操作说明](docs/release-1.2.5.0.md)；v1.3.0.0 运行目录由上游 `LarpMoreBetter-0.8.1.zip` 与 `packaging/frontier-launcher` 组装，并替换为本版启动器与中文引擎。

### v1.3.1.0 的改动（内置 Xbox 脉冲扳机震动）

- **ImpulseTriggersVI 0.3.0 直接内置**：`mods\ImpulseTriggersVI.dll`（SHA-256 `28BA1069…3D4F`）与默认 `mods\ImpulseTriggersVI.ini` 随包启用，许可与说明放在 `KaJn\licenses\impulsetriggersvi`（GPL-3.0-or-later，含 MinHook / gta6master / DriveLab 声明）。
- **DLSS 5 神经渲染画面错误修复（上游 PR #444 + #639）**：0.8.1 的 DLSS 5 NR 在色调映射前的线性/scRGB 画面回调上运行并会从 Streamline 启动线程初始化 host 设备，导致开 `dlss_nr` + Streamline 时卡 `slInit`，且 NR 输出偏暗/颜色错误；已合入 #444（把 NR 移到 present 阶段对完成后的 HDR10/SDR 画面执行，新增 `nrpresent.rs/hlsl`）与 #639（`probed_builds` 不再初始化 host），并重编四套引擎、更新 `engine.ini`。
- **NGX Updater 残留清理**：NVIDIA 的 `nvngx_update.exe` 由游戏进程经 NGX / Streamline / DLSS 启动，游戏异常退出或被强杀后可能残留并持有驱动/NGX 句柄，导致下一次启动卡在初始化（VODKA 同样遇到过）。启动器现在在每次启动前与游戏退出后清理孤儿 `nvngx_update.exe`（父进程已退出或 PID 被复用；不碰仍在运行的游戏所拥有的 updater），避免“能开一次、再开就打不开”。
- **RTX 50 防卡死加固**：RTX 50 系列上启动器始终注入 `LARP_FG_BACKEND=ngx`（原生 NGX 帧生成，原生支持 3×–6× MFG），并忽略 `mfg_unlocker = on`（通过 `KAJN_MFG=off` 阻止加载 MFG Unlocker）。此前若不装 OptiScaler 而开着「MFG Unlocker = on + streamline = on + 6×」，LMB 0.8.1 的 Streamline 初始化在本机会卡住启动。
- **兼容修复**：安装 OptiScaler 时启动器会强制 `LARP_FG_BACKEND=ngx`（LMB 原生 NGX 帧生成路径），避免 OptiScaler 的 DXGI 代理与 LMB 0.8.1 的 Streamline 后端（`LARP_FG_BACKEND=streamline`）在启动时冲突导致游戏卡在初始化、窗口打不开。
- **开关位置**：启动器「键鼠与手柄」页新增「**Xbox 脉冲扳机震动**」开关，启用/停用以 `mods\ImpulseTriggersVI.dll` ↔ `.dll.off` 重命名实现并校验哈希，重启游戏生效；`ImpulseTriggersVI.dll` 纳入内置模组，不出现在外部模组列表。
- **效果**：保留 larp 原版握把震动，通过 GameInput 叠加左右扳机马达：左扳机轻刹底震 + 15 Hz ABS 点刹，右扳机起步牵引力、漂移、升挡、引擎损伤，撞击/落地双扳机脉冲；真实车轮滑移读取失败自动回退车身速度算法。仅支持游戏 1.0.2.1；需 `GameInputSvc` 服务运行；推荐 USB 或官方 Xbox 无线适配器（蓝牙通常不暴露扳机马达）。日志 `mods\ImpulseTriggersVI.log`，配置 `mods\ImpulseTriggersVI.ini` 保存后约 1 秒热重载。
- 其余内容与 v1.3.0.0 相同（引擎 #452/#826 Beer RR + 帧生成闪烁修复、内置 OptiScaler v10.0.0-pre1 XeSS 帧生成、ViceWave 3.2.5、TrueKeys、原生 DLSS5、MFG Unlocker 等）。

### v1.3.0.0 的改动（跟随上游 LMB 0.8.1）

- **引擎升级到 0.8.1**：`bin/larp.exe`、`bin/larp-znver5.exe` 与上游 0.8.1 发布包一致；着色器缓存进入 `v080-a` 纪元，首次启动需一次性重建，0.7.x 缓存不可复用。
- **中文引擎由 v0.8.1 源码重编**：上游 0.8.1 已公开 GPL 源码，中文引擎不再停留在 0.7.0-experimental。补丁包含中文界面词条、`KAJN_RT_OFF` 关闭光追、`KAJN_AUDIO_GUARD` 音频防护、`KAJN_FSR31` 优先 FSR 3.1、`KAJN_XESS_TRACK` 统计、鼠标 LookInputBlock 小游戏右摇杆与 `KAJN_MOIRE` 自适应纹理稳定等；`KaJn/language/rebuild.py` 可按 `changes.zip` 从 `v0.8.1-source.zip` 一键重放并重编双架构引擎。
- **Beer 原始反射（Beer RR）**：`rr_raw` 为 0.8.1 原生选项，改为常规「光影与反射」选项（默认关，PS5 Pro / 高端电脑预设开启）；同时适配 `rr_rt_blend`、`dlss_preset`、`streamline`、`dlss_nr` 等 0.8.1 新默认值，并补充 `rain_fix`、`ambient_lighting_quality`、`particle_lighting_quality`、`volumetrics_raymarch_quality` 等新键。
- **ViceWave 3.2.5 字幕内置**：`mods/ViceWave.dll` 与 `plugins/ViceWave` 已随包内置（独立核心、简繁字幕库、显示组件），「额外内容」页提供开关（切换 `.off`），进游戏后 F1 打开设置面板、F2 帮助。上游 LMB 0.8.1 的 mods 加载器直接加载该 DLL。
- **DLSS 5 神经渲染改用 0.8.1 原生**：上游 0.8.1 已内置原生 NGX 神经渲染（`dlss_nr` / `LARP_DLSS_NR`），本包把随附的 `nvngx_dlssnr.dll` 放到 `bin/dlss/`，启动器恢复原生「神经渲染」选项（开关、构建、强度、结构、色调、肤色、模型、网络、自动遮罩），开启时自动把超分切到 DLSS；旧 zeXPro 1.0.8 仅作回退保留。
- **MFG Unlocker 1.7.3 内置**：`bin/mfg/MFGUnlocker.dll`（SHA-256 `AE31D1D4…DB7C`）随包，修复「文件缺失或校验失败」。
- **旧代理模式启动弹窗修复**：切到 CUDA XeSS / 旧 DLSS 代理模式（`Config.Legacy`）时自动跳过旧 zeXPro 神经渲染并把 `zexpro_nr` 置 `off`，不再弹出误导性的「DLSS 5 需要 LMB 原生」提示（该文案本指旧 zeXPro，与新 `dlss_nr` 无关）。
- **XeSS 帧生成改用内置 OptiScaler v10.0.0-pre1（XeMFG XMX）**：整套 OptiScaler 随包放在 `KaJn/optiscaler`（`OptiScaler.dll`、`OptiScaler.ini`、`OptiScaler/` 含 `custom/XeMFG XMX` 与 `streamline`、`Licenses/`，94 项文件有 SHA-256 清单）；「额外内容 → XeSS 帧生成（OptiScaler）」一键安装到 `bin`（`dxgi.dll` 代理 + `OptiScaler.ini` + `OptiScaler\` + `Licenses\`）、应用内置预设或卸载；安装时自动停用旧 CUDA XeSS / DLSS 代理并切回 LMB 原生、帧生成器设 `dlss`。内置预设：`FGInput=upscaler`、`FGOutput=dlssg`、`FGNvngxReplacement=XeMFG XMX`、`[DLSSG] InterpolationCount=3`（4×）。「超分与帧生成 → 帧生成实现」不再提供旧 CUDA XeSS 选项（旧代理仅保留兼容）。
- **引擎修复（上游 #452 / #826）**：`rr_raw`（Beer RR）与帧生成同开时，`Host::present` 提前返回导致 `rrraw::present` 不运行、stamp 回读环 8 帧后满（日志 `LARP_RR_RAW_RR_FAILED ... ring is full`），Ray Reconstruction 每帧回退并重置历史，造成画面/线条闪烁；已把这两份上游修复合入 0.8.1 源码并重编全部四套引擎（官方 `larp.exe`/`larp-znver5.exe` 与中文 `larp-cn.exe`/`larp-znver5-cn.exe`），`engine.ini` 同步新哈希。MVFG、DLSS/Streamline、CUDA XeSS 旧代理等任何帧生成路径下的 Beer RR 闪烁应一并消失。
- **TrueKeys 0.6.2 汉化版入口**：新增「额外内容 → TrueKeys 键位工具」，可一键安装到游戏目录（原 `amd_fidelityfx_loader_xbox.dll` 备份为 `_original`）、卸载恢复，以及按 `TRUEKEYS_BINDINGS_ONLY=1` 打开汉化原生键位界面；LMB 0.8.1 检测到 TrueKeys 标记会自动让出内置键鼠。
- **界面文案**：游戏内叠加层新增 0.8.1 文案的中文对照（`KaJn/language/zh-CN/panel.tsv`，绘制时按英文原文匹配翻译），旧版词条继续保留。

[与原版 LMB 的区别、整合项目与作者鸣谢](docs/changes-and-credits.md)

![键鼠与手柄页的离线预览](docs/preview.png)

## 下载与升级

[发布页（Latest）](https://github.com/a2754657068/GTA6lmb-Launcher/releases/latest) · [v1.2.5.0 完整安装包](https://github.com/a2754657068/GTA6lmb-Launcher/releases/download/v1.2.5.0/GTA6lmb-1.2.5.0-setup.exe) · [更新内容与校验值](https://github.com/a2754657068/GTA6lmb-Launcher/releases/tag/v1.2.5.0)

- **全新安装**：直接运行 `GTA6lmb-1.2.5.0-setup.exe`，安装到空目录；无需先装旧版本，安装包不含游戏。
- **已有安装（v1.2.5.0 或已支持完整清单的客户端）**：打开「检查更新 → 跨版本增量更新」，点击「检查」→「更新到最新版」，只下载与本地不同的文件；配置按字段迁移，存档与个人文件保留。
- **仍在使用 v1.2.4.7 的安装**：旧启动器只读取 `updates/stable.json`，不会自动发现 v1.2.5.0；可按 [发布操作说明](docs/release-1.2.5.0.md) 的引导原地升级，或直接安装完整安装包。
- **更早版本（v1.2.4.3 及更早）**：使用完整安装包，或按对应发布说明先升级到 v1.2.4.7。
- 主程序文件名继续保留 `GTA6lmb启动器v1.2.3.exe`，以便沿用快捷方式；左下角显示实际版本号 `v1.2.5.0`。

## v1.2.5.0 的改动

- **跨版本增量更新**：新增完整签名清单 `updates/manifest.json` 与 STORED 内容资产 `content-1.2.5.0.zip`；任意受支持的历史版本都可一次直接升到最新版，按文件 Range 只下载差异，支持断点续传、SHA-256 校验与缓存复用。
- **事务式安装与回滚**：独立更新程序 `KaJn\bin\KaJn.Updater.exe` 等待旧进程退出、备份、替换，并重启启动器做健康检查；失败自动回滚，异常退出后下次启动恢复。用户配置按字段迁移，存档、缓存、模组与路径保留。
- **新界面与检查修复**：「检查更新」页显示当前/最新版本、差异数量、下载量、进度、速度与阶段；支持取消下载和「检查与修复」。
- **发布资产**：本 Release 提供完整安装包 `GTA6lmb-1.2.5.0-setup.exe` 与在线更新内容资产 `content-1.2.5.0.zip`；旧版签名补丁 feed `updates/stable.json` 与兼容层更新保持独立。
- 本版同时包含 v1.2.4.7 的暗角/显示模式/过场动画修复，以及之前版本的键位、DLSS 5 和鼠标模拟右摇杆改动。已有 v1.2.4.7 安装的引导升级步骤见 [发布操作说明](docs/release-1.2.5.0.md)。

## v1.2.4.7 的改动

- 修复「画面暗角」「显示模式 / 全屏」「影片与过场动画跳过」三个选项长期不生效：0.7.0 引擎已把窗口模式迁到 `data/7952987A/menu_style.ini` 的 `display_mode`，上游启动脚本仍优先读 `settings.ini` 里被引擎忽略的旧 `borderless` 键，每次启动强制窗口化并锁住 F10 / Alt+Enter 的保存；`options.ini` 的 `vignette` 也从未被正确保存和落地。现在启动器直接读写 `menu_style.ini`，在点「开始游戏」时按 GUI 选择显式设置 `LARP_DISPLAY_MODE`、`LARP_VIGNETTE` / `LARP_NO_VIGNETTE` / `LARP_HDR_VIGNETTE`、`LARP_SKIP_BINK` / `LARP_SKIP_INTRO`，并清理遗留的 `borderless` 行。
- 「启动影片」各档语义明确：跳过全部影片与过场、只跳过首次播放、仅跳过片头、全部播放；「显示模式」新增跟随游戏菜单 / 无边框全屏 / 独占全屏 / 窗口化三态映射。
- 启动日志新增 `KaJn display:` / `KaJn vignette:` / `KaJn movies:` 三行，方便确认实际生效的环境变量。
- 升级补丁不覆盖个人键位、画质设置和 `menu_style.ini` 中的游戏内选择；完整安装包附带修正后的默认配置。

## v1.2.4.6 的改动

- 修正直连鼠标视角下「鼠标模拟右摇杆」的小游戏触发：钩子读取 `LookInputBlock` 锁定标志（VODKA 同款 `TickLock` 判定），接线、开锁、钓鱼、解密等禁用镜头输入的小游戏会自动用鼠标驱动 360° 右摇杆并保持角度，锁定期间不向相机注入鼠标；退出自动回中并恢复直连视角。
- 三种 360° 摇杆模式切换时重置位置，丢弃切换当帧的移动。

## v1.2.4.5 的改动

- 从 VODKA 0.7.6 移植「鼠标模拟右摇杆」：关闭「直连鼠标视角」后鼠标移动通过右摇杆转向；按住模拟右摇杆键、打开武器/电台轮盘或进入锁定镜头的小游戏时改为 360° 位置摇杆，停下保持角度、退出回中。
- 新增「摇杆视角灵敏度」（默认 0.135），与直连镜头的「鼠标灵敏度」分开调整。
- 中文引擎同步重编并更新 `KaJn/language/engine.ini` 与源码补丁。

## v1.2.4.4 的改动

- 驾驶时左 Shift 改为触发氮气 / 鸣笛（左摇杆点击 LS）：全油门且车辆装有氮气时按住左 Shift 加速，否则鸣笛；N 继续作为鸣笛备用键。
- 三套键鼠预设（Frontier、Vodka、VB）同步把驾驶动作 `horn` 设为 `Shift, N`；步行时左 Shift 保持原键位不变。

## v1.2.4.3 的改动

- 修复「LMB 原生」下选择 MVFG、FSR 或 DittoSR 帧生成器时仍被 Streamline 接管的问题：预设的 `streamline = on` 不再覆盖所选生成器，启动器在这些生成器下固定 `LARP_FG_BACKEND=native`。日志可见 `KaJn frame generator: mvfg / backend=native` 与 `MVFG frame generation: context made`。
- 旧代理 CUDA XeSS 继续通过 DLSS-G（NGX）接口截获并运行 XeSS 模型，`play.log` 中的 DLSS/NGX 标签属正常；`launch.log` 增加说明，实际模型记录在 `bin/dlssg_sm86/logs/dlssg_sm86.log`。

## v1.2.4.2 的改动

- 官方 `bin/larp.exe` 与 `bin/larp-znver5.exe` 合并到 LMB **v0.7.0-hotfix1**（与上游 drop-in 包 SHA-256 一致），修复菜单帧生成暂停后无法恢复、16 GB 及以下显存膨胀与路面纹理异常、DLSS 光线重建闪烁、手柄第一人称默认、超宽/1440p 匹配显示器、沙地闪烁、设置热重载与错误报告导出等问题。
- 中文引擎暂由 v0.7.0-experimental 源码编译，保留 `LARP_MENU_FG_PAUSE=0` 兼容设置；上游公开 hotfix1 源码后再重编。
- 修复原生 DLSS 5 神经渲染不生效：模型运行库部署位置由 `bin\dlssnr\<构建>` 改为 `bin\dlss\nvngx_dlssnr.dll`。NGX 核心只搜索注册过的路径（Streamline 注册了 `bin\streamline` 和 `bin\dlss`），旧位置会始终返回 `DLSSNR.Available=0` / `FeatureNotFound`。退出时仍会自动还原到 `KaJn\zeXPro`。

## v1.2.4.1 的改动

- 在「键鼠与手柄 → 键鼠预设」选择 **VB** 即可使用 VIctory Bogdy 2.4 布局。W 加速，S 刹车或倒车，空格手刹，F 上下车，鼠标侧键 4 触发特殊能力，侧键 5 进入掩体。
- 升级会保留已有键位。手动切换会备份并重置旧的 F10 覆盖项。VB 还会启用驾驶镜头自动回正、自动按键图标和 0.135 灵敏度。新装默认使用 Frontier。
- 沿用 v1.2.4.0 的 LMB 0.7.0 中文适配引擎。部分 VB 特有动作没有对应的独立接口，详见[使用说明](docs/usage.md)。

## v1.2.4.0 的改动

- 从 LMB v0.6.3 升级到 v0.7.0-experimental，同步 D3D12、FSR、Streamline 和 DLSS 运行库。通用和 Zen 5 中文引擎补充了 F10、暂停菜单设置、成就、预热进度和异常提示的中文。
- 保留关闭光追、摩尔纹抑制、音频防护、FSR 3.1、XeSS 统计和树木防闪烁。新增光追全局光照超高、光线重建混合、热浪扭曲及禁用低功耗核心等选项。
- 新增独立「神经渲染」页，通过 LMB 原生 NGX 接口管理 DLSS 5。复用两套 NVIDIA 运行库，移除旧版 ReShade 和 zeXPro 插件部署流程。
- 针对 LMB 0.7.0 在菜单中暂停帧生成后可能无法恢复的问题，启动器会给本次游戏进程设置 LARP_MENU_FG_PAUSE=0。可以在 launch.log 搜索这个值。无需编辑 lmb.toml，此设置也不会打开原本已关闭的帧生成。
- 新增显示模式、锐化算法、HDR 亮度、手柄快捷键和性能面板等选项。兼容层更新继续跟踪上游稳定版，启动器更新单独管理。

启动器使用签名清单和文件哈希检查升级包，升级前自动备份。源码自行编译的程序哈希不同，请自行重新构建。

## 快速构建

在安装了 .NET Framework 4.8 的 Windows x64 上，解压源码并在项目根目录运行 Windows PowerShell。桌面程序使用系统自带的 C# 编译器，无需下载 NuGet 包。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test -Preview
```

| 输出 | 用途 |
| --- | --- |
| `artifacts/GTA6lmb启动器v1.2.3.exe` | 主程序 |
| `artifacts/larp-launcher.exe` | 转发到主程序的可选入口 |
| `artifacts/readme.md` | 启动器内的使用说明 |
| `artifacts/KaJn/preview/` | 14 个页面和着色器堆提示窗的 PNG 预览 |

只构建程序可省略两个参数。`-Test` 运行独立逻辑测试，`-Preview` 在本地生成界面预览。两者都无需安装游戏或 LMB。请使用独立的构建目录，避免把实际运行配置混入测试环境。

## 放入已有运行环境

1. 退出游戏与启动器，备份原入口及配置。完整安装包已包含适配后的兼容层核心、启动脚本、中文引擎和中文词典。需要手动组合时，请使用本发布包提供的运行目录；官方 v0.7.0-experimental 原始发行包使用新的桌面启动器和 `lmb.toml`，不能只替换本启动器后直接获得本版的中文引擎和传统配置支持。
2. 将 `src/link.ps1` 放到运行目录的 `KaJn/source/link.ps1`，用于关联已有存档或缓存目录。保留现有的使用说明，或复制生成的 `readme.md`。首页会自动识别可选的 `KaJn/coast.png`。
3. 在首页选取本地游戏目录，根据设备调整画质和键鼠设置。详见[使用说明](docs/usage.md)。

本仓库提供可视化启动器源码和启动器升级补丁。游戏、兼容层引擎、Frontier 和 Vodka 外部预设、第三方图标及插画、模组、驱动组件和整合安装器均需另备。使用本仓库构建的程序与原整合包在资源和预览处理上有差异。

| 功能 | 运行条件 |
| --- | --- |
| AMD 兼容模式、画质推荐和自动保存 | 正常的 LMB 运行目录与配置 |
| 单独关闭光追、动态纹理偏移 | 匹配的 KaJn 中文引擎和校验清单。实验性关闭光追可能造成光照、反射缺失 |
| VB 键位预设 | 编译时嵌入 `src/VB.bindings`，无需额外部署 VB 程序 |
| Frontier 和 Vodka 键位预设 | 运行目录中的 `KaJn/input/` 配置 |
| Menyoo、WorldSmith、旧代理、MFG | 需要各自匹配的本地组件，按界面提示启用 |
| 着色器堆检测和调整 | 通过 SHA-256 校验的可选辅助程序，见下方说明 |

「兼容层更新」查询 LMB 上游版本。此仓库的 [Releases](https://github.com/a2754657068/GTA6lmb-Launcher/releases) 提供启动器升级补丁。

## 开发与测试

界面入口在 `src/Program.cs`、`Window.cs` 和 `Theme.xaml`。设置与启动脚本适配见 `Config.cs`，显卡策略见 `Graphics.cs` 和 `Advice.cs`。键位、模组、更新分别由 `Input.cs`、`Library.cs`、`Update.cs` 处理。选项与中文说明放在两个 TSV 文件中。

有完整 KaJn 开发环境时，可用 `.\tests\test.ps1 -Runtime <开发环境目录> -Package <上游通用版ZIP路径>` 进行额外集成测试。该脚本需要 `KaJn/original`、`KaJn/verification/release.json` 和完整扩展组件。它复制到临时目录并在启动游戏前截断脚本。测试会执行本地组件，请只使用可信副本。临时目录可能包含本机路径，请勿公开上传。

可选的 `python build-heap.py <LMB源码目录>` 需要 Python 3.10+、Rust、MSVC 和受信任的 v0.7.0-experimental 上游源码。它在临时副本中组合 `src/Heap.rs` 与上游 NVIDIA 配置模块。自行编译时先审查代码和生成物，再将 `src/Graphics.cs` 中的 `pinned` 更新为所审查文件的 SHA-256 并重编启动器。主程序不需要此工具即可编译。

## 许可

项目按 [GNU GPL v3](LICENSE) 发布。上游来源、修改范围和组件归属见 [NOTICE.md](NOTICE.md)。这是独立社区项目，与游戏发行商无隶属关系。

### v1.3.2.0 的改动（预装 44 个模组，默认关闭）

- 新增「额外内容 → 已安装模组 → 随包预装模组」：来自 `tools\mod` 的 44 个模组预装于 `KaJn\mods-store\`，默认全部关闭，打开开关才写入运行目录，关闭时移除未修改文件；`Library.Bundled/BundledOn/SetBundled` 负责哈希校验、冲突保护与状态记录。
- 已对照 GitHub / VIper 商店更新到最新开源版本（ViceNET 2.2.40、Palmshift 2.0.0、Leonida Voices 1.7.0、Home Sweet Home 0.4.1、Taxi Leonida 1.8.0、Spotify Radio 0.3.4、Vice Wars 1.1.0、vise-skate 0.15.1 等 27 项）；5 个原本的空包从开源仓库补齐。
- 内置界面汉化：Safehouses / LFR 最新 UI 页面全量中文；Palmshift 2.0.0 脚本加入 158 条简体中文词条。
- 版本号升至 v1.3.2.0；Smoke 119 + 跨版本 54 项通过。详见 `docs/usage.md` 的 v1.3.2.0 章节与 `docs/changes-and-credits.md`。

