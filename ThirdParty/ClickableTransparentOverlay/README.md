# ClickableTransparentOverlay

This directory contains the library source from [ClickableTransparentOverlay 11.1.0](https://github.com/zaafar/ClickableTransparentOverlay/tree/297f3d4f07868f1dd221ed0b6276f77bef5e9bc5/ClickableTransparentOverlay), distributed under the [Apache License 2.0](LICENSE).

The upstream package exposes ImageSharp types in its texture API. GameHelper builds this copy to use SkiaSharp for PNG, WebP and generated map textures. The project targets the same Windows runtime as GameHelper and stages the license notices with the application.

When updating upstream, preserve the changes in Overlay.cs and ImGuiRenderer.cs. File loading requests straight-alpha RGBA8888 data. The in-memory overload expects an SKBitmap with the same layout. Direct3D copies the pixels during upload, so callers can dispose of the bitmap when the call returns.

The PoE1 project uses the supplied PoE2 fork with .NET 10 for Windows x64, ImGui.NET 1.91.6.1
and SkiaSharp 4.159.0. The renderer releases its ImGui context and Direct3D
references during disposal. The local `OnRenderStopped` hook runs in the render loop's
`finally` block so the host can release its reader on the owning thread before shutdown.
Run the [texture tests](../../README.md#verify-the-net-10-build)
after changing the renderer, Radar map generation or HealthBars textures.
