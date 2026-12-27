# Архитектура кода

Сверено с кодом 2026-12-19 (ветка `develop`, коммит ef357a2c). Своих скриптов около 3750 строк.

## Общая схема
- Одна сцена `Assets/Scenes/GameScene.unity`. Меню и игра переключаются через `SetActive`, чтобы не терять скан комнаты.
- Корневые объекты сцены: `MenuRoot`, `EnvironmentDepthManager`, `sounds`, `StageRoot`, `codeObject`, `[BuildingBlock] Passthrough`, `Telemetry`.
- На `codeObject` висят: `Main`, `FloorScript`, `MenuController`, `CompetitionModeService`, `BuilderService`, `RoundsCountController`, `HandednessService`.
- На `Glock17` — `PistolScript`, на его `Slide` — `SlideScript`, `BreakGrabByDistance` и `SlideGrabFilter` (кто может взять затвор рукой, см. known-issues 9).
- `Main.Start` находит пистолет по имени (`GameObject.Find("Glock17")`), собирает сервисы и отдаёт `PistolScript` в `CompetitionModeService.init`. Имена `Glock17`, `codeObject`, `MegaFloor`, `MagazineRoot`, `pushHandPoint`, `Slide` зашиты в коде: не переименовывать.
- Состояние игры — `CompetitionModeService.stateEnum` (`StateEnum`). Его сеттер включает подсветку пола в режимах расстановки.

## Скрипты (`Assets/scripts/`, `FloorScript` лежит в `Assets/`)
| Скрипт | За что отвечает |
|---|---|
| `Main` | ввод с левого контроллера, меню, старт/стоп, 90 Гц, отладочная сетка комнаты |
| `PistolScript` | выстрел, осечка, патронник, магазин, визуальная отдача, вибрация; прячет пистолет, пока контроллер не трекается |
| `SlideScript` | затвор: анимация выстрела, ручное оттягивание рукой, движение стиком, затворная задержка, показ пустого патронника |
| `MagazineScript` | вставка, фиксация, выпадение магазина; 15 патронов |
| `HandScript` | магазин в левой руке (взять/убрать), досылание ладонью |
| `BreakGrabByDistance` | отпускает затвор, когда рука отошла |
| `InsertPositionValidationScript` | проверка угла при вставке магазина |
| `HandednessService` | держит пистолет на позе контроллера, не даёт прыгать на руку; детектор дрейфа |
| `TrackingLossLabel` | на `codeObject`; метка `CenterEyeAnchor/canvas/tracking_loss`: состояние LOST / DRIFT / FROZEN, события JUMP и BACK, под ними история. Лог `[Tracking]` |
| `TrackingSignals` | на `codeObject`; каждый кадр измеряет позу контроллера с пистолетом и руки, даёт признаки метке и пишет `tracking_*.csv` в persistentDataPath (последние 5 запусков). Пороги в инспекторе |
| `PistolGripService` | `switchGrip(GripStyle)`: поза пистолета под прежний хват или reverse grip 2.0 (версия корпуса V5/V6 — в инспекторе; `GripPose`, `ReverseGripShell`) |
| `GripRayService` | `switchRay(GripStyle)`: правый луч родной или вдоль ствола (reverse grip) |
| `menu/SwitchLabels` | подписи переключателей `RedDotSwitch` и `TrackingSwitch` в главном меню; действие — второй обработчик в On Value Changed (`RedDot.SetActive`, `TrackingLossLabel.setShown`) |
| `menu/GripSwitchController` | переключатель Grip в главном меню, подсветка подписей |
| `FloorScript` | плоскость пола `MegaFloor` 40×40 м по MRUK, калибровка уровня |
| `BulletScript`, `TargetScript` | пробоина; звук с задержкой по расстоянию, падение и подъём поппера |
| `DepthMaskSetup` | параметры окклюзии для шейдеров, зона вокруг ствола без окклюзии |
| `ObjectData` | классы JSON стейджа (namespace `DefaultNamespace`) |
| `menu/BuilderService` | расстановка, удаление, зоны, лупа, сохранение/загрузка стейджей, панель описания (1327 строк) |
| `menu/CompetitionModeService` | команды судьи, таймер, подсказки |
| `menu/MenuController` | показ меню, кнопки, правый луч |
| `menu/ReadyStagesMenu`, `RoundsCountController`, `DraggableMenu`, `RayColorController`, `BodyLockedFollow` | список стейджей, режим патронов, перетаскивание меню, цвет луча, место появления меню |

