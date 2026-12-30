// <copyright file="Buffs.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

#nullable enable annotations
namespace GameHelper.RemoteObjects.Components
{
    using System;
    using System.Collections.Concurrent;
    using GameOffsets.Natives;
    using GameOffsets.Objects.Components;
    using GameOffsets.Objects.FilesStructures;

    /// <summary>
    ///     The <see cref="Buffs" /> component in the entity.
    /// </summary>
    public class Buffs : ComponentBase
    {
        private const int MaxStatusEffects = 512;

        /// <summary>
        /// One player effect before name decoration and stack aggregation. These are raw values.
        /// SkillId preserves the full UnknownIdAndEquipmentInfo field, including equipment bits.
        /// </summary>
        public readonly record struct EffectSource(string Name, uint SourceId, uint SkillId);

        /// <summary>Null outside a complete player sample. A verified empty table gives an empty array.</summary>
        public EffectSource[]? EffectSources { get; private set; }

        internal sealed class SourceCapture
        {
            private readonly EffectSource[] rows;
            private int used;

            private SourceCapture(int count) => this.rows = count == 0 ? Array.Empty<EffectSource>() : new EffectSource[count];

            internal static SourceCapture? ForPlayer(IntPtr owner, IntPtr player, int count) =>
                owner > 0 && owner == player && count is >= 0 and <= MaxStatusEffects ? new SourceCapture(count) : null;

            internal void Add(string name, in StatusEffectStruct raw) =>
                this.rows[this.used++] = new EffectSource(name, raw.SourceEntityId, raw.UnknownIdAndEquipmentInfo);

            internal EffectSource[]? Finish(bool complete) =>
                complete && this.used == this.rows.Length ? this.rows : null;
        }

        /// <summary>
        ///     Initializes a new instance of the <see cref="Buffs" /> class.
        /// </summary>
        /// <param name="address">address of the <see cref="Buffs" /> component.</param>
        public Buffs(IntPtr address)
            : base(address) { }

        /// <summary>
        ///     Gets the Buffs/Debuffs associated with the entity.
        ///     This is not updated anymore once entity dies.
        /// </summary>
        public ConcurrentDictionary<string, StatusEffectStruct> StatusEffects { get; } = new();

        /// <summary>False if an effect or its metadata was missing during this refresh.</summary>
        public bool IsComplete { get; private set; }

        public bool[] FlaskActive { get; private set; } = new bool[5];

        /// <inheritdoc />
        protected override void UpdateData(bool hasAddressChanged)
        {
            this.IsComplete = false;
            this.EffectSources = null;
            this.OwnerEntityAddress = IntPtr.Zero;
            this.StatusEffects.Clear();
            Array.Clear(this.FlaskActive);

            var reader = Core.Process.Handle;
            if (!reader.TryReadMemory(this.Address, out BuffsOffsets data) || data.Header.EntityPtr <= 0)
                return;
            this.OwnerEntityAddress = data.Header.EntityPtr;

            int count = EffectCount(data.StatusEffectPtr);
            if (count < 0)
                return;
            var statusEffects = count == 0 ? Array.Empty<IntPtr>() :
                reader.ReadMemoryArray<IntPtr>(data.StatusEffectPtr.First, count);
            if (statusEffects.Length != count)
                return;

            var player = Core.States.InGameStateObject.CurrentAreaInstance.Player;
            var sources = SourceCapture.ForPlayer(data.Header.EntityPtr, player.Address, count);
            bool complete = true;
            foreach (var pointer in statusEffects)
            {
                if (!reader.TryReadMemory(pointer, out StatusEffectStruct statusEffectData) ||
                    !TryDefinition(statusEffectData.BuffDefinationPtr, LoadDefinition, out var definition))
                {
                    complete = false;
                    continue;
                }

                sources?.Add(definition.Name, in statusEffectData);
                if (player.Id != statusEffectData.SourceEntityId)
                {
                    statusEffectData.FlaskSlot = -1;
                }

                var skillGemUnknownId = statusEffectData.UnknownIdAndEquipmentInfo >> 16;

                var (effectName, effectType) = definition;

                if (effectType != 0x4) // Flask Effect Type is 4.
                {
                    statusEffectData.FlaskSlot = -1;
                }
                else if (statusEffectData.FlaskSlot >= 0 && statusEffectData.FlaskSlot < 5)
                {
                    this.FlaskActive[statusEffectData.FlaskSlot] = true;
                }

                if (skillGemUnknownId != 0)
                {
                    effectName += $"_{skillGemUnknownId:X}";
                }

                this.StatusEffects.AddOrUpdate(effectName, statusEffectData, (key, oldValue) =>
                {
                    statusEffectData.Charges = ++oldValue.Charges;
                    return statusEffectData;
                });
            }

            // Recheck the collection once per component, including an apparently empty vector.
            // A stable count alone does not detect an effect replacement.
            if (!complete || !reader.TryReadMemory(this.Address, out BuffsOffsets after) ||
                !SameEffectTable(data, after))
                return;
            bool stable = count == 0 || statusEffects.AsSpan().SequenceEqual(
                reader.ReadMemoryArray<IntPtr>(after.StatusEffectPtr.First, count));
            this.EffectSources = sources?.Finish(stable &&
                Core.States.InGameStateObject.CurrentAreaInstance.Player.Address == after.Header.EntityPtr);
            this.IsComplete = stable;
        }

