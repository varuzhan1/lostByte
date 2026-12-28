# ANDROID BUILD

Windows, Unity Hub, редактор 6000.3.0f1 с Android Build Support, SDK, NDK и OpenJDK. Закрыть редактор. Запуск из каталога игры.

```powershell
$env:UNITY_EDITOR='C:\Program Files\Unity\Hub\Editor\6000.3.0f1\Editor\Unity.exe'
./scripts/unity.ps1 Prepare
./scripts/unity.ps1 Smoke
./scripts/unity.ps1 Android
adb devices
adb install -r builds/arena.apk
```

Последнюю команду выполнять для своего подключённого телефона после разрешения отладки. Проверить запись разрешений в итоговом манифесте и работу игрового цикла. Сборка Development ARM64, не для магазина. Лог builds/Android.log.
