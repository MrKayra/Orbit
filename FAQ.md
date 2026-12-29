# Orbit FAQ

Orbit is a BepInEx mod for Among Us on Windows. This FAQ covers the revised **3.47.40** installer and updater.

[Download Orbit](https://github.com/MrKayra/Orbit/releases/latest) · [Choose Steam or Epic](#how-do-i-choose-steam-or-epic) · [Fix update errors](#why-did-my-update-stop) · [Report a problem](https://github.com/MrKayra/Orbit/issues)

## Installation

### Which ZIP should I download?

Choose the asset ending in `-Automatic-Installer.zip` under **Assets** on the [latest release](https://github.com/MrKayra/Orbit/releases/latest). It includes BepInEx and selects the x86 or x64 files automatically. The source archives are for developers.

### How do I install Orbit?

Close the game, extract the entire installer ZIP, and run **Setup.cmd**. Select a numbered game folder. Choose **Install** for a new copy or **Update** for an existing installation. Confirm with **Y**. The first game launch may take longer while support files are generated.

### How do I choose Steam or Epic?

Read the store, architecture and full path in the selector. If no entry matches, choose **Browse** and select the correct **Among Us.exe**. From Command Prompt in the extracted folder you can also run this example if the path matches your PC.

```bat
Setup.cmd -GamePath "%USERPROFILE%\Epic Games\AmongUs"
```

Each game gets its own store-labeled shortcuts. The short code distinguishes different folders. Older unlabeled shortcuts may still point at a previous copy.

### How do I keep separate profiles or copy my settings?

Choose **Keep independent settings** for a fresh setup or to preserve the destination's current settings. To import once, choose the source game during installation, or select **Copy settings and profiles** later on the destination. Check the direction before confirming.

Setup copies the available Orbit configuration and saved profiles. It backs up matching destination files first. Profiles are replaced as a group, so copying does not merge profile names. Later edits stay local to each game. Launch Orbit on the source once if there are no settings yet.

### What if my Epic launch ID is missing?

Update Orbit and restart your game. The revised 3.47.40 launcher checks both the legacy Epic manifests and the newer Epic Games Launcher v2 installation records for your Windows account.

Orbit saves your mode first. Choose **Yes** to try opening the game directly, or **No** to launch it from the Epic library yourself. Direct launch may require Epic sign-in. If the game is missing from your library, verify your installation with Epic.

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
| **Plugin metadata mismatch** | The release's plugin version or checksum doesn't match. Retry after the maintainer replaces the installer. Download the latest corrected asset. |
| **Archive hash mismatch** | The download doesn't match GitHub's checksum. Retry once. If it persists, report the release and exact message. |
| **Installer unavailable** | The release asset or its checksum may still be unavailable. Wait for the upload to finish, then check again. |
| **Package verification failed** | Download the installer again and extract the entire ZIP into a fresh folder. Avoid merging it with an older installer. |
| **Update ready. Restart Among Us.** | Installation has finished. Close the game completely and reopen it. |

## Removal and support

### Should I update, repair or uninstall?

- **Update** replaces the plugin and refreshes shortcuts. Existing users can instead update in Orbit and restart each game copy.
- **Repair** restores missing or changed bundled loader files on a recognized installation. It can replace customized loader files. Back up custom mods first.
- **Uninstall** removes Orbit's active DLL and its matching new desktop shortcuts. It leaves BepInEx, other mods and settings in place. If you want BepInEx disabled, select Vanilla before uninstalling and close the game.

Setup keeps file backups in `%LOCALAPPDATA%\OrbitLauncher\backups`, grouped by installation code and time. A backup contains replaced files, not a full game copy.

### Why does setup say it needs write access?

Close the game. If Windows protects the game directory, run the trusted extracted Setup.cmd as administrator. Check the selected game path again before confirming.

### What should I include in a bug report?

[Open a GitHub issue](https://github.com/MrKayra/Orbit/issues) with the following details.

- Orbit version and Among Us version
- Steam, Epic Games, or another installation
- What you did, what you expected, and what happened
- Exact error text or a screenshot
- Relevant lines from `BepInEx\LogOutput.log` in the game folder, if available

Remove personal information, Windows usernames, and private lobby codes before posting.
