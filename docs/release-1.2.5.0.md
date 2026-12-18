# v1.2.5.0 发布操作说明（仓库与 Release 均已发布）

> `main` 分支已包含全部源码、文档、工具链、测试与 `updates/manifest.json`（签名完整清单 feed）；tag / Release `v1.2.5.0` 已创建，`content-1.2.5.0.zip` 已作为同名资产上传并通过线上 Range 与哈希校验；完整一键安装包 `GTA6lmb-1.2.5.0-setup.exe` 也已上传到同一 Release。
> 旧版 v1.2.4.7 启动器仍读 `updates/stable.json`，不受影响；但它也不会自动发现 1.2.5.0，引导方式见下方「从 v1.2.4.7 引导到 1.2.5.0」。
> 2026-12-19 更新：v1.2.5.0 已设为 GitHub Latest Release（原 Latest 为 v1.2.4.7）；资产未重传，`updates/stable.json` 与 `updates/manifest.json` 均未改。

## 本地已完成

| 产物 | 说明 |
| --- | --- |
| `artifacts/GTA6lmb启动器v1.2.3.exe` | 新版启动器（AssemblyFileVersion 1.2.5.0，含跨版本更新 UI） |
| `artifacts/KaJn/bin/KaJn.Updater.exe` | 自包含独立更新程序 |
| `artifacts/HealthLauncher.exe`、`artifacts/LauncherTests.exe`、`artifacts/UpdateTests.exe` | 测试用可执行文件 |
| `release/1.2.5.0/content-1.2.5.0.zip` | STORED 内容资产，每个受管理文件为连续字节区间 |
| `release/1.2.5.0/manifest-body.json` | 完整文件清单 body |
| `release/1.2.5.0/manifest.json` | RSA 签名信封（私钥容器 `KaJn.GTA6lmb.Release.v1`） |
| `release/1.2.5.0/version.json` | 版本/资产/文件数/策略统计与 body 哈希 |
| `release/1.2.5.0/file-list.txt`、`KaJn-SHA256SUMS.txt`、`bin-SHA256SUMS.txt` | 文件列表与校验和清单 |
| `G:/GTA6/lmb-1/installer-src/v1250/artifacts/GTA6lmb-1.2.5.0-setup.exe` | 完整一键安装包（工作区构建树，不在 git 仓库内），702,925,824 B，SHA-256 `108e15cfcd20da629b7811b6b8349a4169373913c914682646f3615e382ff819` |
| `installer-src/v1250/pack.py` / `build/package.zip` / `build/Bundle.cs` | 安装包 payload：以 v1.2.4.7 完整包为底 raw-copy 989 个未变条目、重压 21 个差异条目，逐条与签名清单比对（1010 文件、解压后 1,133,691,621 B） |

## 可复现命令

```powershell
# 1. 编译 + 全部测试 + UI 预览
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 -Test
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 -Preview

# 2. 生成内容资产、完整清单 body 与校验文件，并逐条比对
python tools/prepare_release.py

# 3. 用现有私钥容器签名（签名机专用，私钥不入库）
powershell -NoProfile -ExecutionPolicy Bypass -File tools/New-VersionManifest.ps1 `
  -Body release/1.2.5.0/manifest-body.json -Output release/1.2.5.0/manifest.json

