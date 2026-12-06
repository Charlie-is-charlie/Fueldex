# Fueldex

**Windows 任务栏 Codex 额度监控（油表）与多 API 中转站一键切换工具** · Lightweight Windows Tray Quota Monitor & API Relay Switcher for **OpenAI Codex Desktop**

[![Release](https://img.shields.io/github/v/release/Charlie-is-charlie/Fueldex?color=2563EB&label=Release)](https://github.com/Charlie-is-charlie/Fueldex/releases)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0078D6)](#快速上手)
[![Footprint](https://img.shields.io/badge/Footprint-~110%20KB%20%7C%20~8%20MB%20RAM-16A34A)](#设计初衷)
[![License](https://img.shields.io/badge/License-MIT-64748B)](./LICENSE)

[中文文档](#中文) | [English](#english) | [下载最新版 Download v1.1.0](https://github.com/Charlie-is-charlie/Fueldex/releases/latest)

> 一眼看清 **ChatGPT Plus 5 小时 / 7 天限额** 与 **One-API / New-API / 第三方中转站余额**，一键安全切换 Codex 桌面端 `config.toml` 供油通道（不改 `auth.json`、保留历史对话），原生 C# 单文件常驻仅约 **8 MB** 内存。
>
> Monitor **ChatGPT Plus 5h / 7d quotas** and **One-API / New-API / custom relay balances** from your Windows system tray, and switch Codex Desktop `config.toml` providers in one click without touching `auth.json`. Native single-file `.exe` with ~**8 MB** idle RAM.

![Fueldex Preview](./assets/preview.svg)

---

## 中文

Windows 任务栏托盘里的 Codex “油表”与多 API 通道切换工具。

单文件原生 `.exe`（约 100 KB），无需安装额外运行库，静默常驻任务管理器工作集内存约 **8 MB**。将 ChatGPT Plus 官方额度监控、第三方 API 中转站余额/用量统计，以及 Codex 桌面端通道切换整合在同一轻量面板中。

### 设计初衷

同时使用 ChatGPT Plus 官方账号与第三方 API 中转站运行 Codex 桌面端时，通常会遇到以下几个痛点：

1. **切换通道步骤繁琐**：每次切换都需要手动编辑 `config.toml`、结束后台 `ChatGPT.exe` 进程后再重新启动；若后台进程结束不及时，还可能出现 `Connection for host ID local not found` 报错。
2. **多通道剩余额度分散**：ChatGPT Plus 的 5 小时限额、7 天周限额与各第三方通道的余额分布在各自后台，难以集中掌握。
3. **希望后台常驻足够轻量**：Fueldex 基于原生 C# 与 Windows 内置的 .NET Framework 开发，无第三方依赖；编译产物仅约 100 KB，静默常驻时工作集内存约 **8 MB**（私有提交内存约 **30 MB**）。

Fueldex 专注于“看油量”和“切油路”两项核心任务，力求稳定、轻便、易上手。

### 主要功能

![Fueldex Settings & Architecture](./assets/settings-and-specs.svg)

- **动态环形托盘图标**：常驻任务栏右下角，外圈进度弧线直观反映当前生效通道的剩余额度比例，不同通道以不同主题色区分。
- **ChatGPT Plus 官方额度监控**：通过官方本地 `codex app-server` 接口读取 5 小时窗口、7 天周限额、重置倒计时与免费重置次数，不读取原始登录凭证。
- **通用第三方 API 通道管理**：在设置面板中自由新增、编辑或删除任意第三方服务商，不绑定特定平台。内置多协议自动识别：
  - One-API / New-API 标准余额接口（`/api/usage/token`）
  - OpenAI 标准账单接口（`/v1/dashboard/billing/subscription` 与 `/v1/dashboard/billing/usage`）
  - 通用 `/v1/usage` 用量统计接口
  - **本地预算记录**：针对仅返回 Token 统计而不直接返回余额的通道，可自行填入初始充值金额与每百万 Token 单价（输入、缓存读取、输出），由本地自动估算剩余额度并绘制进度条。
- **一键安全切换 Codex 桌面端**：自动结束 `ChatGPT.exe` 及相关辅助进程、备份 `config.toml`、更新默认 `model_provider` 并重启桌面端。
  - **切换前确认弹窗**：自动检测 Codex 桌面端是否正在运行并提示检查进行中的任务，防止误触中断会话（可在设置中关闭或开启）。
  - **绝不修改 `auth.json`**，切回 Plus 账号时无需重新登录。
  - **完整保留所有已配置的 `[model_providers.*]` 定义**，切换通道后历史对话不会显示“模型提供商不可用”。
- **可定制的界面、交互与指标**：
  - 内置 4 套外观主题：银白极简（Silver）、石墨暗黑（Dark）、午夜海蓝（Navy）、暖纸护眼（Paper）。
  - 支持 **简体中文 / English** 完整双语界面切换。
  - 内置 8 款常用字体（6 款中文 + 2 款英文），支持字号调节与界面缩放自动联动。
  - **面板自由拖动与全局快捷键**：支持拖动油表顶部或底部自定义停靠位置并自动记忆（双击标题或托盘右键可一键重置）；支持全局快捷键（默认 `Ctrl + Alt + F`，可在设置中修改或关闭）随时呼出/隐藏油表。
  - 卡片底部指标可按需勾选显示，支持自定义美元低余额与低剩余比例系统托盘提醒。

### 快速上手

#### 方式一：直接运行（推荐）

1. 前往 [Releases](https://github.com/Charlie-is-charlie/Fueldex/releases) 下载最新版本的 `Fueldex.exe`（支持 Windows 10 / 11 x64，双击即可运行）。
2. 启动后任务栏右下角会出现环形油表图标；左键点击打开主面板，右键点击打开快捷菜单。
3. 首次启动会自动导入本机 `C:\Users\<用户名>\.codex\config.toml` 中已有的第三方通道；也可以点击面板右上角 **`⚙` → `油路接口`** 手动新增或管理。

> 如需监控 ChatGPT Plus 的 5 小时 / 7 天额度，请确保本机已安装官方 Codex CLI（`npm install -g @openai/codex`）并完成 Plus 账号登录。

#### 方式二：从源码自行编译

无需安装 Visual Studio 或额外的 .NET SDK，使用 Windows 系统自带的 `csc.exe` 即可完成编译：

```powershell
git clone https://github.com/Charlie-is-charlie/Fueldex.git
cd Fueldex
.\build.ps1
```

编译完成后会在项目根目录生成独立的 `Fueldex.exe`。

### 隐私与安全说明

- 所有配置与 API Key 仅保存在本机的 `%USERPROFILE%\.codex\fueldex-settings.json` 与 `config.toml` 中，**不会上传至任何第三方服务器**。
- 源码中不包含任何硬编码密钥；额度查询仅向用户自行配置的 API 端点及本机官方 `codex` 进程发起只读请求。

---

## English

A lightweight Windows system-tray "fuel gauge" and multi-provider switcher for OpenAI Codex Desktop.

Compiled as a single native `.exe` (~100 KB) with zero external runtime dependencies and ~**8 MB** idle working set (~30 MB private memory). Fueldex brings official ChatGPT Plus quota tracking, third-party API relay monitoring, and one-click Codex Desktop provider switching into one clean tray dashboard.

### Motivation

When using OpenAI Codex Desktop with both an official ChatGPT Plus account and third-party API relays, three friction points commonly come up:

1. **Tedious provider switching**: Switching channels manually requires editing `config.toml`, terminating background `ChatGPT.exe` processes, and relaunching the app; if background processes do not exit in time, Codex Desktop may throw `Connection for host ID local not found`.
2. **Fragmented quota visibility**: ChatGPT Plus 5-hour and 7-day limits and third-party relay balances are scattered across separate dashboards.
3. **Minimal background footprint**: Built with native C# and the Windows built-in .NET Framework with zero external dependencies, Fueldex stays around ~100 KB on disk and ~**8 MB** working set (~**30 MB** private memory) while idling in the tray.

Fueldex focuses on two core jobs—monitoring remaining quota and switching providers—aiming to stay reliable, lightweight, and effortless to use.

### Key Features

- **Dynamic Fuel-Ring Tray Icon**: Sits quietly in the Windows taskbar; the outer ring reflects the remaining quota percentage of the active provider, color-coded per channel.
- **Official ChatGPT Plus Quota Monitoring**: Queries 5-hour window, 7-day weekly limit, reset countdowns, and free reset credits locally via the official `codex app-server` interface without touching raw credentials.
- **Universal API Provider Manager**: Add, edit, or remove any third-party API provider without vendor lock-in. Includes automatic protocol detection:
  - One-API / New-API token balance endpoint (`/api/usage/token`)
  - OpenAI-compatible billing endpoints (`/v1/dashboard/billing/subscription` & `/v1/dashboard/billing/usage`)
  - Generic `/v1/usage` usage statistics endpoint
  - **Local Budget Tracking**: For relays that only return token counts without exposing account balance, enter your initial deposit and per-million token rates (Input, Cache Hit, Output) to automatically estimate remaining budget and render a fuel bar.
- **One-Click Safe Codex Desktop Switching**: Cleanly terminates `ChatGPT.exe` and helper processes, backs up `config.toml`, updates the default `model_provider`, and relaunches Codex Desktop.
  - **Pre-Switch Confirmation Dialog**: Detects whether Codex Desktop is currently running and prompts you to check for active tasks before restarting (configurable in Settings).
  - **Never modifies `auth.json`**, so switching back to ChatGPT Plus requires no re-login.
  - **Preserves all configured `[model_providers.*]` definitions**, preventing "model provider unavailable" errors on existing threads after switching.
- **Customizable UI, Interactions & Metrics**:
  - 4 built-in themes: Silver Light, Graphite Dark, Midnight Navy, and Warm Paper.
  - Full **Chinese / English** bilingual interface.
  - 8 built-in fonts (6 Chinese + 2 English) with adjustable font size and linked window auto-scaling.
  - **Draggable Dashboard & Global Hotkey**: Drag the header or footer to place the dashboard anywhere with automatic position persistence (double-click the title or use the tray menu to reset); toggle visibility globally with a configurable hotkey (default `Ctrl + Alt + F`).
  - Toggleable card metrics and customizable low-balance / low-fuel tray notifications.

### Quick Start

#### Option 1: Direct Download (Recommended)

1. Download the latest `Fueldex.exe` from [Releases](https://github.com/Charlie-is-charlie/Fueldex/releases) (Windows 10 / 11 x64, portable).
2. Double-click to launch. Click the tray fuel-ring icon to open the dashboard, or right-click for the quick menu.
3. On first launch, Fueldex automatically imports existing custom providers from `C:\Users\<Username>\.codex\config.toml`. You can also manage providers anytime via **`⚙` → `API Providers`**.

> To monitor official ChatGPT Plus 5-hour / 7-day quotas, ensure the official Codex CLI (`npm install -g @openai/codex`) is installed and signed in with your Plus account.

#### Option 2: Build from Source

No Visual Studio or external .NET SDK required—uses the Windows built-in `csc.exe`:

```powershell
git clone https://github.com/Charlie-is-charlie/Fueldex.git
cd Fueldex
.\build.ps1
```

This generates a standalone `Fueldex.exe` in the repository root.

### Privacy & Security

- All settings and API keys are stored locally in `%USERPROFILE%\.codex\fueldex-settings.json` and `config.toml` and are **never uploaded to any third-party server**.
- No hardcoded keys exist in the source code; quota checks only send read-only requests to your configured API endpoints and the local official `codex` process.

---

## License

[MIT License](./LICENSE) © 2026 [Charlie](https://github.com/Charlie-is-charlie)
