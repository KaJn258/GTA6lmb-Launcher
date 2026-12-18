# v1.2.5.0 变更文件清单（已提交并推送到 `origin/main`）

## 新增 · 核心模块

| 文件 | 说明 |
| --- | --- |
| `src/Manifest.cs` | 完整清单模型、RSA 签名验证、路径安全、远程源与资产 URL |
| `src/LocalState.cs` | 本地安装清单、可信历史迁移、用户数据保护路径 |
| `src/history.tsv` | 内嵌可信历史版本清单（1.2.4.0 / 1 / 2 / 3 / 6 / 7） |
| `src/UpdatePlan.cs` | 目标状态差异计算、修复模式、拒绝降级 |
| `src/ResourceFetcher.cs` | 文件级 Range 下载、断点续传、缓存、校验、取消、空间检查 |
| `src/UpdateTransaction.cs` | 持久化事务契约与独立更新程序启动 |
| `src/UpdateUi.cs` | 「检查更新」页、检查与修复、进度与取消 |
| `updater/Updater.cs` | 自包含独立更新程序（备份/应用/校验/回滚/恢复/健康检查） |

## 新增 · 工具链与测试

| 文件 | 说明 |
| --- | --- |
| `tools/build_manifest.py` | STORED 内容资产与完整清单 body 生成 |
| `tools/New-VersionManifest.ps1` | 用既有私钥容器签名清单 body |
| `tools/prepare_release.py` | 本地发布目录准备与一致性校验 |
| `tests/CrossVersionTests.cs` | 54 项跨版本测试 |
| `tests/HealthLauncher.cs` | 独立更新程序集成测试的启动器替身 |
| `tests/fixtures/test-manifest-body.json`、`tests/fixtures/test-manifest.json` | 签名测试清单 |

## 新增 · 文档与发布产物

| 文件 | 说明 |
| --- | --- |
| `docs/cross-version-update.md` | 架构与安全边界技术说明 |
| `docs/release-1.2.5.0.md` | 待授权发布步骤与已知限制 |
| `docs/test-report.md` | 测试报告与问题修复清单 |
| `docs/changed-files.md` | 本文件 |
| `release/1.2.5.0/*` | 内容资产、签名清单、版本信息、文件列表与两份校验和清单（仅本地，已由 `.gitignore` 的 `/release/` 排除入库） |
| `updates/manifest.json` | 已签名的完整清单，已推送到 `main` 的 feed 路径并生效 |

## 修改

| 文件 | 改动 |
| --- | --- |
| `src/Config.cs` | 版本号升至 1.2.5.0（`Core.Name` 与 Runner 日志头） |
| `src/Window.cs` | 程序集版本 1.2.5.0；导航提示点改用新更新计划；页脚版本 |
| `src/Entry.cs` | 程序集版本与标题 1.2.5.0 |
| `src/Program.cs` | `--health <id>` 健康检查确认与 `UpdateTransaction.Recover()` 恢复入口 |
| `src/Actions.cs` | 移除旧补丁式「启动器更新」区块，改接 `CrossVersionSection()`；残留引用改新计划 |
| `src/Advice.cs` | 启动时自动检查改为 `CheckCrossVersion(false)` |
| `build.ps1` | 新增核心模块编译、`UpdateUi.cs`、独立更新程序、健康检查替身与跨版本测试编译/运行 |
| `docs/usage.md` | 新增 v1.2.5.0 章节，更新在线升级步骤与「更新」说明 |
| `docs/changes-and-credits.md` | 版本抬头与「0.6 v1.2.5.0 跨版本增量更新系统」章节 |

## 生成的可执行产物（不入库）

`artifacts/GTA6lmb启动器v1.2.3.exe`（v1.2.5.0 程序集版本）、`artifacts/KaJn/bin/KaJn.Updater.exe`、
`artifacts/larp-launcher.exe`、`artifacts/HealthLauncher.exe`、`artifacts/LauncherTests.exe`、
`artifacts/UpdateTests.exe`、`artifacts/readme.md`、`artifacts/KaJn/preview/*.png`。

## 未改动

`updates/stable.json`（旧签名补丁 feed）、`.github/workflows/*`、运行目录 `G:\GTA6\lmb-1\lmb`、任何 GitHub Release / tag / Release 资产。
远程仓库 `main` 分支内容已按用户授权更新。
