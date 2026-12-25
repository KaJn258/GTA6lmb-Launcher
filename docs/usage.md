# GTA6lmb启动器 v1.2.5.0

## v1.2.5.0 跨版本增量更新

本版重写在线更新系统：**任意受支持的历史版本都可一次直接升到最新版**，不需要依次安装历史补丁，也不会重新下载完整整合包。

- **完整文件清单**：远端 `updates/manifest.json` 用原有 RSA 私钥签名，描述最新版全部受管理文件（本版 1010 个）的路径、大小、SHA-256、内容资产名与字节偏移；`content-1.2.5.0.zip` 是 STORED 压缩包，每个文件占一段连续字节，因此可用一次 HTTPS Range 请求单独取一个文件。
- **只下变化的文件**：启动器以完整清单为目标状态、本地安装清单（`KaJn\update\installed.json`）为可信来源计算新增 / 替换 / 配置迁移 / 删除。内容相同的大文件一律跳过，支持有限并发、重试、断点续传、缓存复用、取消下载与磁盘空间检查，逐个校验 SHA-256。
- **用户数据保护**：`options.ini`、`bindings.ini`、`controls.ini`、`data\7952987A\settings.ini` 等按字段迁移，保留你的取值并补充新版默认键；存档、缓存、模组、路径、日志不会被删除。新版不再包含的旧文件只按可信本地清单清理，被你改动过的会保留并给出提示。
- **事务式安装与回滚**：下载与校验全部完成后写入 `KaJn\update\transaction.json`，启动独立的 `KaJn\bin\KaJn.Updater.exe` 私有副本（可替换启动器自身），等待明确 PID 退出、检查游戏与受影响进程、备份、替换、清理、重校验、原子写入新本地清单、再启动新版启动器做健康检查；失败自动回滚，异常退出后下次启动恢复。
- **全新界面**：「检查更新 → 跨版本增量更新」显示当前版本、最新版本、更新日志、新增 / 替换 / 删除数量、下载量、进度、速度、当前文件与阶段，提供「检查更新」「更新到最新版」「检查与修复」「取消下载」「查看更新日志」。
- **检查与修复**：只修复当前版本里缺失或损坏的受管理文件，不会悄悄改变所选版本，也不会重下完整整合包。
- 旧版签名补丁 feed（`updates/stable.json`）与「兼容层更新」保持独立，不受影响。

首次从旧版启动时，会用启动器内嵌的可信历史版本清单（`KaJn\source\history.tsv`）建立本地安装清单；只有路径与哈希都能匹配的文件才会被认作受管理文件，未知文件一律保留并记录到 `KaJn\update\migration.log`。更新事务、缓存与健康检查记录都位于 `KaJn\update`，备份位于 `KaJn\backups\update-*`。

## v1.2.4.7 更新

本版修复启动器里「画面暗角」「游戏全屏 / 显示模式」「影片与过场动画跳过」三个选项设置了却没有效果的问题：

- **显示模式 / 全屏**：LMB 0.7.0 起窗口模式保存在 `data\7952987A\menu_style.ini` 的 `display_mode`（`windowed` / `borderless`），`settings.ini` 里的旧 `borderless` 键已被引擎忽略（日志会报 `unknown key 'borderless', ignored`）。但上游 `bin\gamesettings.ps1` 的 `Get-LaunchDisplayMode` 仍优先读旧键，每次启动强制窗口化，并把 F10 / Alt+Enter 标成"固定"从而不再保存，所以每次都要手动切换。现在启动器直接读写 `menu_style.ini`，按 GUI 选择设置 `LARP_DISPLAY_MODE`，并在启动时清理 settings.ini 里的遗留键；「显示模式」支持跟随游戏菜单、无边框全屏、独占全屏、窗口化。
- **画面暗角**：此前 `options.ini` 里根本没有 `vignette` 行，脚本也只在 `off` 时设置 `LARP_VIGNETTE=0`、`on` 时不清理继承值。现在 GUI 选择会保存到 `options.ini`，启动时同时设置 `LARP_VIGNETTE`、`LARP_NO_VIGNETTE` 和 `LARP_HDR_VIGNETTE`，SDR 与 HDR 都生效。
- **影片与过场动画跳过**：原来 `movies = intro` 只跳过片头，剧情过场仍播放。现在四档语义明确：跳过全部影片与过场、只跳过首次播放、仅跳过片头、全部播放，启动时设置 `LARP_SKIP_BINK` 与 `LARP_SKIP_INTRO`。
- **可验证**：`launch.log` 会新增 `KaJn display:` / `KaJn vignette:` / `KaJn movies:` 三行；`play.log` 里不再有 `unknown key 'borderless'`，`Bink movies are skipped` 的模式会与 GUI 选择一致。

