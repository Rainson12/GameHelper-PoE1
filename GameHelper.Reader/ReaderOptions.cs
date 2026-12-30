namespace GameHelper;

/// <summary>Client and model settings for one headless session. No desktop settings file is read.</summary>
public sealed record ReaderOptions(
    bool IncludeVisuals = true,
    int MaxParallelism = -1,
    bool TaiwanClient = false,
    bool ControllerMode = false,
    bool SkipPreloadsInHideout = true);
