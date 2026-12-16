# CodexSwitch

[简体中文](README.md) · [Download for Windows x64](https://github.com/xu-yapeng/CodexSwitch/releases/latest)

Check another Codex account’s remaining quota without signing out. Open either ring to compare five-hour and weekly limits, see reset times, or switch accounts. The app starts in English or Simplified Chinese based on your system language. Use the language button in the top right to switch at any time.

![Account picker with fictional data](docs/switch-en.png)

## Getting started

1. Install Codex from the Microsoft Store and the .NET 8 Desktop Runtime for x64. Sign in and start a local conversation.
2. Extract the release and run `CodexSwitch.exe`. Choose **Save account** to save the current login and **Add account** to sign in to another account in your browser. Names and emails come from the login profile.
3. Return to Codex. The left ring shows the five-hour balance and the right ring shows the weekly balance. **Track** changes the account you monitor. **Switch** asks for confirmation before switching.

![Account manager with fictional data](docs/accounts-en.png)

## Before switching

Save your work and wait for active tasks to finish. After confirmation, CodexSwitch requests a normal shutdown, replaces the local login file, and reopens Codex. CLI clients sharing that file are affected too. A separate CLI process can block the switch.

Local conversations stay in place. The app checks thread IDs and record counts. Cloud access may differ between accounts. Continuing a conversation can send its context to the new account. Switching does not create a backup. Use **Back up** if you need one.

## Overlay

![An excerpt of background transitions](docs/rotation.gif)

Choose **Fold** to leave just the character on screen. Click it to expand. Drag empty space to move the bar and scroll to resize. Open **Accounts and settings → Appearance** to change the scenery, animation, or glass effect.

For automatic startup, put the extracted files in `%LOCALAPPDATA%\Programs\CodexSwitch` and run `.\FollowCodex.ps1` there in PowerShell. Run `.\FollowCodex.ps1 -Disable` to turn it off.

## Privacy and compatibility

- File-based login only. The app reads `CODEX_HOME` or the current user’s `.codex` directory and requires compatible local SQLite history databases.
- Windows DPAPI protects saved logins and custom portraits for the current Windows user. Preferences stay local. The interface shows full email addresses, so take care when sharing your screen.
- The official CLI uses separate temporary directories for quota checks. Live glass samples the window behind the overlay locally without saving or uploading frames. You can disable it in settings.
- Manual backups are unencrypted. They default to `%LOCALAPPDATA%\CodexSwitch\Backups`. Override the path with `CODEX_SWITCH_BACKUP_DIR`.

## Build

On Windows x64, install the .NET 8 SDK and MinGW-w64 x64 with `g++`. Run `.\Build.ps1` from the repository root. It builds the renderer, publishes the app to `bin\app`, and runs tests with simulated accounts. This independent project is not affiliated with OpenAI. See [credits and licenses](NOTICE.md).
