# Звуки мастерской

Используются записи из интернета. У выбранных материалов лицензия CC0 1.0.
Клипы переведены в mono PCM 44.1 kHz, подрезаны по краям, выровнены по пику и получили короткие плавные края.
Громкость событий задаётся в коде, общая громкость берётся из настроек игры.

## Источники

- Kenney, Interface Sounds: https://kenney.nl/assets/interface-sounds
  Архив автора: https://opengameart.org/sites/default/files/kenney_interfaceSounds.zip
- Kenney, Sci-Fi Sounds: https://kenney.nl/assets/sci-fi-sounds
  Архив автора: https://opengameart.org/sites/default/files/sci-fi_sounds.zip
- Kenney, 85 short music jingles: https://kenney.nl/assets/music-jingles
  Архив автора: https://opengameart.org/sites/default/files/jingleSounds_Kenney.zip
- xUMR, frying.loop.ogg: https://freesound.org/people/xUMR/sounds/478655/
  CC0: https://creativecommons.org/publicdomain/zero/1.0/
  Источник шипения припоя. Использована опубликованная автором MP3 preview-запись, переведена в WAV.

## Выбранные клипы

| Файл в Resources/WorkshopSounds | Исходный файл | Длина, с |
| --- | --- | --- |
| UiHover.wav | interface-sounds/Audio/tick_001.ogg | 0.041 |
| UiClick.wav | interface-sounds/Audio/click_003.ogg | 0.007 |
| ToolPickUp.wav | interface-sounds/Audio/switch_003.ogg | 0.239 |
| PartPickUp.wav | interface-sounds/Audio/drop_002.ogg | 0.178 |
| PartInstall.wav | sci-fi-sounds/Audio/impactMetal_002.ogg | 0.471 |
| ConnectorOn.wav | interface-sounds/Audio/toggle_002.ogg | 0.129 |
| ConnectorOff.wav | interface-sounds/Audio/toggle_001.ogg | 0.131 |
| ScrewComplete.wav | interface-sounds/Audio/click_005.ogg | 0.007 |
| CleanComplete.wav | interface-sounds/Audio/confirmation_001.ogg | 0.29 |
| SolderComplete.wav | interface-sounds/Audio/confirmation_004.ogg | 0.49 |
| TestStart.wav | interface-sounds/Audio/maximize_001.ogg | 0.258 |
| TestFailed.wav | interface-sounds/Audio/error_004.ogg | 0.104 |
| RepairComplete.wav | music-jingles/OGG/jingles_STEEL/jingles_STEEL01.ogg | 1.375 |
| Payment.wav | music-jingles/OGG/jingles_PIZZA/jingles_PIZZA01.ogg | 0.992 |
| OrderAccepted.wav | interface-sounds/Audio/confirmation_002.ogg | 0.539 |
| Purchase.wav | interface-sounds/Audio/glass_004.ogg | 0.679 |
| RobotPickUp.wav | interface-sounds/Audio/drop_003.ogg | 0.188 |
| RobotPlace.wav | sci-fi-sounds/Audio/impactMetal_000.ogg | 0.419 |
| DoorOpen.wav | sci-fi-sounds/Audio/doorOpen_001.ogg | 0.529 |
| DoorClose.wav | sci-fi-sounds/Audio/doorClose_001.ogg | 0.527 |
| StandStart.wav | interface-sounds/Audio/maximize_004.ogg | 0.404 |
| StandPassed.wav | interface-sounds/Audio/confirmation_003.ogg | 0.322 |
| StandFailed.wav | interface-sounds/Audio/error_002.ogg | 0.165 |
| Hint.wav | interface-sounds/Audio/select_002.ogg | 0.04 |
| SolderLoop.wav | SolderSizzle.mp3 | 4.717 |

## Обновление очистки

- BrushScrub.wav: Vrymaa, Paintbrush Hairbrush - Soft brush, CC0. https://freesound.org/people/Vrymaa/sounds/753283/
  Фрагмент 7-11 с, фильтрация резких частот и мягкая компрессия, плавные края.
- CleanComplete.wav: SignatureSoundsOrg, Starry_UI_Click_63, CC0. https://freesound.org/people/SignatureSoundsOrg/sounds/876010/
  Обработана опубликованная MP3 preview-запись. Заменяет confirmation_001.ogg из таблицы выше.

## Первое движение Бориса · 12 декабря 2026

Оригинальный синтез для проекта B.O.R.i.S. без сторонних записей и голосовых моделей.
Оба файла в `Resources/WorkshopSounds` воспроизводятся командой `python ArtSource/WorkshopAmbience/build_boris.py` из корня проекта в формате mono PCM 16 бит, 24 кГц.

- `BorisServo.wav` — работа плечевого привода при самостоятельном приветствии. Частота двигателя следует разгону и торможению, два коротких механических щелчка отмечают начало и конец движения.
- `BorisFirstLine.wav` — пробная реплика «Слышу. Рука слушается. А до окна сам дойду?». Формантный синтез с заданными вручную фонемами, длительностями и высотой тона. Временный дубль для проверки момента ответа и приглушения фона.

## Сварка и открытие приёма · 13 декабря 2026

Оригинальный синтез для проекта B.O.R.i.S. Все 12 новых файлов в `Resources/WorkshopSounds` записаны в mono PCM 16 бит, 24 кГц. Сторонние записи и голосовые модели не использованы. Для воспроизведения нужны только Python 3 и стандартная библиотека.

Команда `python -B ArtSource/WorkshopAmbience/build_boris_motion.py` из корня проекта создаёт десять эффектов. Начальные значения генераторов шума зафиксированы.

| Файлы WAV | Длина, с | Назначение и синтез |
|---|---:|---|
| `WeldLoop` | 2,400 | Контакт сварки. Гул, шипение и нерегулярный треск. На стыке цикла наложены 40 мс звука. |
| `WeldDone` | 0,390 | Готовый шов. Шипение затихает, слышны два коротких металлических отклика. |
| `BorisLift` | 1,220 | Два усилия сервопривода при переносе веса с рук на ноги. |
| `StepBench`, `StepBenchAlt` | 0,230 | Глухой удар по коврику. |
| `StepRamp`, `StepRampAlt` | 0,360 | Звон настила с затухающими частотами металлической пластины. |
| `StepFloor`, `StepFloorAlt` | 0,230 | Короткий удар подошвы о пол. |
| `OpenSign` | 0,260 | Включение таблички. Два механических щелчка с интервалом 93 мс. |

У каждой пары шагов разное время переката подошвы и немного разный звук шарнира. `WorkshopAudio` чередует варианты при каждом контакте.

Команда `python -B ArtSource/WorkshopAmbience/build_boris.py` восстанавливает и прежние звуки приветствия, и две временные реплики у стойки. В `LINES` хранятся ID и тексты для записи, в `TAKES` указаны реплики, для которых подготовлены формантные дубли.

- `BorisAtCounter.wav`, 5,696 с — «До окна дошёл. Можно останусь? Один у верстака, другой на приёме.»
- `BorisStay.wav`, 4,196 с — «Договорились. Позови, если нужно второе мнение.»
