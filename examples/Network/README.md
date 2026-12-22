[English](README.md) | [Русский](README_RU.md) | [简体中文](README_ZH.md)

# Template.Network

Install and enable the same build on a BCL server and a BCL client before connecting. Spawn a vehicle and watch the client BCL log. GEAPI `Vehicle.Spawned` updates the server's counter. PTAPI channel 1 supplies an initial snapshot on `Network.Ready`, and channel 2 pushes changed counts at most once per second. The server validates the empty RPC payload, and clients accept bounded numeric updates from the upstream peer. `ClientOptional` allows players without this plugin to join. Reconnect after enabling a plugin that was disabled during negotiation.

## Build

Install the .NET SDK and the .NET Framework 4.7.2 reference assemblies. Copy `Directory.Build.props.example` to `Directory.Build.props` and set `GameDir`, or pass the absolute path when building.

```powershell
dotnet build Template.Network.csproj -c Release "-p:GameDir=D:/Games/MadOut2"
```

The build writes `bin/Release/Template.Network.dll`. Add `-p:CopyToPlugins=true` to install the DLL in your local game for testing.

Use the [release guide](../README.md#prepare-a-release) to adapt [the manager manifest](manager/manifest.json).
