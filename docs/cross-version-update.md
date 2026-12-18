# 跨版本增量更新系统（v1.2.5.0）技术说明

## 1. 目标与约束

任意受支持的历史版本可以**一次**更新到最新版：

- 不需要按 v1.2.4.0 → … → v1.2.5.0 依次安装历史补丁；
- 不需要重新下载完整整合包；
- 远程描述的是**最新版的完整受管理文件集合**，而不是相邻版本之间的增量包；
- 只有与本地实际状态有差异的文件才会被下载。

## 2. 组件

| 位置 | 职责 |
| --- | --- |
| `src/Manifest.cs` | 完整清单模型、签名验证、路径安全、远程源与资产 URL |
| `src/LocalState.cs` | 本地安装清单、内嵌可信历史清单、首次迁移、用户数据保护路径 |
| `src/UpdatePlan.cs` | 以远程清单为目标状态的差异计算与修复模式 |
| `src/ResourceFetcher.cs` | 文件级 HTTPS Range 下载、断点续传、缓存、校验、取消 |
| `src/UpdateTransaction.cs` | 启动器侧持久化事务与独立更新程序启动 |
| `updater/Updater.cs` | 自包含独立更新程序：备份、应用、校验、回滚、恢复、健康检查 |
| `src/UpdateUi.cs` | 「检查更新」页与检查与修复入口 |
| `tools/build_manifest.py` | 生成 STORED 内容资产、完整清单 body、校验和清单与文件列表 |
| `tools/New-VersionManifest.ps1` | 用原有私钥容器签名清单 body |
| `tools/prepare_release.py` | 本地发布目录准备与清单/资产一致性校验 |

## 3. 远程文件清单

`updates/manifest.json` 是 RSA 签名的信封：`{"body": base64, "signature": base64}`。签名机制与公钥沿用 `LauncherUpdate.cs` 中固定的 `PublicKey`，私钥容器 `KaJn.GTA6lmb.Release.v1` 不进入仓库。

`body` 为 UTF-8 JSON：

```json
{
  "schemaVersion": 1,
  "version": "1.2.5.0",
  "minimumUpdaterVersion": "1.2.4.7",
  "notes": "更新日志",
  "project": "a2754657068/GTA6lmb-Launcher",
  "files": [
    {"path":"bin/launch.ps1","size":123,"sha256":"…64 hex…",
     "asset":"content-1.2.5.0.zip","offset":12345,"policy":"managed"}
  ]
}
```

策略：`managed` 直接校验并替换；`config` 做字段级迁移；`protected` 永不写入。

验证会拒绝：无效签名、非本仓库项目、`schemaVersion` 不符、版本号不合法、更新程序最低版本高于当前版本、重复或大小写冲突的路径、绝对路径 / 遍历 / 保留名 / 空段 / 非法文件名、资产名不合法、负偏移或超大尺寸、总大小超限。

`content-<version>.zip` 是手工写出的 STORED zip：每个文件是一段连续字节，因此 `offset` + `size` 可以用一次 HTTPS `Range: bytes=offset-(offset+size-1)` 请求精确取得，不必解压、不必下载整包、也不需要中间发行版或第三方运行时。发布页下载与 `gh-proxy.com` 备用地址是仅有的两个资产来源。

## 4. 本地状态与历史版本兼容

`KaJn\update\installed.json` 记录 `{schemaVersion, version, files:[{path, sha256}]}`，是**唯一**用于决定「哪些文件属于安装、可以删除」的可信来源；目录扫描只用于发现未知文件并记录到 `KaJn\update\migration.log`，不会删除它们。

首次运行（无本地清单）时，`LocalState.Migrate()` 使用内嵌在启动器资源里的 `history.tsv`（v1.2.4.0 / 1 / 2 / 3 / 6 / 7 的完整文件哈希）选出不高于当前版本的最近可信版本：路径与哈希都匹配的文件才纳入受管理集合；被修改过的文件按**实际哈希**纳入，因而不会被当成新版默认文件；无法确认归属的文件一律保留。

`LocalState.Protected()` 保护 `options.ini`、`bindings.ini`、`controls.ini`、`env.ini`、`KaJn/paths.ini`、`game-dir.txt`，以及 `data/`、`cache/`、`logs/`、`mods/`、`saves/`、`KaJn/backups/`、`KaJn/update/` 等目录与日志/临时文件。**注意**：已签名的完整清单对受管理文件是权威的，保护规则只作用于本地独有路径；否则包内自带目录（如 `bin/menyooStuff/Cards/`）会被误判为用户数据而永远得不到更新。用户配置值通过 `config` 策略的字段级迁移保留。

