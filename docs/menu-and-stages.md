# Меню, стейджи, классифаеры, режимы

Разделы перенесены дословно из прежнего CLAUDE.md (2026-11-02).

## Меню (семпловый префаб Meta)
- Инстанс `ContentUIExample-HorizonOS3` (PrefabInstance 1471377434), сам префаб в PackageCache, в Assets его нет. Кнопки = overrides вложенных тайлов. Тайл = Toggle; onValueChanged дёргается и при включении, и при выключении.
- Подсветка нажатого и группа сделаны конфигом в сцене: Toggle.m_Group → ToggleGroup на Content (added component), AnimatorOverrideLayerWeigth добавлен каждому тайлу (в варианте Regular он удалён), аниматор — `Assets/animation/TileToggle_Dark.controller` через тему `Assets/animation/UITheme_Tiles_Dark.asset` (UIThemeManager иначе перекрывает контроллер). У Toggle в префабе isOn=1 по умолчанию — override m_IsOn 0 обязателен.
- Колонка действий справа: LayoutElement ignoreLayout + ручной RectTransform. Запасных тайлов в сетке два.
- Подробности и id — в памяти агента (`menu-meta-sample-prefab`).

## Стейджи и классифаеры
- JSON: `objectDataList` (prefabName, position, rotation — локально к stageRoot), `shootingZones` (полилинии), `startMarks` (две точки под ноги). Необязательный блок `info` (code, procedure, scoring, briefing, image — путь в Resources без расширения) — панель Stage info справа от списка стейджей; у пользовательских стейджей его нет, панель скрыта. Картинки классифаеров: `Resources/PresetStages/Classifiers/img/<Имя>.png` (Sprite, из PDF-брифингов uspsa.org; скрипт сборки info — scratchpad build_info.py). Вниз по стрельбищу −Z, влево от стрелка +X, мишени y=0.002, стены y=0.811.
- Схемы: реальные PDF `https://uspsa.org/viewer/pdf/<код>.pdf` (с Referer `uspsa.org/viewer/<код>.pdf`); рендер страниц PyMuPDF (`import fitz`). На новых Build Diagram сетка 1 клетка = 1 фут — считать клетки, не пиксели.
- Зоны стрелка могут быть не соединены — перебегать вне зоны нормально по правилам USPSA.
- Нет моделей: диагональный хардкавер, мишень с чёрным низом, перевёрнутый/низкий no-shoot, стол/стул, низкая стена (пользователь отказался).

## Режимы и кнопки
- Левый контроллер: стик-клик — меню; Y — стереть пробоины (и магазины с пола) / выход из Inspect и Remove; grip — старт/стоп прогона; стик вверх — сброс прогона (и после «Your time»).
- Inspect («лупа»): курок по бумажной мишени — копия с пробоинами на земле, 0.8 м, 45° влево, с ореолом; курок по копии убирает её.
- Контур guardian под OpenXR приложению недоступен — не предлагать.
