# GTA6lmb 启动器 v1.3.0.0 改动说明与项目鸣谢

**整合与维护 · KaJn　|　Windows x64　|　官方引擎基于 LMB v0.8.1　|　中文引擎基于 LMB v0.8.1 源码重编**

[上游 LMB v0.8.1](https://github.com/larp-more-better/larp-more-better/releases/tag/v0.8.1) · [启动器源码](https://github.com/KaJn258/GTA6lmb-Launcher)

## 0.15 v1.3.2.0：预装 44 个社区模组并在「已安装模组」中开关（默认全部关闭）

- **需求**：`tools\mod` 下的模组预先装进运行目录、默认关闭，并能在「额外内容 → 已安装模组」管理。
- **实现**：新增 `KaJn\mods-store\`（`catalog.tsv`、每个模组的 `files.tsv`/`payload/`/`docs/`）。`Library` 新增 `Bundled()`、`BundledOn()`、`SetBundled()`：启用时按清单 SHA-256 校验并写入目标位置（`mods\`、`scripts\`、`bin\plugins`、`tools\` 等），状态记于 `Mousse\preinstalled\<id>.txt`；停用仅删除未被修改、哈希一致的文件（多模组共用文件按引用保护）并清理空目录；同名冲突拒绝启用，修改过的文件停用后保留并提示；`List()` 自动排除已启用预装模组文件。`Actions.Mods` 在原「已安装模组」区块内显示 44 张预装卡片（版本、类型、文件数、说明、开关），手动导入区保留。
- **开源最新版**：逐项核对 GitHub 仓库与 VIper 官方商店（`store-v1.toml`），替换为最新发行版：ViceNET 2.2.40、GpsArrows 1.6.0、KeepMyHUD 1.0.1、Pool+ 3.0.0、Palmshift 2.0.0、HelpMe 1.1.0、vise-skate 0.15.1、Home Sweet Home 0.4.1、Taxi Leonida 1.8.0、Vice Wars 1.1.0、StreetLaw 0.1.0、Leonida Voices 1.7.0（NVIDIA 版）、ViceGaragePics 0.3.2、Spotify Radio 0.3.4、Vault Sticky Bombs 2.5.0、Leonida Patrol 1.1.13（社区续维护仓库）、Frame Generation but Better 1.2.1、ViceJobs 0.7.4.2、iFruit Store 0.2.1、CopBlips 1.1.0、Map ESP 0.1.0、Safehouses 0.3.1、Leonida First Response 0.5.1、Dual Wield 0.2.11、Weather Fix 0.2.1、Hostage Shield 0.1.18、Dive & Shoot 0.1.21；原 `tools\mod` 中 5 个空包（CopBlips / 更宽暂停地图 / 911 / StreetLaw / 配送图片）与 Leonida Patrol 均从开源仓库补齐。`更宽暂停地图` 上游无发行版，收录仓库最新快照作为工具包。其余无公开仓库或仓库已失效的模组保留随包版本（Street Scene 1.3.0 上游仓库 404）。
- **汉化**：Safehouses 0.3.1、LFR 0.5.1 从上游拉取最新 `*.ui.html` 并按原文补全简体中文（保留所有 id/键名与脚本逻辑）；Palmshift 2.0.0 在 `palmshift_rt.luau` 加入 158 条 `zh` 翻译表并把语言列表扩展为 7 项（自动/意/英/西/法/德/中）；Taxi Leonida 与 ViceJobs 自带 `zh-CN`。闭源插件或编译进 DLL 的菜单无法可靠改字，保留原文并在卡片说明。
- **验证**：启动器 recompile 通过；Smoke 119 项（新增 bundled catalog/default off/deploy/hide from list/disable cleanup/conflict refuse/modified keep）、跨版本 54 项通过；真实运行目录逐项启用/停用测试通过（测试用临时条目已清理）。

## 0.14 v1.3.1.0：DLSS 5 神经渲染画面变暗/错误修复（上游 PR #444 + #639）

- **现象**：用户截图显示游戏画面整体极暗（仅 HUD 与场景轮廓微弱可见），此时 `dlss_nr = on`（model b / intensity 0.15 / standard）在第一帧 `DLSS 5 neural rendering: first frame evaluated` 后立即出现；无论是否安装 OptiScaler 均出现（23:54 带 OptiScaler 与 23:56 无 OptiScaler 两次运行日志一致，并伴随首帧附近的 `queues: a wait for a memory value was not met at a present` 警告），因此不是 OptiScaler 引起。
- **上游根因**（PR #444）：`0.8.1` 里 DLSS 5 NR 在 FidelityFX 超分回调（色调映射/曝光之前的 scene-linear AP1 R16G16B16A16_FLOAT）上执行，而 DLSS 5 需要显示就绪的 sRGB 画面 → 高光被裁、颜色反转/偏暗，且模型看不到游戏最终调色；同时 `nr::ngx_dir()` 在 Streamline 启动线程调用 `probed_builds()` 会经由 `host::host()` 提前创建设备并卡死 `slInit`（PR #639 / issue #591，“dlss_nr=true + Streamline 挂在 slInit”——也解释了此前 23:13/23:16/23:40 的 Streamline 卡死，并不只是 OptiScaler/解锁器）。
- **合入**（上游标签 base `eb5ba056`，对 merged 与 official-patched 树均 `git apply --check` 通过）：
  - #444：新增 `crates/larp-gpu/src/nrpresent.rs` + `nrpresent.hlsl`、`barriers::around_uav`、`resource.rs` 相关、`lib.rs` 注册；`host.rs` 在 `present_plain` 呈现完成后对最终 HDR10/SDR 画面运行 NR（帧生成/后缓冲拷贝之前）；`dlss.rs` / `dlssfg.rs` 停止在超分回调里喂 NR；`nr.rs` 调整；
  - #639（已含在 #444 中）：`nr.rs` 的 `probed_builds` 改用 `mfg::arch()` + `host::host_if_initialized()`，不在 Streamline 启动线程创建设备。
- **重编**：官方与中文各两套引擎全部重编；安装后更新 `KaJn/language/engine.ini`、`bin/BUILD.txt`、`bin/SHA256SUMS.txt` 哈希，`changes.zip` 收录新增/改动文件并 `rebuild.py --check` 通过。本机运行目录已再次从 `KaJn/optiscaler` 恢复 OptiScaler（94 文件，`dxgi.dll` `F34EBCF8…`，预设 ini）并清理 `bin/RTXMFG-*` 残留。
- **说明**：如果实测画面在 DLSS5 NR 修复后仍异常，可临时把 `dlss_nr` 关掉对照；`NAM`等无关。

## 0.13 v1.3.1.0：清理残留的 nvngx_update.exe（NGX Updater）进程

- **来源**：用户指出 VODKA 之前遇到过同样问题——游戏结束后残留 `nvngx_update.exe` 进程，部分进程持有句柄导致下一次无法启动。23:55 进程检查证实：`larp-znver5-cn.exe`（PID 6304）运行期间会派生约 25 个 `nvngx_update.exe`（DriverStore\nv_dispi.inf_amd64_…\nvngx_update.exe，`-api update -cmsid … -feature dlss/dlssg/dlssd/dlssnr -gpuarch 352`），父进程为游戏引擎；若游戏被强杀或退出异常，这些 updater 可成为孤儿进程。
- **修复**：新增 `src/NgxUpdater.cs`；`GameSession.Run` 在 `Core.Run` 启动前与游戏退出后（finally）调用 `NgxUpdater.Clean()`。只清理孤儿 updater：其 `ParentProcessId` 已不存在或父进程启动时间晚于子进程（PID 被复用）；父进程仍存活时不动，避免误杀其他正在运行的游戏/NVIDIA 组件。
- **说明**：这与前述 Streamline 初始化卡死（OptiScaler/MFG Unlocker 的 Hook 与 LMB 后端冲突）是两类独立问题；两者现在都已防护：RTX 50 强制 `ngx` 后端并忽略 MFG Unlocker，同时清理 NGX Updater 残留。
## 0.12 v1.3.1.0 热修二：再次启动卡死的根因与 RTX 50 加固（23:55）

- **现象**：首次（23:46:48–23:48:06）在修复后的启动器下成功进入游戏并跑通 `fg_state backend=ngx req_mult=4 eff_mult=4 status=ok`（OptiScaler XeMFG 帧生成正常）；随后退出游戏再点开始，第二次（23:48:43）进程 25804 卡住无窗口。
- **根因（两件事叠加）**：
  1. 首次游戏退出后（23:48:26）`bin\dxgi.dll` 与 `bin\OptiScaler\` 下与内置清单哈希一致的文件被「额外内容」页的**卸载**按钮删除（可能误触）：该实现只删哈希一致的文件，被游戏内保存改写过的 `OptiScaler.ini` 与日志保留下来，所以目录看起来还在；此时 `OptiScaler.Installed()` 变 false，启动器不再注入 `ngx`。
  2. 用户随后在启动器把帧生成改为 6×、`mfg_unlocker` 设为 auto→on（备份 23:48:35/36）。第二次启动 `MFG Unlocker 1.7.3` 被加载（`KaJn MFG 1.7.3: 1 / RTX 5070 Ti / 6x`），`launch.ps1` 自动选择 `LARP_FG_BACKEND=streamline`；本机 LMB 0.8.1 的 Streamline 初始化阶段（`slfg` 后 / MFG Unlocker 的 `slInit` 等 detour 安装后）再次卡死，日志停在 `SysDependency futex: installed`（RTXMFG 日志 heartbeat 一直 `route=pending`）。
- **加固**（`Config.Launch`）：识别 RTX 50（`\bRTX\s*50\d\d`）后，① 始终注入 `LARP_FG_BACKEND=ngx`（不再走会卡死的 Streamline 后端；RTX 50 原生 3×–6× MFG 足够，无需 MFG Unlocker）；② `KAJN_MFG=off`，忽略 `mfg_unlocker=on`，注入块不再加载 MFG Unlocker。OptiScaler 已安装时同样走 `ngx`。
- **本机运行目录恢复**：已结束卡死进程 25804；从 `KaJn\optiscaler` 按清单把 94 个文件重新装回 `bin`（`dxgi.dll` `F34EBCF8…`、`OptiScaler.ini` 还原内置预设，游戏内保存的语义相同 diff=0）；`options.ini` 的 `mfg_unlocker` 改回 `auto`（`streamline=on` 保留但被 `ngx` 覆盖）。
- **已删除/更新文件**：新 ZIP 与 Release 资产更新（见校验清单）；重编启动器 Smoke 112 + 跨版本 54 通过。

## 0.11 v1.3.1.0 热修：OptiScaler 与 Streamline 后端冲突导致打不开游戏

- **现象**：安装 OptiScaler 后（`bin\dxgi.dll`）启动游戏，`play.log` 停在 `larp_gpu::slfg: frame generation: Streamline backend asked for (LARP_FG_BACKEND=streamline)`，进程不再前进、主窗口不出现（23:13 / 23:16 / 23:40 三次运行一致；安装 OptiScaler 前 23:11 正常运行）。
- **原因**：OptiScaler 以 DXGI 代理注入并 Hook Streamline 的 `sl.interposer.dll`（其日志 `StreamlineHooks::hookInterposer Streamline version: 2.14.16`）；LMB 0.8.1 在 `options.ini` 的 `streamline = on`（PS5 Pro 预设）时走 `LARP_FG_BACKEND=streamline`，在设备创建阶段初始化 Streamline 卡死。OptiScaler 的帧生成替换面向 NGX/DLSSG 路径。
- **修复**：`Config.Launch` 在检测到 `OptiScaler.Installed()` 时向启动进程注入 `LARP_FG_BACKEND=ngx`（`launch.ps1` 的 `Set-FrameGenerationEnvironment` 会保留已设置的 `LARP_FG_BACKEND`），改走原生 NGX 帧生成，不再初始化会与 OptiScaler 冲突的 Streamline；未安装/卸载 OptiScaler 时不注入，行为保持不变。仅改启动器，无需改 `options.ini`，卸载 OptiScaler 即恢复原后端。
- **即时恢复**：若仍打不开，可在「额外内容」页点 OptiScaler「卸载」（或临时把 `bin\dxgi.dll` 改名为 `dxgi.dll.off`）先正常进游戏，再反馈日志。

## 0.10 v1.3.1.0 内置 ImpulseTriggersVI 0.3.0（Xbox 脉冲扳机震动）

- **新增内置模组**：来自官方 `ImpulseTriggersVI-v0.3.0.zip`，`mods\ImpulseTriggersVI.dll`（406,016 B，SHA-256 `28BA1069A10FF04E616456BDC8A97B00D193E5B91FF1F768436F72FC35403D4F`）与默认 `mods\ImpulseTriggersVI.ini`（909 B）随包启用；`LICENSE`、`THIRD_PARTY_NOTICES.md`、`README.md` 放于 `KaJn\licenses\impulsetriggersvi`。保留 larp 原版 `SDL_RumbleGamepad` 握把震动，并经 GameInput 叠加左右扳机马达（刹车/ABS、牵引力、漂移、换挡、撞击/落地；未就绪时保持被动安全回退）。
- **启动器**：「键鼠与手柄」页新增「Xbox 脉冲扳机震动」开关；`Library.ImpulseTriggersPresent/On/SetImpulseTriggers` 通过 `mods\ImpulseTriggersVI.dll` ↔ `.dll.off` 切换并校验哈希；`Library.Builtin` 纳入 `impulsetriggersvi.dll`，外部模组列表不重复显示。版本号升至 v1.3.1.0（`Config.Name`、窗口页脚、程序集版本、Runner 标识）。
- **限制**：仅支持游戏构建 1.0.2.1；需 Windows `GameInputSvc` 服务；Xbox One / Series 手柄 USB 或官方无线适配器（蓝牙通常不暴露扳机马达）；Steam Input / DS4Windows 等虚拟手柄软件可能抢占。日志 `mods\ImpulseTriggersVI.log`，配置 `mods\ImpulseTriggersVI.ini` 保存后约 1 秒热重载；无游戏内 HUD。GPL-3.0-or-later；第三方 MinHook（BSD-2-Clause）、gta6master（MIT）、DriveLab（MIT）声明随附。

## 0.9 v1.3.0.0 跟随 LMB 0.8.1（中文引擎重编 + TrueKeys + Beer RR）

- **旧代理模式启动弹窗修复**：`Neural.Configure` 在 `Config.Legacy(Mode)`（CUDA XeSS/旧代理）时不再因遗留 `zexpro_nr=auto` 抛出「DLSS 5 需要「LMB 原生」」，改为自动关闭旧 zeXPro 神经渲染继续启动；模式下拉切到旧代理时同步把 `zexpro_nr` 写回 `off`。该弹窗实际来自旧 zeXPro，与新 `dlss_nr` 无关。

- **基线升级**：上游 0.8.1 发布包（`bin/larp.exe`、`bin/larp-znver5.exe` 及运行库）替换 0.7.0-hotfix1；运行脚本、预设与 `options.ini`、`bindings.ini` 来自 0.8.1 源码 `packaging/frontier-launcher`。0.8.0 更换着色器编译器，缓存纪元为 `v080-a`，首次启动重建缓存。
- **中文引擎**：`changes.zip` 以 0.8.1 源码为基线重放补丁：`KAJN_LANG` 外置词典、`KAJN_RT_OFF` 关闭光追（含空 BVH 遍历与着色器缓存盐）、`KAJN_AUDIO_GUARD` 浮点缓冲软拐点限幅与渐入、`KAJN_FSR31` 优先 3.1、`KAJN_XESS_TRACK` 发送间隔统计、`KAJN_MOIRE` 自适应纹理偏移、`KAJN_TREES` / `KAJN_AMD_SAFE` 运行锁、`KAJN_DISPLAY` 等显示策略、`LookInputBlock` 镜头锁定小游戏右摇杆（移植 VODKA 0.7.6 思路）。中文界面词条并入 `locales/*.json`；叠加层新增 0.8.1 文案通过 `KaJn/language/zh-CN/panel.tsv` 绘制时匹配。
- **Beer RR（原始反射）**：0.8.1 上游已内置 `rr_raw`（Beer RR，`LARP_RR_RAW`），由 `launch.ps1` 按 `options.ini` 应用；启动器将其从旧 Sandwich 能力门控改为普通选项，默认关、预设按上游开启，并保留 `rr_rt_blend` 等开关。感谢 Beer、skodar 与上游团队。
- **局部阴影尝试与回退（已回退）**：曾把 `rt_local_shadows` 从防闪烁锁中移除并加入 VODKA Nexus R13 的两份局部阴影降噪着色器替换（`c07823591d4c66c0` / `b1eb5db361c10621`）。实机测试引擎接受了替换（日志 `shader replaced`），但出现画面与线条闪烁；同时 0.8.1 引擎默认把 `rt_local_shadows` 钳制在游戏原生级别（`settings ... held at the title's own: local lights cast blocky tiles above it`，需 `LARP_RT_LOCAL_SHADOWS_ABOVE_RETAIL=1` 才放开），高于原生的块状贴图问题并未被该替换解决。已从运行目录移除两份 DXIL（备份在 `tools/vodka-r13-localshadow-dxil-backup/`），并把 `rt_local_shadows` 恢复进防闪烁锁定列表。
- **DLSS 5 神经渲染（0.8.1 原生）**：0.8.1 上游 `crates/larp-gpu/src/nr.rs` 与 `launch.ps1` 已原生支持 `dlss_nr`（`LARP_DLSS_NR` 等），仅缺签名模型。按“原项目已有则用原项目”原则，本版不再强制 `LARP_DLSS_NR=0`，把用户提供的 `nvngx_dlssnr.dll`（266,424,944 B，SHA-256 `2BC19BC09A7B89DD44F73E2AC0108FCC586E2154BDD0830F242F4F040E28789F`）放入 `bin\dlss\nvngx_dlssnr.dll`，启动器恢复 9 项原生选项（`dlss_nr`、`dlss_nr_build`、`intensity/structure/tone/skin`、`model`、`network`、`automask`）；`Config.Runner` 仅在旧 zeXPro 回退启用时关闭原生，原生开启而超分不是 DLSS 时自动切到 DLSS。zeXPro 1.0.8 文件保留作回退，不再默认部署。
- **MFG Unlocker 1.7.3 补回**：`bin/mfg/MFGUnlocker.dll`（15,880,704 B，SHA-256 `AE31D1D40AD47C017E7A61C94B40EE828475EBC544BF4A84711C70B7FA46DB7C`，启动器 `Input.HasMfg()` 校验一致）此前组装时漏拷，已补入运行目录。
- **ViceWave 3.2.5 内置字幕**：从官方 `内置字幕-罪域声浪3.2.5（可在线更新版独立版）.zip`（管理器 SHA-256 `3278EF95…D6385`）按 856 项索引解压并逐项校验 SHA-256 通过；相对 3.2.2 仅 `mods/ViceWave.dll`（6AB55055…35B5，1,273,344 B）与 `plugins/ViceWave/program.json`（版本 3.2.5）更新，其余 854 个资源文件一致；预置为启用状态，启动器「额外内容」页可停用/重新启用（`.off` 切换并复校验新哈希）。3.2.5 更新：警情卡与警方对白可独立开关并分别调整透明度，修复关闭歌词后频谱预览残留。
- **XeSS 帧生成改为内置 OptiScaler v10.0.0-pre1（XeMFG XMX）**：来源为官方 `OptiScaler_v10.0.0-pre1_20261130_3323e847.7z` 加 `custom/XeMFG XMX`（`dlssg_to_xefg_intel_is_better.dll` + XeFG MFG 程序）与 `streamline` 目录；整理为 `KaJn/optiscaler` 组件（`OptiScaler.dll` → 安装为 `bin/dxgi.dll`，`OptiScaler.ini` 预置 `FGInput=upscaler`、`FGOutput=dlssg`、`FGNvngxReplacement=XeMFG XMX`、`[DLSSG] InterpolationCount=3` 即 4×；`Licenses/` 保留 DirectX/FidelityFX/XeSS 许可）。启动器「额外内容」新增「XeSS 帧生成（OptiScaler）」卡片：安装到 bin、应用内置预设、卸载（只删除与清单哈希一致的文件，保留用户改动与自定义文件）；安装自动停用旧 CUDA XeSS / DLSS 代理（`version.dll`，`Core.Proxy` 校验）并切回 LMB 原生、帧生成器设 `dlss`、帧变形关闭。清单自身 SHA-256 固定为 `53EA4F35…C323ED`。
- **引擎热修：Beer RR + 帧生成导致画面/线条闪烁（上游 PR #452 / #826）**：实机日志出现 `LARP_RR_RAW_RR_FAILED why="raw reflection stamp readback ring is full"`。上游根因：帧生成自行呈现时 `Host::present` 提前返回、`present_plain` 不执行，`rrraw::present` 从未被调用，8 个 stamp 回读槽在 8 次评估后耗尽，Ray Reconstruction 回退到 Super Resolution 且每次 miss 都重置历史（每帧闪烁）；#452 补回 `rrraw_present`，#826 取消满环/未命中时的失败与历史重置（`SceneOnly` 仍保留 GPU stamp 校验、`Beer::note_evaluation` 不再置 `reset_pending`）。两份补丁直接合入 0.8.1 源码（`host.rs`、`rrraw/distance.rs`、`rrraw/hit.rs`、`rrraw/state.rs`），并重编官方与中文各两套引擎；`changes.zip` 同步收录，`rebuild.py --check` 通过。
- **TrueKeys 0.6.2 汉化版**：随包放入 `KaJn/truekeys`（GPL-3.0-or-later，来源 FiveNine/truekeys 与上游汉化补丁），启动器提供安装到游戏目录、卸载与打开原生键位界面；LMB 0.8.1 检测到 TrueKeys 标记后自动让路。
- **兼容说明**：0.8.1 代码重构较大（设置界面合并到 `larp-ingame-ui`、原生设置注册表迁移到 `larp-settings-core`），旧 `KAJN_*` Sandwich 额外特性（FOV/密度/滚轮缩放/鼠标平滑/混响/跳过回拷）未在本版引擎实现，仍按 `engine.ini` 能力位隐藏；`rr_raw` 已改由上游原生支持。

# 历史版本：v1.2.5.0 改动说明与项目鸣谢

**整合与维护 · KaJn　|　Windows x64　|　官方引擎基于 LMB v0.7.0-hotfix1　|　中文引擎基于 LMB v0.7.0-experimental 源码**

[原版 LMB v0.7.0-hotfix1](https://github.com/larp-more-better/larp-more-better/releases/tag/v0.7.0-hotfix1) · [v0.7.0-experimental](https://github.com/larp-more-better/larp-more-better/releases/tag/v0.7.0-experimental) · [启动器源码](https://github.com/a2754657068/GTA6lmb-Launcher) · [本版下载](https://github.com/a2754657068/GTA6lmb-Launcher/releases/tag/v1.2.5.0)

对照[原版 LMB v0.6.3](https://github.com/larp-more-better/larp-more-better/releases/tag/v0.6.3)，本版包含两部分改动。上游将兼容层升级到 v0.7.0 系列（本版官方引擎合并到 v0.7.0-hotfix1，中文引擎源码为 v0.7.0-experimental），提供新的渲染、输入和菜单功能。KaJn 在此基础上维护中文引擎、可视化设置、兼容性选项和安装更新工具。**v1.2.5.0 是启动器版本，0.7.0-hotfix1 / 0.7.0-experimental 是兼容层版本。**

## 0.6 v1.2.5.0 跨版本增量更新系统

- **完整签名清单**：新增 `src/Manifest.cs` 与 `tools/build_manifest.py` / `tools/New-VersionManifest.ps1` / `tools/prepare_release.py`。清单描述最新版全部受管理文件（路径、大小、SHA-256、资产、偏移、策略），沿用原有 RSA 签名与固定公钥；`content-<version>.zip` 为 STORED 压缩包，使每个文件可用一次 HTTPS Range 请求取得。
- **目标状态差异**：`src/UpdatePlan.cs`、`src/LocalState.cs` 与内嵌 `src/history.tsv` 提供可信历史版本迁移、本地安装清单和完整目标状态差异计算；拒绝降级、重复/大小写冲突/越界/保留名/重解析点路径，删除只依据可信本地清单。
- **文件级下载**：`src/ResourceFetcher.cs` 实现有限并发、重试、断点续传 `.part`、SHA-256 校验、缓存复用、取消与磁盘空间检查；用户配置按 `config` 策略做字段级迁移。
- **事务式安装**：`src/UpdateTransaction.cs` 与自包含的 `updater/Updater.cs` 实现持久化事务、独立更新程序私有副本、等待明确 PID、受影响进程检查、备份、替换、清理、重校验、原子写清单、启动健康检查、失败回滚与崩溃恢复；`Program.cs` 处理 `--health` 与恢复入口。
- **界面与「检查与修复」**：`src/UpdateUi.cs` 接入「检查更新」页，显示版本、更新日志、差异统计、下载量与实时进度，提供检查 / 更新 / 修复 / 取消 / 查看日志；`Actions.cs`、`Advice.cs`、`Window.cs` 同步调整。
- **测试**：`tests/CrossVersionTests.cs`、`tests/HealthLauncher.cs` 与 `tests/fixtures/test-manifest.json` 覆盖签名、路径安全、历史清单、跨版本差异、修复、下载与缓存、事务、自更新、健康检查失败回滚、文件占用回滚、崩溃恢复、游戏运行阻止替换、更新程序自身升级等场景。

## 0.5 v1.2.4.7 暗角 / 显示模式 / 过场动画设置落地

- **窗口模式迁移**：0.7.0 引擎把 `display_mode` 持久化到 `data/7952987A/menu_style.ini`（`extra.rs` 读 `LARP_DISPLAY_MODE`，仅接受 `windowed` / `borderless`）。启动器新增 `Menu` Ini 句柄读写该文件；「窗口模式（传统）」不再写被引擎忽略的 `settings.ini::borderless`。
- **Runner 注入策略**：`Core.Runner()` 在 `Set-HdrEnvironment` 之前注入一段策略，读取 `menu_style.ini` 现有选择、按 GUI 的 `display_mode` 决定 `LARP_DISPLAY_MODE` 并回写菜单文件、删除 `settings.ini` 遗留 `borderless` 行、显式设置 `LARP_VIGNETTE` / `LARP_NO_VIGNETTE` / `LARP_HDR_VIGNETTE` 与 `LARP_SKIP_BINK` / `LARP_SKIP_INTRO`，并打印三行 `KaJn display/vignette/movies` 日志。
- **选项语义**：`options.tsv` 明确「显示模式」「窗口模式（传统）」「画面暗角」「启动影片」标签与说明；`Window.cs` 显示映射、`Advice.cs` 页面提示同步修正。
- **不覆盖个人配置**：升级补丁把 `options.ini`、`data/7952987A/settings.ini`、`bindings.ini` 列为个人文件，仅用于发布包组装时复用压缩字节，应用时从载荷移除；`Personalize()` 依据本地清单保留其余文件哈希。

## 0.4 v1.2.4.6 直连视角下小游戏鼠标→右摇杆（对齐 VODKA 0.7.6）

- **LookInputBlock 锁定检测**：移植 VODKA `mouselook.rs` 的 `block_look_locked` 与 `TickLock`。`look_pull` 返回后读取 `[block+0x34c]` 计数与 `+0x20/+0x24`、`+0x30/+0x34` 缩放对；同一引擎帧内所有镜头块都禁用镜头输入时判定为锁定，任一正常镜头立即解除。锁定期间不向该块注入鼠标并清空累积移动。
- **直连视角自动切右摇杆**：`camera_locked_for_minigame()` 在 `LookInputBlock` 锁定时立即返回真（保留镜头空闲 250 ms 兜底），因此即使 `NativeAim = on`，接线、开锁、钓鱼、解密等锁定镜头小游戏也会自动把鼠标转为 360° 位置右摇杆，停下保持角度，退出恢复直连视角并回中。
- **摇杆模式切换重置**：`pos_mode` 区分武器/电台轮盘、按住 RightStickMouse、锁定镜头小游戏；模式切换时重置位置并丢弃当帧增量（对齐 VODKA `sample`）。
- 启动器「键鼠与手柄」直连鼠标视角/鼠标模拟右摇杆提示更新。

## 0.3 v1.2.4.5 鼠标模拟右摇杆（移植自 VODKA 0.7.6）

- **关闭直连鼠标视角后的右摇杆转向**：`NativeAim = off` 时启动器设置 `LARP_MOUSE_CAMERA=stick`，鼠标通过右摇杆驱动镜头；移植 VODKA `mnk.rs::update_look` 的速度平滑与径向死区清除（停止后回中），`Sensitivity` 独立为 `StickLookSensitivity`（默认 0.135）。
- **360° 位置摇杆**：按住 `right_stick_mouse`、打开武器/电台轮盘，或进入锁定镜头的小游戏（`look_pull` 250 ms 未请求且未暂停）时，鼠标控制 360° 右摇杆位置并保持角度/幅度（移植 VODKA `update_positional_stick`）；松开或退出后回中。直连视角下暂停镜头 hook，改由右摇杆接收。
- **镜头锁定检测与屏幕状态**：移植 VODKA `mouselook.rs` 的 `camera_locked_for_minigame()` 判定；右摇杆模式下仍保留经校验的屏幕基址用于轮盘/暂停/UI 探测。v1.2.4.6 起补充 VODKA 的 `LookInputBlock` 锁定标志检测，直连视角下的小游戏也能自动触发。
- 启动器「键鼠与手柄」新增「摇杆视角灵敏度」，并更新直连鼠标视角与鼠标模拟右摇杆提示。

## 0.2 v1.2.4.4 驾驶氮气 / 鸣笛键位修复

- **驾驶时左 Shift = 氮气 / 鸣笛（LS）**：游戏把左摇杆点击同时用于「鸣笛 / 氮气」，全油门且装有氮气时触发氮气加速，否则鸣笛。此前 LMB 驾驶模式把 Shift / Ctrl 固定为侧倾轴，绑定到 LS 的按键在车内失效。现在 Frontier、Vodka、VB 三套预设把 `horn` 设为 `Shift, N`，驾驶时按住左 Shift 即发送 LS；步行时左 Shift 保持原键位（VB、Vodka 为冲刺，Frontier 为 LS）。
- **鸣笛备用键**：N 继续作为鸣笛键且不与其它键位冲突。因游戏将鸣笛与氮气合并在同一 LS 输入，氮气车全油门时 Shift 与 N 都会触发氮气，其余情况为鸣笛。
- 启动器「键鼠与手柄」中该行改名为「氮气 / 鸣笛 · LS」并补充说明。

## 0.1 v1.2.4.3 帧生成修复

- **原生帧生成器不再被 Streamline 劫持**：在「LMB 原生」下选择 MVFG、FSR、DittoSR 或 Skodar 时，即使 `streamline = on`，启动器也会为该次运行设置 `LARP_FG_BACKEND=native`。此前 `LARP_FG_BACKEND=streamline` 会让 Streamline 代理交换链接管呈现并运行 DLSS 帧生成，MVFG 等生成器不会创建上下文。
- **旧代理 CUDA XeSS 日志说明**：旧代理必须保留 DLSS-G（NGX）接口，由 `bin\dlssg_sm86` 代理截获并执行 XeSS 模型，因此 `play.log` 中的 DLSS/NGX 标签属于正常现象；启动日志新增提示，代理自身日志 `bin\dlssg_sm86\logs\dlssg_sm86.log` 记录实际的 XeSS 模型上下文与评估次数。

## 0. v1.2.4.2 合并与修复

- **官方引擎合并 v0.7.0-hotfix1**：`bin/larp.exe`、`bin/larp-znver5.exe`、`BUILD.txt`、`version.json` 与上游 drop-in 包一致。修复菜单帧生成暂停后无法恢复、≤16 GB 显存膨胀与路面纹理颗粒/黑点、16 GB 显卡 DLSS 光线重建闪烁或“脏脸”、手柄第一人称默认占用、超宽屏/1440p 匹配显示器、沙地闪烁，以及设置热重载和错误报告导出问题。
- **中文引擎**：上游尚未公开 hotfix1 的引擎源码提交（发布 tag 仍指向旧提交），两套中文引擎继续由 v0.7.0-experimental 源码编译，哈希记录在 `KaJn/language/engine.ini`。因此 `LARP_MENU_FG_PAUSE=0` 兼容设置继续保留；待上游公开源码后再按同等流程重编中文引擎。
- **DLSS 5 神经渲染修复**：运行库原先部署到 `bin\dlssnr\<构建>`，但 NGX 核心只搜索其注册路径（Streamline 在引擎前注册了 `bin\streamline` 和 `bin\dlss`），导致能力查询恒为 `DLSSNR.Available=0` / `FeatureNotFound`。现改为部署到 `bin\dlss\nvngx_dlssnr.dll`，退出时还原到 `KaJn\zeXPro`，并兼容旧版残留位置迁移。

## 一、保留了哪些原版功能

游戏能够在 Windows 上运行，依靠的是 LMB 及上游社区完成的 Xbox Series 兼容层、D3D12 渲染、着色器转换、音频、输入和存储支持。原版已有简体中文资源、画质预设、HDR、DLSS、FSR、原生帧生成、F9 性能监控和 F10 菜单。0.7.0 系列包含原生画质设置面板、新的 F10 快捷面板、DLSS 光线重建闪烁修复、DLSS 5 神经渲染支持（上游原包需自备模型）等预发布功能；官方引擎在 v1.2.4.2 中进一步合并了 hotfix1 的多项修复。

本版保留了原版通用和 Zen 5 两套引擎，另外从 0.7.0 源码重新编译了两套中文适配引擎。启动器负责设置和组件管理，中文引擎还改动了游戏运行时的部分渲染、音频和统计逻辑。完整安装包不含游戏本体、个人存档或个人缓存。

## 二、从原版换过来，有哪些变化

| 功能 | 本版的改动 |
| --- | --- |
| 中文启动器 | 用中文桌面界面集中管理显示、HDR、超分、光影、纹理、键位等选项。可以按名称、说明和配置键搜索。修改后自动保存，内置使用说明。 |
| 游戏内中文 | 在上游语言资源基础上，补充 F10、Shift + F10、原生暂停菜单设置、成就、预热进度、异常提示和快捷键说明。驱动消息、日志及第三方界面可能保留英文。 |
| 画质推荐 | 提供六套预设。显存 16 GB 及以上推荐 PS5 Pro，12～15 GB 推荐 XSX，11 GB 及以下推荐 XSS。一般由玩家确认应用。系统内存低于 16 GB 时，首次检测会提示、备份并自动应用超低画质。 |
| 存档和缓存 | 存档、着色器缓存、管线缓存和日志可分别指定目录，直接读写已有文件。另有文件夹或 ZIP 存档导入，整组替换前先备份。更换显卡、驱动或引擎后，旧缓存可能需要重建。 |
| 键鼠驾驶 | 提供 Frontier、Vodka 和 VB 三套预设，默认选 Frontier。普通驾驶用 W 加速、S 刹车或倒车、A/D 转向、左键射击；驾驶时按住左 Shift 触发氮气 / 鸣笛（LS），N 为鸣笛备用键。同步写入基础键位和 F10 覆盖项，避免旧配置盖掉修改。独立键盘驾驶依赖 LMB 识别游戏版本 1.0.2.1。 |
| 模组和额外内容 | 集中管理 F5 Menyoo、F8 WorldSmith、离线图鉴和单机附加内容。支持 DLL、ASI、文件夹和 ZIP，7Z、RAR 取决于系统解压能力。新模组默认关闭，可按包切换，重名文件不直接覆盖。 |
| 启动、退出与诊断 | 启动两秒后按钮切换为「关闭游戏」。先请求本次启动的游戏正常退出，超时后可手动强制关闭。限制退出时等待日志的时长，旧日志被占用时另建文件。 |
| 安装和更新 | 提供一键安装包和升级补丁。启动器与 LMB 分开检查更新。启动器升级经确认后校验清单签名、文件大小和 SHA-256，备份后安装并重启。LMB 支持备用下载站、离线 ZIP、分卷导入和版本回退。 |

## 三、画面、显卡和声音具体改了什么

**摩尔纹与树木闪烁。** 针对路面、栅栏和衣物细纹，按实际渲染比例调整纹理采样层级。「加强」档还会临时关闭超分锐化，远景可能稍软。树木与贴图防闪烁开启时，会将「光追远景灯光」「体积全分辨率」「光追局部阴影」恢复默认并关闭「树木曲面细分」，这些选项在启动器中锁定；关闭开关会恢复开启前的取值。运行时仍会等待剔除和阴影管线就绪，并加强资源同步。首次进入新区域时可能多一些编译停顿。

**光追与 AMD 兼容模式。** 配套中文引擎增加关闭硬件光追的选项，AMD 也可使用。关掉后部分反射和间接光照会变化。AMD 兼容模式限制分辨率和基础帧率，暂停模组及部分异步队列。具备硬件光追能力的显卡可重新开启光追，使用额外的几何检查和分批处理，并同时选择 FSR 2× 帧生成。兼容模式会优先尝试 FSR 3.1，运行库不可用时回退。

**0.7.0 选项适配。** 将上游的光追全局光照超高、光线重建混合、热浪扭曲、三种窗口模式、锐化算法、HDR 亮度、处理器调度、手柄快捷键和性能监控纳入中文设置。神经渲染单独成页。

**爆音防护。** 增加音频解码预读和输出缓冲，对支持的空间音频格式过滤异常值、限制峰值，并在声音恢复时短暂渐入。加强档可能增加延迟，无法补回已经丢失的声音。

**NVIDIA 着色器堆。** 按实际运行的引擎检查驱动配置。显存不超过 8 GB 时建议 1024 MiB，更高时建议 2048 MiB。经用户授权才调整对应程序的配置。着色器堆与磁盘上的着色器缓存目录可以分别设置。

## 四、帧生成和神经渲染怎么选

| 方案 | 集成方式和使用限制 |
| --- | --- |
| LMB 原生 | 默认保留原生路径。RTX 20、30、40 系列选择原生 DLSS 多倍帧生成时，可自动加载 MFG Unlocker v1.7.3。实际可用倍率取决于显卡、驱动和运行库。 |
| CUDA XeSS 旧代理 | 可选择 2×、3×、4×，通过 DLSS 接口工作，与 XeSS 超分分开设置。切换到该模式会停用原生 MFG 解锁插件。「流畅优先」根据刷新率和基础帧预算降低倍率或暂停插帧。 |
| 原生 DLSS 5 神经渲染 | 通过上游 0.7 的 NGX 接口接入两套 NVIDIA 运行库。启动器把所选模型临时部署到 `bin\dlss\nvngx_dlssnr.dll`（NGX 实际搜索路径），退出后还原到 `KaJn\zeXPro`。支持自动选择精度，提供强度、结构、色调、肤色、风格、网络和自动遮罩设置。升级后默认关闭，旧版 ReShade 和 zeXPro 插件不再随包部署。 |

由于中文引擎仍基于 0.7.0-experimental，启动器继续给本次游戏进程设置 LARP_MENU_FG_PAUSE=0（上游 hotfix1 官方引擎已不需要该设置，但保留不影响）。可以在 launch.log 搜索这个值。无需编辑 lmb.toml，此设置也不会打开原本已关闭的帧生成。

针对「帧数高但不流畅」的反馈，中文引擎会分别记录 CUDA XeSS 的基础帧、生成帧、成功提交、跳过、迟到和提交间隔。退出后可在「性能与诊断」查看。**成功提交的帧数不能证明显示器实际显示了每一帧，也不能证明每帧画面都不同。**

## 五、哪些项目做了合并，哪些只借用了配置

- **源码改编。** 在 LMB v0.7.0-experimental 源码上重新制作中文适配引擎，保留光追关闭、纹理稳定、音频防护、FSR 3.1、XeSS 统计和树木防闪烁等改动，并基于 Mousse 的 `Library.cs` 调整模组管理与备份逻辑。启动器界面和更新流程由 KaJn 维护。官方通用与 Zen 5 引擎已在 v1.2.4.2 合并到上游 v0.7.0-hotfix1；中文引擎待上游公开 hotfix1 源码后重编。
- **随包组件。** 引入 VULauncher 的 `fg-switch`、MFG Unlocker、Menyoo DX12、WorldSmith 配置及两套 NVIDIA 神经渲染运行库，按需启用。
- **键位移植。** 将 Frontier、UltimateVodka 和 VIctory Bogdy 中可对应的驾驶、鼠标、手柄和飞行动作转换为 LMB 配置。部分特殊操作仍由 LMB 处理。没有合并 Frontier 的完整引擎，也没有合并 Vodka v0.7.7 的渲染或性能改动。v1.2.4.5 的鼠标模拟右摇杆（速度回中、360° 位置摇杆、小游戏镜头锁定检测）参考并移植自 [VODKA](https://github.com/skuza-oss/VODKA) 0.7.6（GPL-3.0-or-later），感谢 skuza 与上游贡献者。
- **单机附加内容。** 终极版、罪恶城内容包、GTA+ 单机权益和完整菜单分别调用 WorldSmith 本地配置，默认关闭。相关资源需在本地已有，开关不会更改在线账号权益。

### 如何核对改动

原版 `bin/larp.exe` 和 `bin/larp-znver5.exe` 与官方 0.7.0-hotfix1 发布的 SHA-256 相同，哈希同时记录在 `bin/BUILD.txt`。本整合包使用 0.7.0 源码附带的 `packaging/frontier-launcher` 启动脚本（`bin/launch.ps1` 等）配合 GTA6lmb 启动器，继续读取 `options.ini`、`settings.ini` 和 `env.ini`；上游新的桌面启动器、`lmb.toml` 和新存档导入界面没有并入本包。原版启动入口、键位和中文语言文件备份在 `KaJn/original`；根目录 `larp-launcher.exe` 仍是打开 GTA6lmb 启动器的转发入口。

新增中文引擎为 `bin/larp-cn.exe` 和 `bin/larp-znver5-cn.exe`，版本和哈希记录在 `KaJn/language/engine.ini`。在「检查更新」关闭「使用外部中文包」可切回官方引擎；版本或校验值不匹配时也会自动回到官方引擎。依赖中文引擎的画面、光追、音频和统计改动需要与 0.7.0-experimental 一起重新适配，不能把 v1.2.3.4 的中文引擎直接用于本版。

完整安装包的 `KaJn/source` 存放启动器源码，`KaJn/language` 存放 `v0.7.0-experimental-source.zip`、`changes.zip`、外置词典和 `rebuild.py`。旧的 `bin/dlss` 重复 DLL、`bin/D3D12/d3d12SDKLayers.dll` 以及 v0.6.3 根目录校验表已移除；本版校验表位于 `bin/SHA256SUMS.txt` 和 `KaJn/SHA256SUMS.txt`。公开的启动器源码仓库与完整安装包所含文件有所不同。

## 六、项目与作者鸣谢

感谢以下项目的作者、维护者、翻译者和测试者。表中按实际贡献列出来源，第三方组件和上游成果保留各自署名。

| 项目 | 作者与贡献 |
| --- | --- |
| [larp-more-better](https://github.com/larp-more-better/larp-more-better) v0.7.0-hotfix1 / v0.7.0-experimental | 感谢 LMB 团队及上游 Xbox Series 兼容层全体贡献者提供运行时、渲染、输入、音频和工具链。特别感谢上游列名的 moistman7 等社区修复贡献者。 |
| Mousse 汉化版 v0.6.2 | 感谢 Mousse 及维护者提供模组库源码、离线图鉴、插画、中文键位和 WorldSmith 配置，以及启动器界面设计参考。 |
| VIctory Bogdy 2.4（VB-6x-portable） | 感谢 VB 项目及键位方案贡献者。启动器按其 bindings.ini 转换了驾驶、飞行及鼠标侧键配置。 |
| VIctory Universal Launcher v1.1 | 感谢 VULauncher 作者和维护者提供旧代理切换脚本、配套组件及 CUDA XeSS 多倍帧生成方案。 |
| [dlssg_for_sm86](https://github.com/sdli1995/dlssg_for_sm86) 与 [dlssg_for_sm75](https://github.com/Coldwood1026/dlssg_for_sm75) | 感谢 sdli1995、Coldwood1026 及贡献者提供帧生成代理和 RTX 20 系列适配。 |
| [MFG Unlocker](https://github.com/dashdogy/MFG-Unlocker) | 感谢 Michael Robles（dashdogy）及贡献者提供多倍帧生成解锁和 XeSS 移植工作。 |
| [larp-frontier](https://github.com/cuddlyblanket/larp-frontier) v2026.12.16-exp1 | 感谢 cuddlyblanket 及贡献者提供键鼠方案，也感谢其键位文件注明的 Night6767 和 native-truekeys 项目。 |
| [Vodka](https://github.com/skuza-oss/vodka) 与 UltimateVodka 0.7.6 | 感谢 skuza-oss、Vodka 贡献者和 UltimateVodka 整理者提供另一套键鼠配置参考。 |
| [Menyoo DX12 v4.3.1](https://github.com/joeplenty/menyoo-dx12/releases/tag/v4.3.1) | 感谢 joeplenty、合作模式贡献者和中文译者。本版使用原包 `bins/both` 中的修改器与故事模式联机组合，沿用自带简体中文。 |
| [WorldSmith](https://git.gtahub.st/WorldSmith/WorldSmithTrainerVI) | **worldsmith by worldsmithh**。感谢全体贡献者，特别感谢 Cavs 的美术和测试、GCSC666 的简体中文和第一人称快捷键、sysrootix 与 KingAlcatraz 的翻译，以及 Z-ROX plus5 的手柄输入处理。 |
| [zeXPro](https://space.bilibili.com/1761239) | 感谢 zeXPro 提供早期版本的 DX12 部署方案和插件。本次保留原有 NVIDIA 运行库，已改为由 LMB 原生加载。 |
| [ReShade](https://github.com/crosire/reshade)、[RenoDX](https://github.com/clshortfuse/renodx)、[openNR](https://github.com/clshortfuse/openNR) 及 GITC Uplift | 感谢 Patrick Mours（crosire）、Carlos Lopez Jr.（ShortFuse）、GhostInTheCamera、Hussain Abdullah 及相关贡献者。也感谢 zeXPro 原工具列名的 Lecram 和汉化者 byDriver。 |

同时感谢 Microsoft、NVIDIA、AMD、Intel 及各开源依赖项目的开发者。各项目许可和详细署名请参阅完整安装包内的 `LICENSE`、`THIRD-PARTY.md`、`THIRD-PARTY.txt`、`THIRD-PARTY-launcher.txt`、`KaJn/Menyoo/LICENSE`、`KaJn/licenses/worldsmith/NOTICE.md` 和 `fg-switch/dlssg_sm86/THIRD_PARTY_NOTICES.txt`。

最后，感谢每一位提供显卡配置、日志、截图和复现步骤的群友。你们反馈的键位回退、白屏、退出卡住、AMD 爆音、贴图闪烁和帧生成流畅度问题，帮助我们确定了改进方向。

**中文适配、启动器开发、打包与维护 · KaJn**
