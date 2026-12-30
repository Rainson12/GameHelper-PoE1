// <copyright file="ImportantUiElements.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace GameHelper.RemoteObjects.States.InGameStateObjects
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Threading.Tasks;
    using Coroutine;
    using CoroutineEvents;
    using GameHelper.Cache;
    using GameHelper.Utils;
    using GameOffsets.Natives;
    using GameOffsets.Objects.States.InGameState;
    using GameOffsets.Objects.UiElement;
    using ImGuiNET;
    using RemoteEnums;
    using UiElement;

    /// <summary>
    ///     This is actually UiRoot main child which contains
    ///     all the UiElements (100+). Normally it's at index 1 of UiRoot.
    ///     This class is created because traversing childrens of
    ///     UiRoot is a slow process that requires lots of memory reads.
    ///     Drawback:
    ///     1: Every league/patch the offsets needs to be updated.
    ///     Offsets used over here are very unstable.
    ///     2: More UiElements we are tracking = More memory read
    ///     every X seconds just to update IsVisible :(.
    /// </summary>
    public class ImportantUiElements : RemoteObjectBase
    {
        private readonly UiElementParents rootCache;
        private readonly UiElementParents passiveSkillTreeCache;
        private readonly Stopwatch auguryTimer = Stopwatch.StartNew();
        private readonly Stopwatch auguryLookup = Stopwatch.StartNew();
        private IntPtr auguryWindowAddress;
        private readonly Dictionary<IntPtr, IntPtr> itemLabels = new();
        private int itemLabelsFrame = -1;

        /// <summary>
        ///     Passive skill tree node Parent UI element.
        ///     UiRoot -> MainChild -> index 28 -> 1
        /// </summary>
        private UiElementBase passiveskilltreenodes;

        /// <summary>
        ///     Initializes a new instance of the <see cref="ImportantUiElements" /> class.
        /// </summary>
        /// <param name="address">
        ///     UiRoot 1st child address (starting from 0)
        ///     or <see cref="IntPtr.Zero" /> in case UiRoot has no child.
        /// </param>
        internal ImportantUiElements(IntPtr address)
            : base(address)
        {
            this.rootCache = new(null, GameStateTypes.InGameState, GameStateTypes.EscapeState);
            this.passiveSkillTreeCache = new(this.rootCache, GameStateTypes.InGameState, GameStateTypes.EscapeState);

            this.passiveskilltreenodes = new(IntPtr.Zero, this.rootCache);
            this.LargeMap = new(IntPtr.Zero, this.rootCache);
            this.MiniMap = new(IntPtr.Zero, this.rootCache);
            this.ChatParent = new(IntPtr.Zero, this.rootCache);

            this.SkillTreeNodesUiElements = new();
            Core.CoroutinesRegistrar.Add(CoroutineHandler.Start(
                this.OnPerFrame(), "[InGameState] Update ImportantUiElements", priority: int.MaxValue - 3));
        }

        /// <summary>
        ///     Gets the LargeMap UiElement.
        ///     UiRoot -> MainChild -> 3rd index -> 1nd index.
        /// </summary>
        public LargeMapUiElement LargeMap { get; }

        /// <summary>
        ///     Gets the MiniMap UiElement.
        ///     UiRoot -> MainChild -> 3rd index -> 2nd index.
        /// </summary>
        public MapUiElement MiniMap { get; }

        /// <summary>
        ///     Gets the Chat UiElement parent.
        ///     UiRoot -> MainChild -> this index keeps moving around
        /// </summary>
        public ChatParentUiElement ChatParent { get; }

        /// <summary>
        ///     Gets the skill tree nodes UI Elements.
        ///     UiRoot -> MainChild -> index 28 -> 2 -> all childrens;
        /// </summary>
        public List<SkillTreeNodeUiElement> SkillTreeNodesUiElements { get; }

        /// <summary>Gets whether the Augury selection window is visible.</summary>
        public bool AuguryWindowVisible { get; private set; }

        /// <summary>Gets whether the invoke controls are visible.</summary>
        public bool AuguryInvokeMode { get; private set; }

        /// <summary>Gets the cards in the upper row from left to right.</summary>
        public List<AuguryCardUiElement> AuguryRowCards { get; private set; } = new();

        /// <summary>Gets the cards in the player's hand from left to right.</summary>
        public List<AuguryCardUiElement> AuguryHandCards { get; private set; } = new();

        /// <summary>
        ///     Looks up the ground label for an item, reading the label list at most once per frame.
        /// </summary>
        /// <param name="entityAddress">The address of the world item entity.</param>
        /// <param name="label">The label element, or null if unavailable.</param>
        /// <returns>True if the label could be read.</returns>
        public bool TryGetItemLabel(IntPtr entityAddress, out UiElementBase label)
        {
            label = null;
            if (ImGui.GetFrameCount() != this.itemLabelsFrame)
            {
                this.itemLabelsFrame = ImGui.GetFrameCount();
                this.ReadItemLabels();
            }

            if (!this.itemLabels.TryGetValue(entityAddress, out var labelAddress))
            {
                return false;
            }

            try
            {
                label = new UiElementBase(labelAddress, this.rootCache);
                return true;
            }
            catch (Exception)
            {
                // The game can remove a label after the list was read.
                return false;
            }
        }

        internal override void ToImGui()
        {
            this.displayParentsCache();
            base.ToImGui();
            ImGui.Text($"Passive Skill Tree Panel Visible: {this.passiveskilltreenodes.IsVisible}");
            ImGui.Text($"Total Skill Tree Nodes: {this.SkillTreeNodesUiElements.Count}");
            if (ImGui.TreeNode("Skill Tree Nodes"))
            {
                for (var i = 0; i < this.SkillTreeNodesUiElements.Count; i++)
                {
                    var skillId = this.SkillTreeNodesUiElements[i].SkillGraphId;
                    ImGuiHelper.DisplayTextAndCopyOnClick($"index: {i}, skillId: {skillId}", $"{skillId}");
                    ImGui.GetForegroundDrawList().AddText(this.SkillTreeNodesUiElements[i].Postion, 0xFF0000FF, $"{i}");
                }

                ImGui.TreePop();
            }
        }

        /// <inheritdoc />
        protected override void CleanUpData()
        {
            this.passiveskilltreenodes.Address = IntPtr.Zero;
            this.MiniMap.Address = IntPtr.Zero;
            this.LargeMap.Address = IntPtr.Zero;
            this.ChatParent.Address = IntPtr.Zero;
            this.SkillTreeNodesUiElements.Clear();
            this.auguryWindowAddress = IntPtr.Zero;
            this.AuguryWindowVisible = false;
            this.AuguryInvokeMode = false;
            this.AuguryRowCards = new();
            this.AuguryHandCards = new();
        }

        /// <inheritdoc />
        protected override void UpdateData(bool hasAddressChanged)
        {
            this.UpdateParentsCache();
            var reader = Core.Process.Handle;
            var data1 = reader.ReadMemory<ImportantUiElementsOffsets>(Core.GHSettings.IsTaiwanClient ? this.Address - 0x08 : this.Address);
            if (Core.GHSettings.EnableControllerMode)
            {
                this.LargeMap.Address = reader.ReadMemory<MapParentStruct>(data1.ControllerModeMapParentPtr).LargeMapPtr;
                this.MiniMap.Address = IntPtr.Zero;
                this.ChatParent.Address = IntPtr.Zero;
                this.passiveskilltreenodes.Address = IntPtr.Zero;
            }
            else
            {
                var data2 = reader.ReadMemory<MapParentStruct>(data1.MapParentPtr);
                var data3 = reader.ReadMemory<PassiveSkillTreeStruct>(data1.PassiveSkillTreePanel);
                // This won't throw an exception (i.e. this address is not a UIElement) because (lucky us)
                // game UiElement garbage collection is not instant. if this ever changes, put try catch on it.
                this.LargeMap.Address = data2.LargeMapPtr;
                this.MiniMap.Address = data2.MiniMapPtr;
                this.ChatParent.Address = data1.ChatParentPtr;
                this.passiveskilltreenodes.Address = data3.SkillTreeNodeUiElements;
                this.updatePassiveSkillTreeData();
            }

            this.UpdateAuguryWindow();
        }

        private void ReadItemLabels()
        {
            this.itemLabels.Clear();
            if (this.Address == IntPtr.Zero)
            {
                return;
            }

            var reader = Core.Process.Handle;
            var labelRoot = reader.ReadMemory<ItemLabelsUiOffsets>(
                Core.GHSettings.IsTaiwanClient ? this.Address - 0x08 : this.Address).LabelRoot;
            var labels = labelRoot == IntPtr.Zero ? default : reader.ReadMemory<ItemLabelRootOffsets>(labelRoot).Labels;
            if (labels.Head == IntPtr.Zero || labels.Size is <= 0 or > 20_000)
            {
                return;
            }

            var next = reader.ReadMemory<StdListNode>(labels.Head).Next;
            for (var i = 0; i < labels.Size && next != labels.Head && next != IntPtr.Zero; i++)
            {
                var node = reader.ReadMemory<StdListNode<LabelOnGroundStruct>>(next);
                this.itemLabels[node.Data.Entity] = node.Data.Label;
                next = node.Next;
            }
        }

        private void UpdateAuguryWindow()
        {
            if (this.auguryTimer.ElapsedMilliseconds < 200)
            {
                return;
            }

            this.auguryTimer.Restart();
            try
            {
                this.UpdateAuguryCards();
            }
            catch (Exception)
            {
                // The selection window may close while traversing its children.
                this.AuguryWindowVisible = false;
                this.AuguryInvokeMode = false;
                this.AuguryRowCards = new();
                this.AuguryHandCards = new();
            }
        }

        private void UpdateAuguryCards()
        {
            var reader = Core.Process.Handle;
            if (this.auguryWindowAddress != IntPtr.Zero &&
                reader.ReadMemory<UiElementBaseOffset>(this.auguryWindowAddress).Self != this.auguryWindowAddress)
            {
                this.auguryWindowAddress = IntPtr.Zero;
            }

            // Only scan the root's children when the cached window is unavailable.
            if (this.auguryWindowAddress == IntPtr.Zero && this.auguryLookup.ElapsedMilliseconds >= 2000)
            {
                this.auguryLookup.Restart();
                foreach (var address in reader.ReadStdVector<IntPtr>(reader.ReadMemory<UiElementBaseOffset>(this.Address).ChildrensPtr))
                {
                    var child = reader.ReadMemory<UiElementBaseOffset>(address);
                    if (child.Self == address && reader.ReadStdWString(child.StringIdPtr) == "augury_card_selection_window")
                    {
                        this.auguryWindowAddress = address;
                        break;
                    }
                }
            }

            var window = this.auguryWindowAddress == IntPtr.Zero ? null : new UiElementBase(this.auguryWindowAddress, this.rootCache);
            this.AuguryWindowVisible = window != null && window.IsVisible;
            if (!this.AuguryWindowVisible)
            {
                this.AuguryInvokeMode = false;
                this.AuguryRowCards = new();
                this.AuguryHandCards = new();
                return;
            }

            // Cards in a row share a parent. Limit traversal to six levels and 600 elements.
            var invokeMode = false;
            var cardsByParent = new Dictionary<IntPtr, List<AuguryCardUiElement>>();
            var queue = new Queue<(IntPtr Address, int Depth)>();
            queue.Enqueue((this.auguryWindowAddress, 0));
            var visited = 0;
            while (queue.Count > 0 && visited++ < 600)
            {
                var (address, depth) = queue.Dequeue();
                if (depth > 0 && AuguryCardUiElement.LooksLikeCard(address))
                {
                    var card = new AuguryCardUiElement(address, this.rootCache);
                    if (card.IsVisible && card.TryGetParent(out var parent))
                    {
                        if (!cardsByParent.TryGetValue(parent.Address, out var row))
                        {
                            cardsByParent[parent.Address] = row = new();
                        }

                        row.Add(card);
                    }
                }
                else if (depth < 6)
                {
                    var children = reader.ReadStdVector<IntPtr>(reader.ReadMemory<UiElementBaseOffset>(address).ChildrensPtr);
                    if (!invokeMode && children.Length >= 6 && IsIconRow(children) && new UiElementBase(address, this.rootCache).IsVisible)
                    {
                        invokeMode = true;
                    }

                    foreach (var child in children)
                    {
                        queue.Enqueue((child, depth + 1));
                    }
                }
            }

            this.AuguryInvokeMode = invokeMode;
            var rows = new List<List<AuguryCardUiElement>>(cardsByParent.Values);
            rows.ForEach(r => r.Sort((a, b) => a.Postion.X.CompareTo(b.Postion.X)));
            rows.Sort((a, b) => a[0].Postion.Y.CompareTo(b[0].Postion.Y));

            // With a single row, its position relative to the window center identifies the hand.
            var midpoint = window.Postion.Y + window.Size.Y / 2f;
            this.AuguryRowCards = rows.Count >= 2 || (rows.Count == 1 && rows[0][0].Postion.Y < midpoint)
                ? rows[0]
                : new();
            this.AuguryHandCards = rows.Count >= 2
                ? rows[^1]
                : rows.Count == 1 && rows[0][0].Postion.Y >= midpoint ? rows[0] : new();
        }

        private void updatePassiveSkillTreeData()
        {
            if (this.passiveskilltreenodes.IsVisible)
            {
                this.AddOrUpdateSkillNodes();
            }
            else
            {
                this.ClearSkillNodes();
            }
        }

        private static bool IsIconRow(IntPtr[] children)
        {
            var reader = Core.Process.Handle;
            var size = reader.ReadMemory<UiElementBaseOffset>(children[0]).UnscaledSize;
            if (size.X < 20f || size.X > 120f || size.Y < 20f || size.Y > 120f)
            {
                return false;
            }

            for (var i = 1; i < 6; i++)
            {
                var other = reader.ReadMemory<UiElementBaseOffset>(children[i]).UnscaledSize;
                if (other.X != size.X || other.Y != size.Y)
                {
                    return false;
                }
            }

            return true;
        }

        private void ClearSkillNodes()
        {
            this.SkillTreeNodesUiElements.Clear();
            this.passiveSkillTreeCache.Clear();
        }

        private void AddOrUpdateSkillNodes()
        {
            if (this.SkillTreeNodesUiElements.Count == 0)
            {
                var currentChild = new UiElementBase(IntPtr.Zero, this.passiveSkillTreeCache);
                for (var i = 3; i < this.passiveskilltreenodes.TotalChildrens; i++)
                {
                    currentChild.Address = this.passiveskilltreenodes[i].Address;
                    if (!currentChild.IsVisible)
                    {
                        break;
                    }

                    this.AddSkillTreeNodeUiElementRecursive(currentChild);
                }
            }
            else
            {
                Parallel.For(0, this.SkillTreeNodesUiElements.Count, (i) =>
                {
                    this.SkillTreeNodesUiElements[i].Address = this.SkillTreeNodesUiElements[i].Address;
                });
            }
        }

        private void AddSkillTreeNodeUiElementRecursive(UiElementBase uie)
        {
            if (uie.TotalChildrens > 0)
            {
                for (var i = 0; i < uie.TotalChildrens; i++)
                {
                    this.AddSkillTreeNodeUiElementRecursive(uie[i]);
                }
            }
            else
            {
                var skillNode = new SkillTreeNodeUiElement(uie.Address, this.passiveSkillTreeCache);
                if (skillNode.SkillGraphId != 0)
                {
                    this.SkillTreeNodesUiElements.Add(skillNode);
                }
            }
        }

        private void displayParentsCache()
        {
            this.rootCache.ToImGui();
            this.passiveSkillTreeCache.ToImGui();
        }

        private void UpdateParentsCache()
        {
            this.rootCache.UpdateAllParentsParallel();
            this.passiveSkillTreeCache.UpdateAllParentsParallel();
        }

        private IEnumerator<Wait> OnPerFrame()
        {
            while (true)
            {
                yield return new Wait(GameHelperEvents.PerFrameDataUpdate);
                if (this.Address != IntPtr.Zero &&
                    Core.States.GameCurrentState == GameStateTypes.InGameState)
                {
                    // sending false because "true" use-case is handled
                    // by UpdateData function when address actually gets changed.
                    this.UpdateData(false);
                }
            }
        }
    }
}
