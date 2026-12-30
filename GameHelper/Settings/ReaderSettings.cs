namespace GameHelper.Settings
{
    using System.Collections.Generic;
    using GameHelper.RemoteEnums;
    using GameHelper.RemoteEnums.Entity;

    /// <summary>Model configuration shared by the standalone overlay and the headless reader.</summary>
    internal class ReaderSettings
    {
        /// <summary>
        ///     Gets a value indicating whether user is using this atlas keystone or not.
        /// </summary>
        public bool UsingUnendingNightmareDeliriumKeystone = true;

        /// <summary>
        ///     Gets a value indicating whether user wants to disable entity processing
        ///     when in town/hideout.
        /// </summary>
        public bool DisableEntityProcessingInTownOrHideout = false;

        /// <summary>
        ///     Gets a value indicating the max degree of parallelism while reading entity list
        ///     in every frame. This is added because some users wanted to limit the cpu usage
        ///     GH uses irrespective of the FPS loss.
        /// </summary>
        public int EntityReaderMaxDegreeOfParallelism = -1;

        /// <summary>
        ///     Gets the value indicating whether to disable all kind of counters and misc features
        ///     to improve the GH performance when running fully juiced + 6 man party maps.
        ///     (even 1 FPS improvement counts at this stage since ppl have 50k entities
        ///     in the network bubble)
        /// </summary>
        public bool DisableAllCounters = false;

        /// <summary>
        ///     Gets or sets a value indicating what big nearby means to the user.
        /// </summary>
        public (int Meaning, bool IsVisible, bool FollowMouse) OuterCircle = (Meaning: 70, IsVisible: false, FollowMouse: false);

        /// <summary>
        ///     Gets or sets a value indicating what small nearby means to the user.
        /// </summary>
        public (int Meaning, bool IsVisible, bool FollowMouse) InnerCircle = (Meaning: 30, IsVisible: false, FollowMouse: false);

        /// <summary>
        ///     Gets a value indicating whether user wants to load the
        ///     preload-loaded-files in hideout or not.
        /// </summary>
        public bool SkipPreloadedFilesInHideout = true;

        /// <summary>
        ///     Gets a value indicating if the game input is keyboard/mouse OR PS4 controller.
        /// </summary>
        public bool EnableControllerMode = false;

        /// <summary>
        ///     Gets the party leader name.
        /// </summary>
        public string LeaderName = string.Empty;

        /// <summary>
        ///     Gets or sets the important NPC Paths.
        /// </summary>
        public List<string> SpecialNPCPaths = new();

        /// <summary>
        ///     Gets or sets the custom categories (and its defination) for monsters
        /// </summary>
        public List<(EntityFilterType filtertype, string filter, Rarity rarity, GameStats stat, int group)> PoiMonstersCategories2 = new();

        /// <summary>
        ///     Gets or sets a value indiciating if user wants to process useless entities as well
        /// </summary>
        public bool ProcessAllRenderableEntities = false;

        /// <summary>
        ///     Gets a value indicating if user is running Taiwan client or not.
        /// </summary>
        public bool IsTaiwanClient = false;
    }
}
