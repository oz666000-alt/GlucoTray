<img align="right" width="116" src="widget.png" alt="Demo reading with a steady trend arrow">

# GlucoTray

**Glucose readings next to the Windows clock**  
[Русский](README.md) · [Download installer](https://github.com/oz666000-alt/GlucoTray/releases/download/v0.3.3-beta/GlucoTray-Setup-0.3.3.exe) · [Report a bug](https://github.com/oz666000-alt/GlucoTray/issues)

My child has diabetes. When I work at my computer, my phone often sits beside me on silent. I can spend hours looking at a screen and still miss an important notification on my phone.

I wanted to see my child’s glucose and trend at a glance. That’s why I made GlucoTray. Now I’m sharing it with other families.

*Olga Kamelina*

> **0.3.3 beta** · Windows 11 · Russian LibreLinkUp account · mmol/L · Russian interface  
> Readings may be delayed and notifications may fail. Keep your primary alarms on. Check readings in the official app. Do not use GlucoTray to make treatment decisions.

## What you see

The tray icon shows the last reading. A floating circle also shows the trend arrow. You choose the color thresholds. A gray **!** means the connection failed or the reading is stale.

![Color settings and sample tray icons](colors.png)

All readings and thresholds shown here are examples, not clinical advice.

## Installation

1. Confirm that LibreLinkUp on your phone shows recent readings for the person you follow.
2. Download **GlucoTray-Setup-0.3.3.exe** from [the beta release](https://github.com/oz666000-alt/GlucoTray/releases/tag/v0.3.3-beta). When updating, first right-click the tray icon and choose **Выход** (Exit).
3. Run the installer. Leave **Запускать при входе в Windows** checked to start at sign-in. Click **Установить** (Install).

![Installer with startup, desktop shortcut and launch options](setup.png)

4. Confirm your color thresholds and sign in with your LibreLinkUp email and password. Compare the selected person, measurement time and reading with your phone.
5. If the icon is hidden, click **∧** beside the clock and drag the icon onto the taskbar.

The installer is unsigned. If Windows blocks it, keep security protections on.

## Testing status

App and installer self-tests passed, including extraction and temporary shortcut creation. Simulated network tests cover a single retry after DNS failure. Installation on another PC, resume from sleep and reliable alerts remain unverified.

## Privacy

GlucoTray connects to LibreLinkUp servers. Settings including email and selected profile details, logs and optional saved credentials remain in `%LOCALAPPDATA%\GlucoTray` after uninstall. Windows encrypts the saved password for the current Windows user.

## Contributing

[Build, test and contribute](CONTRIBUTING.md). Help with Nightscout and JugglucoNG is welcome. Neither is supported in this release.

© 2026 Камелина Ольга Сергеевна (Olga Kamelina) · [MIT](LICENSE.txt)  
Independent project. Abbott has not developed or endorsed GlucoTray. Trademarks belong to their respective owners.
