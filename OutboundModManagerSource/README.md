# Outbound Mod Manager

Outbound Mod Manager is a simple Windows utility for installing and managing community mods for **Outbound**. It can set up BepInEx for you, install mods from downloaded archives or DLL files, and let you enable, disable, or remove managed mods without editing the game folder by hand.

## Requirements

- Windows 10 or Windows 11 (64-bit)
- A Steam installation of Outbound
- An internet connection when installing BepInEx automatically

## Installation

1. Download the latest `OutboundModManager` ZIP.
2. Extract the ZIP to any folder outside the Outbound game directory.
3. Run `OutboundModManager.exe`.

Do not run the manager from inside the downloaded ZIP. Windows may show a SmartScreen warning for unsigned community applications. If you trust the file downloaded from this Nexus page, select **More info**, then **Run anyway**.

## First-time setup

The manager will attempt to find your Steam installation of Outbound automatically.

If it finds the wrong location—or cannot find the game—select **Choose Folder** and choose the folder containing `Outbound.exe`.

If BepInEx is not installed, select **Install BepInEx**. The manager will download the Outbound-compatible Windows IL2CPP version from the official BepInEx build server and install it in the selected game folder. Existing BepInEx loader files are backed up before replacement.

After installing BepInEx, launch Outbound once so it can finish creating its folders and configuration files. The first launch may take longer than normal.

## Installing mods

Download a mod from Nexus Mods, then either:

- Drag the downloaded file anywhere onto the manager window, or
- Select **Install Mod File** and choose it manually.

Supported files include standalone `.dll` plugins and common archive formats such as ZIP, 7z, RAR, TAR, GZip, BZip2, XZ, LZip, Zstandard, ARC, and ARJ.

You do not need to extract downloaded mod archives first. The manager understands common layouts such as:

```text
BepInEx/plugins/ExampleMod.dll
ExampleMod/BepInEx/plugins/ExampleMod.dll
ExampleMod.dll
```

Installed mods appear in the **Installed mods** list. Nexus file IDs and long timestamp numbers are automatically removed from displayed names when possible.

## Updating a mod

Download the new version from Nexus Mods and install it the same way as the original. When the manager recognizes the same plugin name, it replaces the managed files with the new version.

Close Outbound before installing or updating mods.

## Enabling and disabling mods

1. Select a mod from the installed-mod list.
2. Select **Disable** to prevent BepInEx from loading it.
3. Select **Enable** to make it load again.

Disabling a mod does not delete it. The manager temporarily changes its DLL extension so BepInEx ignores it.

Always close Outbound before changing a mod's enabled state.

## Uninstalling mods

Select a managed mod and choose **Uninstall**. The manager removes only the files it recorded for that mod.

Mods installed manually outside the manager are not automatically added to its list and should still be removed manually.

## Useful buttons

- **Launch Outbound** — Starts the game directly.
- **Open Game Folder** — Opens the selected Outbound installation.
- **Open Mods Folder** — Opens `BepInEx/plugins`.
- **View BepInEx Log** — Opens the log used for troubleshooting mod-loading problems.

## Troubleshooting

### The manager cannot find Outbound

Select **Choose Folder** and locate the directory containing `Outbound.exe`. For most Steam installations it is under:

```text
SteamLibrary/steamapps/common/Outbound
```

### A mod does not appear in the game

Confirm that:

- BepInEx shows as installed in the manager.
- The mod is marked **Enabled**.
- The mod is compatible with your current version of Outbound and BepInEx.
- Any required dependency mods are also installed.

Launch the game, close it, and use **View BepInEx Log** to look for the mod name or an error message.

### The archive is rejected

Make sure the download contains a BepInEx `.dll` plugin. Asset packs, source-code archives, password-protected archives, and mods made for a different mod loader may not work.

### Windows blocks the application

Download the manager only from its official Nexus Mods page. On the SmartScreen window, choose **More info** and verify that the filename is `OutboundModManager.exe` before selecting **Run anyway**.

## Important notes

- This is a community tool and is not affiliated with Outbound's developers, Steam, Nexus Mods, or the BepInEx project.
- Mod DLLs are executable code. Only install mods from authors and sources you trust.
- Back up important saves before experimenting with gameplay-changing mods.
- Multiplayer compatibility depends on the individual mod. Check each mod's description before using it in co-op.
