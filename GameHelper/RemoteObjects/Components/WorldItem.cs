namespace GameHelper.RemoteObjects.Components
{
    using System;
    using System.Linq;
    using GameHelper.RemoteEnums;
    using GameOffsets.Objects.Components;
    using GameOffsets.Objects.States.InGameState;
    using ImGuiNET;

    /// <summary>
    ///     Describes the item entity referenced by an object on the ground.
    /// </summary>
    public class WorldItem : ComponentBase
    {
        private const int MaxComponents = 50;
        private IntPtr itemAddress;

        /// <summary>Gets the metadata path of the underlying item.</summary>
        public string ItemPath { get; private set; } = string.Empty;

        /// <summary>Gets the render resource path.</summary>
        public string ArtPath { get; private set; } = string.Empty;

        /// <summary>Gets the item's visual identity.</summary>
        public string VisualId { get; private set; } = string.Empty;

        /// <summary>Gets the item's rarity.</summary>
        public Rarity Rarity { get; private set; }

        /// <summary>Gets the size of the largest group of linked sockets.</summary>
        public int LargestLink { get; private set; }

        /// <summary>Reads the world item component at the given address.</summary>
        public WorldItem(IntPtr address)
            : base(address) { }

        internal override void ToImGui()
        {
            base.ToImGui();
            ImGui.Text($"Item: {this.ItemPath}");
            ImGui.Text($"Art: {this.ArtPath}");
            ImGui.Text($"Visual: {this.VisualId}");
            ImGui.Text($"Rarity: {this.Rarity}");
            ImGui.Text($"Largest link: {this.LargestLink}");
        }

        /// <inheritdoc />
        protected override void UpdateData(bool hasAddressChanged)
        {
            var reader = Core.Process.Handle;
            var worldItem = reader.ReadMemory<WorldItemOffsets>(this.Address);
            this.OwnerEntityAddress = worldItem.Header.EntityPtr;
            if (!hasAddressChanged && worldItem.ItemEntity == this.itemAddress)
            {
                return;
            }

            this.itemAddress = worldItem.ItemEntity;
            this.ItemPath = this.ArtPath = this.VisualId = string.Empty;
            this.Rarity = Rarity.Normal;
            this.LargestLink = 0;
            if (worldItem.ItemEntity == IntPtr.Zero)
            {
                return;
            }

            var item = reader.ReadMemory<ItemStruct>(worldItem.ItemEntity);
            var details = reader.ReadMemory<EntityDetails>(item.EntityDetailsPtr);
            this.ItemPath = reader.ReadStdWString(details.name);
            var lookup = reader.ReadMemory<ComponentLookUpStruct>(details.ComponentLookUpPtr);
            if (lookup.ComponentsNameAndIndex.Capacity > MaxComponents)
            {
                return;
            }

            var names = reader.ReadStdBucket<ComponentNameAndIndexStruct>(lookup.ComponentsNameAndIndex);
            var components = reader.ReadStdVector<IntPtr>(item.ComponentListPtr);
            foreach (var component in names)
            {
                if (component.Index < 0 || component.Index >= components.Length)
                {
                    continue;
                }

                switch (reader.ReadString(component.NamePtr))
                {
                    case "RenderItem":
                        this.ArtPath = reader.ReadStdWString(
                            reader.ReadMemory<RenderItemOffsets>(components[component.Index]).ResourcePath);
                        break;
                    case "Base":
                        var visual = reader.ReadMemory<BaseOffsets>(components[component.Index]).VisualIdentity;
                        this.VisualId = visual == IntPtr.Zero
                            ? string.Empty
                            : reader.ReadUnicodeString(reader.ReadMemory<IntPtr>(visual));
                        break;
                    case "Mods":
                        this.Rarity = (Rarity)reader.ReadMemory<ModsOffsets>(components[component.Index]).Details0.Rarity;
                        break;
                    case "Sockets":
                        var groups = reader.ReadMemory<SocketsOffsets>(components[component.Index]).LinkGroups;
                        var count = groups.Last.ToInt64() - groups.First.ToInt64();
                        if (count > 0 && count <= 6)
                        {
                            this.LargestLink = reader.ReadMemoryArray<byte>(groups.First, (int)count).Max();
                        }

                        break;
                }
            }
        }
    }
}
