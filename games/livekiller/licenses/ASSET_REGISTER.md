# Игровые материалы

Forge.cs собирает мух из моделей FLY и генерирует мишень. OrbitPulse формирует следы. Hall рисует виртуальный зал шейдером, без текстур. Эффекты и звуки обращения с оружием создаёт код (`client/Assets/Audio`), выстрелы записаны, см. ниже. Векторные метки находятся в markers. Авторская реализация создана в рамках LK-001. Моделей ML, музыки и шрифтов нет. Интерфейс использует системные средства Windows или Unity.

## LK-ART-001, коллекция оружия

| Ресурс | Происхождение | Права |
| --- | --- | --- |
| LK-W01…LK-W10: модели и текстуры | Готовые модели десяти авторов Sketchfab, выбор и загрузка одобрены владельцем 28.12.2026. Авторы, ссылки и изменения: [LICENSES.md](../assets-source/weapons/LICENSES.md) | CC BY 4.0: коммерческое использование разрешено, автора указывать обязательно |
| Форма кисти: `assets-source/weapons/hand_cc0.npz` | Blender Studio, Human Base Meshes 1.4.1, «Hand - Realistic», blender.org, загрузка одобрена владельцем 28.12.2026 | CC0: коммерческое использование без условий |
| LK_Hands: перчатка, рукав, текстуры, скелет, клипы, материалы SCAR, AUG и дерева | Скрипты `assets-source/weapons/*.py` в Blender 4.5 (Claude) | LostByte |
| Руки игрока: `Weapons/Hands/Bare`, `Olive`, `Black`, `Grips` | Основа: Blender Studio, Human Base Meshes 1.4.1, «Body Male - Realistic» (Dan Ulrich), blender.org. Скелет, хваты, перчатки, текстуры, клипы пистолета: LostByte (Claude) в Blender 4.5, исходники в закрытой студии анимации проекта, HANDS-01 | Основа CC0: коммерческое использование без условий; остальное LostByte |
| LK-W00, мухобойка: модель, текстуры, клипы | Скрипт `assets-source/weapons/swatter.py` в Blender 4.5 (Claude), кисть из строки выше | LostByte |
| Названия | В игре и App Store только вымышленные (`catalog.json`, publicName) | Реальные названия лишь для указания источника |

## Насекомые

| Ресурс | Происхождение | Права |
| --- | --- | --- |
| FLY-01…FLY-07: модели, текстуры, скелеты, крылья | Скрипт `assets-source/insects/insects.py` в Blender 4.5 (Claude), без чужих моделей и фотографий | LostByte |
| Замок, дужка, пятно света, капли (`Resources/Hud`) | `assets-source/hud/draw.cjs` | LostByte |
| Значки, панели и кнопки боя и меню (`Resources/Hud`) | `assets-source/hud/draw.cjs` | LostByte |
| Монета, полёт монет, комната и мухи меню (`Resources/Menu`) | `assets-source/menu/*.py` в Blender 4.5 | LostByte |
| Тридцать картинок заданий (`Resources/Missions`) | `assets-source/menu/missions.py` в Blender 4.5: свои сцены, утверждённые модели FLY-01…06 и N01…03, существа Specimens 02…12 и змея `Resources/Beasts/SP-08` | LostByte |
| Миниатюры оружия `Resources/Menu/Gun-*` | Снимки моделей самой игры (`Capture/Shots.cs -thumbs`) | Права моделей, см. выше |
| Шрифт Roboto (`Resources/Fonts`) | Google | Apache License 2.0 |

## Звук

| Ресурс | Происхождение | Права |
| --- | --- | --- |
| LK-W01…LK-W10, по 3 выстрела (`client/Assets/Resources/Audio`) | The Free Firearm Sound Library, opengameart.org, загрузка одобрена владельцем 28.12.2026. Обработка: `assets-source/audio/shots.py`, там же указано, какая запись взята для какой модели | CC0: коммерческое использование без условий |
| Перезарядка, смена, пусто, осмотр и остальные звуки каждой модели, сигналы, дроны, зал | Синтез в коде: `EquipmentSound.cs`, `GameAudio.cs` | LostByte |

Авторы показаны в игре: Настройки → Авторы 3D-моделей. Клейма и логотипы стёрты. Подлинность авторства загруженных на Sketchfab моделей проверить нельзя; форма реального оружия может быть предметом товарных знаков, это решает владелец.
