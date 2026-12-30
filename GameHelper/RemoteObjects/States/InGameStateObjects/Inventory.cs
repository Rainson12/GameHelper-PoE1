// <copyright file="Inventory.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace GameHelper.RemoteObjects.States.InGameStateObjects
{
    using System;
    using System.Collections.Concurrent;
    using System.Linq;
    using System.Threading.Tasks;
    using GameOffsets.Natives;
    using GameOffsets.Objects.States.InGameState;

    /// <summary>
    ///     Knows how to parse player, NPC, Crafting, stash inventories available in ServerData
    ///     and get the items available in them.
    /// </summary>
    public class Inventory : RemoteObjectBase
    {
        /// <summary>
        ///     This array stores items addresses in a given inventory.
        ///     Items addresses are in order w.r.t inventory slots. There might be duplicates or IntPtr.Zero
        ///     in case an item holds 2 slots or there is no item in the slot respectively.
        /// </summary>
        private IntPtr[] itemsToInventorySlotMapping;

        /// <summary>
        ///     Initializes a new instance of the <see cref="Inventory" /> class.
        /// </summary>
        /// <param name="address">address of the remote memory object.</param>
        /// <param name="name">name of the inventory for displaying purposes.</param>
        internal Inventory(IntPtr address, string name)
            : base(address, forceUpdate: true, skipFirstUpdate: true) { }

        /// <summary>
        ///     Gets a value indicating total number of boxes in the inventory.
        /// </summary>
        public StdTuple2D<int> TotalBoxes { get; private set; }

        /// <summary>
        ///     Gets a value indicating total number of requests send to the server for this inventory.
        /// </summary>
        public int ServerRequestCounter { get; private set; }

        /// <summary>
        ///     Gets all the items in the inventory.
        /// </summary>
        public ConcurrentDictionary<IntPtr, Item> Items { get; } =
            new();

        /// <summary>
        ///     Gets the item at the specific slot in the inventory.
        ///     Always check if the returned item IsValid or not by comparing
        ///     Item Address with IntPtr.Zero.
        /// </summary>
        /// <param name="y">Inventory slot row, starting from 0.</param>
        /// <param name="x">Inventory slot column, starting from 0.</param>
        /// <returns>Item on the given slot.</returns>
        [SkipImGuiReflection]
        public Item this[int y, int x]
        {
            get
            {
                if (y < 0 || x < 0 || y >= this.TotalBoxes.Y || x >= this.TotalBoxes.X)
                {
                    return new Item(IntPtr.Zero);
                }

                var index = y * this.TotalBoxes.X + x;
                if (this.itemsToInventorySlotMapping == null || (uint)index >= this.itemsToInventorySlotMapping.Length)
                {
                    return new Item(IntPtr.Zero);
                }

                var itemAddr = this.itemsToInventorySlotMapping[index];
                if (itemAddr == IntPtr.Zero)
                {
                    return new Item(IntPtr.Zero);
                }

                if (this.Items.TryGetValue(itemAddr, out var item))
                {
                    return item;
                }

                return new Item(IntPtr.Zero);
            }
        }

        /// <inheritdoc />
        protected override void CleanUpData()
        {
            this.TotalBoxes = default;
            this.ServerRequestCounter = default;
            this.itemsToInventorySlotMapping = null;
            this.Items.Clear();
        }

        /// <inheritdoc />
        protected override void UpdateData(bool hasAddressChanged)
        {
            var reader = Core.Process.Handle;
            var invInfo = reader.ReadMemory<InventoryStruct>(this.Address);
            this.TotalBoxes = invInfo.TotalBoxes;
            this.ServerRequestCounter = invInfo.ServerRequestCounter;
            if (this.TotalBoxes.X is <= 0 or > 128 || this.TotalBoxes.Y is <= 0 or > 128 ||
                invInfo.ItemList.Last - invInfo.ItemList.First > 128 * 128 * IntPtr.Size)
            {
                this.CleanUpData();
                return;
            }

            this.itemsToInventorySlotMapping = reader.ReadStdVector<IntPtr>(invInfo.ItemList);
            if (hasAddressChanged)
            {
                this.Items.Clear();
            }

            foreach (var item in this.Items)
            {
                item.Value.IsValid = false;
            }

            Parallel.ForEach(this.itemsToInventorySlotMapping.Distinct(), invItemPtr =>
            {
                if (reader.TryReadMemory<InventoryItemStruct>(invItemPtr, out var invItem) && invItem.Item != IntPtr.Zero)
                {
                    if (this.Items.ContainsKey(invItemPtr))
                    {
                        this.Items[invItemPtr].Address = invItem.Item;
                    }
                    else
                    {
                        var item = new Item(invItem.Item);
                        if (!string.IsNullOrEmpty(item.Path))
                        {
                            if (!this.Items.TryAdd(invItemPtr, item))
                            {
                                throw new Exception("Failed to add item into the Inventory Item Dict.");
                            }
                        }
                    }
                }
            });

            foreach (var item in this.Items)
            {
                if (!item.Value.IsValid)
                {
                    this.Items.TryRemove(item.Key, out _);
                }
            }
        }
    }
}
