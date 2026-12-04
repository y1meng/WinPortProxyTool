[简体中文](README.md) | [English](README.en.md)
# WinPortProxyTool

WinPortProxyTool is a graphical port forwarding management tool built on Windows' native PortProxy functionality.

<p align="center">
  <img src="docs/images/screenshot-en.png" alt="WinPortProxyTool Screenshot" width="900">
</p>

## Features

### Lightweight by Design

- **Single-File Distribution** — Published using AOT (Ahead-of-Time) compilation as a standalone executable. No installation or runtime dependencies required.
- **No Additional Background Services** — Built on Windows' native PortProxy functionality. No additional background services are required to maintain port forwarding tunnels.

### Rule Management

- **Rule Groups** — Organize large numbers of forwarding rules into custom groups.
- **Custom Colors** — Assign custom colors to different groups for easy visual identification.
- **Notes** — Add notes to forwarding rules to document their purpose and related information.
- **Temporarily Disable Rules** — Temporarily disable forwarding configurations without deleting them.
- **Quick Network Adapter IP Detection** — Quickly retrieve IP addresses from active local network adapters, including virtual adapters used by WSL and virtual machines, making it easier to configure port forwarding in development environments.

### Multilingual Support

- Currently includes **Simplified Chinese** and **English**.
- Uses JSON localization files, making it easy to add support for additional languages.
- Community translations are welcome!

## Download

Visit [GitHub Releases](../../releases) to download the latest version.

Choose between the standard version and the UPX-compressed version according to your needs.

## Adding a New Language

The project supports adding new languages through JSON files without modifying any C# code.

1. Copy [`en.json`](src/WinPortProxyTool/Localization/en.json) and create a new UTF-8 JSON file in the `src/WinPortProxyTool/Localization/` directory. Use a language tag as the filename, such as `fr.json` or `pt-BR.json`.

2. Set `name` to the language's native name (e.g., `Français`). Translate the text values under `strings` while keeping all keys unchanged. Missing keys automatically fall back to English, so incomplete translations are welcome. Do not leave untranslated text empty; simply omit the corresponding keys instead.

3. Preserve all numbered placeholders from the English template (e.g., `{0}`, `{1}`). You may change their order or reuse them as needed. Messages involving quantities use `{0}` as the quantity placeholder. The base key handles the general case, while an optional `.One` key can be provided for quantities exactly equal to 1. If only the base key is provided, it will also handle quantities of 1. Currently, the quantity formatting system does not support additional plural forms required by some other languages.

4. Run `dotnet build src/WinPortProxyTool.slnx` and launch the application. During main window initialization, the application validates localization files. Duplicate or unknown keys, empty text values, and invalid or mismatched placeholders will be reported as errors. Switch languages through the language menu and check the main window, search result counts (both singular and plural), and various dialogs to ensure there are no missing or incomplete translations.

All language JSON files are automatically embedded into the application during the build process. No C# code or project configuration changes are required, and no additional language files need to be distributed.

## Contributing

Bug reports, feature suggestions, code improvements, and language translations are all welcome!

You can report issues through [Issues](../../issues) or contribute to the project by submitting a Pull Request.

---

## License

This project is licensed under the [MIT License](LICENSE).

You are free to use, copy, modify, merge, publish, distribute, sublicense, and sell copies of this project, provided that the original copyright notice and license notice are retained.