从 v1.2.4.6 升级到 v1.2.4.7 时，打开「检查更新 → 检查启动器 → 更新并重启」，也可以退出游戏和启动器后手动运行 GTA6lmb-1.2.4.7-patch.exe。升级保留存档、缓存、键位、模组、画质设置与游戏内 F10 的窗口模式选择；首次启动游戏时若发现 settings.ini 有遗留 `borderless` 行会自动清理。原文件及恢复说明保存在 KaJn\backups\upgrade-* 目录。

## v1.2.4.6 更新

本版修正「鼠标模拟右摇杆」在直连鼠标视角下的小游戏触发条件，行为对齐 VODKA 0.7.6：

- **直连视角下小游戏自动用鼠标控制右摇杆**：此前只靠「镜头请求空闲 250 毫秒」判断锁定镜头的小游戏，而接线、开锁、钓鱼、解密等小游戏仍会每帧调用镜头函数、只是通过 `LookInputBlock` 禁用镜头输入，因此不会触发。现在镜头钩子与 VODKA 一样读取 `LookInputBlock` 的锁定标志：同一帧所有镜头块都禁用镜头输入即判定为锁定，任一正常镜头立即解除。锁定期间不再向镜头注入鼠标，鼠标移动直接驱动 360° 右摇杆并保持角度；退出小游戏后自动恢复直连鼠标视角并回中。
- **摇杆模式切换重置**：武器轮盘、按住「鼠标模拟右摇杆」、锁定镜头小游戏三种 360° 摇杆模式互相切换时，右摇杆回到中心并丢弃切换当帧的移动，避免残留角度。
- 中文引擎已同步重编（`bin\larp-cn.exe`、`bin\larp-znver5-cn.exe`），改动写入 `KaJn\language\changes.zip`。
- 本版同时包含 v1.2.4.4 的驾驶氮气键位修复（左 Shift 触发 LS 氮气 / 鸣笛，N 为备用鸣笛键）和 v1.2.4.5 的鼠标模拟右摇杆（关闭直连视角后鼠标驱动右摇杆，新增「摇杆视角灵敏度」）。

从 v1.2.4.3 升级到 v1.2.4.6 时，打开「检查更新 → 检查启动器 → 更新并重启」。也可以退出游戏和启动器后手动运行 GTA6lmb-1.2.4.6-patch.exe。升级保留存档、缓存、键位、模组和画质设置，原有键位中若自定义过 `horn`，请在「键鼠与手柄」将该行改为 `Shift, N` 或重新应用对应预设。原文件及恢复说明保存在 KaJn\backups\upgrade-* 目录。

## v1.2.4.5 更新

本版从 VODKA 0.7.6 合并「鼠标模拟右摇杆」功能，并完善鼠标视角切换：

- **关闭「直连鼠标视角」后使用右摇杆转向**：在「键鼠与手柄」把 `直连鼠标视角`（NativeAim）设为关闭，启动器会设置 `LARP_MOUSE_CAMERA=stick`，鼠标移动通过右摇杆驱动镜头，而不是直接改写相机。算法对齐 VODKA 0.7.6：速度平滑、径向清除右摇杆死区，停止移动约 40 毫秒后回中。
- **360° 位置摇杆**：按住 `鼠标模拟右摇杆`（默认 Alt，VB 等预设中为 X）、打开武器/电台轮盘，或进入接线、开锁、钓鱼、劫车等锁定镜头的小游戏时，鼠标改为控制 360° 右摇杆位置：移动鼠标改变摇杆角度和幅度，停下后保持当前角度和幅度，退出该状态后自动回中。小游戏由镜头 `LookInputBlock` 锁定标志（及镜头空闲 250 毫秒兜底）自动识别；直连视角下自动生效。
- **独立灵敏度**：新增「摇杆视角灵敏度」（`StickLookSensitivity`，默认 0.135），控制关闭直连视角时的每像素右摇杆偏转和 360° 位置摇杆移动速度；原「鼠标灵敏度」继续控制直连镜头的 1:1 鼠标速度。
- 中文引擎同步更新（`bin\larp-cn.exe`、`bin\larp-znver5-cn.exe`），相关改动已写入 `KaJn\language\changes.zip`。

