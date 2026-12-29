# Выпуск Shot Zone 1.0.0 в App Store

`node scripts/release.cjs doctor` показывает незакрытые пункты. Загрузка и отправка невозможны, пока список не пуст.

## Заполняет владелец

- [ ] Членство Apple Developer, принятые соглашения, Team ID. Bundle ID `com.lostbyte.shotzone` и запись приложения в App Store Connect создаются один раз вручную.
- [ ] `metadata/*/app.json`: `supportURL`, `privacyPolicyURL`, `supportContact`, `copyright`. Страницы собирает `prepare-metadata`, их нужно разместить на своём сайте.
- [ ] `compliance/*.json`: проверить ответы о возрасте и шифровании, указать `finalRating`, `usesNonExemptEncryption`, снять `draft`.
- [ ] `approvals.json`: права на имя и материалы, запись приложения, соглашения, проверка на iPhone (`model`, `ios`, `build`, `date`, `passed`).

## iPhone, сборка из Xcode

- [ ] Авиарежим: тренировка и выживание до победы и до поражения, реванш, сохранение рекордов после перезапуска.
- [ ] Камера: отказ, разрешение через настройки, блокировка экрана, звонок, сворачивание.
- [ ] Обе горизонтальные ориентации, вырез, левша, два пальца, вибрация, звук.
- [ ] 30 минут игры: FPS, память, нагрев в Instruments.
- [ ] Не менее трёх снимков на язык в `screenshots/en-US` и `screenshots/ru`, без людей в кадре.

## Отправка

- [ ] App Store Connect: бесплатно, iPhone, автоматический выпуск после одобрения. Для первой версии поля What's New нет.
- [ ] `validate-app` → `upload-appstore --confirm-upload` → прикрепить обработанную сборку → `submit-for-review --confirm-submit` → `check-release-status`.

Требования Apple, проверены 28.12.2026: сборка с iOS SDK 26; с апреля 2027 нужен SDK 27. С 16.11.2026 в анкете новые вопросы о возрасте, срок ответа 12.01.2027. [Требования](https://developer.apple.com/support/upcoming-requirements/) · [Отправка](https://developer.apple.com/app-store/submitting/)

Имя: точных совпадений в поиске App Store (US) не найдено. Это не проверка товарных знаков, а занятость имени покажет только App Store Connect.

## Сборка без своего Mac

Источник сборки — `feature/livekiller-1.1.0`, теги ставить на её коммит. `.github/workflows/livekiller-ios.yml`: тег `livekiller-1.0.0-check-1` собирает архив без подписи, тег `livekiller-1.0.0-upload-1` подписывает и загружает его в App Store Connect, если `release.cjs doctor` не находит блокеров. Для внутреннего теста есть тег `livekiller-1.0.0-testflight-1`: ему нужны только согласованное имя (`nameApproved` в `approvals.json` равно `title`), запись приложения и соглашения. Нужные секреты перечислены в начале файла, добавляет их владелец.

Unity в облаке не нужна: `scripts/unity.ps1 -Task IOS`, затем `bash scripts/cloud.sh send` кладёт проект Xcode в черновик релиза, а Mac сверяет его с коммитом тега.

## Обязательное обновление

Игра читает `release/ios/version.json` из ветки `feature/livekiller-1.1.0` на GitHub (задержка до 5 минут). Поднимать номер только тогда, когда новая сборка уже доступна для установки, иначе игроки останутся без игры:

- `testflight`: номер сборки, доступной в TestFlight;
- `store`: номер сборки, вышедшей в App Store.

Ноль ничего не закрывает. Ошиблись номером: вернуть прежний, игра откроется при следующей проверке. Ветку и файл не удалять и не переименовывать, пока есть установленные версии.
