![Doraemon clears the snow and builds a snowman](docs/scenes/snow.gif)

# CodexSwitch

**[Download for Windows x64](https://github.com/xu-yapeng/CodexSwitch/releases/latest)** · [X post](https://x.com/jolekatho/status/2133261936523632661) · [简体中文](README.md) · [Scene gallery](#scene-gallery)

Check another account’s quota while you work in Codex. The left ring shows the five-hour balance and the right ring shows the weekly balance. Choose **Track** to follow a different account without changing your login.

![The coastal overlay above a Codex conversation with the account picker open](docs/codex-en.png)

<sub>Placement mockup. The app rendered the overlay and menu. The Codex window, conversation and accounts are examples.</sub>

## Getting started

1. Install Codex from the Microsoft Store and the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) for Windows x64. Sign in to Codex and start a local conversation.
2. Extract the release and run `CodexSwitch.exe`. Choose **Save account**, then **Add account**. Finish signing in through your browser.
3. Back in Codex, click either ring. Choose **Switch** beside the account you want and check the name and email before confirming.

> **Switching restarts Codex.** Save your work and let active tasks finish. CLI clients sharing the same login are affected too. The app checks local thread IDs and record counts. Backups are manual. Continuing an old conversation can send context to the new account, which may have different cloud access.

<details>
<summary>Account manager and switch menu screenshots</summary>

![Account manager](docs/accounts-en.png)

<img src="docs/switch-en.png" width="410" alt="Switch menu">

</details>

## Overlay

Drag empty space to move the bar and scroll to resize it. Choose **Fold** to leave just Doraemon on screen. Click the character to expand. Open **Accounts and settings → Appearance** to adjust scenes, speed and glass effects. The language switch is in the upper right of the main window.

For automatic startup, put the extracted files in `%LOCALAPPDATA%\Programs\CodexSwitch` and run `.\FollowCodex.ps1` there in PowerShell. Run `.\FollowCodex.ps1 -Disable` to turn it off.

## Privacy and compatibility

- File-based login only. The app reads `CODEX_HOME` or the current user’s `.codex` directory and requires compatible local SQLite history databases.
- Windows DPAPI protects saved logins and custom portraits for the current Windows user. Preferences stay local. The interface shows full email addresses, so take care when sharing your screen.
- The official CLI uses separate temporary directories for quota checks. Live glass samples the window behind the overlay locally without saving or uploading frames. You can disable it in settings.
- Manual backups are unencrypted. They default to `%LOCALAPPDATA%\CodexSwitch\Backups`. Override the path with `CODEX_SWITCH_BACKUP_DIR`.

## Build

On Windows x64, install the .NET 8 SDK and MinGW-w64 x64 with `g++`. Run `.\Build.ps1` from the repository root. It builds the renderer, publishes the app to `bin\app`, and runs tests with simulated accounts. This independent project is not affiliated with OpenAI. See [credits and licenses](NOTICE.md).

## Scene gallery

Choose **Shuffle** or pick a scene in **Appearance**. Double-click Doraemon to replay any of the twelve scenes below the first row. These clips are sped up.

<table>
<tr>
<td width="50%"><strong>Rain pool</strong><br><sub>A swim across the rising water</sub><br><br><img src="docs/scenes/swim.gif" width="590" alt="A swim across the rising water"></td>
<td width="50%"><strong>Football</strong><br><sub>Click the ball to start a chase</sub><br><br><img src="docs/scenes/football.gif" width="590" alt="Click the ball to start a chase"></td>
</tr>
<tr>
<td width="50%"><strong>Fireworks</strong><br><sub>A jump sends three sparks into the sky</sub><br><br><img src="docs/scenes/fireworks.gif" width="590" alt="A jump sends three sparks into the sky"></td>
<td width="50%"><strong>Concert</strong><br><sub>Notes rise on the downbeat</sub><br><br><img src="docs/scenes/orchestra.gif" width="590" alt="Notes rise on the downbeat"></td>
</tr>
<tr>
<td width="50%"><strong>Garden</strong><br><sub>Flowers follow the watering can</sub><br><br><img src="docs/scenes/garden.gif" width="590" alt="Flowers follow the watering can"></td>
<td width="50%"><strong>Rainbow</strong><br><sub>A brushstroke draws an arc across the bar</sub><br><br><img src="docs/scenes/rainbow.gif" width="590" alt="A brushstroke draws an arc across the bar"></td>
</tr>
<tr>
<td width="50%"><strong>Koi pond</strong><br><sub>A handful of food draws the koi closer</sub><br><br><img src="docs/scenes/pond.gif" width="590" alt="A handful of food draws the koi closer"></td>
<td width="50%"><strong>Jellyfish</strong><br><sub>A beam of light wakes the reef</sub><br><br><img src="docs/scenes/reef.gif" width="590" alt="A beam of light wakes the reef"></td>
</tr>
<tr>
<td width="50%"><strong>Paper planes</strong><br><sub>A flight through the clouds</sub><br><br><img src="docs/scenes/plane.gif" width="590" alt="A flight through the clouds"></td>
<td width="50%"><strong>Train</strong><br><sub>A red flag signals the train</sub><br><br><img src="docs/scenes/train.gif" width="590" alt="A red flag signals the train"></td>
</tr>
<tr>
<td width="50%"><strong>Windmills</strong><br><sub>One gust sets the blades spinning</sub><br><br><img src="docs/scenes/mills.gif" width="590" alt="One gust sets the blades spinning"></td>
<td width="50%"><strong>Maple leaves</strong><br><sub>A little rake and a shower of leaves</sub><br><br><img src="docs/scenes/maple.gif" width="590" alt="A little rake and a shower of leaves"></td>
</tr>
<tr>
<td width="50%"><strong>Stargazing</strong><br><sub>Stars join up above the telescope</sub><br><br><img src="docs/scenes/stars.gif" width="590" alt="Stars join up above the telescope"></td>
<td width="50%"><strong>City lights</strong><br><sub>A click lights up the street</sub><br><br><img src="docs/scenes/city.gif" width="590" alt="A click lights up the street"></td>
</tr>
</table>
