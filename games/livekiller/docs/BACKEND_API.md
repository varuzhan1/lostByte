# BACKEND API

[OpenAPI](../backend/openapi.json) и [запуск](../backend/README.md). POST /guest, /create, /join/{code}, /leave. GET /profile, /state, /history, /stats. Проверки /health и /metrics. Игроки и комнаты находятся в оперативной памяти, Flyway создаёт таблицу итогов в H2. Выбор H2 позволяет локально проверить JAR без Docker. Постоянной истории после перезапуска нет.
