# Сборка LiveKiller на Mac

Архив LiveKiller-iOS-source.zip переносит только исходники и релизные материалы. Распакуйте на собственном Mac и откройте Terminal в папке livekiller. Для разработки в репозитории используйте games/livekiller.

1. Установите Unity 6000.3.0f1 с iOS Build Support и активируйте редактор в Hub. Установите Node.js 18+ и Xcode 26+ с iOS SDK 26+. Завершите первый запуск Xcode. Разрешите загрузку зависимостей Unity. Для проверки без подписи выполните первые три команды после задания UNITY_EDITOR.
2. В Xcode выберите существующую команду. Проверьте, свободен ли com.lostbyte.livekiller или принадлежит ли он этому приложению. Если нужен другой идентификатор, измените release/ios/config.json. Зарегистрируйте отдельное приложение и подготовьте подпись в связке ключей Mac. Не заменяйте профили других проектов.
3. Задайте LK_TEAM_ID в окружении. Для повторных запусков с нового Mac или без предыдущего счётчика задайте LK_BUILD_NUMBER больше уже отправленных номеров. Автоматический счётчик хранится только в builds/testflight/counter.json.

```bash
export UNITY_EDITOR="/Applications/Unity/Hub/Editor/6000.3.0f1/Unity.app/Contents/MacOS/Unity"
bash scripts/ios.sh validate-ios-project
bash scripts/ios.sh check-ios-environment
bash scripts/ios.sh run-ios-tests
# После настройки команды подписи
node scripts/release.cjs export-ios
node scripts/release.cjs archive-ios
node scripts/release.cjs export-ipa
node scripts/release.cjs validate-app
```

Сборка запускает тест Play Mode, подготовку параметров XR, повторный запуск Unity с iOS, экспорт, архивирование и локальную проверку. Редактор нужно закрыть до запуска. При интерактивной проверке выбрать iOS и Arena → Prepare and open. Проверить Active Input Handling = Both, ARKit в XR Plug-in Management, ввод и поддержку камеры. Проверить итоговый Privacy Report, локализации и значок. Не передавать ключи через чат.

Ожидаемые выходы после успешной сборки

- builds/ios/Unity-iPhone.xcodeproj
- builds/testflight/1.0.0-1/LiveKiller.xcarchive
- builds/testflight/1.0.0-1/export/*.ipa
- builds/testflight/1.0.0-1/dSYMs.zip и report.json

Для другого номера заменить суффикс -1. Внешняя проверка и отправка отключены по умолчанию. Только после отдельного разрешения, с настроенным altool и ключом App Store Connect вне проекта выполнить по очереди

```bash
node scripts/release.cjs doctor
node scripts/release.cjs upload-appstore --confirm-upload
node scripts/release.cjs submit-for-review --confirm-submit
node scripts/release.cjs check-release-status
```

[Подпись](../release/ios/signing/README.md) · [Чек-лист выпуска](../release/ios/RELEASE_CHECKLIST.md) · [Результаты этапа](../release/ios/reports/PHASE_02.md)