## v1.2.4.4 更新

本版修复驾驶时无法用键盘触发车辆氮气的问题，并调整驾驶键位：

- **左 Shift 在驾驶时触发氮气 / 鸣笛**：GTA 6 默认把左摇杆点击（L3 / LS）同时用于「鸣笛 / 氮气」——全油门且车辆装有氮气时按住触发氮气加速，其他情况鸣笛。此前启动器把驾驶时的 Shift / Ctrl 固定为车身侧倾轴，绑定在 LS 上的按键在车内不生效。现在 Frontier、Vodka、VB 三套预设均把驾驶动作 `horn` 设为 `Shift, N`：驾驶时按住左 Shift 即发送左摇杆点击（LS），步行时左 Shift 保持原键位（VB、Vodka 为冲刺，Frontier 为 LS）。
- **鸣笛备用键**：N 继续作为鸣笛键，不与其它键位冲突。游戏本身将鸣笛与氮气合并在同一 LS 输入上：装有氮气的车辆在全油门时按 Shift 或 N 都会触发氮气，非全油门或未装氮气时只鸣笛。
- 原有配置中若已自定义 `horn`，请在「键鼠与手柄」将该行改为 `Shift, N`，或重新应用对应键鼠预设。

## v1.2.4.3 更新

本版修复了在「LMB 原生」模式下选择 MVFG、FSR 或 DittoSR 帧生成器时仍被 Streamline 接管的问题。此前画质预设会保存 `streamline = on`，启动脚本因此强制设置 `LARP_FG_BACKEND=streamline`；Streamline 代理交换链随后运行 DLSS 帧生成，选择的其他帧生成器无法呈现。现在只要帧生成器是 FSR、MVFG、DittoSR 或 Skodar 且未启用 XeSS 帧生成，启动器会为该次运行固定原生后端，`streamline = on` 不再劫持这些生成器。日志可见 `KaJn frame generator: mvfg / backend=native` 与 `MVFG frame generation: context made`。

同时澄清旧代理 CUDA XeSS 的日志：旧代理保留 DLSS-G 的 NGX 接口，由代理截获后运行 XeSS 模型，因此 `play.log` 中的 `DLSS` / `NGX` 标签和游戏内菜单的 DLSS 显示属于正常现象；是否实际走 XeSS 应查看 `bin\dlssg_sm86\logs\dlssg_sm86.log` 中的 `xefg_engine`、`xefg_context` 记录。启动日志会直接提示这一点。启动器不提供 LMB 原生 Intel XeSS 帧生成（`xess_fg`）开关，需要 XeSS 插帧请继续使用旧代理 CUDA XeSS。

## v1.2.4.2 更新

本版将官方通用引擎与 Zen 5 引擎从 LMB 0.7.0-experimental 合并到上游最新的 **LMB 0.7.0-hotfix1**（`bin\larp.exe`、`bin\larp-znver5.exe`，SHA-256 与上游 drop-in 包一致）。上游 hotfix1 修复了菜单中帧生成暂停后可能无法恢复、16 GB 及以下显存在部分场景的显存膨胀与路面纹理颗粒/黑点、DLSS 光线重建在 16 GB 显卡上的闪烁或“脏脸”、手柄 `L3+R3` 第一人称默认占用、超宽屏和 1440p “匹配显示器”解析错误、沙地闪烁，以及设置热重载和错误报告导出问题。中文引擎目前仍由 0.7.0-experimental 源码编译（上游尚未公开 hotfix1 的源码提交），因此启动器继续保留 `LARP_MENU_FG_PAUSE=0`，待上游公开源码后再重编中文引擎。

