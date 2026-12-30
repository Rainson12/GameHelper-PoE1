namespace GameHelper;

using System;
using System.Collections.Generic;
using System.IO;
using Coroutine;
using GameHelper.Cache;
using GameHelper.RemoteObjects;
using GameHelper.Settings;
using GameHelper.Ui;
using GameHelper.Utils;
using ImGuiNET;

/// <summary>Desktop and plugin entry point. The reader owns all game models and updates.</summary>
public static class Core
{
    private static string version = "Dev";
    public static GameOverlay Overlay { get; internal set; }
    public static List<ActiveCoroutine> CoroutinesRegistrar => ReaderCore.CoroutinesRegistrar;
    public static GameStates States => ReaderCore.States;
    public static LoadedFiles CurrentAreaLoadedFiles => ReaderCore.CurrentAreaLoadedFiles;
    public static GameProcess Process => ReaderCore.Process;
    internal static long FrameId => ReaderCore.FrameId;
    internal static GgpkAddresses<string> GgpkStringCache => ReaderCore.GgpkStringCache;
    internal static GgpkAddresses<object> GgpkObjectCache => ReaderCore.GgpkObjectCache;
    internal static AreaChangeCounter AreaChangeCounter => ReaderCore.AreaChangeCounter;
    internal static GameWindowScale GameScale => ReaderCore.GameScale;
    internal static GameWindowCull GameCull => ReaderCore.GameCull;
    internal static TerrainHeightHelper RotationSelector => ReaderCore.RotationSelector;
    internal static TerrainHeightHelper RotatorHelper => ReaderCore.RotatorHelper;
    internal static State GHSettings { get; } = JsonHelper.CreateOrLoadJsonFile<State>(State.CoreSettingFile);

    public static void Initialize()
    {
        try { version = File.ReadAllText("VERSION.txt"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { version = "Dev"; }
    }

    public static string GetVersion() => version.Trim();

    internal static void RemoteObjectsToImGuiCollapsingHeader() => ModelDebug.DrawCore(typeof(Core));

    internal static void CacheImGui()
    {
        if (ImGui.CollapsingHeader("GGPK String Data Cache")) GgpkStringCache.ToImGui();
        if (ImGui.CollapsingHeader("GGPK Object Cache")) GgpkObjectCache.ToImGui();
    }
}
