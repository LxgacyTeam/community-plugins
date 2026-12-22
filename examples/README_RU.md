[English](README.md) | [Русский](README_RU.md) | [简体中文](README_ZH.md)

# BCL plugin templates

Самостоятельные шаблоны для MadOut2 PC 9.4, BepInEx 5, BCL 1.5.0 и .NET Framework 4.7.2.

| Template | Example |
| --- | --- |
| [Basic](Basic/README_RU.md) | Настройки, журнал и Activation API. Без окна. |
| [ApiUI](ApiUI/README_RU.md) | Окно LegacyUIFramework, лаунчер, переназначаемый хоткей, настройки в менеджере и подсказки. |
| [Network](Network/README_RU.md) | События на сервере, RPC для получения состояния и обновления от сервера клиентам. |

## Подготовка к публикации

1. Скопируйте папку выбранного шаблона. Задайте уникальный GUID BepInEx и обновите имя, версию и автора в коде, проекте и манифесте менеджера.
2. Синхронизируйте минимальную версию BCL, уровень взаимодействия и оба номера протокола в `manager/manifest.json` с `[BepInDependency]` и `[LegacyPluginApi]`. Версия API задаёт контракт BCL, а `pluginProtocolVersion` — формат сетевого обмена вашего плагина.
3. Упакуйте DLL плагина в ZIP по пути `BepInEx/plugins/<ИмяПлагина>/<ИмяПлагина>.dll`. Включите зависимости самого плагина. DLL игры, BepInEx, BCL и LegacyUIFramework берутся из установленной игры.
4. Поместите метаданные `manager/` в `plugins/<ИмяПлагина>/manager/` репозитория. Укажите сайт проекта, пути к README и архивам, платформы, размер в байтах и дату выпуска в секундах Unix. При наличии изображения задайте `preview`. В шаблонах пути к архивам обозначают структуру будущего релиза. Перед публикацией подставьте реальные пути.
5. После добавления архива или указания ссылки на опубликованный пакет запустите `python tools/build_pluginsdb.py` из корня репозитория.

См. [требования к публикации](../README.md#publication-requirements) и [справочник BCL API](https://github.com/LxgacyTeam/BigCityLegacy/blob/main/docs/ru-RU/dev-docs/README.md). [Старый пример UI](UI/README_RU.md) остаётся доступен для справки.
