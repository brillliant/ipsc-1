# ipsc-1 — MR-симулятор практической стрельбы IPSC/USPSA для Meta Quest 3

Платный тренажёр сухой тренировки. Игрок в своей комнате (passthrough) стреляет по стейджам из виртуального Glock 17; правый Touch Plus вставлен в печатный макет пистолета. Разработчик один.

Unity 6000.3.6f1, URP 17.3, Android (Quest), Meta XR SDK 201 (MRUK, Interaction SDK), OpenXR 1.16.1, Meta OpenXR 2.5.0. Пакет `com.xrdevelopment.practicalshooting`.

## Как работать с пользователем
- Отвечать по-русски, коротко и прямо, с таблицами для чисел. Мягкий тон, без мата.
- Не выдавать догадки за факты. Честно называть, что не проверено в очках.
- Неясно — задать вопрос. Инструкции давать по шагам: куда нажать.
- Команды для cmd — одной строкой.
- Сначала самое простое решение под текущую архитектуру. Менять только то, что просили.
- Пользователь тестирует на очках (APK), редактор Unity обычно открыт.

## Подробности (читать по теме задачи)
| Файл | Что внутри |
|---|---|
| `docs/status.md` | что сделано, что дальше, открытые вопросы |
| `docs/architecture.md` | сцена, скрипты, ход прогона, кнопки |
| `docs/menu-and-stages.md` | устройство меню Meta, формат стейджей, классифаеры, режимы |
| `docs/decisions.md` | принятые решения и причины |
| `docs/known-issues.md` | открытые проблемы, грабли Unity и Meta XR |
| `docs/build-and-deploy.md` | сборка, установка на Quest, логи |
| `docs/hardware-3d.md` | печатный макет: версии, пути, механизм, правила для моделей |
| `docs/tools.md` | все папки проекта, unityMCP, запуск, OpenSpec |
| `docs/marketing.md` | позиционирование и план продвижения |

## Где что лежит
- Игра: `D:\unity\ipsc-1` (здесь).
- 3D, рабочие файлы: `D:\DOKI\Cloud\MR oculus quest unity app`.
- 3D, файлы для печати: `D:\DOKI\AR projects\3d model FINAL tuned\new pistol_my_AI model`. Внутри с 26.12.2026 три папки: `1.0_базовая\v1.x`, `2.0_реверс\v2.x_grip`, `3.0_базовая с отдельным сбросом\v3.x`. В корень версии не класть.

## Структура
- `Assets/scripts/` — геймплей: `PistolScript`, `SlideScript`, `MagazineScript`, `HandScript`, `BulletScript` (пробоина + Destroy), `TargetScript` (реакция мишени: звук, падение поппера, reset), `Main` (ввод с контроллеров, старт/стоп), `HandednessService` (поза пистолета, левша). `FloorScript` (пол, калибровка) лежит в `Assets/`.
- `Assets/scripts/menu/` — `BuilderService` (расстановка, зоны, загрузка/сохранение стейджей, лупа Inspect), `MenuController` (кнопки меню, стейты), `CompetitionModeService` (прогон: команды, таймер, hintText/readyText), `ReadyStagesMenu`.
- `Assets/scripts/enum/StateEnum.cs` — режимы: расстановка объектов, Remove, MoveStage, DrawShootingZone, Inspect, StageRun.
- `Assets/prefubs/` — модели (имя префаба = ключ в prefabMap и в JSON стейджей, с суффиксом `(Clone)`): USPSA_target, USPSA_no_shot_target, USPSA_target_left/right/left_right_half_dark, ipsc_target_prefub, ipsc_target_noShot_prefub, USPSAMiniPopperPrefub, USPSAPopperPrefub, barrel2prefub, wallPrefub (8 ft), wall4Prefub (4 ft). Для каждого есть *Preview-префаб.
- `Assets/Resources/PresetStages/<Категория>/*.json` — готовые стейджи, кнопка в меню появляется по имени файла. Папка = пункт дропдауна категорий в панели Ready stages (сейчас `Classifiers`, 20 шт.); новая категория = новая папка + активированный пункт дропдауна с тем же названием в сцене. Пункты `All` и `Custom` (стейджи игрока из persistentDataPath) зашиты. Префикс `DRAFT_` = черновик.
- `Assets/Scenes/GameScene.unity` — единственная рабочая сцена. Меню — инстанс семплового префаба Meta. Сцены в `Samples` и `_Recovery` не трогать.

## Конвенции кода (пользователь на них настаивает)
- Звуки: `public AudioSource`-поля, назначаются в инспекторе, `PlayOneShot(clip)`. Не `GameObject.Find`, не `PlayClipAtPoint`, не `[HideInInspector]` на публичных полях.
- Новый объект для расстановки = поле Preview/Prefab в BuilderService + ссылка в сцене + запись в prefabMap + значение StateEnum + ветка в `BuilderService.Update` + choose-метод в MenuController + `isPlacementState` в CompetitionModeService + тайл меню.
- Стиль: K&R скобки, русские имена там, где уже есть (`установленныеМишени`, `пробоины`), методы lowerCamelCase.
- Делать «по аналогии с тем, как уже сделано»; настройки предпочитать коду («код — крайняя мера»); откатывать сразу, если пользователь просит.
- Без лишних абстракций, если в коде уже есть паттерн попроще.
- Код не компилируется локально: после правок просить Refresh (Ctrl+R) в Unity, при правке сцены — переоткрыть её без сохранения. Редактор может перезаписать правки с диска своей копией.
- Правка YAML сцены/префабов напрямую — рабочий приём; guid в .meta сохранять; сцена может быть в CRLF или LF — сохранять как есть.

## Инструменты
- unityMCP (MCP for Unity, CoplayDev, порт 6400): настройка, проверка и правила — `docs/tools.md`. Статус на 2026-12-19: **работает** в локальной сессии (вкладка Code), инструменты появляются через ~20 с после старта.
- Логи с очков: `adb logcat -s Unity`, полный путь к adb и буфер — `docs/build-and-deploy.md`.
- Git: рабочая ветка `develop`. Коммитить и пушить только по просьбе.

## Поддержка этих файлов
- В конце сессии обновить `docs/status.md`; новое решение — в `docs/decisions.md`, новая проблема — в `docs/known-issues.md`.
- Напечатана или собрана новая версия макета — обновить `docs/hardware-3d.md`.
- Расходятся документ и код — верить коду и поправить документ.
- Этот файл держать короче 200 строк.
