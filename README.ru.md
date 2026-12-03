# XboxAuth Launcher

[English](README.md) · [Скачать](https://github.com/mmnt1337/XboxAuthLauncher/releases/latest)

Небольшой лаунчер для входа через Microsoft/Xbox и запуска игр с совместимой конфигурацией Online-Fix. Изначально сделан для PAYDAY 3. Интерфейс на русском и английском.

VirusTotal: [отчёт проверки версии 0.4.1](https://www.virustotal.com/gui/file/0d9058360cf37ad327d8f7f9eba05ca61c85960f39e3ced91465c1cef0305013).

## Запуск

Нужны Windows x64, [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) и [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/).

1. Скачай `XboxAuthLauncher.exe` из Releases.
2. Положи его в папку игры, рядом с её `OnlineFix.json`.
3. Открой лаунчер и нажми **Войти и запустить**. Войди в аккаунт на открывшейся странице Microsoft.

Во время игры лаунчер сворачивается. Оставь его открытым до выхода из игры.

Если хочешь хранить лаунчер отдельно:

```powershell
.\XboxAuthLauncher.exe --game-dir "C:\Games\YourGame"
```

## Как работает

Лаунчер читает путь к игре и параметры запуска из `OnlineFix.json`, выполняет вход через страницу Microsoft и передаёт игре данные авторизации Xbox. **Запомнить меня** сохраняет сессию входа, **Забыть аккаунт** удаляет её. Настройки и журнал находятся в `%LOCALAPPDATA%\XboxAuthLauncher`.

Нужны уже установленные файлы Online-Fix для этой игры. В конфигурации должны быть `sendToken=false` и `photonIntegration=false`; другие режимы не поддерживаются. Совместимость с другими играми зависит от их способа авторизации.

## Сборка

Установи .NET 10 SDK и выполни в Windows:

```powershell
.\source\build.ps1
```

Скрипт создаст `release\XboxAuthLauncher.exe` и выполнит встроенную самопроверку без подключения к сети.
