# LOCAL SETUP

Из games/livekiller запускать в PowerShell. Для настольного теста достаточно Windows с .NET Framework.

```powershell
./scripts/lab.ps1
./scripts/test-core.ps1
./markers/test.ps1
./backend/run.ps1 -Build
./scripts/test-link.ps1
```

Тест сети требует PowerShell 7.4+. Для мобильного клиента установить Unity 6.3 LTS с нужными модулями, выбрать client через Add в Unity Hub. После импорта открыть Arena → Prepare and open и нажать Play. Оставить Input Manager или Both. Для автоматизации закрыть редактор, задать UNITY_EDITOR и вызвать scripts/unity.ps1 Prepare, затем Smoke. В Bash использовать sh scripts/unity.sh Prepare. Файлы Generated заменяются генератором, индивидуальные изменения хранить в Game.asset и исходниках.