## 5. 差异计算

`UpdatePlan.Build(remote, local, root, repairOnly)`：

1. 用 `Core.CompareVersion` 做数值分段比较，远程版本低于本地版本直接拒绝；`repairOnly` 要求版本完全相同。
2. 对远程清单每个文件，按本地文件是否存在与实际哈希决定 `Add` / `Replace` / `Migrate` / `Skip`；配置文件的可信状态来自本地清单而非磁盘字节。
3. 对**仅**存在于本地清单、且哈希未被用户修改的废弃文件生成 `Delete`；被修改的废弃文件保留并写入 `Warnings`。
4. 汇总 `DownloadBytes`、`TempBytes`、`BackupBytes`、`SkippedBytes` 与各类计数，供 UI 和空间检查使用。

## 6. 下载与校验

`ResourceFetcher` 以 4 路并发、最多 3 次重试下载到 `KaJn\update\tmp-<transactionId>\files`：

- 缓存按 SHA-256 命名，已校验资源直接复用，不重复请求；
- `.part` 支持断点续传，失败会删除分片并回退进度；
- 下载后同时校验长度与 SHA-256，全部通过才算 `Verified`；
- `CancellationToken` 可取消；`Space()` 检查目标磁盘剩余空间；
- 进度回调提供当前阶段、当前文件、字节数、速度与文件数，UI 实时显示。

## 7. 事务式安装与启动器自更新

事务状态：`Prepared → Downloading → Verified → BackingUp → Applying → Validating → AwaitingConfirmation → Completed`，异常时进入 `RollingBack → RolledBack` 或 `Failed`。

1. 启动器完成下载与校验后，`UpdateTransaction.Begin()` 写入事务 JSON 与清单副本，阻止并发事务。
2. `UpdateTransaction.Launch()` 把 `KaJn\bin\KaJn.Updater.exe` 复制到 `%TEMP%\KaJn-updater-<id>\` 私有副本并以 `--self --root … --pid <pid> --transaction <id>` 启动；私有副本使更新程序也能替换自己。
3. 独立更新程序重新用固定公钥校验磁盘上的清单，等待明确 PID 的启动器退出，检查游戏与受影响进程是否在跑（是则保留事务待恢复），然后备份、应用、清理空目录、按清单重校验、原子写入新的本地清单。
4. 以 `--health <id>` 启动新版启动器；新版在 `Program.Main` 写健康标记并确认事务。健康检查超时或任何异常都会触发回滚：恢复旧清单、删除新增文件、从备份还原替换/迁移/删除的文件，并重新启动旧版启动器。
5. 崩溃或断电后，`Program.Main` 的 `UpdateTransaction.Recover()` 用 `--self --recover` 启动私有副本，按事务阶段恢复或回滚；`AwaitingConfirmation` 阶段已写健康标记则确认，否则回滚。备份在确认前绝不清理。

## 8. 安全边界

- 签名验证与 SHA-256 内容校验分离：签名决定「清单来自发布者」，哈希决定「文件字节正确」；
- 所有下载强制 HTTPS，响应跳转后仍校验 scheme；
- 路径遍历、ZIP Slip（无解压）、绝对路径、驱动器、保留名、重解析点、大小写冲突、重复路径、任意删除均被拒绝；
- 更新程序自包含，不引用启动器程序集，可替换启动器与自身；
- 禁止降级、禁止并发事务、拒绝版本不兼容的清单；
- 只允许从可信本地安装清单产生删除项，用户文件保留并记录警告。

## 9. 界面与检查修复

`UpdateUi.cs` 在「检查更新」页展示当前版本、最新版本、更新日志、新增 / 替换 / 删除数量、下载量、实时进度（字节、速度、当前文件、阶段、文件数）、成功或失败信息，以及「检查更新」「更新到最新版」「检查与修复」「取消下载」「查看更新日志」「更新事务目录」。

「检查与修复」以 `repairOnly=true` 构建计划：只补回当前版本缺失或损坏的受管理文件，不新增新版组件、不改变所选版本，也不重新下载完整包。

## 10. 发布步骤（本地，未推送）

见 `docs/release-1.2.5.0.md`。本任务不执行任何 GitHub 推送、Release 创建、tag 或远程仓库修改。
