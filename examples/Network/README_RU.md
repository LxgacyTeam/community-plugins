[English](README.md) | [Русский](README_RU.md) | [简体中文](README_ZH.md)

# Template.Network

Установите и включите одинаковую сборку на сервере и клиенте BCL до подключения. Создайте машину и проверьте журнал BCL на клиенте. Событие GEAPI `Vehicle.Spawned` обновляет счётчик на сервере. Канал PTAPI 1 запрашивает начальное значение при `Network.Ready`, а канал 2 отправляет изменившийся счётчик не чаще раза в секунду. Сервер принимает только пустой запрос, а клиент проверяет источник и формат числа. Уровень `ClientOptional` позволяет подключаться игрокам без плагина. Если плагин был отключён при согласовании возможностей, после включения переподключитесь.

## Сборка

Установите .NET SDK и reference assemblies .NET Framework 4.7.2. Скопируйте `Directory.Build.props.example` в `Directory.Build.props` и задайте `GameDir` или передайте абсолютный путь при сборке.

```powershell
dotnet build Template.Network.csproj -c Release "-p:GameDir=D:/Games/MadOut2"
```

Сборка создаёт `bin/Release/Template.Network.dll`. Параметр `-p:CopyToPlugins=true` скопирует DLL в локальную игру для проверки.

См. [подготовку релиза](../README_RU.md#подготовка-к-публикации) и [манифест менеджера](manager/manifest.json).
