
[English](README.en.md) | [简体中文](README.md)

# WinPortProxyTool

**A Lightweight GUI Manager for Windows PortProxy**

A lightweight and easy-to-use Windows port forwarding manager built on native Windows PortProxy. No additional runtime, database, or background service required.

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