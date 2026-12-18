# PinStart
> [!NOTE]
> **Also check out [FluentFox](https://github.com/Deathbyteacup/fluentfox)** and **[FluentBird](https://github.com/Deathbyteacup/fluentbird)**: Fluent Design and Mica for Firefox and Thunderbird.
<p align="center">
  <picture>
    <source srcset="https://www.dannyking.co.uk/github/pinstart-logo dark.png?cb=1" media="(prefers-color-scheme: dark)">
    <source srcset="https://www.dannyking.co.uk/github/pinstart-logo.png?cb=1" media="(prefers-color-scheme: light)">
    <img src="https://www.dannyking.co.uk/github/pinstart-logo.png" alt="PinStart Logo" style="width:50%;">
  </picture>
</p>

PinStart lets you pin files to the Windows 11 Start menu. Choose the documents you use most, and PinStart keeps them at the top of the **Recommended** section, in your chosen order, so you can stop hunting through recent files.

Windows 11 has no built-in way to pin files to Recommended, or to stop it filling up with whatever you opened last. PinStart takes over that list. Your pinned files always show first, and nothing else appears.

Created by Danny King - www.dannyking.co.uk

Released under the MIT License

<p align="center">
  <img src="https://www.dannyking.co.uk/github/pinstart-preview.png" alt="PinStart settings window and pinned files in the Windows 11 Start menu Recommended section" style="width:90%;">
</p>

---------------------------------------------------------------

Features
--------
- Pin any files to the Windows 11 Start menu **Recommended** section, in your order
- Hides other recent files from Start, so Recommended only shows what you pinned
- Event-driven: reacts the moment the Recent folder changes, with no polling, timers or scheduled tasks
- Lightweight background agent with no window and no tray icon, and no CPU use while idle
- Settings app with Fluent Design and Mica, following your light/dark mode and Windows accent colour
- Add files with a file picker or by dragging and dropping, and reorder them with one click
- Optional start with Windows
- No administrator rights or installer needed, and no internet connection or telemetry
- Builds from source with the compiler that's part of Windows. Nothing else to install

There may be some bugs and issues, especially on Windows builds other than Windows 11.
If reporting an issue, please use the report templates, including your Windows version and build number, and the contents of the log file (see **Files** below).
Thanks!

1.0.0 Release Notes
--------
- Initial release
- Added: background agent that keeps pinned files at the top of Start's Recommended section
- Added: settings app with Fluent Design, Mica, light/dark mode and accent colour support
- Added: drag and drop, reordering, and "Show in File Explorer" for each pin
- Added: start with Windows, and a one-click rebuild of the Recent folder
- Added: handling for files on drives that aren't connected yet, which are added automatically once the drive comes back

Credits
--------
The interface uses the Segoe Fluent Icons font that comes with Windows 11. No Microsoft icons or artwork are included in this repository.

---------------------------------------------------------------

Setup Instructions
------------------

1. Download PinStart
   - Download the latest version from the **Releases** page, or clone this repository
   - Extract the folder somewhere permanent, for example `%LOCALAPPDATA%\Programs\PinStart`
   - Keep `PinStart.exe` and `PinStartAgent.exe` together in the same folder

2. Build it (only if you downloaded the source code)
   - Double-click `build.cmd`
   - This uses the .NET Framework C# compiler that's already part of Windows, so there's nothing to install
   - It creates `PinStart.exe` and `PinStartAgent.exe` in the same folder

3. Choose your pinned files
   - Open `PinStart.exe`
   - Click **Add files…**, or drag files onto the window
   - Use the arrows to set the order. The top file appears first in Start

4. Turn it on
   - Switch on **Keep files pinned**
   - Switch on **Start with Windows** to keep your pins after a restart

5. Open the Start menu. Your pinned files are now in Recommended.

---------------------------------------------------------------

How It Works
------------------

Windows builds Start's Recommended list from your recent files, stored in `%APPDATA%\Microsoft\Windows\Recent`.

PinStart's background agent asks Windows to report changes in that folder. When a file is opened or removed and a recent item appears or disappears, it clears the folder and recreates shortcuts to your pinned files, with the first pin newest so it shows on top. It doesn't poll or check the folder on a timer, so it uses no CPU while nothing changes.

> [!IMPORTANT]
> While pinning is on, PinStart clears **all** other recent items, as soon as they appear. That includes recent files in Start, recent files in File Explorer's Home and Quick Access, and recent and pinned items in taskbar jump lists.
> Turn off **Keep files pinned** at any time to get normal recent-file history back.

---------------------------------------------------------------

Files
------------------

| Location | Contents |
|---|---|
| `%APPDATA%\PinStart\config.json` | Your pinned files, in order. Changes are picked up automatically. |
| `%LOCALAPPDATA%\PinStart\PinStart.log` | Activity and errors. Please include this when reporting an issue. |
| `%LOCALAPPDATA%\PinStart\status.txt` | Last reset time, shown in the settings window. |

---------------------------------------------------------------

Uninstall
------------------

1. Open PinStart and switch off **Start with Windows** and **Keep files pinned**.
2. Delete the PinStart folder, plus `%APPDATA%\PinStart` and `%LOCALAPPDATA%\PinStart`.

---------------------------------------------------------------

Known Issues
------------
- Designed for Windows 11. It runs on Windows 10, but Windows 10's Start menu has no Recommended section, and the settings window shows a plain background instead of Mica.
- Mica needs Windows 11 22H2 or later for the full effect.
- If another app or script also manages the Recent folder, the two will fight over it. PinStart detects this, pauses for a minute and notes it in the log.
- Pinned files on a network or removable drive are skipped while that drive is unavailable, and added back automatically when it returns.
- Report issues via the GitHub repository.

---------------------------------------------------------------

Questions?
Check the GitHub repo or open an issue there. Enjoy!

<!-- Keywords: pin files to Start menu Windows 11, pin documents to Recommended, Windows 11 Start menu Recommended section, customize Recommended files, hide recent files Start menu, pin recent files Windows 11, Start menu file pinning tool -->
