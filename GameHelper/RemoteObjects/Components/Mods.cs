// <copyright file="Mods.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace GameHelper.RemoteObjects.Components
{
    using System;
    using System.Collections.Generic;
    using GameHelper.RemoteEnums;
    using GameOffsets.Objects.Components;

    /// <summary>
    ///     The <see cref="Mods" /> component in the entity.
    /// </summary>
    public class Mods : ComponentBase
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="Mods" /> class.
        /// </summary>
        /// <param name="address">address of the <see cref="Mods" /> component.</param>
        public Mods(IntPtr address)
            : base(address) { }

        /// <summary>
        ///     Gets a value indicating item rarity information.
        /// </summary>
        public Rarity Rarity { get; private set; } = Rarity.Normal;

        /// <summary>True when all modifier containers, rows and identifiers were read.</summary>
        public bool IsComplete { get; private set; }

        /// <summary>
        ///     Gets the mods and their values of the entity.
        ///     If a mod doesn't have a value, it will be represented by
        ///     <see cref="float.NaN"/>.
        /// </summary>
        public List<(string name, (float value0, float value1) values)>
            ImplicitMods = new(),
            ExplicitMods = new(),
            EnchantMods = new(),
            HellscapeMods = new();

        /// <inheritdoc />
        protected override void UpdateData(bool hasAddressChanged)
        {
            var reader = Core.Process.Handle;
            var data = reader.ReadMemory<ModsOffsets>(this.Address);
            this.OwnerEntityAddress = data.Header.EntityPtr;
            this.Rarity = (Rarity)data.Details0.Rarity;

            this.ImplicitMods.Clear();
            this.ExplicitMods.Clear();
            this.EnchantMods.Clear();
            this.HellscapeMods.Clear();
            this.IsComplete = this.OwnerEntityAddress != IntPtr.Zero;
            Add(this.ImplicitMods, data.Details0.Mods.ImplicitMods);
            Add(this.ExplicitMods, data.Details0.Mods.ExplicitMods);
            Add(this.EnchantMods, data.Details0.Mods.EnchantMods);
            Add(this.HellscapeMods, data.Details0.Mods.HellscapeMods);
            Add(this.HellscapeMods, data.Details0.Mods.CrucibleMods);

            void Add(List<(string name, (float, float) values)> target, GameOffsets.Natives.StdVector vector)
            {
                var bytes = vector.Last - vector.First;
                var size = System.Runtime.CompilerServices.Unsafe.SizeOf<ModArrayStruct>();
                if (vector.First < 0 || bytes < 0 || bytes > 128 * size || bytes % size != 0 || vector.Last > vector.End)
                {
                    this.IsComplete = false;
                    return;
                }

                var count = target.Count;
                ObjectMagicProperties.AddToMods(target, reader.ReadStdVector<ModArrayStruct>(vector));
                this.IsComplete &= target.Count - count == bytes / size && target.TrueForAll(m => !string.IsNullOrEmpty(m.name));
            }
        }
    }
}