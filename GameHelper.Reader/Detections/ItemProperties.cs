#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using GameHelper.RemoteEnums;
using GameHelper.RemoteObjects.Components;
using GameHelper.RemoteObjects.States.InGameStateObjects;
using GameOffsets.Objects.Components;

namespace GameHelper.Detections;

public static partial class GameDetections
{
    // Constants from the public 330.11 Stack, CurrencyInfo, MapKey, MapKeyDat and Quality getters.
    private const int InfoOffset = 16;
    private const int ItemValueOffset = 24;
    private const int MaxStackOffset = 40;
    private const int MapKeyRowOffset = 16;
    private const int MapTierOffset = 16;

    // ExileCore 330.11 WorldItem.AllocatedToPlayer and AllocatedToOtherTime.
    // The local loot identifier immediately precedes XP. It is not the entity ID.
    [StructLayout(LayoutKind.Explicit, Pack=1)]
    private struct WorldDrop
    {
        [FieldOffset(0)] public WorldItemOffsets World;
        [FieldOffset(0x40)] public uint Owner;
        [FieldOffset(0x44)] public int Timer;
    }

    private static uint? LocalLootId()
    {
        var player=Core.States.InGameStateObject.CurrentAreaInstance.Player;
        var reader=Core.Process.Handle;
        if (!player.IsValid || player.Address<=0 || !player.TryGetComponentAddress("Player",out var address) ||
            address<=0 || !reader.TryReadMemory(address,out ComponentHeader header) || header.EntityPtr!=player.Address ||
            !reader.TryReadMemory(address+0x188,out uint id) || id is 0 or uint.MaxValue) return null;
        return id;
    }

    internal static bool? Allocation(uint? player, uint? after, uint owner, uint ownerAfter, int timer, int timerAfter)
    {
        if (player is null or 0 or uint.MaxValue || player!=after || owner!=ownerAfter ||
            timer!=timerAfter || owner==uint.MaxValue) return null;
        if (owner==0) return timer==0 ? true : null;
        // Never estimate expiry against the desktop clock. Wait for a public or local owner.
        return owner==player;
    }

    public static ItemProperties? ReadWorldItem(Entity entity)
    {
        var reader = Core.Process.Handle;
        var local=LocalLootId();
        if (!entity.TryGetComponentAddress("WorldItem", out var address) ||
            !entity.TryGetComponent<WorldItem>(out var source) || source.Address != address ||
            !source.IsParentValid(entity.Address) || !reader.TryReadMemory(address, out WorldDrop first) ||
            first.World.Header.EntityPtr != entity.Address || first.World.ItemEntity <= 0)
            return null;
        var item = new Item(first.World.ItemEntity);
        if (!item.IsValid)
            return null;
        var properties = ReadItem(item);
        if (properties==null || !reader.TryReadMemory(address, out WorldDrop last) ||
            !SameWorldItem(entity.Address,source.ItemPath,item.Path,first.World,last.World)) return null;
        return properties with { CanPickUp=Allocation(local,LocalLootId(),first.Owner,last.Owner,first.Timer,last.Timer) };
    }

    internal static bool SameWorldItem(nint owner, string sourcePath, string path,
        WorldItemOffsets before, WorldItemOffsets after) =>
        owner > 0 && before.Header.EntityPtr == owner && after.Header.EntityPtr == owner &&
        before.ItemEntity > 0 && after.ItemEntity == before.ItemEntity &&
        path.StartsWith("Metadata/Items/", StringComparison.Ordinal) && sourcePath == path;

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    internal struct StackData
    {
        [FieldOffset(0)] public ComponentHeader Header;
        [FieldOffset(InfoOffset)] public nint Info;
        [FieldOffset(ItemValueOffset)] public int Count;
    }

    internal readonly record struct StackReading(StackState State, int? Size, int? Maximum)
    {
        internal static StackReading Absent(bool complete) =>
            complete ? new(StackState.NonStackable, null, null) : default;

        internal static StackReading Measure(nint owner, StackData before, int maximum, StackData after) =>
            owner > 0 && before.Header.EntityPtr == owner && after.Header.EntityPtr == owner &&
            before.Info > 0 && after.Info == before.Info && before.Count == after.Count &&
            before.Count > 0 && maximum >= before.Count
                ? new(StackState.Verified, before.Count, maximum) : default;
    }

