# Outbound Mod Manager

A small Windows manager for installing BepInEx mods for Outbound from ZIP archives.

## Current features

- Detects the common Steam installation locations for Outbound.
- Lets the player choose another Outbound installation folder.
- Automatically downloads and installs the pinned Outbound-compatible BepInEx IL2CPP Windows x64 build from the official BepInEx build server.
- Validates the download and backs up an existing BepInEx loader before replacing it.
- Installs ZIP, 7z, RAR, TAR, GZip, BZip2, XZ, LZip, Zstandard, ARC, and ARJ mod archives by button or drag and drop.
- Installs a standalone DLL into a managed folder named after that DLL.
- Enables and disables managed mods by renaming `.dll` to `.dlldisable`, without moving or deleting their files.
- Understands `BepInEx/plugins`, wrapper-folder, and flat DLL package layouts.
- Records which files each managed mod installed.
- Uses the main plugin DLL for clean mod names instead of Nexus download IDs and timestamps.
- Uninstalls only the files recorded for the selected mod.
- Opens the game, plugin folder, game folder, and BepInEx log.

## Testing

1. Start `OutboundModManager.exe`.
2. Confirm that it detects the correct Outbound folder.
3. Drag a downloaded Nexus mod ZIP anywhere over the window.
4. Confirm that the mod appears in the installed-mod list.
5. Launch Outbound and check the BepInEx log.

The current prototype uses the ZIP filename as its mod identity. Renaming the same mod's ZIP between versions can therefore install it as a second mod; embedded mod metadata is planned for a later version.
