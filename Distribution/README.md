# GameHelper for Path of Exile 1 – continued

Overlay for **Path of Exile 1** (Radar, HealthBars, PreloadAlert, AutoHotKeyTrigger, WorldDrawing).
A live test covered a single PoE1 area and the four display plugins.
Automated input was disabled.

## Origin and credits

GameHelper / GameOverlay was written by **GameHelper** (zaafar) on ownedcore, with help from the people listed in
`GameOffsets/GameProcessName.cs` and the ownedcore community. In November 2024 he posted the source code in his
thread for anyone who wants to keep it updated:
[GameHelper: A light version of PoeHUD/Exile-Api](https://www.ownedcore.com/forums/mmo/path-of-exile/poe-bots-programs/953353-gamehelper-light-version-of-poehud-exile-api.html).

This community continuation updates the PoE1 offsets, renderer and runtime.
The [source and GPL-3.0-only license](https://github.com/Rainson12/GameHelper-PoE1)
are available on GitHub. Third-party components retain their own licenses.

## Changes compared to the posted source

- Updated static patterns, structure offsets, stat IDs and game file columns.
- Controller mode: large map container offset updated.
- Keyboard Config: optional random delay between key presses ("Add random delay", min/max in ms).
- Fixes found while updating: buff/flask fields, chat detection, passive tree, skill use stage, shrine/town flags.
- AutoHotKeyTrigger uses System.Linq.Dynamic.Core 1.7.4 for expressions.
- GameHelper and its plugins target .NET 10 on Windows x64 and use ImGui.NET 1.91.6.1.
- Radar and HealthBars use ClickableTransparentOverlay 11.1.0 adapted for SkiaSharp 4.159.0.
  Keep the native DLLs beside the executable and include the `licenses` directory.
- The launcher has no automatic update source in this version.

## Running a build

1. Install the [.NET 10 Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) for Windows x64.
2. Keep the output directory together with its plugins, assets, native libraries and licenses.
3. Run `GameHelper.exe` from that directory. Use **F12** to open the settings.

## Good to know

- **F12** opens the settings. Settings are saved when you close the settings window or exit GameHelper normally;
  a crash or killing the process loses unsaved changes.
- AutoHotKeyTrigger only presses keys when a profile is selected ("No Profile Selected" in its debug window).
- **After a game patch, do not use AutoHotKeyTrigger until a new version is out.** Broken offsets can make it
  spam flasks or skills.
- Preload and TGT files are not included, use your own.

## Disclaimer

This third-party tool reads the game's memory. Use may result in account restrictions.
Review the [Path of Exile Terms of Use](https://www.pathofexile.com/legal/terms-of-use-and-privacy-policy).
The software comes without warranty.

## Building (source zip)

Install the .NET 10 SDK and run `dotnet build GameOverlay.sln -c Release` from the directory containing the solution.
The output is in `GameHelper/bin/Release/net10.0-windows/win-x64`.