# 4. 构建完整一键安装包（独立安装器树 installer-src/v1250）
powershell -NoProfile -ExecutionPolicy Bypass -File ../installer-src/v1250/build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File ../installer-src/v1250/compile-tests.ps1
../installer-src/v1250/Verify.exe ../installer-src/v1250/artifacts/GTA6lmb-1.2.5.0-setup.exe
```

校验说明：`tools/prepare_release.py` 已逐条比对 1010 条清单与内容资产的字节和 SHA-256；
`tools/build_manifest.py --sign` 另会校验签名信封中 base64 解码的 body 与 `manifest-body.json` 完全相同，
`version.json` 的 `manifestBodySha256` 即 body 的 SHA-256。
`installer-src/v1250/Verify.exe` 会把安装包真正解包到临时目录，验证 15 项：一键默认值、已有文件保护、取消与清理暂存、Unicode/空格路径、
启动器与引擎、程序集版本 1.2.5.0 与内嵌 VB、1009 条校验和、无本地数据/活动模组、Frontier/Vodka/MFG、原生 NR、Menyoo 中文 F5、
14 页预览与 heap 提示、快捷方式路径与重复保护。本版 15 项全部 PASS。

## 线上实测（发布后）

| 检查 | 结果 |
| --- | --- |
| `origin/main` HEAD | 与远端一致；Latest 切换前为 `2dffaf4`，本次文档同步提交见仓库日志 |
| raw.githubusercontent / cdn.jsdelivr 两个清单 URL | 均 200，299790 B，与本地签名文件逐字节一致 |
| 真实引擎 `ManifestReader.CheckBytes()` / `Parse()` 读取线上清单 | 通过：签名有效、schema 1、1010 文件（managed 1006 / config 4）、版本 1.2.5.0 |
| `updates/stable.json` | 未改动，仍 200；v1.2.4.7 补丁资产仍返回 200 / 468480 B；Latest 切换后不变 |
| Release | id `488329442`，tag `v1.2.5.0`，非草稿；**2026-12-19 已设为 Latest（`make_latest=true`），原 Latest 为 v1.2.4.7**；资产未重传 |
| GitHub Latest | `/releases/latest` 返回 `v1.2.5.0`；`v1.2.4.7` 保留为普通 Release |
| 同名资产 | id `902525433`，`state=uploaded`，size `1133875415`，GitHub `digest=sha256:93f8fcfb…c505990`，与本地一致 |
| 资产 HEAD | 200，`Content-Length: 1133875415`，`Accept-Ranges: bytes` |
| Range 探针 | `.gitattributes` `bytes=44-642` → 206，`Content-Range: bytes 44-642/1133875415`，区段 SHA-256 与清单一致 |
| 多区段探针 | 首条、最大文件 `KaJn/zeXPro/RTX20_40.bin`（276,162,560 B）、末尾 `series-x.cmd`、随机 menyooStuff 卡片，均 206 且字节/SHA-256 与清单一致 |
| 完整安装包资产 | id `902604649`，`state=uploaded`，702,925,824 B，GitHub `digest=sha256:108e15cfcd20da629b7811b6b8349a4169373913c914682646f3615e382ff819` 与本地一致；HEAD 200 且 `Content-Length` 一致；`Range: bytes=0-15` → 206、`Content-Range: bytes 0-15/702925824`，首 16 字节一致 |
| 完整安装包本地验收 | `installer-src/v1250/Verify.exe` 实安装 15 项全部 PASS（含 1009 条哈希、版本 1.2.5.0、14 页预览、快捷方式） |
| Release 说明 | 已更新为「完整安装包 + 内容资产」双资产，含两资产校验表与全新安装步骤；Latest 切换时同步修正了旧安装与 Latest 的状态描述 |

> 上传时 curl 在最终响应前连接被关闭（错误 56），但 GitHub 侧资产已完整生成，API 返回的 size/state/digest 与本地完全一致；后续 Range 探针再次确认线上字节正确。

## 2026-12-19：切换 Latest 与更新链路复核

- **元数据变更**：对 Release id `488329442` 执行 `PATCH make_latest=true`，并将说明中「已有安装」与「Latest 仍为 v1.2.4.7」两处过时描述改为：仅已使用 v1.2.5.0 或后续客户端的安装可直接检查更新，v1.2.4.7 先按 bootstrap 引导；本 Release 现为 GitHub Latest。
- **资产未动**：`content-1.2.5.0.zip`（id `902525433`，1,133,875,415 B，digest `sha256:93f8fcfb…c505990`）与 `GTA6lmb-1.2.5.0-setup.exe`（id `902604649`，702,925,824 B，digest `sha256:108e15cf…ff819`）的 id、大小、digest、state 在切换前后一致；没有重新打包、上传或改名。
- **更新机制独立性（源码核对）**：
  - 旧补丁链：`src/LauncherUpdate.cs` 的 `Check()` 只从 raw.githubusercontent / jsDelivr 读取 `updates/stable.json`；补丁下载 URL 固定为 `/releases/download/v<version>/…`，不使用 GitHub `releases/latest`。
  - 新完整清单链：`src/Manifest.cs` 只读取 `updates/manifest.json`，`AssetUrl()` 拼 `/releases/download/v<manifest.version>/…`，同样不使用 `releases/latest`。
  - 仓库中唯一的 `releases/latest` 调用在 `src/Update.cs`：它请求的是上游兼容层仓库 `larp-more-better/larp-more-better/releases/latest`（供 LMB 引擎更新），与本启动器仓库的 Latest 无关。因此切换 Latest 不会改变旧补丁、完整清单或兼容层更新路径。
- **线上实测**：切换后 API `/releases/latest` 返回 `v1.2.5.0`，网页 `/releases/latest` 最终落到 `/releases/tag/v1.2.5.0`；两个 feed 仍为 raw / jsDelivr 200，字节哈希与切换前及本地一致（`stable.json` 1,398 B / `00a8cc13…30585`；`manifest.json` 299,790 B / `fc1c47ec…b0ef67`）。用 `artifacts/FeedVerify.exe` 对远端 `manifest.json` 复核：签名有效、schema 1、1010 文件（managed 1006 / config 4）、版本 1.2.5.0；`artifacts/UpdateTests.exe` 54 项 PASS。
- **旧链复核**：用 `src/LauncherUpdate.cs` 内置公钥验证远端 `stable.json` 的 RSA 签名有效，plan 为 `a2754657068/GTA6lmb-Launcher` / `1.2.4.7` / `GTA6lmb-1.2.4.7-patch.exe`（468,480 B）；实际下载该补丁 468,480 B，SHA-256 `7501d62d…f9140` 与 feed 和 Release digest 一致，Range 探测返回 206。
- **新链复核**：`content-1.2.5.0.zip` 的 `.gitattributes` 区段 `bytes=44-642` 返回 206 / 599 B，SHA-256 `6e762d83…2845c`；`GTA6lmb-1.2.5.0-setup.exe` 的 `bytes=0-15` 返回 206 / 16 B；内容资产 HEAD 为 200 / 1,133,875,415 B / `Accept-Ranges: bytes`。
- **仍未完成的真机项**：已有 v1.2.4.7 安装的 bootstrap 与「检查更新 → 更新到最新版」端到端操作仍需用户验收；旧启动器只读 `stable.json` 的行为没有改变，不能因为 v1.2.5.0 成为 Latest 就认为它会自动发现新版。

## 发布执行记录

1. **[已完成]** 把 `release/1.2.5.0/manifest.json` 复制到仓库 `main` 分支的 `updates/manifest.json`。启动器固定从
   `https://raw.githubusercontent.com/a2754657068/GTA6lmb-Launcher/main/updates/manifest.json`
   与 `https://cdn.jsdelivr.net/gh/a2754657068/GTA6lmb-Launcher@main/updates/manifest.json` 读取，两个来源都要求签名有效。
