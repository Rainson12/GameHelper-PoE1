using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using GameHelper;
using GameHelper.Detections;
using GameOffsets.Objects.Components;
using Core = GameHelper.ReaderCore;

// Optional passive comparison of the cursor, current label identity and Atlas device.
internal static class InteractionCheck
{
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(nint window, ref Point point);

    internal static int Run(string[] args)
    {
        if (args is not ["--inspect-interactions", var pid, var duration] ||
            !int.TryParse(pid, out int process) || process <= 0 ||
            !int.TryParse(duration, out int seconds) || seconds is < 1 or > 300)
        {
            Console.Error.WriteLine("Expected --inspect-interactions <PoE1 PID> <seconds 1-300>");
            return 2;
        }

        using var session = new ReaderSession(process);
        var clock = Stopwatch.StartNew();
        string? last = null;
        int valid = 0, inside = 0, pairs = 0, samples = 0;
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            Thread.Sleep(45);
            if (!session.Advance()) continue;
            var window = session.WindowHandle;
            if (window == 0 || window != GetForegroundWindow() || !GetCursorPos(out var cursor) ||
                !ScreenToClient(window, ref cursor)) continue;
            long start = clock.ElapsedMilliseconds;
            var hud = GameDetections.ReadHud(inspectDevice:true);
            string? observation;
            bool hit = false, paired = false;
            if (hud.Device.AtlasVisible == true)
                observation = Describe(hud.Device);
            else if (hud.Device.AtlasVisible == false && hud.LargeMap == false &&
                hud is { Inventory:false, Dialog:false, Chat:false, CursorItem:false })
                observation = Labels(cursor, hud.HoveredLabel, out hit, out paired);
            else
                continue;
            if (observation == null || !session.IsCurrent() || window != GetForegroundWindow() ||
                !GetCursorPos(out var after) || !ScreenToClient(window, ref after) || after != cursor ||
                clock.ElapsedMilliseconds - start > 120) continue;
            valid++;
            if (hit) inside++;
            if (paired) pairs++;
            if (hud.Device.Sample != null) samples++;
            if (last == observation) continue;
            last = observation;
            Console.WriteLine($"+{clock.ElapsedMilliseconds}ms {observation}");
        }
        Console.WriteLine($"Focused observations={valid} insideOneLabel={inside} verifiedLabelFrames={pairs} deviceSamples={samples}");
        return valid > 0 ? 0 : 1;
    }

    private static string Describe(DeviceFacts device)
    {
        if (device.Sample is not { } sample)
            return device.Visible == false ? "Atlas only" : "Device sample unavailable";
        string slots = string.Join(",", sample.Slots.Select(s => $"{s.Visible}/{s.Total}"));
        string body = "unknown";
        if (sample.Map1 is { } map)
        {
            string Item(ItemFact item) => $"({item.X},{item.Y}) rev={item.Revision} tier={item.MapTier?.ToString() ?? "?"} " +
                $"rarity={item.Rarity ?? "?"} quantity={item.StackSize?.ToString() ?? "?"} " +
                $"modifiers={item.ModIds?.Length.ToString() ?? "?"}";
            body = $"{map.Width}x{map.Height} rev={map.Revision} count={map.Items.Length} " +
                string.Join(" ",map.Items.Select(Item));
        }
        return $"Device caption={sample.KnownCaption ?? "?"} visible/total=[{slots}] " +
            $"buttonFlags={sample.ButtonFlags?.ToString("X") ?? "?"} Map1={body} trayRev={device.Storage?.Revision}";
    }

    // Public ExileCore 330.11 getter displacements. Only a paired experiment with a
    // reserved item can establish the meaning of these fields on the current client.
    [StructLayout(LayoutKind.Explicit, Pack=1)]
    private struct AllocationSample
    {
        [FieldOffset(0)] public WorldItemOffsets World;
        [FieldOffset(0x40)] public uint Owner;
        [FieldOffset(0x44)] public int Timer;
    }

    private static string? CompareAllocation(nint entity, AllocationSample a, AllocationSample b)
    {
        if (entity <= 0 || a.World.Header.EntityPtr != entity || b.World.Header.EntityPtr != entity ||
            a.World.ItemEntity <= 0 || a.World.ItemEntity != b.World.ItemEntity ||
            a.Owner != b.Owner || a.Timer != b.Timer) return null;
        // Never print player identifiers. Never feed these candidates to CanPickUp.
        return (a.Owner == 0 ? "zero" : "set") + "/" + (a.Timer == 0 ? "zero" : a.Timer > 0 ? "positive" : "negative");
    }

    private static string? Labels(Point cursor, LabelHoverFact? hover, out bool hit, out bool paired)
    {
        hit = paired = false;
        var game = Core.States.InGameStateObject;
        if (!game.GameUi.ItemLabelListComplete) return null;
        int visible = 0, overlaps = 0, drops = 0, shown = 0, zeros = 0, other = 0;
        string? match = null, hoveredAllocation = null;
        foreach (var entity in game.CurrentAreaInstance.AwakeEntities.Values)
        {
            if (!entity.IsValid) continue;
            bool drop = entity.TryGetComponentAddress("WorldItem", out var address);
            var reader = Core.Process.Handle;
            AllocationSample first = default;
            bool measured = drop && address > 0 && reader.TryReadMemory(address,out first);
            var label = GameDetections.ReadLabel(entity);
            if (drop)
            {
                drops++;
                if (label?.Visible == true) shown++;
                if (measured && reader.TryReadMemory(address,out AllocationSample second) &&
                    CompareAllocation(entity.Address,first,second) is { } evidence)
                {
                    if (evidence == "zero/zero") zeros++;
                    else other++;
                    if (hover?.EntityId == entity.Id) hoveredAllocation = evidence;
                }
            }
            if (label is not { Visible:true } box) continue;
            visible++;
            if (cursor.X < box.X || cursor.X >= box.X+box.Width ||
                cursor.Y < box.Y || cursor.Y >= box.Y+box.Height) continue;
            overlaps++;
            if (hover == null || hover.EntityId != entity.Id || hover.Label != box) continue;
            string kind = box.ArenaEntrance ? "arena" : entity.HasComponent("WorldItem") ? "drop" :
                entity.HasComponent("Portal") ? "portal" : "other";
            match = $"{kind}#{entity.Id}";
        }
        hit = overlaps == 1;
        paired = hit && match != null;
        return $"Labels marked visible={visible} underCursor={overlaps} verifiedLabel={(paired ? match : "none")}" +
            $" drops={drops} shown={shown} candidateZeroPairs={zeros} otherPairs={other} unknownPairs={drops-zeros-other}" +
            (paired && hoveredAllocation != null ? $" hoveredOwner/Timer={hoveredAllocation}" : "");
    }

    internal static void Test()
    {
        var before = new AllocationSample { World=new() { Header=new() { EntityPtr=1 }, ItemEntity=2 } };
        var tagged = before with { Owner=7, Timer=20 };
        if (CompareAllocation(1,before,before) != "zero/zero" ||
            CompareAllocation(1,tagged,tagged) != "set/positive" ||
            CompareAllocation(1,tagged,tagged with { Timer=-1 }) != null ||
            CompareAllocation(1,before,tagged) != null || CompareAllocation(3,before,before) != null ||
            CompareAllocation(1,before,before with { World=before.World with { ItemEntity=8 } }) != null)
            throw new InvalidOperationException("Allocation samples must refer to the same stable drop.");
        var sample = new DeviceSample(new(3,2,7,[new("Metadata/Items/Maps/Test",1,0,1,1,3) { MapTier=6 }]),
            [(2,2),(0,0),(0,0),(0,0),(0,0),(0,0)],"Dunes",123);
        var device = new DeviceFacts(true,true,null,null,null,null,null) { Sample=sample };
        if (!Describe(device).Contains("tier=6") || device.Map != null || device.SelectedNode != null || device.CanActivate != null)
            throw new InvalidOperationException("Device candidates must stay separate.");
    }
}
