// <copyright file="ServerData.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace GameHelper.RemoteObjects.States.InGameStateObjects
{
    using System;
    using System.Collections.Generic;
    using GameOffsets.Objects.States.InGameState;
    using RemoteEnums;
    using Utils;

    /// <summary>
    ///     Points to the InGameState -> ServerData object.
    /// </summary>
    public class ServerData : RemoteObjectBase
    {

        /// <summary>
        ///     Initializes a new instance of the <see cref="ServerData" /> class.
        /// </summary>
        /// <param name="address">address of the remote memory object.</param>
        internal ServerData(IntPtr address)
            : base(address, forceUpdate: true, skipFirstUpdate: true) { }

        /// <summary>Current main backpack. An unavailable inventory has a zero address.</summary>
        public Inventory MainInventory { get; } = new(IntPtr.Zero, "Main");

        /// <summary>
        ///     Gets an object that points to the flask inventory.
        /// </summary>
        public Inventory FlaskInventory { get; }

            = new(IntPtr.Zero, "Flask");

        /// <summary>
        ///     Gets the inventories associated with the player.
        /// </summary>
        internal Dictionary<InventoryName, IntPtr> PlayerInventories { get; }

            = new();

        /// <inheritdoc />
        protected override void CleanUpData()
        {
            this.PlayerInventories.Clear();
            this.FlaskInventory.Address = IntPtr.Zero;
            this.MainInventory.Address = IntPtr.Zero;
        }

        /// <inheritdoc />
        protected override void UpdateData(bool hasAddressChanged)
        {
            var reader = Core.Process.Handle;
            var data = reader.ReadMemory<ServerDataStructure>(this.Address + ServerDataStructure.SKIP);
            var inventoryData = reader.ReadStdVector<InventoryArrayStruct>(data.PlayerInventories);
            this.PlayerInventories.Clear();
            for (var i = 0; i < inventoryData.Length; i++)
            {
                var invName = (InventoryName)inventoryData[i].InventoryId;
                var invAddr = inventoryData[i].InventoryPtr0;
                this.PlayerInventories[invName] = invAddr;
            }

            this.FlaskInventory.Address = this.PlayerInventories.GetValueOrDefault(InventoryName.Flask1);
            this.MainInventory.Address = this.PlayerInventories.GetValueOrDefault(InventoryName.MainInventory1);
        }
    }
}