## Прогон стейджа
1. Старт → «Load and make ready» → 7 с → «Are you ready?» → 2 с → «Stand by!» → случайно 2–4 с → сигнал, пошёл таймер.
2. Каждый выстрел обновляет время последнего выстрела. Оно и есть итог.
3. Стоп → «If you are finished, unload and show clear» → магазин вынут и затвор удержан назад 2 с с пустым патронником → «If clear, hammer down and holster».
4. Ствол направлен вниз (в пределах 25°) → «Range is clear», на экране «Your time».

## Стейджи
- Все объекты — дети `StageRoot`; позиции и повороты в JSON локальны к нему.
- Готовые: `Resources/PresetStages/<Категория>/*.json`. Пользовательские: `Application.persistentDataPath/<имя>.json`.
- При загрузке `StageRoot` ставится в 2 м перед игроком, высота пола — лучом вниз, затем включается режим `MoveStage`.
- Ключ объекта — имя префаба в `prefabMap`. Незнакомое имя пропускается с предупреждением в логе.

## Кнопки в коде
При открытом меню горят оба луча. Объекты и стейдж идут за лучом руки, нажавшей курок последней (`BuilderService.rayController`); нажатие, которое меняет руку, само ничего не ставит.

| Кнопка | Действие |
|---|---|
| Правый курок | выстрел / установка объекта / подтверждение |
| Правый grip | подтвердить установку стейджа (MoveStage) |
| B (правый) | сбросить магазин; в режиме расстановки — удалить все объекты |
| A (правый) | снять с затворной задержки |
| Правый стик вниз | оттянуть затвор |
| Левый курок | взять или убрать магазин в левой руке; при открытом меню — левый луч: клик и установка |
| Левый grip | старт/стоп прогона; в режиме MoveStage — подтвердить установку стейджа |
| Левый стик: нажатие / вверх / вниз | меню / сброс прогона / отладочная сетка |
| Y (левый) | стереть пробоины и магазины; выход из Inspect и Remove |

В редакторе: Space — выстрел, P — меню, O — старт/стоп, U — сброс магазина, X — магазин в руку, M — отладочная сетка.

## Графика
- URP 17.3, Vulkan. Свои шейдеры: `Assets/MyShaders/LitShader`, `Assets/MyShaders/MyEnvironmentDepth` (окклюзия по карте глубины).
- Вырез окклюзии `ExcludeOcclusionBox` — ребёнок `Glock17`, закрывает ствол и затвор. Место взято из исходной позы (старая модель, хват Standard) и не зависит от того, как контроллер стоит в корпусе.
- Коллиматор: `Slide/RedDot` (префаб `redDotPrefub`, в метрах, +Z к дулу), едет с затвором. Марку рисует шейдер `Custom/RedDotGlass`: точка там, где луч из глаза параллелен forward объекта `Glass`, поэтому нет параллакса. Точка и открытые прицелы пристреляны на 25 ярдов (22,86 м от дула). Открытые прицелы задаёт модель, поэтому под них повёрнут `bulletPoint` (направление пули, 0,2° вниз от ствола), а `Glass` повёрнут в ту же точку. Меняя дистанцию, пересчитывать оба поворота. Размер, цвет и свечение — в материале `RedDotGlass`. Выключить: снять галочку у `RedDot`.
- В сцене: окклюзия действует до 0,7 м; в редакторе `DepthMaskSetup` отключает свой объект.
