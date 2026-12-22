[English](README.md) | [Русский](README_RU.md) | [简体中文](README_ZH.md)

# Template.ApiUI

Open the counter in Plugin Launcher or press **Shift+F8**. The counter window uses LegacyUIFramework. In the manager, **Settings** controls hints and **Controls** lets you change the hotkey or hide the launcher entry. The Activation API closes the window when you disable the feature.

## Build

Install the .NET SDK and the .NET Framework 4.7.2 reference assemblies. Copy `Directory.Build.props.example` to `Directory.Build.props` and set `GameDir`, or pass the absolute path when building.

```powershell
dotnet build Template.ApiUI.csproj -c Release "-p:GameDir=D:/Games/MadOut2"
```

The build writes `bin/Release/Template.ApiUI.dll`. Add `-p:CopyToPlugins=true` to install the DLL in your local game for testing.

Use the [release guide](../README.md#prepare-a-release) to adapt [the manager manifest](manager/manifest.json).
