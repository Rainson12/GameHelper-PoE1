#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using GameHelper.RemoteEnums;
using GameHelper.RemoteObjects.States.InGameStateObjects;
using GameOffsets.Natives;
using GameOffsets.Objects.States.InGameState;

namespace GameHelper.Detections;

/// <summary>Call on the reader thread between a successful Advance and the final IsCurrent check.</summary>
public static partial class GameDetections
{
    // The 330.11 slot enum does not describe the current server's map storage inventory.
    // Validate the observed ID against both the grid dimensions and item component metadata.
    private const InventoryName MapDeviceStorage = (InventoryName)139;

    private static InventoryFacts? ReadMapStorage()
    {
        if (ReadContainer(MapDeviceStorage) is not { Width: 4, Height: 5 } storage)
            return null;
        foreach (var item in storage.Items)
            if (!item.Path.StartsWith("Metadata/Items/Maps/", StringComparison.Ordinal) || item.MapTier == null)
                return null;
        return storage;
    }

    private static bool TryVector<T>(StdVector vector, int limit, out T[] values) where T : unmanaged
    {
        values = [];
        var bytes = (long)vector.Last - (long)vector.First;
        var size = Unsafe.SizeOf<T>();
        if (vector.First < 0 || vector.Last < vector.First || vector.End < vector.Last ||
            bytes % size != 0 || bytes / size > limit)
            return false;
        if (bytes == 0)
            return vector.First != 0 || vector.End == 0;
        if (vector.First == 0)
            return false;
        values = Core.Process.Handle.ReadMemoryArray<T>(vector.First, (int)(bytes / size));
        return values.Length == bytes / size;
    }

    // ExileCore 330.11 InventoryOffsets.DefaultServerInventoryOffset. The active
    // inventory changes with the tab. InventoryName.StashInventoryId yielded 1x1.
    private const int StashGridInventory = 0x600;
    private static InventoryFacts? ReadStashGrid(nint grid)
    {
        var reader=Core.Process.Handle;
        var inventories=Core.States.InGameStateObject.CurrentAreaInstance.ServerDataObject.PlayerInventories;
        if (!reader.TryReadMemory(grid+StashGridInventory,out nint ptr) || ptr<=0 ||
            !reader.TryReadMemory(grid+StashGridInventory+8,out nint owner) || owner!=ptr-16 ||
            !reader.TryReadMemory(ptr,out InventoryStruct info) || info.TotalBoxes.X!=12 ||
            info.TotalBoxes.Y!=12 || info.ServerRequestCounter<=0) return null;
        InventoryName? match=null;
        foreach (var (id,address) in inventories)
        {
            if (address!=ptr) continue;
            if (match!=null) return null;
            match=id;
        }
        if (match==null || ReadContainer(match.Value) is not { Width:12, Height:12 } tab ||
            tab.Revision!=info.ServerRequestCounter ||
            !reader.TryReadMemory(grid+StashGridInventory,out nint final) || final!=ptr ||
            !reader.TryReadMemory(grid+StashGridInventory+8,out nint other) || other!=owner ||
            !inventories.TryGetValue(match.Value,out var current) || current!=ptr) return null;
        return tab;
    }

    public static InventoryFacts? ReadInventory() => ReadContainer(InventoryName.MainInventory1);

    // The device inventory alone says nothing about the destination or button state.
    internal static bool TryReadJungleDevice(out ItemFact? map) =>
        MatchJungleDevice(ReadContainer(InventoryName.Map1),out map);

    internal static bool MatchJungleDevice(InventoryFacts? sample, out ItemFact? map)
    {
        map = null;
        if (sample is not { Width:3, Height:2, Revision:>0 } device)
            return false;
        if (device.Items.Length == 0) return true;
        if (device.Items is not [{ X:0, Y:0, Width:1, Height:1, Revision:>0,
                Footprint:{ Width:1, Height:1 }, StackState:StackState.NonStackable,
                StackSize:null, MaxStackSize:null, Rarity:"Normal", ModIds:{ Length:0 },
                Path:"Metadata/Items/Maps/MapKeyTier2", MapTier:2 } key] || key.Revision != device.Revision)
            return false;
        map = key;
        return true;
    }

