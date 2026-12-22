[English](README.md) | [Русский](README_RU.md) | [简体中文](README_ZH.md)

# BCL plugin templates

Independent templates for MadOut2 PC 9.4, BepInEx 5, BCL 1.5.0 and .NET Framework 4.7.2.

| Template | Example |
| --- | --- |
| [Basic](Basic/README.md) | Settings, logging and Activation API. No window. |
| [ApiUI](ApiUI/README.md) | LegacyUIFramework window, launcher, rebindable hotkey, manager settings and hints. |
| [Network](Network/README.md) | Server game events, snapshot RPC and server-to-client updates. |

## Prepare a release

1. Copy the chosen folder to start your project. Set a unique BepInEx GUID and update the name, version and author in the source, project and manager manifest.
2. Keep the BCL minimum version, feature level and both protocol fields in `manager/manifest.json` aligned with `[BepInDependency]` and `[LegacyPluginApi]`. The API protocol describes the BCL API contract, while `pluginProtocolVersion` describes your own wire format.
3. Place the built plugin DLL in a ZIP rooted at `BepInEx/plugins/<PluginName>/<PluginName>.dll`. Include any dependencies specific to your plugin. Game DLLs, BepInEx, BCL and LegacyUIFramework come from the game installation.
4. Put your `manager/` metadata under `plugins/<PluginName>/manager/` in the community repository. Set the project website, README paths, download paths, platform list, size in bytes and release timestamp in Unix seconds. Set `preview` to an image path if you have one. The template download paths show the intended layout and must be replaced with actual package paths before release.
5. After adding the release package or configuring a published URL, run `python tools/build_pluginsdb.py` from the repository root.

See the [publication requirements](../README.md#publication-requirements) and the [BCL API reference](https://github.com/LxgacyTeam/BigCityLegacy/blob/main/docs/en-US/dev-docs/README.md). The [legacy UI example](UI/README.md) is available for reference.
