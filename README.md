# WinPortProxyTool

**Windows PortProxy 图形化端口转发管理工具**

一款轻量、易用的 Windows 端口转发管理工具。基于 Windows 原生 PortProxy，无需额外安装运行时、数据库或启动常驻服务。

[English](#english)

---

## 项目简介

WinPortProxyTool 是一款基于 Windows 原生 PortProxy 的图形化端口转发管理工具。

无需额外安装运行环境、数据库或部署独立的后台服务，即可通过直观的图形界面管理 Windows 端口转发规则。

专为开发者设计，尤其适合需要管理 WSL、Docker、虚拟机等开发环境网络转发规则的场景。

## 软件截图

<p align="center">
  <img src="docs/images/screenshot-zh.png" alt="WinPortProxyTool 软件截图" width="900">
</p>

## 功能特性

### 极致轻量化

- **单文件发布** — 所有程序内容集成于单个可执行文件，无需复杂安装。
- **无运行时依赖** — 采用 Native AOT 发布，无需额外安装 .NET Runtime。
- **无额外数据库** — 不需要创建或维护独立的数据库文件。
- **无需额外常驻服务** — 基于 Windows 原生 PortProxy 功能，无需额外部署或启动独立的后台管理服务。

### 灵活的规则管理

- **规则分组** — 支持自定义分组，让大量转发规则更加有序。
- **自定义颜色** — 为不同分组设置颜色，方便快速区分。
- **备注功能** — 为转发规则添加备注，记录用途和相关信息。
- **临时禁用** — 无需删除规则，即可临时禁用不需要的转发配置。
- **网卡地址快捷读取** — 快速获取本机活跃网络适配器的 IP 地址，包括 WSL、Docker、虚拟机等虚拟网卡，方便配置开发环境中的端口转发。

### 多语言支持

- 当前内置 **简体中文** 和 **English**。
- 采用 JSON 本地化文件，方便扩展其他语言。
- 欢迎社区贡献翻译！

## 下载

前往 [GitHub Releases](../../releases) 下载最新版本。

根据需要选择普通版或 UPX 压缩版。

## 添加新语言

项目支持通过 JSON 文件扩展语言，无需修改 C# 代码。

1. 复制 [`en.json`](src/WinPortProxyTool/Localization/en.json)，在 `src/WinPortProxyTool/Localization/` 目录下创建一个新的 UTF-8 JSON 文件。文件名使用语言标签，例如 `fr.json` 或 `pt-BR.json`。
2. 将 `name` 设置为该语言使用者所使用的本地语言名称（例如 `Français`）。翻译 `strings` 下的文本值，保持所有 Key 不变。缺失的 Key 会自动回退到英文，因此欢迎提交不完整的翻译。不要将未翻译的文本留空，直接省略对应的 Key 即可。
3. 保留英文模板中所有编号占位符（例如 `{0}`、`{1}`）。允许调整占位符顺序或重复使用。数量相关的消息使用 `{0}` 表示数量。普通形式使用基础 Key，可选提供 `.One` Key 表示数量恰好为 1。如果只提供基础 Key，它也会处理数量为 1 的情况。目前数量规则尚不支持其他语言所需的额外复数形式。
4. 执行 `dotnet build src/WinPortProxyTool.slnx` 并启动程序。应用主窗口初始化时会验证语言文件，重复或未知的 Key、空文本以及无效或不匹配的占位符都会报告为错误。通过语言菜单切换语言，并检查主窗口、搜索结果数量（1 条和多条）以及各种对话框，确保没有缺失或显示不完整的文本。

所有语言 JSON 文件都会在构建时自动嵌入程序，无需修改 C# 代码或项目配置，也无需额外分发语言文件。

新增语言需要重新构建可执行文件，并发布更新后的版本。

## 参与贡献

欢迎提交 Bug 反馈、功能建议、代码改进以及语言翻译！

你可以通过 [Issues](../../issues) 提交问题，或通过 Pull Request 参与项目开发。

---

## License

本项目采用 [MIT License](LICENSE) 开源协议。

你可以自由使用、复制、修改、合并、发布、分发、再许可和销售本项目的副本，但需要保留原始版权声明和许可证声明。

---

<a id="english"></a>

# English

**A Lightweight GUI Manager for Windows PortProxy**

A lightweight and easy-to-use Windows port forwarding manager built on native Windows PortProxy. No additional runtime, database, or background service required.

[简体中文](#winportproxytool)

---

## Introduction

WinPortProxyTool is a graphical management tool for Windows port forwarding, built on native Windows PortProxy functionality.

Manage Windows port forwarding rules through an intuitive graphical interface without installing additional runtimes, setting up a database, or deploying a separate background service.

Designed with developers in mind, especially those working with WSL, Docker, virtual machines, and other development environments.

## Screenshots

<p align="center">
  <img src="docs/images/screenshot-en.png" alt="WinPortProxyTool Screenshot" width="900">
</p>

## Features

### Lightweight & Standalone

- **Single-file Deployment** — Distributed as a single executable, with no complicated installation required.
- **No Runtime Dependencies** — Built with Native AOT. No additional .NET Runtime installation required.
- **No Extra Database** — No external database files or database setup required.
- **No Background Service** — Built on native Windows PortProxy functionality. No additional always-running management service is required.

### Flexible Rule Management

- **Rule Grouping** — Organize forwarding rules into custom groups.
- **Custom Colors** — Assign different colors to groups for easy visual identification.
- **Notes** — Add notes to individual forwarding rules to document their purposes and other relevant information.
- **Temporary Disabling** — Temporarily disable forwarding rules without deleting their configurations.
- **Network Adapter Discovery** — Quickly retrieve local IP addresses from active network adapters, including WSL, Docker, and virtual machine adapters, making development environment configuration easier.

### Multilingual Support

- Currently includes **Simplified Chinese** and **English**.
- Uses JSON localization files, making it easy to add support for additional languages.
- Community translations are welcome!

## Download

Download the latest version from [GitHub Releases](../../releases).

Choose between the standard build and the UPX-compressed build.

## Contributing Translations

Adding a new language is straightforward and requires no C# code changes.

1. Copy [`en.json`](src/WinPortProxyTool/Localization/en.json) to a new UTF-8 JSON file in `src/WinPortProxyTool/Localization/`. Use a language tag for the filename, for example `fr.json` or `pt-BR.json`.
2. Set `name` to the language's native name (e.g. `Français`). Translate the values under `strings` while keeping the keys unchanged. Missing keys fall back to English, so partial translations are welcome. Do not leave untranslated values empty; omit those keys instead.
3. Preserve every numbered placeholder (`{0}`, `{1}`, etc.) from the corresponding English template. You may reorder or repeat them. Count messages use `{0}` for the count. Provide the base key as the general form and optionally a `.One` key for exactly 1. If only the base key is provided, it also handles 1. Languages requiring additional plural forms are not yet supported by this count rule.
4. Run `dotnet build src/WinPortProxyTool.slnx` and launch the application. Language files are validated when the main window is initialized. Duplicate or unknown keys, empty values, and invalid or mismatched placeholders are reported as errors. Switch languages from the language menu and check the main window, search counts (1 and multiple), and dialogs for missing or clipped text.

All locale JSON files are automatically embedded during the build. No C# or project configuration changes are required, and no external language files need to be distributed.

Adding a new language to an existing release requires rebuilding the executable.

## Contributing

Contributions, bug reports, feature requests, and translations are welcome!

Feel free to open an [Issue](../../issues) or submit a Pull Request.

---

## License

This project is licensed under the [MIT License](LICENSE).