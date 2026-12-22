# Community Plugins for BigCityLegacy

This is a official repository of community created plugins for [BigCityLegacy](https://github.com/LxgacyTeam/BigCityLegacy)

> [!WARNING]
> LegacyTeam has no involvement in the development of the plugins hosted here. We are only responsible for publishing them via official BigCityLegacy channels.

Want to add your plugin here? Contact us in [Telegram](https://t.me/BigCityLegacy)

---

## Plugins list


| Plugin name         | Author     | Version | Supported Platforms | About                                                   | Download link        |
| ------------------- | ---------- | ------- | ------------------- | ------------------------------------------------------- | -------------------- |
| EnhancedCarTuning   | LegacyTeam | 1.1.1   | Windows, Linux      | [Link](https://github.com/LxgacyTeam/EnhancedCarTuning) | [Windows](https://github.com/LxgacyTeam/EnhancedCarTuning/releases/download/1.1.1/EnhancedCarTuning-1.1.1-windows.zip), [Linux](https://github.com/LxgacyTeam/EnhancedCarTuning/releases/download/1.1.1/EnhancedCarTuning-1.1.1-linux.zip) |
| LegacyMapExpansion  | zzest()    | 1.0.1   | Windows, Linux      | [Link](https://github.com/zzest-dev/LegacyMapExpansion) | [Windows](https://github.com/zzest-dev/LegacyMapExpansion/releases/download/1.0.1/LegacyMapExpansion-1.0.1-windows.zip), [Linux](https://github.com/zzest-dev/LegacyMapExpansion/releases/download/1.0.1/LegacyMapExpansion-1.0.1-linux.zip) |
| RadioReplacer       | Mr_Dodep   | 3.0.0   | All                 | [Link](./plugins/RadioReplacer/README.md)               | [Universal](https://raw.githubusercontent.com/LxgacyTeam/community-plugins/refs/heads/main/plugins/RadioReplacer/releases/RadioReplacer-3.0.0.zip) |
| CinematicCameraPlus | Mr_Dodep   | 5.0.0   | All                 | [Link](./plugins/CinematicCameraPlus/README.md)         | [Universal](https://raw.githubusercontent.com/LxgacyTeam/community-plugins/refs/heads/main/plugins/CinematicCameraPlus/releases/CinematicCameraPlus_5.0.0.zip) |
| WinterPack          | dvwhrf     | 1.0.0   | Windows             | [Link](./plugins/WinterPack/README.md)                  | [Windows](https://raw.githubusercontent.com/LxgacyTeam/community-plugins/refs/heads/main/plugins/WinterPack/releases/WinterPack-1.0.1.zip) |
| AdvancedHUD         | Mr_Dodep   | 1.4.0   | All                 | [Link](./plugins/AdvancedHUD/README.md)                 | [Universal](https://raw.githubusercontent.com/LxgacyTeam/community-plugins/refs/heads/main/plugins/AdvancedHUD/releases/AdvancedHUD-1.4.0.zip) |
| DriftConsole        | 一只 car   | 1.2.2   | All                 | [Link](./plugins/DriftConsole/README.md)                 | [Universal](https://raw.githubusercontent.com/LxgacyTeam/community-plugins/refs/heads/main/plugins/DriftConsole/releases/DriftConsole-1.2.2.zip) |
| EnhancedChaseCamera | LegacyTeam  | 2.3.1   | All                | [Link](./plugins/EnhancedChaseCamera/README.md)          | [Universal](https://raw.githubusercontent.com/LxgacyTeam/community-plugins/refs/heads/main/plugins/EnhancedChaseCamera/releases/EnhancedChaseCamera-2.3.1.zip) |
| SpeedometerMod      | UserRP, 一只 car   | 1.3.1   | All         | [Link](./plugins/SpeedometerMod/README.md)                | [Universal](https://raw.githubusercontent.com/LxgacyTeam/community-plugins/refs/heads/main/plugins/SpeedometerMod/releases/SpeedometerMod-1.3.1.zip) |

---

## Installation
Download plugin zip and extract it to root game folder (MadOut2 PC 9.4 with BigCityLegacy)

---

## Plugin development

Start with [Basic](./templates/Basic/README.md) for a plugin without UI, [ApiUI](./templates/ApiUI/README.md) for a window with Native UI registration, or [Network](./templates/Network/README.md) for GEAPI events and PTAPI synchronization. Each template includes a Plugin Manager manifest.

### Publication requirements

- Declare the BepInEx dependency on BCL and the Plugin API contract in your plugin class. Keep the manager manifest in sync with those declarations.
- Implement the Activation API so the manager can enable and disable the feature.
- Use LegacyUIFramework for plugin interfaces.
- Register gameplay hotkeys through Native UI's `RegisterHotkey` when they open the plugin UI or change plugin state. Shortcuts scoped to an already open plugin interface, such as editor commands, may be handled locally.
- Use PTAPI for plugins that synchronize data over the network.

Use the other BCL APIs where they fit your plugin. See the [template setup and packaging guide](./templates/README.md).


## In-game manager catalog

Each plugin has a `manager/manifest.json`, localized `readme-ru.md` / `readme-en.md`, and optional `preview.png`. Download URLs may refer to external repositories. The root `pluginsdb.json` is generated with `python tools/build_pluginsdb.py`; CI regenerates it after manager metadata changes. `python tools/build_pluginsdb.py --check` validates freshness. GUID/version must match the actual plugin DLL, rather than the archive filename.
