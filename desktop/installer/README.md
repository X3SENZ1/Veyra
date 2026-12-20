# Установщик Veyra

Для сборки требуется Inno Setup 6.7.4 или совместимая более новая версия.
Подготовьте актуальную папку Windows-сборки по [инструкции](../modules/README.md) или распакуйте официальный ZIP-файл 3.1.0.
В ней должны быть Veyra.exe, core, network, tg и лицензии. Не используйте папку с пользовательскими данными.

Скачайте Microsoft Edge WebView2 Evergreen Bootstrapper с [официальной страницы Microsoft](https://developer.microsoft.com/microsoft-edge/webview2/) и проверьте его цифровую подпись.

Из каталога desktop, после выполнения prepare.ps1 для создания icon.ico, запустите в PowerShell

```powershell
& $innoCompiler "/DPayloadDir=$releaseFolder" "/DWebViewBootstrapper=$webViewInstaller" "/DOutputFolder=$outputFolder" .\installer\Veyra.iss
```

Переменные должны содержать абсолютные пути к ISCC.exe, папке Windows-сборки, WebView2 Bootstrapper и выходной папке соответственно.
Установщик включает весь комплект Veyra и проверяет наличие WebView2 перед копированием файлов. Если компонента нет, установщик запускает встроенный Bootstrapper.
Параметры подписки и Telegram находятся в профиле пользователя Windows и сохраняются при переустановке.
