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

## What you can edit

- Inspect equipment, currencies, active missions and inventory capacity on the overview.
- Upgrade your exosuit, ship or multi-tool with a preview. Top up supplies, recharge technology and sort cargo.
- Browse 113 ship and multi-tool appearances or keep a collection of your own.
- Manage bases, settlements, companions, fleets, rewards and mission progress. Completing a mission line can skip rewards.
- Inspect raw JSON, export data and restore backups from the Edit menu.

## Compatibility

This release targets No Man’s Sky 7.16 on Windows x64. The main workflow is Steam. The Windows interface and in-game loading have not been verified for this release. Treat other platforms as experimental. PS4 memory.dat supports inspection and JSON export only. Xbox container saves use their own save and restore workflow. Avoid editing while cloud sync is running.

For detailed panel instructions see the [inherited user guide](docs/user/README.md). Some screenshots and menu locations refer to earlier versions.

## Build and test

With the .NET 10 SDK installed, run the following from the repository root.

```sh
dotnet test NMSE.Tests/NMSE.Tests.csproj
dotnet publish NMSE.csproj -c Release -p:PublishAot=false --self-contained true
```

## Credits and source

TheBhang maintains this modified edition based on [NMSE 1.7.4](https://github.com/vectorcmdr/NMSE) by vectorcmdr and contributors. See the [change history](CHANGELOG.md), [upstream documentation](README-NMSE.md), [AGPL-3.0 license](LICENSE) and [third-party notices](LICENCE-DATA.txt). The upstream project excludes game-derived portions from its license. No Man’s Sky and its artwork belong to Hello Games. This unofficial project is independent of Hello Games.

[Source code for version 2.0.0](https://github.com/TheBhang/No-Man-Sky-Inventory-editor/tree/v2.0.0)
