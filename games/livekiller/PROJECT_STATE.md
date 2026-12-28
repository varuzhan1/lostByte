# Shot Zone (рабочее имя LiveKiller) 1.0.0 · проект для Xcode собирается, IPA ещё нет

28.12.2026. Основная ветка `feature/livekiller-1.1.0`. Десять реалистичных моделей оружия стоят в игре вместо бластеров. Игра собрана в Unity 6000.3.0f1 для Windows и пройдена ботом в обоих режимах на двух языках. **Сборки IPA и отправки в Apple не было**: нужны Mac (или GitHub Actions), Team ID и ключ App Store Connect. На iPhone игра не запускалась. **Публикация остановлена владельцем до его повторной проверки и явного одобрения.** Дуэль 1 на 1 (до двух побед) входит в первый выпуск; для телефонов нужен размещённый HTTPS-сервер. Проверка на компьютере: `scripts/preview.ps1`.

- Что не даёт выпустить: `node scripts/release.cjs doctor`
- Проверки: `node scripts/release.cjs run-tests` · [результаты](docs/TEST_REPORT.md)
- Дальше: [сборка на Mac](docs/IOS_BUILD.md) → [чек-лист выпуска](release/ios/RELEASE_CHECKLIST.md)
