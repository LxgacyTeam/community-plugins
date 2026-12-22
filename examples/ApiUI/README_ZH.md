[English](README.md) | [Русский](README_RU.md) | [简体中文](README_ZH.md)

# Template.ApiUI

通过插件启动器或 **Shift+F8** 打开计数器窗口。窗口使用 LegacyUIFramework。可在管理器的设置页切换提示，在控制页重新绑定快捷键或隐藏启动器项目。禁用功能时将关闭窗口。

## 构建

安装 .NET SDK 和 .NET Framework 4.7.2 引用程序集。将 `Directory.Build.props.example` 复制为 `Directory.Build.props` 并设置 `GameDir`，或者在构建时传入绝对路径。

```powershell
dotnet build Template.ApiUI.csproj -c Release "-p:GameDir=D:/Games/MadOut2"
```

构建生成 `bin/Release/Template.ApiUI.dll`。添加 `-p:CopyToPlugins=true` 可将 DLL 安装到本地游戏以供测试。

参阅[发布指南](../README_ZH.md#准备发布)并填写[管理器清单](manager/manifest.json)。
