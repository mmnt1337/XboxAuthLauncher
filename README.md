# XboxAuth Launcher

[Русский](README.ru.md) · [Download](https://github.com/mmnt1337/XboxAuthLauncher/releases/latest)

A small Windows launcher for Microsoft/Xbox sign-in and starting games that use a compatible Online-Fix configuration. Originally made for PAYDAY 3. English and Russian interface.

VirusTotal: [scan report for v0.4.1](https://www.virustotal.com/gui/file/0d9058360cf37ad327d8f7f9eba05ca61c85960f39e3ced91465c1cef0305013).

## Run

Requires Windows x64, [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) and [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/).

1. Download `XboxAuthLauncher.exe` from Releases.
2. Put it in the game folder, next to that game's `OnlineFix.json`.
3. Open it and click **Sign in and launch**. Sign in on the Microsoft page that appears.

The launcher minimizes while the game runs. Leave it open until you exit the game.

To keep the launcher elsewhere:

```powershell
.\XboxAuthLauncher.exe --game-dir "C:\Games\YourGame"
```

## How it works

The launcher reads the game path and launch options from `OnlineFix.json`, signs you in through Microsoft's page, then passes Xbox authentication to the game. **Remember me** keeps your sign-in session; **Forget account** removes it. Settings and logs are in `%LOCALAPPDATA%\XboxAuthLauncher`.

You need the game's existing Online-Fix files. Configurations must use `sendToken=false` and `photonIntegration=false`; other modes are unsupported. Compatibility with other games depends on their authentication setup.

## Build

Install the .NET 10 SDK, then run on Windows:

```powershell
.\source\build.ps1
```

The script builds `release\XboxAuthLauncher.exe` and runs the included offline self-test.
