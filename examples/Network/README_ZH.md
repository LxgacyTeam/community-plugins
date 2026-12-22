[English](README.md) | [Русский](README_RU.md) | [简体中文](README_ZH.md)

# Template.Network

连接前在 BCL 服务器和客户端上安装并启用相同版本的插件。生成一辆车并查看客户端的 BCL 日志。服务器通过 GEAPI `Vehicle.Spawned` 更新计数。PTAPI 通道 1 在 `Network.Ready` 后请求初始快照，通道 2 最多每秒推送一次已变化的计数。服务器校验空请求，客户端校验来源和数值格式。`ClientOptional` 允许未安装插件的玩家加入。若握手时插件处于禁用状态，请启用后重新连接。

## 构建

安装 .NET SDK 和 .NET Framework 4.7.2 引用程序集。将 `Directory.Build.props.example` 复制为 `Directory.Build.props` 并设置 `GameDir`，或者在构建时传入绝对路径。

```powershell
dotnet build Template.Network.csproj -c Release "-p:GameDir=D:/Games/MadOut2"
```

构建生成 `bin/Release/Template.Network.dll`。添加 `-p:CopyToPlugins=true` 可将 DLL 安装到本地游戏以供测试。

参阅[发布指南](../README_ZH.md#准备发布)并填写[管理器清单](manager/manifest.json)。
