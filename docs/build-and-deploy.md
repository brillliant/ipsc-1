# Сборка и установка на Quest

## Настройки (из ProjectSettings, 2026-12-19)
| Параметр | Значение |
|---|---|
| Unity | 6000.3.6f1 |
| Платформа | Android, IL2CPP, ARM64 |
| Графика | только Vulkan |
| Android API | минимум 32, целевой 34 |
| Пакет | `com.xrdevelopment.practicalshooting` |
| Версия | 0.3, код 1 |
| Сцена в сборке | `Assets/Scenes/GameScene.unity` |

Перед загрузкой в магазин увеличивать `AndroidBundleVersionCode`.

## Шаги
Стандартная последовательность. Привычный порядок пользователя не записан: уточнить и поправить здесь.
1. Unity: File → Build Profiles → Android → Build. Прошлая сборка лежит в корне: `1.apk` (2026-11-02, в git не попадает).
2. Подключить Quest по USB, разрешить отладку в шлеме.
3. Установить: `"C:\Program Files\Unity\Hub\Editor\6000.3.6f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe" install -r D:\unity\ipsc-1\1.apk`

## Логи
- `adb logcat -G 16M` — сначала увеличить буфер, иначе служебный шум вытесняет строки.
- `adb logcat -s Unity` — логи игры.
- Отладчик Rider: включить `Wait For Managed Debugger`, затем `adb forward tcp:34999 tcp:34999`.

## После правок кода или сцены с диска
- Код: Ctrl+R в Unity.
- Сцена: переоткрыть без сохранения, иначе редактор перезапишет правку своей копией.
