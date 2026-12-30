# GameHelper for Path of Exile 1

GameHelper is a standalone Windows x64 overlay for Path of Exile 1. This community
continuation of the original project by GameHelper (zaafar) uses SkiaSharp for
map and health bar textures.

The solution includes Radar, HealthBars, PreloadAlert, WorldDrawing and
AutoHotKeyTrigger. **F12** opens the settings. See the
[distribution notes and credits](Distribution/README.md) for runtime requirements.

> **Account risk**
>
> This unofficial project reads the game client's memory. Using it may lead to
> account restrictions. Check the [Path of Exile Terms of Use](https://www.pathofexile.com/legal/terms-of-use-and-privacy-policy)
> before use. Game updates can invalidate offsets. Keep automated input disabled
> while checking compatibility.

## Compatibility

A live test in one PoE1 area verified the game state, player health and position,
terrain, entity list and both map elements. The overlay ran for 120 in-game frames
with all four display plugins enabled. The check excluded AutoHotKeyTrigger.
Area transitions, combat, controller mode and other client builds remain unverified.

## Build on Windows x64

Install the .NET 10 SDK for Windows x64 and run these commands from this directory.
The host, renderer and plugins share ImGui.NET 1.91.6.1 through `Directory.Build.props`.

```powershell
dotnet build .\GameOverlay.sln -c Release
dotnet build .\GameOverlay.sln -c Debug
```

The solution assembles the application, launcher, five plugins and assets in
`GameHelper\bin\Release\net10.0-windows\win-x64` or
`GameHelper\bin\Debug\net10.0-windows\win-x64`. Run `GameHelper.exe` from that
directory so the overlay can find its plugins and assets. Building only
`GameHelper.csproj` omits the launcher and plugins. The optional plugin template builds separately with
`dotnet build .\SamplePluginTemplate\Changeme -c Release`.

## Verify the .NET 10 build

After building the solution, run the graphics tests on Windows x64.

```powershell
dotnet run --project .\TextureTests -c Release -- .\GameHelper\bin\Release\net10.0-windows\win-x64
dotnet list .\GameOverlay.sln package --include-transitive --vulnerable
```

The tests load all five plugin assemblies, verify the managed and native ImGui
versions and generate draw data for a settings window. They use the Direct3D 11
software renderer (WARP) to check PNG uploads, the texture cache, map rotation and RGBA pixels
and transparency, JPEG export, resizing and disposal. No game or visible window
is needed.

To compare a fresh Release build with the unpacked .NET 10 release, run
`dotnet run --project .\Verification -c Release -- <unpacked-release-directory> .\GameHelper\bin\Release\net10.0-windows\win-x64`.
This compares all nine managed assemblies by metadata and IL, native apphost
code and supporting files. Use the same compiler for both builds.

The solution builds [ClickableTransparentOverlay](ThirdParty/ClickableTransparentOverlay/README.md)
from source. The upstream NuGet package uses ImageSharp in its public API.
SkiaSharp and its Windows native library share the version in `Directory.Build.props`.
Distribute the whole output directory. Keep `cimgui.dll` and `libSkiaSharp.dll`
beside the executable and include the `licenses` directory.
Rebuild custom plugins that pass in-memory images to the overlay using
`SKBitmap` with RGBA8888 pixels and straight alpha.

## Changes from the original project

- Updated PoE1 structures, static patterns, stat IDs, loaded file lookup and actor skill stages.
- Restored area stats, world item details, ground labels and the Augury selection window.
- Restored keyboard delay settings and AutoHotKeyTrigger's expression parser for Dynamic LINQ 1.7.4.
- Kept the original PoE1 plugin assets. Radar uses SkiaSharp for map generation
  and preserves terrain coordinates when resizing textures to fit 8192 pixels.
- Enabled plugins in sequence so Radar and HealthBars can safely share the renderer's texture cache.

## License and credits

This project is distributed under the [GNU General Public License, version 3](LICENSE)
(`GPL-3.0-only`). See the [original project credits](Distribution/README.md#origin-and-credits).
The vendored [ClickableTransparentOverlay](ThirdParty/ClickableTransparentOverlay/README.md)
retains its [Apache 2.0 license](ThirdParty/ClickableTransparentOverlay/LICENSE).
NuGet dependencies remain under their respective licenses.
