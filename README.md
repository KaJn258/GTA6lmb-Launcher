# GTA6lmb 中文可视化启动器

**KaJn · v1.2.4.0 · Windows x64 · C# / WPF**

这是一个面向 [larp-more-better v0.7.0-experimental](https://github.com/larp-more-better/larp-more-better/releases/tag/v0.7.0-experimental) 的社区启动器。0.7.0-experimental 是上游预发布版；本版采用其引擎与运行库，并从同版本源码重新编译配套中文引擎，继续保留桌面中文界面、画质预设、键位、存档、缓存路径和模组管理。更改会自动保存。

[与原版 LMB 的区别、整合项目与作者鸣谢](docs/changes-and-credits.md)

![显示与画面页的离线预览](docs/preview.png)

## 下载与升级

[发布页](https://github.com/a2754657068/GTA6lmb-Launcher/releases/tag/v1.2.4.0) · [完整安装包](https://github.com/a2754657068/GTA6lmb-Launcher/releases/download/v1.2.4.0/GTA6lmb-1.2.4.0-setup.exe) · [1.2.3.4 升级补丁](https://github.com/a2754657068/GTA6lmb-Launcher/releases/download/v1.2.4.0/GTA6lmb-1.2.4.0-patch.exe)

- 已有启动器 v1.2.3.4 的用户可在「检查更新 → 检查启动器」点「更新并重启」。也可退出游戏与启动器后运行升级补丁。补丁会保留存档、键位、画质设置、模组和路径配置。
- 仍在使用 v1.2.3.3 时，请先运行 [v1.2.3.4 升级补丁](https://github.com/a2754657068/GTA6lmb-Launcher/releases/download/v1.2.3.4/GTA6lmb-1.2.3.4-patch.exe)，再按上一条升级。更早版本建议使用完整安装包，或按各版本发布说明逐步升级。
- 新装请把完整包安装到空目录。安装包不含游戏。主程序文件名保留 v1.2.3，以便继续使用原快捷方式；左下角显示 v1.2.4.0。

本次更新把兼容层从 LMB v0.6.3 升级到 v0.7.0-experimental：替换官方引擎、D3D12、FSR、Streamline 和 DLSS 运行库，并从 0.7.0 源码重新编译两套中文引擎。兼容层继续使用 0.7.0 源码附带的 Frontier 启动脚本和本启动器管理的传统配置文件（`options.ini`、`settings.ini`、`env.ini`），不启用上游新的桌面启动器和 `lmb.toml`。界面新增「光追全局光照超高」「光线重建混合」「热浪扭曲效果」以及处理器调度的「禁用低功耗核心」等 0.7 选项；原有关闭光追、纹理稳定、音频防护、FSR 3.1、XeSS 统计和树木防闪烁仍由中文引擎提供。

0.7.0-experimental 是预发布版，部分新增界面文本可能仍为英文；上游新的桌面启动器、其内置更新/存档导入和原生 DLSS 5 神经渲染设置面板未整合到本启动器，旧 zeXPro 方案继续作为可选组件保留。启动器的「兼容层更新」仍只跟踪上游稳定版，不会用 v0.6.3 覆盖此实验版。需要回退时请保留 v1.2.3.4 完整包。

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
| `artifacts/KaJn/preview/` | 13 个设置页面和着色器堆提示窗的 PNG 预览 |

只构建程序可省略两个参数。`-Test` 运行独立逻辑测试，`-Preview` 在本地生成界面预览。两者都无需安装游戏或 LMB。请使用独立的构建目录，避免把实际运行配置混入测试环境。

## 放入已有运行环境

1. 退出游戏与启动器，备份原入口及配置。完整安装包已包含适配后的兼容层核心、启动脚本、中文引擎和中文词典。需要手动组合时，请使用本发布包提供的运行目录；官方 v0.7.0-experimental 原始发行包使用新的桌面启动器和 `lmb.toml`，不能只替换本启动器后直接获得本版的中文引擎和传统配置支持。
2. 将 `src/link.ps1` 放到运行目录的 `KaJn/source/link.ps1`，用于关联已有存档或缓存目录。保留现有的使用说明，或复制生成的 `readme.md`。首页会自动识别可选的 `KaJn/coast.png`。
3. 在首页选取本地游戏目录，根据设备调整画质和键鼠设置。详见[使用说明](docs/usage.md)。

本仓库提供可视化启动器源码和启动器升级补丁。游戏、兼容层引擎、按键预设文件、第三方图标及插画、模组、驱动组件和整合安装器均需另备。使用本仓库构建的程序与原整合包在资源和预览处理上有差异。

| 功能 | 运行条件 |
| --- | --- |
| AMD 兼容模式、画质推荐和自动保存 | 正常的 LMB 运行目录与配置 |
| 单独关闭光追、动态纹理偏移 | 匹配的 KaJn 中文引擎和校验清单。实验性关闭光追可能造成光照、反射缺失 |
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
