# Инструменты, пути, MCP, OpenSpec

## Пути проекта
| Что | Путь |
|---|---|
| Игра (этот репозиторий) | `D:\unity\ipsc-1` |
| Рабочая папка по 3D, подключена к проекту claude.ai | `D:\DOKI\Cloud\MR oculus quest unity app` |
| 3D-модели и печать | `D:\DOKI\AR projects` |
| Другие Unity-проекты, к игре не относятся | остальные папки в `D:\unity` |

Запуск с доступом ко всем трём: `cd /d D:\unity\ipsc-1 && claude --add-dir "D:\DOKI\Cloud\MR oculus quest unity app" --add-dir "D:\DOKI\AR projects"`

## Где какая сессия
| Где | Что доступно |
|---|---|
| Вкладка Code (Local) или CLI в `D:\unity\ipsc-1` | код, git, Unity через unityMCP |
| Чат проекта на claude.ai | документы `claude/*.md`, Fusion и Blender; Unity недоступен |

## unityMCP (MCP for Unity, CoplayDev)
**Статус: работает** (проверено 2026-12-19 из вкладки Code, Local; результат ниже).

- Сервер в Unity: Window → MCP for Unity (Ctrl+Shift+M), Transport = Stdio, порт 6400, должно быть «Session Active».
- Вкладка Code берёт сервер из `claude_desktop_config.json`, он там уже прописан.
- Для CLI в терминале: `.mcp.json` в корне пуст. Посмотреть список: `claude mcp list`. Если `unityMCP` нет: `claude mcp add --transport stdio unityMCP -- "C:\Users\Legion 5 Pro\AppData\Local\Microsoft\WinGet\Packages\astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe\uvx.exe" --from mcpforunityserver==10.3.0 mcp-for-unity --transport stdio`

### Первая проверка (сделать в локальной сессии и записать результат сюда)
1. Показать список MCP-серверов сессии.
2. Через unityMCP найти в `GameScene` объект `Glock17`, вывести позицию и поворот.
3. Результат (2026-12-19, вкладка Code, Local):
   - `claude mcp list`: `UnityMCP` (uvx, mcpforunityserver==10.3.0) — Connected. Инструменты `mcp__UnityMCP__*` появляются через ~20 с после старта сессии.
   - Активная сцена `Assets/Scenes/GameScene.unity`, не изменена (isDirty = false).
   - `Glock17` найден один, путь `OVRCameraRig/TrackingSpace/RightHandAnchor/RightControllerAnchor/Glock17`, активен, слой Character.

   | | x | y | z |
   |---|---|---|---|
   | localPosition | 0.0086 | -0.02 | -0.035191 |
   | localRotation (Euler) | 345 | 180 | 357.548 |
   | localScale | 3.2 | 3.2 | 3.2 |
   | position (мир, в редакторе) | 0.0086 | 0.183 | -0.061491 |

   Мировые значения в редакторе зависят от позы рига, в очках будут другими.

### Основной режим: работа в редакторе, а не только код
Пользователь хочет, чтобы Claude сам двигал и вращал модели до нужных углов и считал это, а не отдавал числа для ручного ввода.
1. Прочитать через unityMCP текущие позицию, поворот, масштаб и родителя объекта.
2. Посчитать цель скриптом (матрицы или кватернионы), а не на глаз. Углы Эйлера — только для показа.
3. Записать старые значения в ответ, чтобы можно было вернуть.
4. Применить через unityMCP, прочитать значения обратно и сверить с расчётом.
5. Сделать снимок сцены, проверить консоль, сохранить сцену.
6. Сказать, что осталось проверить в очках.

### Правила при работе через unityMCP
- Менять сцену либо через unityMCP, либо правкой YAML, но не одновременно: редактор перезапишет файл.
- После изменения проверить консоль Unity на ошибки и сохранить сцену.

## OpenSpec
Не установлен. Пользователь планирует крупную работу, поэтому подходит для новых больших функций. Существующий код целиком не описывать. Ставить после его согласия.
- Нужен Node.js 22.20 или новее.
- Установка: `npm install -g @fission-ai/openspec@latest && cd /d D:\unity\ipsc-1 && openspec init`
- Ход работы: предложение → согласование → реализация → архив. Точные команды покажет `openspec init`: в разных версиях они отличаются.
- Для мелких правок и багов не нужен.
