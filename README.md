# Fueldex

Windows 任务栏托盘里的 Codex 油表与多 API 通道切换工具。

单文件原生 `.exe`（约 100 KB），零运行库依赖，静默常驻任务管理器内存约 **8 MB**。把 ChatGPT Plus 官方额度、第三方中转站余额/用量监控，以及 Codex 桌面端通道切换放进同一个轻量化面板里。

> **English Summary**: Fueldex is a lightweight (~100 KB, ~8 MB idle working set) Windows system-tray quota monitor and provider switcher for OpenAI Codex Desktop. It tracks official ChatGPT Plus 5h/7d rate limits alongside any third-party API relays, supports local budget tracking for token-only relays, and switches Codex Desktop safely without touching `auth.json`.

---

## 为什么做这个工具

同时用 ChatGPT Plus 官方账号和一两个第三方 API 中转站跑 Codex 桌面端时，经常会遇到三个麻烦：
1. **切一次通道太折腾**：改 `config.toml`、杀后台 `ChatGPT.exe` 进程再重启，关晚了还容易弹 `Connection for host ID local not found`。
2. **不知道哪家还剩多少额度**：Plus 的 5 小时窗口、周限额和中转站余额分散在不同地方。
3. **市面上的桌面面板太重**：Electron 套壳工具动辄占几百 MB 内存，只是一个托盘小工具没必要这么重。

Fueldex 用纯 C# + Windows 自带 .NET Framework 编写，去掉了所有第三方依赖和重型程序集，只做“看油量”和“切油路”两件事。

---

## 主要功能

- **动态环形托盘图标**：常驻任务栏右下角，外圈圆弧直接反映当前供油通道的剩余油量，不同通道对应不同主题色。
- **ChatGPT Plus 官方额度监控**：通过官方本地 `codex app-server` 接口读取 5 小时窗口、7 天周限额、重置倒计时与免费重置次数（不接触原始登录凭证）。
- **通用第三方 API 管理**：在设置里自由新增、编辑、删除任意中转站，不绑定特定服务商。内置多协议自动识别：
  - One-API / New-API 标准余额接口（`/api/usage/token`）
  - OpenAI 标准账单接口（`/v1/dashboard/billing/subscription` + `usage`）
  - 通用 `/v1/usage` 统计接口
  - **本地预算记录**：如果某个中转站只返回 Token 统计、不直接返回余额，可填入初始充值金额和每百万 Token 单价（输入 / 缓存读取 / 输出），由本地自动估算剩余额度并绘制进度条。
- **一键安全切换 Codex 桌面端**：自动结束 `ChatGPT.exe` 及相关辅助进程、备份 `config.toml`、更新顶部默认 `model_provider` 并重启 Codex。
  - **绝不修改 `auth.json`**，切回 Plus 无需重新登录。
  - **保留所有已配置的 `[model_providers.*]` 定义**，切换后旧对话不会报“模型提供商不可用”。
- **可定制的外观与指标**：
  - 4 套主题：银白极简（Silver）、石墨暗黑（Dark）、午夜海蓝（Navy）、暖纸护眼（Paper）。
  - 完整 **简体中文 / English** 双语切换。
  - 8 款常用字体（6 中文 + 2 英文），支持字号调节与界面缩放自动联动。
  - 卡片底部指标可按需勾选，支持美元低余额与百分比低油量系统通知预警。

---

## 快速上手

### 方式一：直接运行（推荐）
1. 前往 [Releases](https://github.com/Charlie-is-charlie/Fueldex/releases) 下载最新版的 `Fueldex.exe`（Windows 10 / 11 x64 开箱即用）。
2. 双击运行，任务栏右下角会出现环形油表图标；左键点击打开面板，右键打开快捷菜单。
3. 首次启动会自动导入你本机 `C:\Users\<用户名>\.codex\config.toml` 中已有的第三方接口；也可以点面板右上角 **`⚙` → `油路接口`** 手动添加。

> 如需显示 ChatGPT Plus 5h/7d 额度，请确保本机已安装官方 Codex CLI（`npm install -g @openai/codex`）并登录过 Plus 账号。

### 方式二：从源码自行编译
无需安装 Visual Studio 或 .NET SDK，Windows 自带的 `csc.exe` 即可在 2 秒内完成编译：

```powershell
git clone https://github.com/Charlie-is-charlie/Fueldex.git
cd Fueldex
.\build.ps1
```

编译完成后会在当前目录生成独立的 `Fueldex.exe`。

---

## 隐私与安全说明

- 所有配置与 API Key 仅保存在你本机的 `%USERPROFILE%\.codex\fueldex-settings.json` 与 `config.toml` 中，**不会上传到任何第三方服务器**。
- 源码中不包含任何硬编码密钥；查询额度仅向你自己配置的 API 地址和本地官方 `codex` 进程发起只读请求。

---

## License

[MIT License](./LICENSE) © 2026 [Charlie](https://github.com/Charlie-is-charlie)
