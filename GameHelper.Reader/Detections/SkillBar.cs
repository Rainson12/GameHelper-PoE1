#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using GameOffsets.Objects.States.InGameState;

namespace GameHelper.Detections;

public static partial class GameDetections
{
    internal sealed record BarSnapshot(nint Area, nint Player, nint Server, ushort[] Slots);
    private static readonly int OwnerOffset = (int)Marshal.OffsetOf<AreaInstanceOffsets>(nameof(AreaInstanceOffsets.PlayerInfo));

    // Bracket the actor snapshot with two reads of the local player's server table.
    // These local addresses never become part of a public fact or a recording.
    private static BarSnapshot? ReadBar()
    {
        var area = Core.States.InGameStateObject.CurrentAreaInstance;
        var reader = Core.Process.Handle;
        if (area.Address <= 0 || !reader.TryReadMemory(area.Address + OwnerOffset, out LocalPlayerStruct owner) ||
            owner.ServerDataPtr <= 0 || owner.ServerDataPtr != area.ServerDataObject.Address ||
            owner.LocalPlayerPtr <= 0 || owner.LocalPlayerPtr != area.Player.Address)
            return null;
        var slots = reader.ReadMemoryArray<ushort>(owner.ServerDataPtr + ServerDataStructure.SkillBarOffset,
            ServerDataStructure.SkillSlotCount);
        return slots.Length == ServerDataStructure.SkillSlotCount
            ? new BarSnapshot(area.Address, owner.LocalPlayerPtr, owner.ServerDataPtr, slots) : null;
    }

    // Only the bar join uses the low word. Actor identity, cooldowns and activation
    // continue to use all 32 bits. Include internal actions when checking for collisions.
    internal static (SkillFact[] Skills, bool Known, uint? UnnamedPrimaryId) ApplyBar(BarSnapshot? before, BarSnapshot? after,
        IReadOnlyList<uint> actorIds, SkillFact[] skills)
    {
        // Inputs are fresh actor observations. Never leave an old assignment after a failed read.
        var result = skills.Select(s => s.SlotIndex == null ? s : s with { SlotIndex=null }).ToArray();
        if (before == null || after == null || before.Area <= 0 || before.Player <= 0 || before.Server <= 0 ||
            before.Area != after.Area || before.Player != after.Player || before.Server != after.Server ||
            before.Slots.Length != ServerDataStructure.SkillSlotCount ||
            !before.Slots.AsSpan().SequenceEqual(after.Slots))
            return (result, false, null);

        uint? primary = null;
        var matches = new List<(int Skill,int Slot)>();
        for (int slot = 0; slot < before.Slots.Length; slot++)
        {
            ushort key = before.Slots[slot];
            if (key == 0) continue;
            // This observed first-button key joined to an unnamed action. Keep its
            // entire identity so a different action sharing only the low word cannot
            // inherit a user's icon confirmation. No ordinary skill may use this key.
            if (slot == 0 && key == 0x2909)
            {
                if (!result.Any(s => (ushort)s.Id == key) &&
                    actorIds.Where(id => (ushort)id == key).Take(2).ToArray() is [var unique])
                    primary = unique;
                continue;
            }
            if (key is 0x2909 or ushort.MaxValue) return (result,false,null);
            int index = Array.FindIndex(result,s => (ushort)s.Id == key);
            if (index < 0 || !actorIds.Contains(result[index].Id)) return (result,false,null);
            if (actorIds.Count(id => (ushort)id == key) != 1 ||
                before.Slots.Count(id => id == key) != 1 ||
                result.Count(s => (ushort)s.Id == key) != 1) continue;
            matches.Add((index,slot));
        }
        foreach (var (index,slot) in matches)
            result[index] = result[index] with { SlotIndex=slot };
        return (result,matches.Count != 0,matches.Count != 0 ? primary : null);
    }
}
