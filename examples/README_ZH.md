[English](README.md) | [Русский](README_RU.md) | [简体中文](README_ZH.md)

# BCL plugin templates

适用于 MadOut2 PC 9.4、BepInEx 5、BCL 1.5.0 和 .NET Framework 4.7.2 的独立模板。

| Template | Example |
| --- | --- |
| [Basic](Basic/README_ZH.md) | 配置、日志和 Activation API，无窗口。 |
| [ApiUI](ApiUI/README_ZH.md) | LegacyUIFramework 窗口、启动器、可重新绑定的快捷键、管理器设置和提示。 |
| [Network](Network/README_ZH.md) | 服务器游戏事件、状态快照 RPC 和服务器向客户端推送更新。 |

## 准备发布

1. 复制所选模板文件夹。使用唯一的 BepInEx GUID，并在源代码、项目文件和管理器清单中更新名称、版本与作者。
2. 保持 `manager/manifest.json` 中的 BCL 最低版本、功能级别和协议版本与 `[BepInDependency]`、`[LegacyPluginApi]` 一致。API 协议代表 BCL 接口契约，`pluginProtocolVersion` 代表插件自身的通信格式。
3. 将插件 DLL 按 `BepInEx/plugins/<插件名>/<插件名>.dll` 路径打包到 ZIP 中，并包含插件专有依赖。游戏 DLL、BepInEx、BCL 和 LegacyUIFramework 由游戏安装提供。
4. 将 `manager/` 元数据放在仓库的 `plugins/<插件名>/manager/` 下。填写项目网站、README 和下载路径、平台、字节大小以及 Unix 秒级时间戳。有预览图时填写 `preview`。模板中的下载路径仅演示目录结构，发布时请填写实际路径。
5. 添加压缩包或已发布的下载链接后，从仓库根目录运行 `python tools/build_pluginsdb.py`。

参阅[发布要求](../README.md#publication-requirements)和 [BCL API 参考](https://github.com/LxgacyTeam/BigCityLegacy/blob/main/docs/zh-CN/dev-docs/README.md)。[旧版 UI 示例](UI/README_ZH.md)可供参考。
