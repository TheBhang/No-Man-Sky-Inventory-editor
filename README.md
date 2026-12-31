# No Man’s Sky Inventory Editor

Edit a No Man’s Sky save on Windows, search your inventories and review changes before writing them back. Maintained by **TheBhang**. The interface opens in English on first launch. Choose another language, including Czech, from **Language**.

**[Download the Windows x64 ZIP](https://github.com/TheBhang/No-Man-Sky-Inventory-editor/releases/latest/download/NMS-Inventory-Editor-win-x64.zip)** · [Release history](https://github.com/TheBhang/No-Man-Sky-Inventory-editor/releases) · [Report a problem](https://github.com/TheBhang/No-Man-Sky-Inventory-editor/issues)

## Get started

1. Close the game. Keep a separate copy of your save folder.
2. Extract the entire ZIP into a writable folder such as Documents. The .NET runtime is included.
3. Run **NMSE.exe**. Windows may show a SmartScreen prompt because the executable is unsigned.
4. Choose a slot and file, then click **Load**. Start with a copy of your Steam save.
5. On **Overview**, select **Find in inventories** to search by item name, internal ID or location. Select **Show issues only** to inspect duplicate positions, invalid quantities and missing IDs.
6. Use **Save** to review changes and back up the loaded save before writing. **Save a copy** creates a separate .hg file and keeps the original open. A standalone copy excludes account files and platform metadata.

## Updates

Choose **Help → Check for Updates** to compare your version with the latest stable GitHub release. **Check for updates at startup** is optional and off by default. Checks send a request to GitHub without save data. If a newer version is available, review its notes and choose **Install update**. Select a writable parent folder. The editor checks the ZIP against GitHub’s SHA-256 digest and extracts it into a new versioned folder. Save your work and close the old editor before starting the new **NMSE.exe**. The previous installation remains available.

## Editing in 2.2

**Inventories** adapt the tiles to the available width. Search by name, ID or category. Press Enter to cycle through matches and Esc to clear the filter. Select **Large tiles** for more room per item. Search only changes the display. Pinned slots stay in place during automatic stacking.

**Overview** adapts to window width. Select a balance to change Units, Nanites or Quicksilver. Artwork appears for exact gallery matches. Use **Top up supplies** or **One-click upgrade** to save named presets. Upgrade presets remember the level and equipment categories. Check the selected ship and multi-tool before applying one.

**Edit → Change history** (Ctrl+Shift+H) shows checkpoints for the current save. Select a step to compare against your current state, then choose **Restore this step**. Ctrl+Z and Ctrl+Y undo and redo save edits. Text fields and the JSON editor keep their own editing shortcuts. Use the Edit menu for save-level undo while typing.

Closely spaced edits are grouped. Up to 30 previous steps are kept in memory, subject to a 96 MiB compressed history budget with a minimum of two states after an edit. Opening, importing or reloading a save starts a new session. Editing after undo replaces the redo branch. Saving writes the current state to disk. Undoing a saved edit requires saving again to update the file. Account files, external settings and backup restores are outside session history.

**Optimize technology** previews slot moves for your exosuit, active multi-tool, active ship or freighter. Coordinates are column and row starting at 1. The lightning symbol marks a supercharged destination. The planner searches for moves and swaps that improve matching horizontal or vertical links or fill existing supercharged positions. It leaves blocked slots, unrecognized items and damaged modules in place. The counts measure layout changes, not simulated damage or range. Review the moves before applying.

**Edit → Restore Backup** lets you label a ZIP locally and compare its file list, sizes and CRCs with the newest other backup before restoring. Labels do not prevent automatic rotation.

## What you can edit

- Inspect equipment, currencies, active missions and inventory capacity on the overview.
- Upgrade your exosuit, ship or multi-tool with a preview. Top up supplies, recharge technology and sort cargo.
- Browse 113 ship and multi-tool appearances or keep a collection of your own.
- Manage bases, settlements, companions, fleets, rewards and mission progress. Completing a mission line can skip rewards.
- Inspect raw JSON, export data and restore backups from the Edit menu.

## Compatibility

This release targets No Man’s Sky 7.16 on Windows x64. The main workflow is Steam. In-game loading has not been verified for this release. Treat other platforms as experimental. PS4 memory.dat supports inspection and JSON export only. Xbox container saves use their own save and restore workflow. Avoid editing while cloud sync is running.

For detailed panel instructions see the [inherited user guide](docs/user/README.md). Some screenshots and menu locations refer to earlier versions.

## Build and test

With the .NET 10 SDK installed, run the following from the repository root.

```sh
dotnet test NMSE.Tests/NMSE.Tests.csproj
dotnet publish NMSE.csproj -c Release -p:PublishAot=false --self-contained true
```

## Credits and source

TheBhang maintains this modified edition based on [NMSE 1.7.4](https://github.com/vectorcmdr/NMSE) by vectorcmdr and contributors. See the [change history](CHANGELOG.md), [upstream documentation](README-NMSE.md), [AGPL-3.0 license](LICENSE) and [third-party notices](LICENCE-DATA.txt). The upstream project excludes game-derived portions from its license. No Man’s Sky and its artwork belong to Hello Games. This unofficial project is independent of Hello Games.

[Source code for version 2.2.0](https://github.com/TheBhang/No-Man-Sky-Inventory-editor/tree/v2.2.0)