本版修复了原生 DLSS 5 神经渲染启用后不生效的问题。旧版把 `nvngx_dlssnr.dll` 放到 `bin\dlssnr\<构建>`，但 NGX 核心实际只搜索它注册过的路径（Streamline 在引擎之前注册了 `bin\streamline` 和 `bin\dlss`），因此始终报告 `DLSSNR.Available=0` / `FeatureNotFound` 并放弃。现在启动器改为把模型放到 `bin\dlss\nvngx_dlssnr.dll`（与 `nvngx_dlssd.dll` 同目录），退出时自动还原回 `KaJn\zeXPro`。正常生效时游戏日志会出现 `NGX capability report available=Some(1)`、`feature created feature=18` 和 `first frame evaluated`。

本版仍使用 LMB 的中文桌面启动器配置体系以及 options.ini、settings.ini 和 env.ini。通用和 Zen 5 中文引擎补充了 F10、原生暂停菜单设置、成就、预热进度和异常提示等界面的中文。

## v1.2.4.1 更新

v1.2.4.1 增加了内置 VB 键位。升级后继续使用现有键位，新装默认使用 Frontier。要启用 VB，先退出游戏，打开「键鼠与手柄 → 键鼠预设 → VB」并确认。切换时会备份原配置、重置 F10 键位覆盖项，按键图标改为自动。切换后可继续自定义。

v1.2.4.6 的补丁（GTA6lmb-1.2.4.6-patch.exe）适用于 v1.2.4.3，相关修复已包含在本版完整安装包；v1.2.4.3 及更早版本请先按对应发布说明逐步升级，或使用完整安装包。

### 启动器在线升级（v1.2.5.0 起）

1. 在「检查更新 → 跨版本增量更新」点「检查更新」。启动时默认也会在后台比对完整文件清单，可以单独关闭；下载与安装始终需要你确认。
2. 确认版本与更新日志后点「更新到最新版」。程序先验证清单签名，再只下载有差异的文件，逐个校验 SHA-256；全部通过后写入更新事务，由独立更新程序备份、替换、清理并重启启动器做健康检查，失败自动回滚。请勿在升级期间打开游戏。
3. 界面会显示新增 / 替换 / 删除数量、下载量、进度、速度、当前文件与阶段；可随时「取消下载」，已校验的缓存会在重试时复用。
4. 主站连接失败时会尝试备用下载地址。也可从 https://github.com/a2754657068/GTA6lmb-Launcher/releases 查看发布内容。普通全新安装器只适用于空目录。「兼容层更新」只管理 LMB，两个更新入口相互独立。

v1.2.4.7 及更早版本的历史补丁仍可用于对应基线，但 v1.2.5.0 起不再需要按顺序安装补丁。

v1.2.5.0 已设为 GitHub Latest。仍在使用 v1.2.4.7 的启动器只读 `updates/stable.json`，不会自动发现本版；请按 [v1.2.5.0 发布操作说明](release-1.2.5.0.md) 的「从 v1.2.4.7 引导到 1.2.5.0」取得新版启动器，或直接使用完整安装包。全新安装无需先装旧版本。

## 原生 DLSS 5 神经渲染

1. 在「超分与帧生成」选择「LMB 原生」。旧代理、AMD 兼容模式或未识别到支持的 RTX 显卡时，神经渲染会暂停，已保存的参数保留。
2. 打开左侧「神经渲染」，确认模型文件就绪。默认关闭总开关，启用后重启游戏。自动模式为 RTX 50 系选择标准模型，RTX 20、30、40 系选择 FP16。使用 DLSS 超分或光线重建，其他超分选择仅在本次运行时调整。
3. 可分别调整强度、结构、色调、肤色、外观模型、网络预设和自动遮罩。点击「恢复默认参数」会保留总开关，其余八项恢复默认。模型文件就绪只表示找到文件，运行效果需结合游戏日志判断。

本版使用 LMB 原生 NGX 接口。启动器把选中的模型临时部署到 `bin\dlss\nvngx_dlssnr.dll`，退出后放回 `KaJn\zeXPro`。升级时备份并移除本包管理的 ReShade 和 zeXPro 插件，保留原有的两套 NVIDIA 运行库。KaJn\zeXPro 目录名用于兼容旧版文件布局。请勿将旧插件重新复制进 bin。外部自行安装的组件请通过原工具管理。

### 菜单帧生成与日志

