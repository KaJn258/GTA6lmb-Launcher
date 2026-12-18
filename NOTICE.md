# 来源与修改说明

KaJn 维护的 GTA6lmb 可视化启动器 v1.2.4.2。项目附带 GNU General Public License 第 3 版全文。保留原始文件中已有的许可和署名。

- [larp-more-better](https://github.com/larp-more-better/larp-more-better) v0.7.0-hotfix1（官方通用与 Zen 5 引擎）及 v0.7.0-experimental（中文适配引擎源码）提供兼容层和选项定义。启动器通过配置和启动脚本与其交互。上游 Rust 工作区标明 GPL-3.0-or-later。
- 模组管理文件 `src/Library.cs` 基于 Mousse v0.6.2 随附的 `Mousse/source/Library.cs`。该发行版根目录附有 GPL v3。KaJn 对模组管理及备份逻辑进行了调整，保留了原命名空间。感谢 Mousse 的中文键位、模组管理和界面设计参考。
- `src/Heap.rs` 是 KaJn 对上游 NVIDIA 配置模块的辅助入口，按 GPL-3.0-or-later 提供。构建所需的上游模块来自使用者提供的 LMB 源码。
- 感谢 Frontier、Vodka、VIctory Bogdy（VB）、VULauncher、Menyoo 和 WorldSmith 项目。相应第三方程序、资源包、插画和游戏文件均未随源码发布。相关名称与商标归各自权利人所有。

源码发布版增加了独立构建、缺少背景图时的渐变背景、无运行环境时的界面预览和离线测试。完整安装包内的中文引擎基于 LMB v0.7.0-experimental（官方引擎已合并 v0.7.0-hotfix1；待上游公开 hotfix1 源码后再重编中文引擎）。配套源文件及构建脚本在 KaJn/language/changes.zip 和 rebuild.py，原始源码包已随完整安装包内附为 KaJn/language/v0.7.0-experimental-source.zip。
