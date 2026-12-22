[English](README.md) | [Русский](README_RU.md) | [简体中文](README_ZH.md)

# Template.Basic

在插件管理器中启用或禁用功能。启用时，插件会将 `General.Message` 写入 BCL 日志。配置和日志记录器由上下文提供，启用状态无需重启即可保存。

## 构建

安装 .NET SDK 和 .NET Framework 4.7.2 引用程序集。将 `Directory.Build.props.example` 复制为 `Directory.Build.props` 并设置 `GameDir`，或者在构建时传入绝对路径。

```powershell
dotnet build Template.Basic.csproj -c Release "-p:GameDir=D:/Games/MadOut2"
```

构建生成 `bin/Release/Template.Basic.dll`。添加 `-p:CopyToPlugins=true` 可将 DLL 安装到本地游戏以供测试。

参阅[发布指南](../README_ZH.md#准备发布)并填写[管理器清单](manager/manifest.json)。