由于中文引擎仍基于 0.7.0-experimental，启动器继续为本次游戏进程设置 LARP_MENU_FG_PAUSE=0（上游 hotfix1 官方引擎已不需要该设置，但保留不影响）。可以在 launch.log 搜索这个值。无需编辑 lmb.toml，此设置也不会打开原本已关闭的帧生成。

之前的日志若被驱动辅助进程占用，新一轮自动使用带运行编号的日志。「性能与诊断」会打开最新一份，无须删除旧日志。

### CUDA XeSS 流畅度

「超分与帧生成」里选择旧代理 CUDA XeSS，建议先用 2×。可选「XeSS 流畅优先」按显示器刷新率自动限帧，将每秒 40 个基础帧作为分配倍率的预算，必要时降倍率或暂停插帧。它不会把低于 40 FPS 的实际渲染性能强制提升到 40 FPS。关闭后恢复手动限帧设置。使用旧代理时会暂停原生神经渲染。

用配套中文引擎运行一段时间，正常退出后到「性能与诊断」查看上一次约 4 秒的采样。基础帧、生成帧与成功提交按秒统计，跳过、迟到和生成失败为该段累计。P95 表示约 95% 的提交间隔不超过该值，100 毫秒以上合并显示。提交成功无法证明每帧图像各不相同或显示器实际显示了每一帧。基础帧低或间隔波动大时，先降低插帧倍率和光追负载再比较。


KaJn · 基于 LMB v0.7.0-hotfix1（官方引擎）与 v0.7.0-experimental（中文引擎）的 Windows 中文图形启动器

## 启动与设置

完整安装包已包含适配后的 LMB 运行目录、启动脚本和中文引擎。仅手动组合时，请使用本发布包提供的运行目录；官方 0.7.0-hotfix1 原始发行包使用新的桌面启动器和 `lmb.toml`，不能只替换启动器就获得本版的中文引擎和传统配置支持。首次使用时在首页选择游戏目录。选项会自动保存，切换画质预设会备份原设置。键位输入后等待半秒或按回车。游戏运行期间请勿从外部修改同一份配置。

## 显示、兼容性与性能

首页按照独立显存和系统内存推荐画质。内存低于 16 GB 的设备首次使用会备份并应用超低画质。可在「显示与画面」调节摩尔纹抑制和树木防闪烁。开启树木防闪烁会锁定光追远景灯光、体积全分辨率、光追局部阴影和树木曲面细分；关闭后恢复开启前的数值。可在「性能与诊断」查看运行日志和着色器堆建议。

「光影与反射」包含 AMD 兼容模式、光追选项，以及 0.7 的「光追全局光照超高」「光线重建混合」「热浪扭曲效果」。兼容模式限制基础帧率及分辨率，暂停模组，允许单独选择 FSR 2×。要关闭光追，请选「光线追踪 → 关闭（实验）」。此功能依赖匹配的外置中文引擎，可能导致室内偏暗或阴影、反射缺失。修改后需重启游戏。处理器调度的「禁用低功耗核心」仅对支持的混合架构处理器有明显作用。

## 键位、模组和文件

在「键鼠与手柄」可切换 Frontier、Vodka 和 VB 三套预设，切换前备份当前键位和 F10 覆盖项。鼠标模拟右摇杆：关闭直连视角后鼠标移动即驱动右摇杆；按住鼠标模拟右摇杆键、打开武器/电台轮盘或进入锁定镜头的小游戏时切换为 360° 位置摇杆并保持角度。VB 采用 VIctory Bogdy 2.4 的布局，驾驶镜头自动回正，按键图标自动跟随设备，灵敏度为 0.135。W 前进，S 刹车或倒车，空格手刹，H 车灯。驾驶时按住左 Shift 触发氮气 / 鸣笛（LS：全油门且车辆装有氮气时加速，否则鸣笛），N 也可鸣笛；步行时左 Shift 保持冲刺。飞行时 Q / E 偏航，Shift 压低机头，Ctrl 抬高机头，G 控制起落架。F 上下车，鼠标侧键 4 触发特殊能力，侧键 5 进入掩体。LMB 未提供与 VB 一一对应的冲刺连点、独立瞄准系数、G 快投、Alt 换肩和 Ctrl 潜水接口。

