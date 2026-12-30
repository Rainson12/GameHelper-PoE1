using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using ClickableTransparentOverlay;
using ImGuiNET;
using SkiaSharp;
using Vortice.Direct3D;
using Vortice.Direct3D11;

if (args.Length is < 1 or > 2 || !Directory.Exists(args[0]) || (args.Length == 2 && !Directory.Exists(args[1])))
{
    Console.Error.WriteLine("Pass the GameHelper output directory from a full solution build and optionally a pre-migration GameHelper output directory.");
    return 2;
}

var root = Path.GetFullPath(args[0]);
var deps = File.ReadAllText(Path.Combine(root, "GameHelper.deps.json"));
Check(!deps.Contains("SixLabors.ImageSharp") && !File.Exists(Path.Combine(root, "SixLabors.ImageSharp.dll")),
    "Old ImageSharp dependency or file still present.");
foreach (var file in new[] { "GameHelper.Reader.dll", "ImGui.NET.dll", "cimgui.dll", "SkiaSharp.dll", "libSkiaSharp.dll",
    "licenses/SkiaSharp.txt", "licenses/SkiaSharp-ThirdParty.txt", "licenses/ClickableTransparentOverlay.txt" })
{
    Check(File.Exists(Path.Combine(root, file)), $"Missing {file}");
}

// Exercise the exact binding and native library that will ship with the host.
foreach (var file in new[] { "ImGui.NET.dll", "cimgui.dll" })
{
    var packaged = File.ReadAllBytes(Path.Combine(root, file));
    var local = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, file));
    Check(packaged.AsSpan().SequenceEqual(local), $"Packaged {file} differs from the test build.");
}

var binding = typeof(ImGui).Assembly;
var version = binding.GetName().Version;
Check(ImGui.GetVersion() == version.ToString(3), "Native ImGui and the managed binding are out of sync.");
Console.WriteLine($"ImGui.NET {version}, native ImGui {ImGui.GetVersion()}");

// Use the host's loader so the test catches incompatible copies of SkiaSharp in plugin directories.
var host = typeof(GameHelper.Core).Assembly;
var rotate = typeof(GameHelper.RemoteObjects.States.InGameStateObjects.AreaInstance)
    .GetMethod("RotateGridCell", BindingFlags.Static | BindingFlags.NonPublic)
    .CreateDelegate<Func<int, int, byte, byte[], byte[], (int, int)>>();
Check(rotate(3, 5, 0, [0], [1, 0, 1]) == (17, 3), "Grid rotation changed.");
Check(rotate(3, 5, 0, [8], new byte[25]) == (3, 5), "Incomplete rotation read.");
Check(rotate(3, 5, 1, [0], [1, 0, 1]) == (3, 5), "Unknown rotation selector.");
Check(rotate(3, 5, 0, [0], [255, 0, 0]) == (3, 5), "Invalid rotation axis.");

var loader = host.GetType("GameHelper.Plugin.PluginAssemblyLoadContext", throwOnError: true);
PluginCompatibility.Check(host, loader, root, args.Length == 2 ? args[1] : null);
// Keep generated ImGui state and test-only defaults out of the user's working directory.
Directory.SetCurrentDirectory(AppContext.BaseDirectory);
SettingsCompatibility.Check();
var desktop = typeof(GameHelper.ReaderSession).GetMethod("CreateDesktopSession", BindingFlags.Static | BindingFlags.NonPublic);
var state = typeof(GameHelper.Core).GetProperty("GHSettings", BindingFlags.Static | BindingFlags.NonPublic);
var shared = typeof(GameHelper.ReaderCore).GetProperty("GHSettings", BindingFlags.Static | BindingFlags.NonPublic);
using (var session = (GameHelper.ReaderSession)desktop.Invoke(null, [state.GetValue(null)]))
{
    Check(ReferenceEquals(state.GetValue(null), shared.GetValue(null)) &&
        ReferenceEquals(GameHelper.Core.Process, GameHelper.ReaderCore.Process) &&
        ReferenceEquals(GameHelper.Core.States, GameHelper.ReaderCore.States),
        "Desktop and reader have different model or settings instances.");
}
using (var nextSession = new GameHelper.ReaderSession(Environment.ProcessId))
{
    Check(!ReferenceEquals(state.GetValue(null), shared.GetValue(null)), "Headless session inherited desktop settings.");
}
Type map = null;
foreach (var name in new[] { "Radar", "HealthBars", "PreloadAlert", "WorldDrawing", "AutoHotKeyTrigger" })
{
    var file = Path.Combine(root, "Plugins", name, name + ".dll");
    var context = (AssemblyLoadContext)Activator.CreateInstance(loader, file);
    var assembly = context.LoadFromAssemblyPath(file);
    var reference = assembly.GetReferencedAssemblies().SingleOrDefault(a => a.Name == binding.GetName().Name);
    if (reference != null)
    {
        Check(reference.Version == version && context.LoadFromAssemblyName(reference) == binding,
            $"{name} does not share the host's ImGui binding.");
    }

    var core = assembly.GetTypes().Single(t => t.IsSealed &&
        t.GetInterfaces().Any(i => i.FullName == "GameHelper.Plugin.IPCore"));
    Console.WriteLine($"Resolved {core.FullName}");
    if (name == "Radar")
    {
        map = assembly.GetType("Radar.WalkableMapTexture", throwOnError: true);
    }
}

// WARP provides a software device. No window, game process or plugin callbacks are needed.
D3D11.D3D11CreateDevice(null, DriverType.Warp, DeviceCreationFlags.None,
    new[] { FeatureLevel.Level_10_0 }, out ID3D11Device device, out ID3D11DeviceContext dc).CheckError();
