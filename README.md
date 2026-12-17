# Emergency 4 Launcher

A small launcher for **Emergency 4**, **Emergency 4 Deluxe** and **911: First Responders**. Pick a mod from a list and start the game or the editor with that mod loaded, without making shortcuts by hand.

## Contents

- [Requirements](#requirements)
- [Getting started](#getting-started)
- [The window](#the-window)
- [What it remembers](#what-it-remembers)
- [Which folders count as mods](#which-folders-count-as-mods)
- [How the game is started](#how-the-game-is-started)
- [Troubleshooting](#troubleshooting)

## Requirements

- Windows 10 or 11. Windows 7 and 8 also work if .NET Framework 4.5 or newer is installed.
- Nothing to install. `Emergency 4 Launcher.exe` is a single file. Put it anywhere you like (desktop, game folder, tools folder) and run it.

> **Note:** The first time you run it, Windows SmartScreen may say *"Windows protected your PC"* because the file isn't signed. Click **More info**, then **Run anyway**.

## Getting started

1. Start `Emergency 4 Launcher.exe`.
2. Click the green **+** button next to **EM4 Game Install**.
3. Click **Browse...** and choose the game's executable, for example:
   - `...\steamapps\common\EMERGENCY 4 Deluxe\Em4.exe`
   - `C:\Program Files (x86)\WizardWorks\911 - First Responders\Em4.exe`
4. A name is suggested from the game folder (*Emergency 4*, *Emergency 4 Deluxe* or *911: First Responders*). Pick one from the list or type your own. Each install needs a different name.
5. Click **Save**. The mods in that game's `Mods` folder appear in the list.
6. Select a mod and click **Start Game** or **Start Editor**.

You can add as many game installs as you like, for example a Steam copy and a 911: First Responders copy.

## The window

### EM4 Game Install

| Control | What it does |
|---|---|
| **Dropdown** | Choose which game install you're working with. The full path to its executable is shown underneath. |
| **+** (green) | Add a game install. |
| **−** (red) | Remove the selected install from the list. You're asked to confirm first. No game or mod files are deleted, and your favorites for that install come back if you add it again. |

### Search

| Control | What it does |
|---|---|
| **Search box** | Filters the mod list as you type. Matches the mod's name or its folder name. |
| **List favorites only** | Shows only mods you've marked as favorites. |
| **List mods from all installs** | Shows mods from every game install at once, with a **Game Install** column saying which install each mod belongs to. Only available when you've added two or more installs. |

### Mods

Lists every mod in the selected install's `Mods` folder. Only one mod can be selected at a time.

- The name shown comes from the mod's `e4mod.info` file. If it has no name, the folder name is used.
- A gold ★ marks a favorite mod.
- **(No Mods)** at the top starts the plain game or editor with no mod loaded. It's hidden while searching or when **List favorites only** is on.
- The **refresh icon** next to *Mods* (or **F5**) re-reads the `Mods` folder, for example after installing or deleting a mod.
- **Double-click** a mod, or press **Enter**, to start the game with it.

**Hover over a mod for 2 seconds** to see its details:

- Name and folder name
- Author, version and comment (if the `e4mod.info` file has them)
- Size of the mod folder in MB and GB. This is worked out in the background, so large mods may show *"calculating..."* for a moment.

### Options

The switches above the buttons:

| Switch | What it does |
|---|---|
| **Safe mode** | Starts the game with safe graphics settings: 800×600, 16-bit colour, shadows off, low detail. Use this if the game won't start or doesn't display properly. |
| **VSync** | Starts the game with vertical sync on, which caps the frame rate to your monitor's refresh rate and can stop screen tearing. |
| **Close on launch** | Closes the launcher once the game or editor has started. If starting fails, the launcher stays open. |

- Safe mode and VSync can't both be on. Turning one on turns the other off.
- Both only affect **Start Game**, not the editor.
- While one of them is on, a coloured bar at the bottom of the window reminds you: **orange** for safe mode, **light blue** for VSync.
- Hover over a switch for a short description.

### Buttons

| Button | What it does |
|---|---|
| **Start Game** | Starts the game with the selected mod. |
| **Start Editor** | Starts the map editor with the selected mod. |
| **Mark Favorite** / **Unmark Favorite** | Adds or removes the selected mod from your favorites. |
| **Open Mod Folder** | Opens the selected mod's folder in Explorer. |
| **Open Game Folder** | Opens the folder containing the game's executable. |

The status line at the bottom shows what the launcher just did.

## What it remembers

Everything below is saved automatically and restored the next time you open the launcher:

- Your game installs and which one was selected
- The last mod you selected (if it no longer exists, nothing is selected)
- Favorites
- **List favorites only** and **List mods from all installs**
- **Safe mode**, **VSync** and **Close on launch**
- Window size

Settings are stored in:

```
%APPDATA%\Emergency 4 Launcher\settings.xml
```

To reset the launcher completely, close it and delete that file.

## Which folders count as mods

A folder inside `<game folder>\Mods\` is listed only if it contains an `e4mod.info` file. Backup copies, archives and other folders without that file are skipped.

If a mod you expect is missing:

- Check that it's in the `Mods` folder of the install selected in the dropdown, or turn on **List mods from all installs**.
- Check that its folder contains `e4mod.info`.
- Click the refresh icon or press **F5**.

## How the game is started

The launcher runs the game's executable from its own folder with these command lines. The mod name is the mod's **folder name**.

| Action | Command line |
|---|---|
| Start Game | `Em4.exe -game -mod "<mod folder>"` |
| Start Game (Safe mode) | `Em4.exe -safe -mod "<mod folder>"` |
| Start Game (VSync) | `Em4.exe -video -mod "<mod folder>"` |
| Start Editor | `Em4.exe -editor -mod "<mod folder>"` |
| (No Mods) | The same, without the `-mod` part |

You can use the same command lines in your own shortcuts.

> **Note:** EM4 only reads `-mod` when it comes second, right after `-game`, `-safe`, `-video` or `-editor`. `Em4.exe -mod "<name>"` on its own does **not** load the mod.

## Troubleshooting

**"Game executable not found"**
The game was moved or uninstalled. Remove the install with the red **−** button and add it again with **+**.

**The game starts but the mod doesn't load**
Make sure the mod works when started from the game's own mod menu. The launcher passes the folder name exactly as it appears in the `Mods` folder.

**The game won't start or shows a black screen**
Turn on **Safe mode** and try again.

**The game is installed in Program Files**
That's fine for launching. Installing or editing mods there may need administrator rights, but the launcher itself only reads that folder.
