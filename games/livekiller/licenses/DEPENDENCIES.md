# Зависимости

[Таблица сервера](../backend/DEPENDENCIES.md). Клиент рассчитан на [Unity 6000.3](https://unity.com/releases/editor/archive) и встроенные модули 1.0.0 из [manifest.json](../client/Packages/manifest.json), лицензия Unity. Симулятор использует .NET Framework из Windows и Segoe UI без упаковки шрифта. В тестах используются локальные .NET и PowerShell. Разрешения на коммерческую поставку отдельно не подтверждались.

LK-002 · [AR Foundation](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.1/manual/index.html) 6.1.1, Apple ARKit XR Plugin 6.1.1, XR Management 4.5.0 и Input System 1.11.2. Проверить LICENSE.md, NOTICE и транзитивные версии каждого пакета после первого разрешения зависимостей через UPM. Включение в манифест не означает проведённую проверку бинарников.

LK-003 · Только для проверок, в игру не входят: [Microsoft.Net.Compilers.Toolset](https://www.nuget.org/packages/Microsoft.Net.Compilers.Toolset/4.11.0) 4.11.0, MIT; Blender 4.5.6, GPL, рендер контрольных кадров.
