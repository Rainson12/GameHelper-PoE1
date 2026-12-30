// <copyright file="State.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace GameHelper.Settings
{
    using System.Collections.Generic;
    using System.IO;
    using GameHelper.RemoteEnums;
    using GameHelper.RemoteEnums.Entity;
    using ClickableTransparentOverlay;
    using ClickableTransparentOverlay.Win32;
    using Newtonsoft.Json;

    /// <summary>
    ///     Game Helper Core Settings.
    /// </summary>
    internal class State : ReaderSettings
    {
        /// <summary>
        ///     Core Setting File Information.
        /// </summary>
        [JsonIgnore]
        public static readonly FileInfo CoreSettingFile = new("configs/core_settings.json");

        /// <summary>
        ///     Plugins metadata File information.
        /// </summary>
        [JsonIgnore]
        public static readonly FileInfo PluginsMetadataFile = new("configs/plugins.json");

        /// <summary>
        ///     Folder containing all the plugins.
        /// </summary>
        [JsonIgnore]
        public static readonly DirectoryInfo PluginsDirectory = new("Plugins");

        /// <summary>
        ///     Gets or sets a value indicating whether to hide
        ///     the performance stats window when game is in background.
        /// </summary>
        public bool HidePerfStatsWhenBg = false;

        /// <summary>
        ///     Gets or sets a value indicating wherther to show
        ///     full performance stats window or minimum one.
        /// </summary>
        public bool MinimumPerfStats = true;

        /// <summary>
        ///     Gets a value indicating whether user wants to hide the overlay on start or not.
        /// </summary>
        public bool HideSettingWindowOnStart = false;

        /// <summary>
        ///     Gets or sets a value indicating whether the overlay is running or not.
        /// </summary>
        [JsonIgnore]
        public bool IsOverlayRunning = true;

        /// <summary>
        ///     Gets a value indicating how much time to wait between key presses.
        /// </summary>
        public int KeyPressTimeout = 80;

        /// <summary>Use the configured delay range in addition to the key timeout.</summary>
        public bool KeyPressRandomDelay;

        /// <summary>Minimum additional delay in milliseconds.</summary>
        public int KeyPressRandomMinMs;

        /// <summary>Maximum additional delay in milliseconds, inclusive.</summary>
        public int KeyPressRandomMaxMs = 50;

        /// <summary>
        ///     Gets the font pathname to load in ImGui.
        /// </summary>
        public string FontPathName = @"C:\Windows\Fonts\msyh.ttc";

        /// <summary>
        ///     Gets the font size to load in ImGui.
        /// </summary>
        public int FontSize = 18;

        /// <summary>
        ///     Gets the language that the font supports.
        /// </summary>
        public FontGlyphRangeType FontLanguage = FontGlyphRangeType.ChineseSimplifiedCommon;

        /// <summary>
        ///     Gets the custom glyph range to load from the font texture. This is useful in case
        ///     <see cref="FontGlyphRangeType"/> isn't enough. Set it to empty string to disable this
        ///     feature.
        /// </summary>
        public string FontCustomGlyphRange = string.Empty;

        /// <summary>
        ///     Gets or sets hotKey to show/hide the main menu.
        /// </summary>
        public VK MainMenuHotKey = VK.F12;

        /// <summary>
        ///     Gets or sets a value indicating whether
        ///     to show DataVisualization window or not.
        /// </summary>
        public bool ShowDataVisualization = false;

        /// <summary>
        ///     Gets or sets a value indicating whether
        ///     to show KrangledPassiveDetector window or not.
        /// </summary>
        public bool ShowKrangledPassiveDetector = false;

        /// <summary>
        ///     Gets or sets a value indicating whether
        ///     to show Game Ui Explorer or not.
        /// </summary>
        public bool ShowGameUiExplorer = false;

        /// <summary>
        ///     Gets or sets a value indicating whether to show
        ///     the performance stats or not.
        /// </summary>
        public bool ShowPerfStats = false;

        /// <summary>
        ///     Gets a value indicating whether user wants to close the Game Helper when
        ///     the game exit or not.
        /// </summary>
        public bool CloseWhenGameExit = false;

        /// <summary>
        ///     Gets a value indiciating if vsync is enabled or not.
        /// </summary>
        public bool Vsync = true;

        /// <summary>
        ///     Gets or sets hotKey to disable/enable all rendering.
        /// </summary>
        public VK DisableAllRenderingKey = VK.F9;

        /// <summary>
        ///     Gets or sets the custom categories (and its defination) for monsters
        /// </summary>
        public List<(EntityFilterType filtertype, string filter, Rarity rarity, int group)> PoiMonstersCategories = new();

    }
}
