[English](README.md) | [Русский](README_RU.md) | [简体中文](README_ZH.md)

# Template.Basic

Enable or disable the feature from the Plugin Manager. Enabling writes the configured `General.Message` to the BCL log. The context owns the settings and logger, and the activation setting is saved without restarting the game.

## Build

Install the .NET SDK and the .NET Framework 4.7.2 reference assemblies. Copy `Directory.Build.props.example` to `Directory.Build.props` and set `GameDir`, or pass the absolute path when building.

```powershell
dotnet build Template.Basic.csproj -c Release "-p:GameDir=D:/Games/MadOut2"
```

The build writes `bin/Release/Template.Basic.dll`. Add `-p:CopyToPlugins=true` to install the DLL in your local game for testing.

Use the [release guide](../README.md#prepare-a-release) to adapt [the manager manifest](manager/manifest.json).