        internal static int EffectCount(StdVector vector)
        {
            if (vector.First == 0)
                return vector.Last == 0 && vector.End == 0 ? 0 : -1;
            if (vector.First < 0 || vector.Last < vector.First || vector.End < vector.Last ||
                vector.First % IntPtr.Size != 0 || vector.Last % IntPtr.Size != 0 || vector.End % IntPtr.Size != 0)
                return -1;

            long count = vector.TotalElements(IntPtr.Size);
            return count <= MaxStatusEffects ? (int)count : -1;
        }

        internal static bool SameEffectTable(in BuffsOffsets before, in BuffsOffsets after) =>
            before.Header.EntityPtr > 0 && before.Header.EntityPtr == after.Header.EntityPtr &&
            before.StatusEffectPtr.First == after.StatusEffectPtr.First &&
            before.StatusEffectPtr.Last == after.StatusEffectPtr.Last &&
            before.StatusEffectPtr.End == after.StatusEffectPtr.End;

        internal static bool TryDefinition(IntPtr pointer, Func<IntPtr, (string Name, byte Type)> load,
            out (string Name, byte Type) definition)
        {
            definition = default;
            if (pointer <= 0)
                return false;

            var cache = Core.GgpkObjectCache;
            if (!cache.Entries.TryGetValue(pointer, out var entry))
            {
                // A failed read must be retried next frame, never cached until the game closes.
                var loaded = load(pointer);
                if (!ValidStatusId(loaded.Name))
                    return false;
                entry = cache.AddOrGetExisting(pointer, _ => loaded);
            }

            if (entry is not ValueTuple<string, byte> value)
                return false;
            definition = value;
            return true;
        }

        private static bool ValidStatusId(string name)
        {
            // ReadUnicodeString uses a 256-byte buffer including the UTF-16 terminator.
            // Preserve metadata punctuation, case and suffixes without a fixed list of effects.
            if (string.IsNullOrEmpty(name) || name.Length > 127)
                return false;
            foreach (char c in name)
                if (char.IsControl(c) || char.IsWhiteSpace(c) || c == '\uFFFD')
                    return false;
            return true;
        }

        private static (string Name, byte Type) LoadDefinition(IntPtr pointer)
        {
            var reader = Core.Process.Handle;
            return reader.TryReadMemory(pointer, out BuffDefinitionsOffset row) && row.Name > 0
                ? (reader.ReadUnicodeString(row.Name), row.BuffType) : default;
        }
    }
}