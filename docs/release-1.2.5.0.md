# v1.2.5.0 发布操作说明（仓库已推送，Release 资产待发布）

> 用户已授权「推送到仓库」，因此 `main` 分支已包含全部源码、文档、工具链、测试与 `updates/manifest.json`（签名完整清单 feed）。
> **尚未创建 Release / tag，也未上传 `content-1.2.5.0.zip`**；在完成下方第 2 步之前，新版启动器的在线更新与「检查与修复」无法下载内容资产。旧版 v1.2.4.7 启动器仍读 `updates/stable.json`，不受影响。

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

```

第 4 步：`tools/prepare_release.py` 已逐条比对 1010 条清单与内容资产的字节和 SHA-256；
`tools/build_manifest.py --sign` 另会校验签名信封中 base64 解码的 body 与 `manifest-body.json` 完全相同，
`version.json` 的 `manifestBodySha256` 即 body 的 SHA-256。

## 线上实测（仓库推送后）

| 检查 | 结果 |
| --- | --- |
| `origin/main` HEAD | `1bef9a5`，与本地一致 |
| raw.githubusercontent / cdn.jsdelivr 两个清单 URL | 均 200，299790 B，与本地签名文件逐字节一致 |
| 真实引擎 `ManifestReader.Parse` 解析线上清单 | 通过：schema 1、1010 文件（managed 1006 / config 4）、版本 1.2.5.0、签名有效 |
| `updates/stable.json` | 未改动，仍可访问 |
| 内容资产 URL | 404（Release / tag 尚未创建） |

## 待授权发布步骤

1. **[已完成]** 把 `release/1.2.5.0/manifest.json` 复制到仓库 `main` 分支的 `updates/manifest.json`。启动器固定从
   `https://raw.githubusercontent.com/a2754657068/GTA6lmb-Launcher/main/updates/manifest.json`
   与 `https://cdn.jsdelivr.net/gh/a2754657068/GTA6lmb-Launcher@main/updates/manifest.json` 读取，两个来源都要求签名有效。
2. 创建 Release tag `v1.2.5.0`，把 `content-1.2.5.0.zip` 作为同名资产上传（约 1.13 GB）。资产 URL 由
   `ManifestReader.AssetUrl()` 拼为
   `https://github.com/a2754657068/GTA6lmb-Launcher/releases/download/v1.2.5.0/content-1.2.5.0.zip`；
   备用源为 `https://gh-proxy.com/` + 同一 URL。不要改资产文件名。
3. 校验发布后：
   - 两个清单 URL 均返回签名信封且能被引擎解析；
   - 资产 URL 支持 HTTPS Range（`Range: bytes=<offset>-<offset+size-1>` 返回 206）；
   - 用 `version.json` 的 `assetSize` 与 `Content-Length` 比对；
   - 在一台 v1.2.4.7 安装上实际执行「检查更新 → 更新到最新版」，确认只下载差异文件、事务进入 `Completed`、新版启动器通过健康检查。
4. **不要**覆盖 `updates/stable.json`（旧签名补丁 feed）；旧版启动器仍依赖它。

## 已知限制

- `minimumUpdaterVersion = 1.2.4.7`：清单校验会拒绝比这更旧的**启动器本体**。安装目录的文件状态可以是任意受支持历史版本（内嵌 `history.tsv` 覆盖 1.2.4.0 / 1 / 2 / 3 / 6 / 7），但启动器二进制本身需先通过既有的 v1.2.4.7 升级补丁或完整安装包升级一次，之后所有版本都能一次直达最新版，不再需要依次安装历史补丁。
- GitHub Release 单资产上限 2 GB；`content-1.2.5.0.zip` 约 1.13 GB 在限制内，但上传需要稳定网络。
- 启动器与更新程序自身升级依赖 `%TEMP%` 下的私有副本；若系统策略禁止在 TEMP 执行可执行文件，更新会拒绝并回滚。