2. **[已完成]** 创建 Release tag `v1.2.5.0`，把 `content-1.2.5.0.zip` 作为同名资产上传（1.13 GB）。资产 URL 由
   `ManifestReader.AssetUrl()` 拼为
   `https://github.com/a2754657068/GTA6lmb-Launcher/releases/download/v1.2.5.0/content-1.2.5.0.zip`；
   备用源为 `https://gh-proxy.com/` + 同一 URL。不要改资产文件名。
3. **[部分完成]** 发布后校验：两个清单 URL、引擎解析、Range 206、`Content-Length` 比对均已完成并通过；
   「在一台 v1.2.4.7 安装上实际执行检查更新 → 更新到最新版」由用户验收（见 `WORKLOG.md` 的发布交接清单）。
   已完成的只读预检：以真实 v1.2.4.7 安装目录为基线、以线上签名清单为目标，用引擎计算差异 ——
   **新增 9 / 替换 14 / 删除 0 / 跳过 987，仅下载 14.5 MB，备份 0.8 MB，临时 18.5 MB，0 警告**；
   可信历史清单 1001 条，`KaJn\update\installed.json` 尚不存在（首次升级时迁移）。
4. **[已完成]** 未覆盖 `updates/stable.json`（旧签名补丁 feed）；旧版启动器仍依赖它。
5. **[已完成]** 构建并上传完整一键安装包 `GTA6lmb-1.2.5.0-setup.exe` 到同一 Release：payload 由 `installer-src/v1250/pack.py` 从 v1.2.4.7 完整包与签名清单合成，`build.ps1` 编译嵌入，`Verify.exe` 实安装验收 15 项 PASS。全新安装从此可直接用本安装包，不再需要先装 v1.2.4.7。

