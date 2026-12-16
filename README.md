<p align="center"><img src="assets/icon-preview.png" width="76" alt=""></p>
<h1 align="center">BatteryBar</h1>
<p align="center"><strong>Заряд мыши, клавиатуры, гарнитуры и геймпадов на панели задач Windows</strong></p>
<p align="center">Windows 10 и 11 · x64 · Бесплатно · Без регистрации</p>
<p align="center"><strong>Русский</strong>　·　<a href="README.en.md">English</a></p>

<p align="center"><img src="docs/screenshots/taskbar.png" width="760" alt="Пять устройств на панели задач. Зелёная молния рядом с мышью показывает, что она заряжается."></p>

<p align="center"><a href="https://github.com/RonRealiza/BatteryBar/releases/latest"><strong>Скачать BatteryBar для Windows</strong></a>　·　<a href="releases/v0.4.4.md">Что нового в 0.4.4</a>　·　<a href="#devices">Совместимость</a></p>

## Начало работы

1. На [странице релиза](https://github.com/RonRealiza/BatteryBar/releases/latest) выберите **Setup.exe** для установки без прав администратора или **Portable.zip** для запуска из папки. В обоих вариантах уже есть .NET 10.
2. Запустите установщик или распакуйте архив и откройте `BatteryBar.exe`. Подключите устройство и дайте программе до минуты на первый опрос.
3. Нажмите на устройство на панели задач, чтобы открыть обзор. Настройки доступны через значок BatteryBar в трее или повторный запуск программы.

## Заряд всех устройств в одном окне

<p align="center">
  <img src="docs/screenshots/overview-ru.png" width="390" alt="Обзор заряда трёх устройств с типом подключения и временем обновления">
</p>

В обзоре видно, что заряжается и когда устройство ответило в последний раз. Если устройство сообщает о разрядке, BatteryBar оценивает оставшееся время по расходу за текущий сеанс. Для первой оценки нужно хотя бы 20 минут и снижение заряда на три процентных пункта. Сон, зарядка и длительная пауза сбрасывают расчёт.

### Уведомления о заряде

<p align="center"><img src="docs/screenshots/alert-ru.png" width="364" alt="Уведомление о низком заряде мыши при 18%"></p>

Включите **Уведомления о заряде** в настройках. По умолчанию предупреждения срабатывают при 20% и 10%, а после завершения зарядки появляется отдельное сообщение. Звук включается отдельно. Во время полноэкранных игр уведомления приостанавливаются.

### Настройки для каждого устройства

<p align="center"><img src="docs/screenshots/settings-ru.png" width="540" alt="Список устройств, меню индивидуальных настроек и переключатели уведомлений"></p>

- Нажмите **«…»** в строке устройства, чтобы выбрать монитор, цвет, значок или процент, задать свои пороги и отключить ненужные предупреждения.
- Оставьте мышь на панели задач, а гарнитуру перенесите в трей. Можно использовать оба места сразу. Чтобы поменять порядок устройств, перетащите их.
- Нажмите на имя или значок, чтобы изменить их. Устройства во сне можно скрывать, а отключённые оставлять полупрозрачными до конца сеанса.
- Для всей панели доступны шесть позиций в Windows 11, разделители, масштаб и отображение заряда числом или батарейкой.

<p align="center"><img src="docs/screenshots/tray.png" width="258" alt="Значки устройств с полосками заряда в трее"></p>

<details>
<summary><strong>Если Windows скрывает значки или на панели нет места</strong></summary>

В Windows 11 перетащите значок из меню под стрелкой вверх в трей. Ещё один способ — откройте **Параметры → Персонализация → Панель задач → Другие значки в трее**.

Поддерживаются Windows 11 и Windows 10 x64 с версии 1809 (сборка 17763). Поддержка классической панели задач Windows 10, включая LTSC 2019, экспериментальная. По умолчанию блок находится перед треем. Если панель недоступна, программа временно показывает заряд в трее.

</details>

<a id="devices"></a>

## Совместимость

BatteryBar читает заряд через Bluetooth, USB и приёмники 2,4 ГГц. Поддержка зависит от модели, ревизии и прошивки. Среди проверенных устройств — Logitech PRO X Superlight 2, Zornher ZH870, HyperX Cloud III Wireless, AirPods Pro 2 и DualSense.

<details>
<summary><strong>Все семейства устройств и статус проверки</strong></summary>

| Устройства | Статус |
|---|---|
| Мыши и клавиатуры Logitech (ресиверы Lightspeed, Unifying, Bolt и провод) | ✅ проверено на PRO X Superlight 2 |
| HyperX Cloud III Wireless | ✅ проверено |
| Геймпады Xbox (адаптер, Bluetooth, USB) | ✅ проверено |
| DualSense / DualSense Edge (USB, Bluetooth) | ✅ проверено |
| AirPods и Beats | ✅ проверено на AirPods Pro 2 |
| Клавиатура Zornher ZH870 | ✅ проверено |
| DualShock 4 | 🧪 должно работать |
| Беспроводные мыши Razer, в том числе через Mouse Dock Pro | ✅ проверено на Basilisk V3 Pro и на Cobra Pro с Mouse Dock Pro |
| Мыши на чипе CompX: LAMZU TORN и Atlantis, VXE R1, VGN, io Ergo, Lunacy и другие (ресивер и кабель) | 🧪 должно работать |
| Мышь LAMZU Maya X (ресивер 8K, ресивер 1K и кабель) | ✅ проверено на Maya X с ресивером 8K и по кабелю |
| Attack Shark X11PRO V2 и Furycube G11 (`1D57:FA60`) | 🧪 экспериментальная поддержка через приёмник 2,4 ГГц |
| Attack Shark R5 Ultra (`373E:0046`, `373E:0047`) | 🧪 экспериментально, USB и 2,4 ГГц |
| Cidoo QK75 (`36B0:3002`) | 🧪 чтение через VIA, нужна проверка на устройстве |
| Logitech G435 (только `046D:0ADF`) | 🧪 приблизительный заряд по напряжению аккумулятора |
| Клавиатуры и гарнитуры Razer | 🧪 должно работать |
| Razer Barracuda X (`1532:054E`, `1532:0550`, `1532:0552`) и MCHOSE K7 Ultra (`3837:4150`) | 🧪 экспериментальная поддержка через USB-приёмник 2,4 ГГц |
| Клавиатуры AULA с ресивером 2.4G (F75, F87, AU75 и другие) | ✅ проверено на AU75 |
| Клавиатуры Akko и MonsGeek с ресивером 2.4G (в том числе магнитные, например Akko 5075 V5 TMR) | ✅ проверено на MonsGeek |
| Мыши и клавиатуры Rongyuan, SONiX (включая AJAZZ AK820 Pro), ASUS ROG / TUF | 🧪 отдельные ревизии |
| Мыши Glorious, LAMZU, WLMOUSE, Hitscan, VGN, Keychron, MCHOSE, Incott и CompX | 🧪 отдельные ревизии |
| Гарнитуры JBL Quantum, Jabra Link 390, Corsair Bragi и Razer Nari | 🧪 отдельные ревизии |
| SteelSeries Arctis Nova 7 / 7P / 7X, Nova 5, Nova Pro Wireless, Arctis 7 / 7+ / 1 / 9 / Pro | 🧪 должно работать |
| HyperX Cloud III S Wireless, Cloud Alpha Wireless, Cloud II Wireless, Cloud Flight | 🧪 должно работать |
| Гарнитуры Corsair Void и родственные | 🧪 должно работать |
| Гарнитуры Logitech G (G535, G733, PRO X и другие) | 🧪 должно работать |
| Любые Bluetooth-устройства, заряд которых Windows показывает в Параметрах | 🧪 должно работать |

✅ — проверено на указанных моделях. 🧪 — экспериментальная поддержка, для которой нужны отзывы владельцев.

</details>

В [каталоге USB-устройств](docs/receivers.md) перечислены 298 пар VID/PID одного из модулей. Один идентификатор может встречаться у нескольких моделей.

### Устройство не определяется или заряд неверный?

В настройках выберите **«Устройство не определилось или работает неправильно?»**. Отметьте устройство и его приёмник, укажите модель и способ подключения. Проверьте текст отчёта перед отправкой. Кнопка **«Отправить на GitHub»** откроет форму в браузере.

<details>
<summary>Как выглядит выбор устройства</summary>

<p align="center"><img src="docs/screenshots/report-ru.png" width="540" alt="Выбор гарнитуры, приёмника и клавиатуры для отчёта"></p>

</details>

[Открытые заявки](https://github.com/RonRealiza/BatteryBar/issues) · [Сообщить о проблеме или предложить идею](https://github.com/RonRealiza/BatteryBar/issues/new/choose)

## Приватность и обновления

BatteryBar работает локально без аккаунта и телеметрии. Установленная версия хранит настройки и журнал в `%LOCALAPPDATA%\BatteryBar`, портативная — в папке `data` рядом с программой. После запуска и каждые 12 часов BatteryBar проверяет обновления на GitHub. Автопроверку можно отключить. Отчёты публикуются только после вашего подтверждения на GitHub.

## Разработка

[Сборка и архитектура](docs/DEVELOPMENT.md) · [План развития](ROADMAP.md) · [Лицензия MIT](LICENSE) · [Источники и протоколы](docs/receivers.md)

Протоколы устройств основаны на открытых описаниях из [HeadsetControl](https://github.com/Sapd/HeadsetControl), [HyperHeadset](https://github.com/LennardKittner/HyperHeadset), [OpenRazer](https://github.com/openrazer/openrazer), [OpenPods](https://github.com/adolfintel/OpenPods) и [Solaar](https://github.com/pwr-Solaar/Solaar).
