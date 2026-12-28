# Подготовка локальной подписи

Запускать из games/livekiller. Нужны доверенный Mac, Xcode 26 или новее с iOS SDK 26+, Node.js 18+ и активированный редактор из client/ProjectSettings/ProjectVersion.txt с iOS Build Support. Для Smoke требуется графический сеанс. Перед запуском закрыть Unity.

1. В Xcode открыть Settings → Accounts и авторизоваться напрямую. В Developer проверить действующее членство, права на подпись, доступность идентификатора из config.json в своей команде и соответствие отдельной записи приложения в App Store Connect. Не менять идентификаторы существующих приложений.
2. Проверить доступ к ключам подписи и подходящим профилям в Xcode. Используется Automatic Signing с уже доступными ресурсами. Скрипт не вызывает создание или отзыв сертификатов и не передаёт флаг автоматического обновления профилей. Если нужного профиля нет, остановиться на этапе архива или экспорта и подготовить именно его в Xcode.
3. Указать в окружении UNITY_EDITOR и LK_TEAM_ID по шаблону BuildEnvironment.example. Не добавлять заполненные значения в Git. Перед первой сборкой сверить последний номер в App Store Connect. Если нужно, задать LK_BUILD_NUMBER больше использованного. Локальный счётчик в builds/testflight/counter.json резервирует номер перед экспортом, включая неудачные попытки. В другой рабочей копии, после очистки builds или в CI нужно задать уникальный возрастающий номер самостоятельно.

## Проверка и сборка

```bash
node --test scripts/ios.test.cjs
bash scripts/ios.sh validate-ios-project
bash scripts/ios.sh check-ios-environment
bash scripts/ios.sh prepare-testflight
bash scripts/ios.sh generate-release-report
```

Команда prepare-testflight вызывает Smoke, экспорт Unity, архив Release ARM64 для iPhone, упаковку dSYM, экспорт App Store Connect и локальную проверку IPA. Вызовы по отдельности возможны в том же порядке через run-ios-tests, export-unity-ios, archive-ios, export-ipa и validate-ipa. Для исходников и проверок на Windows заменить bash scripts/ios.sh на node scripts/ios.cjs.

Каталог builds/ios содержит Xcode-проект Unity-iPhone. Подкаталог builds/testflight/версия-номер содержит LiveKiller.xcarchive, dSYMs.zip, export, отчёт report.json и служебные файлы. Экспорт в существующую неизвестную папку запрещён. Предыдущий экспорт скрипта переносится рядом с архивом предыдущей сборки. После прерванной сборки сохранить вручную свои правки проекта и проверить, что процесс остановлен, прежде чем снять оставшуюся блокировку builds/testflight/lock. Команда generate-release-report до первой сборки записывает только проверку входных файлов. Позже она показывает путь к обновляемому по шагам отчёту. Не публиковать эту директорию или журналы инструментов.

## Внешние действия только по отдельному разрешению

Проверка Apple передаёт бинарник Apple. Она не включена в локальную подготовку. Для двух следующих команд требуется разрешённый доступ altool к App Store Connect и предварительно настроенные вне репозитория ASC_KEY_ID и ASC_ISSUER_ID. Ключ доступен только инструменту Apple через штатное локальное расположение. Пароль Apple ID не передаётся. Для проверки прав, статуса программы и доступности Bundle ID нужен реальный вход в аккаунт.

```bash
bash scripts/ios.sh validate-ipa --apple
```

Только после положительной валидации этой же IPA и отдельного разрешения на загрузку выполнить

```bash
bash scripts/ios.sh upload-testflight --confirm-upload
```

При изменении IPA потребуется повторная валидация. Успех команды означает приём запроса загрузки. Обработку, проверку шифрования и доступность тестировщикам подтверждает App Store Connect. Рассылка приглашений и публикация не автоматизированы. Для анализа сбоев сохранить архив и символы конкретной сборки, открыть Crashes в Xcode Organizer и проверить сопоставление UUID через dwarfdump --uuid.

## CI

Шаблон ../ci/macos.yml.example отключён. Он рассчитан на одобренную частную копию и изолированный локальный runner владельца. Не подключать к публичным PR. Проверить разрешение на использование CI, ограничения окружения approved-ios-build, права доступа и нумерацию до активации. Встроенной доставки в Apple и загрузки артефактов на сторонние серверы нет.

[Требования SDK](https://developer.apple.com/support/upcoming-requirements/) · [Загрузка через altool](https://developer.apple.com/help/app-store-connect/manage-builds/upload-builds/) · [Архивирование и проверка](https://developer.apple.com/documentation/xcode/distributing-your-app-for-beta-testing-and-releases)