    // Only Map1 uses a single null-item rectangle spanning the locked third column.
    // The other unused cells must actually be empty, including all scarab slots.
    internal static bool JungleLayout(nint[] cells, InventoryItemStruct locked) =>
        cells is [>=0, 0, >0, 0, 0, >0] && cells[2] == cells[5] && cells[0] != cells[2] &&
        locked.Item == 0 && locked.ServerRequestCounterSnapShot == 0 &&
        (locked.SlotStart.X, locked.SlotStart.Y, locked.SlotEnd.X, locked.SlotEnd.Y) == (2,0,3,2);

    private static InventoryFacts? ReadContainer(InventoryName name)
    {
        var server = Core.States.InGameStateObject.CurrentAreaInstance.ServerDataObject;
        var reader = Core.Process.Handle;
        if (!server.PlayerInventories.TryGetValue(name, out var address) || address == 0 ||
            !reader.TryReadMemory(address, out InventoryStruct info))
            return null;

        var width = info.TotalBoxes.X;
        var height = info.TotalBoxes.Y;
        if (width is <= 0 or > 64 || height is <= 0 or > 64 ||
            !TryVector(info.ItemList, width * height, out nint[] cells) || cells.Length != width * height)
            return null;

        var device = name == InventoryName.Map1;
        if (device && (width != 3 || height != 2 || info.ServerRequestCounter <= 0 ||
            cells[2] <= 0 || !reader.TryReadMemory(cells[2], out InventoryItemStruct locked) ||
            !JungleLayout(cells,locked))) return null;

        var items = new List<ItemFact>();
        var seen = new HashSet<nint>();
        var covered = new bool[cells.Length];
        for (var i = 0; i < cells.Length; i++)
        {
            var slot = cells[i];
            if (slot == 0 || covered[i] || device && i is 2 or 5)
                continue;
            if (!seen.Add(slot) || !reader.TryReadMemory(slot, out InventoryItemStruct item) ||
                !reader.TryReadMemory(item.Item, out ItemStruct entity) ||
                !reader.TryReadMemory(entity.EntityDetailsPtr, out EntityDetails details))
                return null;

            // Derive footprints from the actual row-major occupancy. Check every cell of the
            // rectangle before claiming capacity. This also rejects torn or disjoint footprints.
            var x = i % width;
            var y = i / width;
            var w = 1;
            var h = 1;
            while (x + w < width && cells[i + w] == slot)
                w++;
            while (y + h < height && cells[i + h * width] == slot)
                h++;
            for (var j = 0; j < h; j++)
            for (var k = 0; k < w; k++)
            {
                var cell = i + j * width + k;
                if (cells[cell] != slot)
                    return null;
                covered[cell] = true;
            }

            var path = reader.ReadStdWString(details.name);
            if (!path.StartsWith("Metadata/", StringComparison.Ordinal))
                return null;
            var model = name == InventoryName.MainInventory1 && server.MainInventory.Items.TryGetValue(slot, out var cached)
                && cached.IsValid && cached.HasCompleteComponentTable && cached.Address == item.Item && cached.Path == path
                ? cached : new Item(item.Item);
            if (device && (!model.HasCompleteComponentTable || item.ServerRequestCounterSnapShot != info.ServerRequestCounter ||
                (item.SlotStart.X,item.SlotStart.Y,item.SlotEnd.X,item.SlotEnd.Y) != (0,0,1,1)))
                return null;
            if (!model.IsValid || model.Path != path)
                return null;
            var properties = ReadItem(model);
            if (!reader.TryReadMemory(slot, out InventoryItemStruct current) || current.Item != item.Item ||
                current.ServerRequestCounterSnapShot != item.ServerRequestCounterSnapShot ||
                device && (current.SlotStart.X,current.SlotStart.Y,current.SlotEnd.X,current.SlotEnd.Y) != (0,0,1,1))
                return null;
            items.Add(properties.InSlot(path, x, y, w, h, item.ServerRequestCounterSnapShot));
        }

        if (!reader.TryReadMemory(address, out InventoryStruct check) ||
            info.ServerRequestCounter != check.ServerRequestCounter || width != check.TotalBoxes.X ||
            height != check.TotalBoxes.Y || check.ItemList.First != info.ItemList.First ||
            !TryVector(check.ItemList, cells.Length, out nint[] after) || !cells.AsSpan().SequenceEqual(after))
            return null;
        if (device && (!reader.TryReadMemory(after[2], out InventoryItemStruct finalLocked) ||
            !JungleLayout(after,finalLocked) || !server.PlayerInventories.TryGetValue(name,out var currentAddress) ||
            currentAddress != address)) return null;
        return new(width, height, info.ServerRequestCounter, items.ToArray());
    }
}
