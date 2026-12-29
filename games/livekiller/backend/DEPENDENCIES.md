# Зависимости backend

Зафиксированы по pom.xml и BOOT-INF/lib собранного JAR. Версии управляются BOM Spring Boot. Встроенные NOTICE и LICENSE сторонних JAR сохраняются. До распространения необходима повторная проверка транзитивных зависимостей, уведомлений, уязвимостей и условий образа Docker.

| Компонент | Версия | Назначение | Лицензия |
|---|---|---|---|
| [Spring Boot](https://github.com/spring-projects/spring-boot) / Spring Framework | 3.5.16 / 6.2.19 | Web MVC, JDBC, планирование | Apache-2.0 |
| [Apache Tomcat](https://tomcat.apache.org/) | 10.1.55 | HTTP, WebSocket | Apache-2.0 |
| [Jackson](https://github.com/FasterXML/jackson) | 2.21.4, annotations 2.21 | JSON | Apache-2.0 |
| [Flyway Core](https://github.com/flyway/flyway) | 11.7.2 | миграция | Apache-2.0 |
| [H2](https://www.h2database.com/) | 2.3.232 | временные результаты | MPL-2.0 или EPL-1.0 |
| [PostgreSQL JDBC](https://jdbc.postgresql.org/) / Flyway PostgreSQL | 42.7.11 / 11.7.2, BOM Spring Boot | постоянная база, если задан ARENA_DB | BSD-2-Clause / Apache-2.0 |
| [HikariCP](https://github.com/brettwooldridge/HikariCP) | 6.3.3 | пул JDBC | Apache-2.0 |
| [Logback](https://logback.qos.ch/) / [SLF4J](https://slf4j.org/) | 1.5.34 / 2.0.18 | журнал | EPL-1.0 или LGPL-2.1 / MIT |
| [JUnit Jupiter](https://junit.org/) | Spring Boot BOM, только тесты | проверки | EPL-2.0 |

Прочие встроенные компоненты — Log4j API и адаптер 2.24.3, SnakeYAML 2.4, Micrometer Commons и Observation 1.15.12, Jakarta Annotations 2.1.1. Образ Eclipse Temurin 21 JRE не входит в JAR. Проверка списка проводилась локально, без внешнего сканера.
