# Orbit FAQ

Orbit is a BepInEx mod for Among Us on Windows. This FAQ covers the revised **3.47.39** installer and updater.

[Download Orbit](https://github.com/MrKayra/Orbit/releases/latest) · [Choose Steam or Epic](#how-do-i-choose-steam-or-epic) · [Fix update errors](#why-did-my-update-stop) · [Report a problem](https://github.com/MrKayra/Orbit/issues)

## Installation

### Which ZIP should I download?

Choose the asset ending in `-Automatic-Installer.zip` under **Assets** on the [latest release](https://github.com/MrKayra/Orbit/releases/latest). It includes BepInEx and selects the x86 or x64 files automatically. The source archives are there aswell.

### How do I install Orbit?

1. Close Among Us.
2. Right-click the installer ZIP and choose **Extract All**. Keep the extracted folder for repairs and removal.
3. If you have both Steam and Epic installed, [choose your copy first](#how-do-i-choose-steam-or-epic). Otherwise, open the extracted folder and double-click `Setup.cmd`.
4. Check the **Game folder** shown in the installer. Wait for **Installation verified**.
5. Launch **Among Us - Orbit** from your desktop. At the main menu, press **F1**.

The first launch can take longer while Orbit generates support files. Give it time to finish before starting another copy.

### How do I choose Steam or Epic?

Setup tries the game folder it saved last time, then Steam, then Epic. If it finds a valid copy, it can skip the folder picker. Use `-GamePath` to choose the copy yourself.

1. Find the folder containing the **Among Us.exe** you want to use. If a suggested folder is empty, see [How do I find my game folder?](#how-do-i-find-my-game-folder).
2. Close Among Us. Open the extracted **Orbit installer folder** in File Explorer.
3. Click the address bar, type `cmd`, and press **Enter**.
4. Run one of the following commands. Replace the path in quotes if your game is elsewhere.

**Epic Games** — example for a game installed under your Windows profile

```bat
Setup.cmd -GamePath "%USERPROFILE%\Epic Games\AmongUs"
```

**Steam** — example for the default Steam library

```bat
Setup.cmd -GamePath "C:\Program Files (x86)\Steam\steamapps\common\Among Us"
```

You can also type `Setup.cmd -GamePath ` with a trailing space, drag **Among Us.exe** into the Command Prompt window, and press **Enter**.

Setup remembers your choice in `device-install.json`. Choosing a different copy leaves the previous installation in place. If you use Orbit with both copies, keep a separate extracted installer folder for each so their installation records stay separate.

### How do I find my game folder?

Open File Explorer and search **This PC** for `Among Us.exe`. Right-click a result and choose **Open file location**. Look for `Among Us_Data`, `GameAssembly.dll`, and `UnityPlayer.dll` next to the executable.

- An Epic installation often contains a hidden `.egstore` folder. Try pasting `%USERPROFILE%\Epic Games\AmongUs` into File Explorer's address bar.
- A Steam installation usually has `steamapps\common` in its path.
- Ignore temporary copies under `AppData\Local\Temp`.

You don't need to move the game or create an empty folder.

## Launching and controls

### Can I play without Orbit?

Close Among Us before switching modes.

| Desktop shortcut | What it does |
| --- | --- |
| **Among Us - Orbit** | Starts the game with BepInEx enabled. |
| **Among Us - Vanilla** | Disables BepInEx and keeps your Orbit settings. Other BepInEx mods are disabled too. |
| **Among Us - Choose mode** | Lets you pick Orbit or Vanilla before launch. |

### Why doesn't F1 open the menu?

Make sure you launched **Among Us - Orbit** and installed it into the copy you're playing. Try **Fn + F1** if your keyboard uses the function keys for media controls.

If you changed the menu key and forgot it, press **Ctrl + Shift + F1**. This opens Orbit and **resets all Orbit shortcuts** to their defaults.

### Why are some controls unavailable?

Some actions need a specific game state, role, or host permission. For example, online player removal requires the lobby host. Check the message at the bottom of the menu and make sure Orbit isn't paused.

## Updates

### How do automatic updates work?

Orbit checks GitHub when the main menu loads. Press **F1** and select **Update** at the bottom of Orbit to change **Automatic updates on launch**.

- **On** — Orbit downloads, verifies, and installs the update. The startup window and the in-menu Update window show the same progress.
- **Off** — Orbit still checks for updates and lets you know when one is available. Choose **Update Now** to install it.

Closing the window doesn't cancel an active update. When Orbit says the update is installed, **restart Among Us** to load it.

### Why is Orbit offering the same version again?

A release can include a revised plugin under the same version number. Orbit compares the plugin in the release with your installed `OrbitMenu.dll`. If they differ, it can install the revision without a version bump.

Even with automatic installation off, Orbit may download the ZIP to compare the files. If the DLL is identical, Orbit skips installation.

### Why did my update stop?

| Message | What to do |
| --- | --- |
| **Plugin metadata mismatch** | The release's plugin version or checksum doesn't match. Retry after the maintainer replaces the installer. If you downloaded the original 3.47.39 ZIP, get the revised asset. |
| **Archive hash mismatch** | The download doesn't match GitHub's checksum. Retry once. If it persists, report the release and exact message. |
| **Installer unavailable** | The release asset or its checksum may still be unavailable. Wait for the upload to finish, then check again. |
| **Package verification failed** | Download the installer again and extract the entire ZIP into a fresh folder. Avoid merging it with an older installer. |
| **Update ready. Restart Among Us.** | Installation has finished. Close the game completely and reopen it. |

## Removal and support

### How do I uninstall Orbit?

If you only want to play unmodded, use **Among Us - Vanilla**. For removal, close the game and open the original extracted installer folder containing `install-manifest.json`. Confirm that its `GamePath` points to the right copy of Among Us. Right-click `Uninstall.ps1` and choose **Run with PowerShell**.

The uninstaller moves the recorded loader files and directories into a timestamped `backups` folder. This can include other mods inside `BepInEx`. Back up anything you want to keep first. If the manifest is missing or the script reports a changed file, stop and include the message in a support request.

### What should I include in a bug report?

[Open a GitHub issue](https://github.com/MrKayra/Orbit/issues) with the following details.

- Orbit version and Among Us version
- Steam, Epic Games, or another installation
- What you did, what you expected, and what happened
- Exact error text or a screenshot
- Relevant lines from `BepInEx\LogOutput.log` in the game folder, if available

Remove personal information, Windows usernames, and private lobby codes before posting.
