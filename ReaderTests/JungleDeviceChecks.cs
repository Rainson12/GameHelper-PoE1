using GameHelper.Detections;
using GameOffsets.Objects.States.InGameState;

internal static class JungleDeviceChecks
{
    internal static void Run()
    {
        // Synthetic cell references. The right column is a single locked rectangle.
        var locked = new InventoryItemStruct { SlotStart=new(2,0), SlotEnd=new(3,2) };
        nint[] empty = [0,0,200,0,0,200];
        nint[] filled = [100,0,200,0,0,200];
        Require(GameDetections.JungleLayout(empty,locked) && GameDetections.JungleLayout(filled,locked),
            "Empty and occupied 3x2 device layouts");
        for (int i=0; i<filled.Length; i++)
        {
            var changed = filled.ToArray();
            changed[i] = i == 0 ? 200 : 300;
            Require(!GameDetections.JungleLayout(changed,locked), "Unexpected device cell "+i);
        }
        Require(!GameDetections.JungleLayout(empty[..5],locked) &&
            !GameDetections.JungleLayout([0,0,0,0,0,0],locked) &&
            !GameDetections.JungleLayout(empty,locked with { Item=100 }) &&
            !GameDetections.JungleLayout(empty,locked with { ServerRequestCounterSnapShot=1 }) &&
            !GameDetections.JungleLayout(empty,locked with { SlotStart=new(1,0) }) &&
            !GameDetections.JungleLayout(empty,locked with { SlotEnd=new(3,1) }),
            "The locked column must have its exact, empty sentinel");

        var key = new ItemFact("Metadata/Items/Maps/MapKeyTier2",0,0,1,1,2)
        {
            Footprint=new(1,1), MapTier=2, StackState=StackState.NonStackable, Rarity="Normal", ModIds=[]
        };
        var device = new InventoryFacts(3,2,2,[key]);
        Require(GameDetections.MatchJungleDevice(device,out var item) && item == key &&
            GameDetections.MatchJungleDevice(new(3,2,3,[]),out var blank) && blank == null,
            "The key and the verified empty state must be distinct");
        foreach (var invalid in new InventoryFacts?[] { null, device with { Width=2 }, device with { Height=3 },
            device with { Revision=0, Items=[] }, device with { Revision=3 }, device with { Items=[key,key] } })
            Require(!GameDetections.MatchJungleDevice(invalid,out var unknown) && unknown == null,
                "Invalid or changed device must stay unknown");
        foreach (var invalid in new[] { key with { X=1 }, key with { Y=1 }, key with { Width=2 },
            key with { Revision=1 }, key with { Path="Metadata/Items/Maps/MapKeyTier4" },
            key with { MapTier=4 }, key with { Rarity="Magic" }, key with { Footprint=null },
            key with { StackState=StackState.Unknown }, key with { ModIds=null }, key with { ModIds=["Extra"] } })
            Require(!GameDetections.MatchJungleDevice(device with { Items=[invalid] },out var unknown) && unknown == null,
                "Invalid key in Jungle Valley slot");
    }

    private static void Require(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }
}