    private static StackReading ReadStack(Item item)
    {
        if (!item.HasComponent("Stack"))
            return StackReading.Absent(item.HasCompleteComponentTable);

        // A stack can change independently of the inventory revision. Recheck it around the
        // normal capacity read. A failed component or descriptor read cannot prove absence.
        var reader = Core.Process.Handle;
        if (!item.TryGetComponentAddress("Stack", out var address) ||
            !reader.TryReadMemory(address, out StackData before) || before.Header.EntityPtr != item.Address ||
            before.Info <= 0 || !reader.TryReadMemory(before.Info + MaxStackOffset, out int maximum) ||
            !reader.TryReadMemory(address, out StackData after))
            return default;
        return StackReading.Measure(item.Address, before, maximum, after);
    }

    private static ItemFootprint? ReadFootprint(Item item)
    {
        var reader = Core.Process.Handle;
        if (!item.TryGetComponentAddress("Base", out var address) ||
            !reader.TryReadMemory(address, out BaseOffsets first) || first.Header.EntityPtr != item.Address ||
            first.ItemInfo <= 0 || !reader.TryReadMemory(first.ItemInfo, out ItemInfoDimensions dimensions) ||
            !reader.TryReadMemory(first.ItemInfo, out ItemInfoDimensions check) ||
            !reader.TryReadMemory(address, out BaseOffsets last)) return null;

        return VerifiedFootprint(item.Address,first,last,dimensions,check);
    }

    internal static ItemFootprint? VerifiedFootprint(nint owner, BaseOffsets first, BaseOffsets last,
        ItemInfoDimensions dimensions, ItemInfoDimensions check) =>
        owner > 0 && first.Header.EntityPtr == owner && last.Header.EntityPtr == owner &&
        first.ItemInfo > 0 && first.ItemInfo == last.ItemInfo &&
        dimensions.Width is >= 1 and <= 2 && dimensions.Height is >= 1 and <= 4 &&
        check.Width == dimensions.Width && check.Height == dimensions.Height
            ? new(dimensions.Width, dimensions.Height) : null;

    private static ItemProperties ReadItem(Item item)
    {
        var reader = Core.Process.Handle;
        int? quality = null, tier = null;
        string? rarity = null;
        string[]? modIds = null;
        if (item.TryGetComponentAddress("Quality", out var qualityComponent) &&
            reader.TryReadMemory(qualityComponent + ItemValueOffset, out int amount) && amount is >= 0 and <= 100)
            quality = amount;

        var map = item.TryGetComponentAddress("MapKey", out var key);
        if (map && reader.TryReadMemory(key + InfoOffset, out nint mapInfo) && mapInfo > 0 &&
            reader.TryReadMemory(mapInfo + MapKeyRowOffset, out nint row) && row > 0 &&
            reader.TryReadMemory(row + MapTierOffset, out byte value) && value is >= 1 and <= 17)
            tier = value;

        if (item.TryGetComponentAddress("Mods", out var mods) && reader.TryReadMemory(mods, out ModsOffsets data) &&
            data.Header.EntityPtr == item.Address && data.Details0.Rarity is >= 0 and <= 3)
        {
            rarity = ((Rarity)data.Details0.Rarity).ToString();
            if (map)
            {
                modIds = ReadMapMods(data.Details0.Mods);
                if (modIds is { Length: 0 } && data.Details0.Rarity != (int)Rarity.Normal)
                    modIds = null;
            }
        }

        var stack = ReadStack(item);
        return new() { Footprint = ReadFootprint(item), StackState = stack.State, StackSize = stack.Size, MaxStackSize = stack.Maximum,
            Quality = quality, MapTier = tier, Rarity = rarity, ModIds = modIds };
    }

    private static string[]? ReadMapMods(AllModsType mods)
    {
        var names = new List<string>();
        foreach (var list in new[] { mods.ImplicitMods, mods.ExplicitMods, mods.EnchantMods, mods.HellscapeMods,
                     mods.CrucibleMods })
        {
            if (!TryVector(list, 128, out ModArrayStruct[] entries))
                return null;
            foreach (var entry in entries)
            {
                if (entry.ModsPtr == 0 || ObjectMagicProperties.GetModName(entry.ModsPtr) is not { Length: > 0 } name)
                    return null;
                names.Add(name);
            }
        }
        return names.ToArray();
    }
}