「键鼠与手柄」可调整车辆油门和刹车，并在「氮气 / 鸣笛 · LS」行修改驾驶时触发 LS 的按键（默认 `Shift, N`）。「直连鼠标视角」开启时为原生 1:1 鼠标镜头，关闭时为鼠标模拟右摇杆；「摇杆视角灵敏度」控制模拟右摇杆时的灵敏度。「额外内容」可管理已安装的模组，请仅加载可信文件。「存档与目录」可指定已有存档、着色器及管线缓存位置。更换目录前请备份重要存档。

## 更新

「兼容层更新」仍只查询 larp-more-better 的稳定版，不会用 v0.6.3 覆盖本实验版的 hotfix 引擎。「跨版本增量更新」负责启动器与完整安装目录的文件级升级，0.7.0 的后续修复请通过 GTA6lmb-Launcher 的发布页更新。若上游启动脚本或引擎发生变化，请先检查外置中文引擎及相关功能的兼容性。启动器源码版本见 GitHub 上的 GTA6lmb-Launcher 项目。

- **DLSS 5 神经渲染**：0.8.1 原生支持，模型在 `bin\dlss\nvngx_dlssnr.dll`；在「神经渲染」页开启 `dlss_nr` 并重启游戏，需要 DLSS 超分（选择其他超分时会自动改用 DLSS）。zeXPro 1.0.8 仅作旧引擎回退保留。
- **MFG Unlocker**：`bin\mfg\MFGUnlocker.dll` 已随包并在「超分与帧生成」页显示「已安装并校验」。
- **ViceWave 字幕**：`mods\ViceWave.dll` + `plugins\ViceWave\` 已内置并默认启用；在「额外内容」页的「ViceWave 罪城声浪 3.2.5 内置字幕」开关可切换（停用会把 DLL 改名为 `.off`）。进入可操作场景后等几秒、保持游戏窗口在前台，按 F1 打开设置面板，再按 F1 保存退出，F2 切换帮助。与 TrueKeys 同开时先看各自冲突提示；诊断日志位于 `%LOCALAPPDATA%\VWCoreProbe`。
- **DLSS 5 神经渲染画面错误**：0.8.1 的 DLSS5 NR 在调色前线性画面上运行且启动线程初始化会卡 Streamline，导致画面偏暗/颜色错误和 `dlss_nr + Streamline` 启动卡死；已合入上游 PR #444 + #639 并重编四套引擎。开启 `dlss_nr` 时画面应恢复正常亮度与色彩；若仍异常可先关闭 `dlss_nr` 对照。
- **残留 NGX Updater 清理**：每次点「开始游戏」前和游戏退出后，启动器会自动结束孤儿 `nvngx_update.exe`（NVIDIA DLSS/NGX 的更新器进程；父进程已退出或 PID 被复用）。若此前强杀过游戏，它们的残留可能占着驱动句柄导致再次启动卡住；现在会自动清掉，正常退出时也不影响其他程序。
- **RTX 50 启动加固**：RTX 50 系列上启动器固定使用原生 NGX 帧生成（`LARP_FG_BACKEND=ngx`），不会走本机会卡死的 Streamline 后端，并自动忽略 `MFG Unlocker = on`（RTX 50 原生已支持 3×–6×，无需解锁器）。所以 RTX 50 上「MFG Unlocker」保持自动即可；若误点「额外内容」的 OptiScaler「卸载」，同时又会回落到 Streamline 路径，此时重新点「安装到 bin 并启用」或在启动器保持默认即可。
- **启动兼容**：安装 OptiScaler 后启动器会自动设置 `LARP_FG_BACKEND=ngx`（原生 NGX 帧生成路径），避免 OptiScaler 代理与 LMB 0.8.1 的 Streamline 后端冲突导致游戏卡在启动、窗口不出现；卸载 OptiScaler 即恢复原后端。若更新启动器后仍卡住，先在「额外内容」卸载 OptiScaler（或把 `bin\dxgi.dll` 改名为 `.off`）恢复进游戏，并把 `logs\play.log` 尾部反馈给作者。
- **XeSS 帧生成（OptiScaler）**：在「额外内容 → XeSS 帧生成（OptiScaler）」点「安装到 bin 并启用」，会写入 `dxgi.dll`、`OptiScaler.ini`、`OptiScaler\`、`Licenses\`，自动停用旧 CUDA XeSS/DLSS 代理并切到 LMB 原生 + 帧生成器 `dlss`。游戏内「帧生成」保持开启（建议 4×）；进游戏按 **Insert** 呼出 OptiScaler 菜单，Frame Gen 页应显示 `ON 4x`（内置预设已填 `FGInput=upscaler`、`FGOutput=dlssg`、`FGNvngxReplacement=XeMFG XMX`）。「应用内置预设」可恢复 INI，「卸载」只删除与内置清单哈希一致的文件。
- **Beer RR + 帧生成闪烁修复**：0.8.1 引擎已合入上游 #452 / #826（`rrraw` stamp 回读环满后不再回退 RR/每帧重置历史）。此前 MVFG、CUDA XeSS 旧代理等任何帧生成路径与 `rr_raw=on` 同开时的画面/线条闪烁应消失；若仍遇到，可先关 `rr_raw` 对比并保留 `logs/play.log`。
## v1.3.1.0（Xbox 脉冲扳机震动内置）

- **Xbox 脉冲扳机震动**：位于「键鼠与手柄」页顶部，开关名为「Xbox 脉冲扳机震动」。默认启用（`mods\ImpulseTriggersVI.dll` + `mods\ImpulseTriggersVI.ini` 随包内置）；关闭会改名为 `mods\ImpulseTriggersVI.dll.off`，重启游戏生效，可随时打开。
  - 手柄与连接：支持带扳机马达的 Xbox One / Series 手柄；推荐 USB 直连或官方 Xbox 无线适配器（蓝牙通常不暴露脉冲扳机）；Xbox 360 无扳机马达不支持。需要 Windows `GameInputSvc` 服务运行；尽量关闭 Steam Input / DS4Windows / reWASD 等虚拟手柄软件。
  - 仅支持游戏构建 **1.0.2.1**；其他版本插件会自动保持被动（不 Hook、不写震动，原版震动不变）。
  - 调校与日志：`mods\ImpulseTriggersVI.ini` 保存后约 1 秒热重载（`master_gain`、`mix_mode=overlay/native/replace/off`、`slip_source=wheel/body`、`test_mode=1` 可做四马达自检）；日志在 `mods\ImpulseTriggersVI.log`。许可证与第三方声明在 `KaJn\licenses\impulsetriggersvi`。

## v1.3.0.0（LMB 0.8.1）与 TrueKeys
- **旧代理模式**：选择「CUDA XeSS · 旧代理」等旧帧生成代理时，启动器自动跳过旧 zeXPro 神经渲染；若看到「DLSS 5 需要『LMB 原生』」提示，更新启动器后不再出现（与 `dlss_nr` 无关）。

- **引擎与缓存**：本版整合包基于 LMB 0.8.1，官方与中文引擎分别为 0.8.1 官方二进制与同源码重编版。0.8.0 起着色器编译器更换，缓存纪元变为 `v080-a`，旧 0.7.x 缓存不能复用；首次启动游戏会重建一次缓存。可在「性能与诊断」预编译着色器（`larp.exe precompile --cache-dir <目录>`）。
- **Beer 原始反射**：`rr_raw` 已从旧 QoL 能力位改为 0.8.1 原生选项（光影与反射页），默认关闭；PS5 Pro / 高端电脑预设按上游默认开启，需要 DLSS 光线重建并重启生效。
- **0.8.1 新增选项**：`rain_fix`（自由模式降雨修复）、`ambient_lighting_quality`、`particle_lighting_quality`、`volumetrics_raymarch_quality` 等已加入目录；`rt_gi_ultra`、`aniso_16`、`launcher_heatwave`、`rr_rt_blend`、`rt_experimental` 等沿用 0.7 条目并匹配 0.8.1 新默认值。
- **TrueKeys**：在「额外内容 → TrueKeys 键位工具」点「安装到游戏目录」会把 `KaJn	ruekeys` 里的 TrueKeys 0.6.2 汉化版加载器写入游戏目录的 `amd_fidelityfx_loader_xbox.dll`（原文件保存为 `amd_fidelityfx_loader_xbox_original.dll`），并复制 `truekeys.ini` 与 `input_icons_truekeys.gfx`；点「打开键位界面」会以 `TRUEKEYS_BINDINGS_ONLY=1` 启动原生汉化界面，保存后下次启动游戏生效；「卸载」恢复原版加载器并把 `truekeys.ini` 改名为 `.disabled` 保留。LMB 0.8.1 检测到 TrueKeys 标记会自动让出内置键鼠，两者不要同时强制占用。
- **说明**：0.7 时期的 LarpSandwich QoL 额外开关（FOV/密度/滚轮缩放/鼠标平滑/混响/跳过回拷）未移植到 0.8.1 中文引擎，启动器会按 `KaJn\language\engine.ini` 能力位自动隐藏；`rr_raw` 例外，改由上游原生提供。游戏内叠加层的新 0.8.1 文案通过 `KaJn\language\zh-CN\panel.tsv` 在绘制时按英文原文匹配翻译，启动器会注入 `KAJN_LANG` 指向该目录。

## v1.3.2.0（预装 44 个模组，默认关闭）

「额外内容 → 已安装模组」现分为「随包预装模组」与「手动导入的模组」两部分：

- **预装列表**：来自 `tools\mod` 的 44 个 GTA6/Vodka/VISE 模组已整理进 `KaJn\mods-store\<id>\`，默认**全部关闭**，运行目录不产生任何文件。每条卡片显示版本、类型（原生 / VIper / 脚本或 VISE / 需安装脚本 / 工具）、文件数和说明。
- **开关行为**：打开开关时启动器校验 `files.tsv` 中的 SHA-256 并把文件复制到各自运行位置（`mods\`、`scripts\`、`bin\plugins`、`tools\` 等），写入状态到 `Mousse\preinstalled\<id>.txt`；关闭时只删除未被修改且内容仍与清单一致的文件，并清理空目录。若已有同名且内容不同的文件会拒绝启用；若启用后文件被改过，停用时会保留该文件并提示。被预装模组管理的文件不会再出现在手动导入列表里。
- **开源最新版**：已对照 GitHub 与 VIper 商店下载最新发行版：ViceNET 2.2.40、GPS HUD 1.6.0、KeepMyHUD 1.0.1、Pool+ 3.0.0、Palmshift 2.0.0、HelpMe 1.1.0、vise-skate 0.15.1、Home Sweet Home 0.4.1、Taxi Leonida 1.8.0、Vice Wars 1.1.0、StreetLaw 0.1.0、Leonida Voices 1.7.0、ViceGaragePics 0.3.2、Spotify Radio 0.3.4、Vault Sticky Bombs 2.5.0、Leonida Patrol 1.1.13、Frame Generation but Better 1.2.1、ViceJobs 0.7.4.2、iFruit Store 0.2.1、CopBlips 1.1.0、Map ESP 0.1.0、Safehouses 0.3.1、Leonida First Response 0.5.1、Dual Wield 0.2.11、Weather Fix 0.2.1、Hostage Shield 0.1.18、Dive & Shoot 0.1.21。
- **汉化**：Safehouses 0.3.1 与 LFR 0.5.1 的最新设置页面 `viper_safehouses.ui.html` / `viper_lfr.ui.html` 已补全中文翻译；Palmshift 2.0.0 脚本内嵌了 158 条简体中文语言包（`zh`）。Taxi Leonida、ViceJobs 上游自带简中；其余模组的菜单文字编译在 DLL 内或由插件绘制，无法在不重编上游的前提下安全汉化，已保留原文/说明文档。
- **运行时提示**：`native` 类写入 `mods\` 可由 LMB 原生加载器加载；`viper` 类需要 VIper 加载器，`vise` 类脚本需要 VISE / ViceHook 脚本运行时，`install` / `tool` 类含安装器或外部工具，启用后请阅读卡片说明或 `KaJn\mods-store\<id>\docs`。当前 LMB 运行目录未内置 VISE/VIper 运行时，脚本类模组可能需要另行安装对应运行时后才会生效。
- **更新（1.3.1.0 → 1.3.2.0）**：启动器 Smoke 测试增至 119 项（新增 7 项预装模组目录/部署/冲突/修改保护/列表去重测试），跨版本 54 项通过。运行目录新增 `KaJn\mods-store\`（234 MB），其余引擎与配置不变。

