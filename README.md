# Veyra VPN 3.0

Клиент для Windows x64. Актуальный проект находится в [desktop](desktop). Сетевой код, управление процессами и хранение подписки написаны на Rust. Интерфейс и анимация написаны на TypeScript с использованием Tauri 2 и WebView2. Файлы C#, XAML и build.ps1 в корне оставлены для сборки предыдущей версии 2.9.

- Подключение через Xray в режиме TUN, импорт и обновление подписки по HTTPS.
- VLESS, VMess, Trojan и Shadowsocks. Для JSON импортируются поддерживаемые параметры исходящих подключений.
- Проверка задержки через каждый профиль по кнопке. Поиск и сортировка по медиане.
- Темы, акцентный цвет, интерактивная анимация и сворачивание в трей.
- Отдельное управление установленными Zapret и TGWSProxy.

## Сборка версии 3.0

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

Модульные тесты не требуют подписки. Для дополнительных проверок выполните `cargo build --locked` и поместите core рядом с отладочной сборкой. Закройте другие экземпляры Veyra. Следующие команды используют сохранённую подписку Windows.

- `target\debug\veyra.exe --ui-test` проверяет загрузку профилей, список и настройки в скрытом окне.
- `target\debug\veyra.exe --check` проверяет локальные конфигурации Xray.
- `target\debug\veyra.exe --routes` дополнительно подключается к серверам через физический адаптер. При этом провайдер подписки может увидеть ваш прямой IP-адрес.

[Инструкция и ограничения](Как%20пользоваться.md)