using (device)
using (dc)
using (var overlay = new TestOverlay())
{
    const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
    var field = typeof(Overlay).GetField("renderer", instance);
    var renderer = Activator.CreateInstance(field.FieldType, device, dc, 320, 200);
    field.SetValue(overlay, renderer);
    var resources = (Dictionary<IntPtr, ID3D11ShaderResourceView>)field.FieldType
        .GetField("textureResources", instance).GetValue(renderer);

    ImGui.NewFrame();
    ImGui.SetNextWindowPos(Vector2.Zero);
    ImGui.SetNextWindowSize(new Vector2(320, 200));
    if (ImGui.Begin("Settings test", ImGuiWindowFlags.NoSavedSettings))
    {
        if (ImGui.BeginChild("Results", Vector2.Zero, ImGuiChildFlags.Borders))
        {
            // Render a real reader model with an empty state and no client or input provider.
            var drawModel = host.GetType("GameHelper.Ui.ModelDebug", throwOnError: true)
                .GetMethod("ToImGui", BindingFlags.Static | BindingFlags.NonPublic, [typeof(GameHelper.RemoteObjects.RemoteObjectBase)])
                .CreateDelegate<Action<GameHelper.RemoteObjects.RemoteObjectBase>>();
            drawModel(GameHelper.ReaderCore.States);
            ImGui.PushTextWrapPos();
            ImGui.TextUnformatted("Check text wrapping in a bordered child window.");
            ImGui.PopTextWrapPos();
        }

        ImGui.EndChild();
    }

    ImGui.End();
    ImGui.Render();
    Check(ImGui.GetDrawData().TotalVtxCount > 0, "ImGui produced no draw data.");

    foreach (var asset in new[] { "Radar/icons.png", "HealthBars/Textures/full_bar.png", "HealthBars/Textures/hollow_bar.png" })
    {
        var path = Path.Combine(root, "Plugins", asset);
        overlay.AddOrGetImagePointer(path, false, out var tex, out var width, out var height);
        overlay.AddOrGetImagePointer(path, false, out var cached, out var w, out var h);
        Check(tex != IntPtr.Zero && width > 0 && height > 0 && cached == tex && w == width && h == height, asset);
        Check(overlay.RemoveImage(path) && !overlay.RemoveImage(path), "Texture removal failed.");
        Console.WriteLine($"Uploaded, reused and released {asset} {width}x{height}");
    }

    const BindingFlags helper = BindingFlags.NonPublic | BindingFlags.Static;
    var draw = map.GetMethod("TryDraw", helper)
        .CreateDelegate<Func<SKBitmap, byte[], int, float[][], float, uint, bool>>();
    var size = map.GetMethod("GetUploadSize", helper).CreateDelegate<Func<int, int, SKSizeI>>();
    var grid = new[] { new float[4] };
    var color = ImGui.ColorConvertFloat4ToU32(new Vector4(16, 32, 64, 128) / 255);
    IntPtr handle;
    using (var image = new SKBitmap())
    {
        Check(!draw(image, Array.Empty<byte>(), 2, grid, 1, color) && !draw(image, new byte[2], 0, grid, 1, color),
            "Invalid terrain accepted.");
        Check(draw(image, new byte[] { 2, 0 }, 2, grid, 1, color), "Valid terrain rejected.");
        var pixels = MemoryMarshal.Cast<byte, uint>(image.GetPixelSpan());
        Check(pixels.SequenceEqual(new uint[] { 0, 0x80402010, 0, 0 }), "Incorrect map color or transparency.");
        using var jpeg = new MemoryStream();
        Check(image.Encode(jpeg, SKEncodedImageFormat.Jpeg, 90) && jpeg.Length > 0, "JPEG export failed.");
        overlay.AddOrGetImagePointer("map", image, false, out handle);
    }

    // Read back after disposing the bitmap. The texture must retain straight alpha and channel order.
    using var resource = resources[handle].Resource;
    using var original = resource.QueryInterface<ID3D11Texture2D>();
    var desc = original.Description;
    desc.BindFlags = BindFlags.None;
    desc.Usage = ResourceUsage.Staging;
    desc.CPUAccessFlags = CpuAccessFlags.Read;
    using var staging = device.CreateTexture2D(desc);
    dc.CopyResource(staging, original);
    var read = dc.Map(staging, 0, MapMode.Read, MapFlags.None);
    var value = (uint)Marshal.ReadInt32(read.DataPointer, sizeof(uint));
    dc.Unmap(staging, 0);
    Check(value == color && overlay.RemoveImage("map"), "D3D11 pixel readback failed.");

    Check(size(1, 20000) == new SKSizeI(1, 8192) && size(16384, 4096) == new SKSizeI(8192, 2048),
        "Invalid scaled dimensions.");
    using var wide = new SKBitmap(10000, 4, SKColorType.Rgba8888, SKAlphaType.Unpremul);
    wide.Erase(SKColors.Red);
    using var resized = wide.Resize(size(wide.Width, wide.Height), new SKSamplingOptions(SKFilterMode.Linear));
    overlay.AddOrGetImagePointer("wide", resized, false, out var scaled);
    Check(resized.Width == 8192 && scaled != IntPtr.Zero && overlay.RemoveImage("wide"), "Scaled upload failed.");
}

Check(ImGui.GetCurrentContext() == IntPtr.Zero, "ImGui context was not released.");
Console.WriteLine("Texture checks passed.");
return 0;

static void Check(bool success, string detail)
{
    if (!success) throw new InvalidOperationException(detail);
}

sealed class TestOverlay : Overlay
{
    protected override void Render() { }
}
