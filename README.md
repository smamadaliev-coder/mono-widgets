# Mono Widgets

Монохромные виджеты для рабочего стола Windows 11: один столбец, 9 блоков одинаковой высоты.

**Этот проект мы сделали вместе: [smamadaliev-coder](https://github.com/smamadaliev-coder) — идея и дизайн, Claude (ИИ от Anthropic) — код. Пусть служит всем!**

![Виджеты](screenshot.png)

## Что показывает

1. Часы: Ташкент, Стамбул, Дубай, Нью-Йорк
2. Погода на 7 дней
3. Загрузка CPU, GPU и RAM
4. Золото, биткоин, нефть Brent
5. Скорость интернета и температура (видеокарта AMD и системный SSD)
6. Звук, Wi-Fi и Bluetooth: громкость меняется полоской или колёсиком мыши, значок динамика выключает звук, Wi-Fi и Bluetooth включаются переключателями
7. Диски, включая переносные
8. Календарь на месяц
9. Заметки, сохраняются сами

## Как запустить

1. Положите `Widgets.exe` в отдельную папку, например `C:\Widgets`.
2. Запустите его. Windows может предупредить о неизвестном издателе: у программы нет платной цифровой подписи. Если сомневаетесь, посмотрите код и соберите программу сами.
3. Правая кнопка мыши по столбцу: автозапуск вместе с Windows, вернуть на место, закрыть.

Город меняется в файле `settings.ini`, который появится рядом с программой: `City`, `Latitude`, `Longitude`. После изменения перезапустите виджеты.

## Как собрать самому

Запустите `build.cmd`. Ничего устанавливать не нужно: используется компилятор, который уже есть в Windows.

## Что стоит знать

- Температура видеокарты работает только с AMD. Если датчик недоступен, показывается «—».
- Обороты кулеров и температура процессора не показываются: для них нужен отдельный драйвер.
- Погода берётся с open-meteo.com, цены с Yahoo Finance. Заметки хранятся только на вашем компьютере.

---

## English

Monochrome desktop widgets for Windows 11 in a single column: world clocks, 7-day weather, CPU/GPU/RAM load, gold/bitcoin/oil prices, network speed and temperatures, sound volume with Wi-Fi and Bluetooth switches, drives, calendar, and notes. The interface is in Russian.

Run `Widgets.exe`, or build it yourself with `build.cmd` (uses the C# compiler included with Windows). GPU temperature requires an AMD card.

**Made together: idea and design by [smamadaliev-coder](https://github.com/smamadaliev-coder), code by Claude (Anthropic's AI). May it serve everyone!**

Windows may warn about an unknown publisher because the program is not code-signed. You can read the source and build it yourself.