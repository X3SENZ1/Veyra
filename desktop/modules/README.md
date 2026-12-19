# Компоненты Veyra 3.1

Запускайте команды в PowerShell из desktop. Используйте отдельную пустую папку сборки вне репозитория. Примеры предполагают, что в переменной $work указан её абсолютный путь. Для готовой программы нужен Windows x64 с WebView2.

## Telegram

Распакуйте в $work/runtime встраиваемую сборку Python 3.13.17 x64 с python.org с исходным python313._pth. Для подготовки зависимостей используйте Python 3.13 x64. Версия [Flowseal TG WS Proxy](https://github.com/Flowseal/tg-ws-proxy/tree/v1.12.0) зафиксирована на v1.12.0.

~~~powershell
git clone --depth 1 --branch v1.12.0 https://github.com/Flowseal/tg-ws-proxy.git "$work/tg-src"
python -m pip install --no-compile --only-binary=:all: --target "$work/runtime" "cryptography==46.0.5" "httpx[http2]==0.28.1" "psutil==7.0.0"
python modules/package_telegram.py "$work/runtime" "$work/tg-src" "$work/app/tg"
~~~

В процесс Veyra загружается python313.dll. Клиент запускает только серверную часть через asyncio и останавливает её через событие. Графический клиент и исполняемые файлы Python в поставку не входят.

## Сетевой модуль

Потребуются Cygwin x64 с GCC, binutils, w32api-headers, w32api-runtime, Lua 5.3, zlib, libintl и libiconv с заголовками и библиотеками разработки. В $cyg укажите корень Cygwin. Используйте исходники [Zapret 2](https://github.com/bol-van/zapret2/tree/b2be05b5b98474181af719c6b1bffb2fabe987ae) и [профиль Flowseal](https://github.com/Flowseal/zapret-discord-youtube/tree/2.0.0).

~~~powershell
git clone https://github.com/bol-van/zapret2.git "$work/zap-src"
git -C "$work/zap-src" checkout b2be05b5b98474181af719c6b1bffb2fabe987ae
git clone --depth 1 --branch 2.0.0 https://github.com/Flowseal/zapret-discord-youtube.git "$work/profile"
python modules/build_network.py "$work/zap-src" "$work/profile" "$work/obj" "$work/app/network" "$cyg"
& "$work/app/network/VeyraNetwork.exe" --check
~~~

При сборке в модуль включаются все 24 профиля General без дополнительных режимов GameFilter и YoutubeWS. Индексы профилей соответствуют строкам profiles.txt начиная с нуля. Сохраняйте порядок строк, чтобы не менять сохранённые настройки. Модуль принимает идентификатор родительского процесса, номер событий Windows и индекс профиля. При закрытии родителя либо получении сигнала остановки фильтр завершается. Проверка --check с индексом от 0 до 23 валидирует параметры соответствующего профиля без запуска фильтра.

## Сборка клиента

После подготовки интерфейса выполните в том же окне PowerShell

~~~powershell
$env:VEYRA_NETWORK_DIR = "$work/app/network"
$env:VEYRA_TEST_ROOT = "$work/app"
cargo test --locked -- --include-ignored
cargo build --release --locked
Copy-Item target/release/veyra.exe "$work/app/Veyra.exe"
~~~

При заданном CARGO_TARGET_DIR используйте его вместо target. Добавьте core по инструкции из основного README. Для выхода в сеть через Telegram нужен работающий Telegram с выбранным локальным прокси. Тест loopback использует временный порт и проверяет занятость, запуск и повторную остановку без производственного ключа.

Модификации модуля находятся в network.c и build_network.py. Сохраняйте лицензии сторонних компонентов. В Git не добавляйте личные списки, двоичные пакеты, конфигурации и ключи.
