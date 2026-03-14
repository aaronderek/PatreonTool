# Patreon Archiver

Patreon Archiver is a WinUI 3 desktop app for downloading and organizing Patreon creator content.

Patreon Archiver 是一个基于 WinUI 3 的桌面工具，用于下载并整理 Patreon 创作者内容。

## 简介 | Overview

- Browser-based Patreon login (WebView2), with local session persistence.
- Fetch pledged creators automatically, or add creators by URL.
- Fetch posts by creator, then queue downloadable files by media type.
- Download manager with concurrency control, progress tracking, and skip-already-downloaded behavior.
- Supports external links (Mega / Dropbox) and a built-in downloaded media browser.
- Built-in logs for login/network/download troubleshooting.
- Proxy modes for China network scenarios:
  - System Proxy / VPN
  - Direct (No Proxy)
  - Manual Proxy (HTTP / SOCKS5, e.g. V2Ray local port)

## 主要功能（中文）

- 通过内置浏览器登录 Patreon，并保存本地会话。
- 自动加载已订阅创作者，或手动粘贴创作者链接添加。
- 按创作者抓取帖子，按图片/视频/音频/附件筛选下载。
- 并发下载、进度展示、已下载文件自动跳过。
- 支持帖子内外链资源（Mega / Dropbox）。
- 内置已下载媒体浏览器（查看图片与幻灯片）。
- 内置日志，便于排查登录、网络和下载问题。
- 设置页支持代理模式切换，适配 VPN / V2Ray 等场景。

## Key Features (English)

- Patreon login via embedded browser with persisted session.
- Creator discovery from pledges plus manual creator URL intake.
- Post fetching with media extraction and queue generation.
- Concurrent downloader with status/progress visibility.
- External link handling for Mega and Dropbox.
- Downloaded-library image browser with slideshow support.
- Enhanced auth/network logs for debugging.
- Flexible proxy configuration for restricted network environments.

## 系统要求 | Requirements

- Windows 10 (1809+) or Windows 11
- x64 architecture

## 安装 | Installation

1. Go to the latest GitHub Release.
2. Download `PatreonArchiver_Setup_1.2.0_x64.exe`.
3. Run the installer and finish setup.

1. 打开 GitHub Release 页面。
2. 下载 `PatreonArchiver_Setup_1.2.0_x64.exe`。
3. 双击安装并完成向导。

## 快速使用（中文）

1. 点击 **Login via Browser** 完成 Patreon 登录。
2. 点击 **Load My Pledges** 加载订阅创作者。
3. 选择创作者后点击 **Fetch Posts**。
4. 根据需要勾选筛选项（图片/视频/音频/附件）。
5. 点击 **Start Download** 开始下载。
6. 在 **Settings > Network & Proxy** 中配置代理（如需）。

## Quick Start (English)

1. Click **Login via Browser** and finish Patreon sign-in.
2. Click **Load My Pledges** to fetch your subscribed creators.
3. Select a creator and click **Fetch Posts**.
4. Adjust media filters as needed.
5. Click **Start Download** to begin.
6. Configure proxy under **Settings > Network & Proxy** when needed.

## 代理说明 | Proxy Notes

- **System Proxy / VPN**: recommended when VPN or system proxy is already configured.
- **Manual Proxy**: supports formats like:
  - `http://127.0.0.1:7890`
  - `socks5://127.0.0.1:10808`
- Save settings and re-run login flow if network behavior changes.

## 开发构建 | Build From Source

```powershell
dotnet build .\PatreonArchiver\PatreonArchiver.csproj -p:WindowsPackageType=None
```

Portable publish:

```powershell
dotnet publish .\PatreonArchiver\PatreonArchiver.csproj -c Release -r win-x64 --self-contained true -p:WindowsPackageType=None
```

## 开源依赖 | Open-Source Libraries

- Windows App SDK / WinUI 3
- CommunityToolkit.Mvvm
- HtmlAgilityPack
- MegaApiClient
- Newtonsoft.Json
- Microsoft.Web.WebView2

