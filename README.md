# Veyra VPN 3.1

Клиент для Windows x64. Исходный код приложения находится в [desktop](desktop). Сетевой код, управление процессами и хранение подписки написаны на Rust. Интерфейс и анимация написаны на TypeScript с использованием Tauri 2 и WebView2.

- Подключение через Xray в режиме TUN, импорт и обновление подписки по HTTPS.
- VLESS, VMess, Trojan и Shadowsocks. Для JSON импортируются поддерживаемые параметры исходящих подключений.
- Проверка задержки через каждый профиль по кнопке. Поиск и сортировка по медиане.
- Темы, акцентный цвет, интерактивная анимация и сворачивание в трей.
- TGWSProxy внутри процесса Veyra и собственный модуль VeyraNetwork с ядром Zapret 2.

## Установка

Скачайте [установщик Veyra 3.1 для Windows x64](https://github.com/X3SENZ1/Veyra/releases/download/v3.1.0/Veyra-3.1.0-windows-x64-setup.exe) и запустите его. Он установит Veyra, Xray, TGWSProxy, Zapret и при необходимости Microsoft Edge WebView2. Для установки WebView2 может понадобиться интернет. Удалить Veyra можно через список установленных приложений Windows.

Также доступна [портативная версия ZIP](https://github.com/X3SENZ1/Veyra/releases/download/v3.1.0/Veyra-3.1.0-windows-x64.zip). Распакуйте весь архив и запустите Veyra.exe.

Перед запуском новой копии завершите предыдущую через значок в трее.

В разделе «Настройки» → «Zapret» доступны 24 профиля. Выберите профиль и сохраните настройки. Если фильтр уже включён, выключите и снова включите его. Пункт «Активный профиль» показывает, какой профиль используется сейчас.

## Встроенные сервисы

Для полной сборки сначала подготовьте [компоненты Telegram и Zapret](desktop/modules/README.md). Папка network фиксируется при сборке Rust. Без неё собирается клиент без возможности запуска Zapret. Файлы tg и core загружаются из каталога приложения.

## Сборка версии 3.1

Потребуются Windows x64, Rust MSVC, Visual Studio Build Tools с C++ и Windows SDK, Node.js с npm, PowerShell и WebView2. Из корня репозитория выполните в PowerShell

~~~powershell
cd desktop
npm.cmd ci --ignore-scripts
.\prepare.ps1
cargo test --locked
cargo build --release --locked
~~~

Скрипт подготовки собирает TypeScript, копирует шрифты и создаёт значок из SVG. При изменении интерфейса повторите подготовку перед сборкой Rust. По умолчанию результат находится в `desktop\target\release\veyra.exe`.

Поместите рядом с программой папку `core` с файлами [Xray-core 26.11.9 для Windows x64](https://github.com/XTLS/Xray-core/releases/tag/v26.11.9). Проверяемые SHA-256 для xray.exe и wintun.dll указаны в [engine.rs](desktop/src/engine.rs). Эти компоненты нужно установить отдельно. Лицензии Inter и JetBrains Mono находятся в папке Fonts.

## Проверка

Модульные тесты не требуют подписки. Для дополнительных проверок выполните `cargo build --locked` и поместите core рядом с отладочной сборкой. Закройте другие экземпляры Veyra. Команды --check и --routes используют сохранённую подписку Windows.

- `target\debug\veyra.exe --ui-test` проверяет список, выбор профиля Zapret, отмену и сохранение в скрытом окне с демонстрационными данными.
- `target\debug\veyra.exe --check` проверяет локальные конфигурации Xray.
- `target\debug\veyra.exe --routes` дополнительно подключается к серверам через физический адаптер. При этом провайдер подписки может увидеть ваш прямой IP-адрес.

[Инструкция и ограничения](Как%20пользоваться.md)

## Участники проекта

- [X3SENZ1](https://github.com/X3SENZ1) — автор проекта.
- [OpenAI Codex](https://github.com/codex) — ИИ-соавтор, участвовавший в разработке, тестировании и сборке Veyra.
