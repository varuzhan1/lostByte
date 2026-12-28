# Техническая конфигурация

Unity 6000.3.0f1 с Built-in Render Pipeline. Ввод Both для IMGUI, Touch и AR. Для iOS в manifest.json указаны AR Foundation и Apple ARKit XR Plugin 6.1.1, XR Management 4.5.0 и Input System 1.11.2. Пакеты требуют проверки в Unity Package Manager. Профиль iPhone задаётся в release/ios/config.json. Условия сборки — [IOS_BUILD](IOS_BUILD.md). Android сохраняет локальную конфигурацию. Сервер разработки требует Java 21+ и Maven.
