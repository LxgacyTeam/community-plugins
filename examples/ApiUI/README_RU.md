[English](README.md) | [Русский](README_RU.md) | [简体中文](README_ZH.md)

# Template.ApiUI

Откройте счётчик через лаунчер плагинов или сочетанием **Shift+F8**. Окно построено на LegacyUIFramework. Во вкладке менеджера **Настройки** можно отключить подсказки, а в **Управлении** — переназначить клавиши или скрыть пункт лаунчера. При деактивации окно закрывается.

## Сборка

Установите .NET SDK и reference assemblies .NET Framework 4.7.2. Скопируйте `Directory.Build.props.example` в `Directory.Build.props` и задайте `GameDir` или передайте абсолютный путь при сборке.

```powershell
dotnet build Template.ApiUI.csproj -c Release "-p:GameDir=D:/Games/MadOut2"
```

Сборка создаёт `bin/Release/Template.ApiUI.dll`. Параметр `-p:CopyToPlugins=true` скопирует DLL в локальную игру для проверки.

См. [подготовку релиза](../README_RU.md#подготовка-к-публикации) и [манифест менеджера](manager/manifest.json).
