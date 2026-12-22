[English](README.md) | [Русский](README_RU.md) | [简体中文](README_ZH.md)

# Template.Basic

Включайте и отключайте функцию в менеджере плагинов. При включении плагин пишет `General.Message` в журнал BCL. Настройки и журнал доступны через контекст. Состояние активации сохраняется без перезапуска игры.

## Сборка

Установите .NET SDK и reference assemblies .NET Framework 4.7.2. Скопируйте `Directory.Build.props.example` в `Directory.Build.props` и задайте `GameDir` или передайте абсолютный путь при сборке.

```powershell
dotnet build Template.Basic.csproj -c Release "-p:GameDir=D:/Games/MadOut2"
```

Сборка создаёт `bin/Release/Template.Basic.dll`. Параметр `-p:CopyToPlugins=true` скопирует DLL в локальную игру для проверки.

См. [подготовку релиза](../README_RU.md#подготовка-к-публикации) и [манифест менеджера](manager/manifest.json).
