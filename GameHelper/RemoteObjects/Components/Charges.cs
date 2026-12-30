// <copyright file="Charges.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace GameHelper.RemoteObjects.Components
{
    using System;
    using GameOffsets.Objects.Components;

    /// <summary>
    ///     The <see cref="Charges" /> component in the entity.
    /// </summary>
    public class Charges : ComponentBase
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="Charges" /> class.
        /// </summary>
        /// <param name="address">address of the <see cref="Charges" /> component.</param>
        public Charges(IntPtr address)
            : base(address) { }

        /// <summary>
        ///     Gets a value indicating number of charges the flask has.
        /// </summary>
        public int Current { get; private set; }

        /// <summary>
        ///     Gets the base capacity of the flask, before item modifiers.
        /// </summary>
        public int MaxCharges { get; private set; }

        /// <summary>
        ///     Gets the base number of charges required per flask use.
        /// </summary>
        public int PerUseCharge { get; private set; }

        /// <inheritdoc />
        protected override void UpdateData(bool hasAddressChanged)
        {
            var reader = Core.Process.Handle;
            this.OwnerEntityAddress = IntPtr.Zero;
            this.Current = this.MaxCharges = this.PerUseCharge = 0;
            if (!reader.TryReadMemory(this.Address, out ChargesOffsets data) ||
                data.Header.EntityPtr <= 0 || data.ChargesInternalPtr <= 0 ||
                !reader.TryReadMemory(data.ChargesInternalPtr, out ChargesInternalStruct details))
                return;

            this.OwnerEntityAddress = data.Header.EntityPtr;
            this.Current = data.current;
            this.MaxCharges = details.MaxCharges;
            this.PerUseCharge = details.PerUseCharges;
        }
    }
}