## 从 v1.2.4.7 引导到 1.2.5.0

v1.2.4.7 发布标签的源码中，更新按钮调用 `LauncherUpdate.Check()`，**只读 `updates/stable.json`**（仍指向 v1.2.4.7 补丁），
因此旧启动器不会自动发现 1.2.5.0；`minimumUpdaterVersion=1.2.4.7` 只是清单校验的版本下限，不构成升级路径。
**全新安装无需以下引导，直接用本 Release 的 `GTA6lmb-1.2.5.0-setup.exe` 完整安装包即可**（安装到空文件夹）。已有 v1.2.4.7 安装若不想重装，可按以下引导原地升级：

1. 从 `release/1.2.5.0/bootstrap/` 取两个文件（直接从内容资产按清单 offset 提取，SHA-256 与线上清单一致）：
   - `GTA6lmb启动器v1.2.3.exe` → 覆盖安装目录同名文件（程序集版本 1.2.5.0，含跨版本更新 UI）；
   - `KaJn.Updater.exe` → 放到安装目录 `KaJn\bin\KaJn.Updater.exe`。
2. 关闭正在运行的启动器与游戏后启动新版启动器，在「检查更新」点「检查更新」→「更新到最新版」。
   首次会做可信历史清单迁移（写 `KaJn\update\installed.json`），然后只下载 23 个差异文件（约 14.5 MB），
   由独立更新程序应用并做健康检查；用户配置与个人文件不受影响。
3. 验收要点：只下载差异、用户设置保留、事务到达 `Completed`、新版启动器通过健康检查。

真机端到端测试建议用独立的 v1.2.4.7 安装副本作文件基线，避免直接改动日常运行目录。

## 已知限制

- `minimumUpdaterVersion = 1.2.4.7`：清单校验会拒绝比这更旧的**启动器本体**。安装目录的文件状态可以是任意受支持历史版本（内嵌 `history.tsv` 覆盖 1.2.4.0 / 1 / 2 / 3 / 6 / 7），要取得支持完整清单的启动器，可直接使用本 Release 的完整安装包全新安装，或按上节「从 v1.2.4.7 引导到 1.2.5.0」原地升级；之后任意受支持文件状态都能一次直达最新版，不再需要依次安装历史补丁。
- **`bin/menyooStuff/menyooConfig.ini` 目前是 `managed` 策略**：不在 4 个 `config` 策略文件内，升级时会被整文件替换为包内默认值。若用户改过 Menyoo 配置，建议升级前备份该文件；后续版本可考虑在 `tools/build_manifest.py` 的 `CONFIG` 中加入它，改为字段级迁移（需重新生成内容资产、重签清单、重传资产与同步 feed）。
- GitHub Release 单资产上限 2 GB；`content-1.2.5.0.zip` 约 1.13 GB 在限制内，但上传需要稳定网络；curl 可能丢失最终响应，应以 GitHub API 的资产 `state`/`digest` 与实际 Range 探针为准。
- 启动器与更新程序自身升级依赖 `%TEMP%` 下的私有副本；若系统策略禁止在 TEMP 执行可执行文件，更新会拒绝并回滚。
