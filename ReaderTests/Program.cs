using Core = GameHelper.ReaderCore;
using ActorData = GameOffsets.Objects.Components;
using System.Reflection;
using GameHelper;
using GameHelper.Detections;
using GameHelper.RemoteEnums;
using GameHelper.RemoteObjects.States.InGameStateObjects;
using GameHelper.RemoteObjects.Components;
using GameOffsets.Natives;
using GameOffsets.Objects.States.InGameState;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}

if (args.Length != 0)
{
    Environment.ExitCode = InteractionCheck.Run(args);
    return;
}

InteractionCheck.Test();
Require(GameDetections.ActiveStashPage("Stash",3,[true,false,false])==0 &&
        GameDetections.ActiveStashPage("Stash",3,[false,true,false])==1 &&
        GameDetections.ActiveStashPage("Guild Stash",3,[false,true,false])==null &&
        GameDetections.ActiveStashPage("Stash",3,[false,true,true])==null &&
        GameDetections.ActiveStashPage("Stash",3,[false,false,false])==null &&
        GameDetections.ActiveStashPage("Stash",3,[false,true])==null,
        "An exact personal stash title and one visible page in a complete list are required.");
Require(GameDetections.Allocation(17,17,17,17,2946,2946)==true &&
    GameDetections.Allocation(17,17,0,0,0,0)==true &&
    GameDetections.Allocation(17,17,15,15,0,0)==false &&
    GameDetections.Allocation(17,18,17,17,5,5)==null &&
    GameDetections.Allocation(17,17,0,0,5,5)==null &&
    GameDetections.Allocation(17,17,17,17,4,0)==null &&
    GameDetections.Allocation(17,17,17,15,0,0)==null &&
    GameDetections.Allocation(null,null,0,0,0,0)==null,"Local allocation must be stable and owned or unreserved.");
var fateClose = new UiBounds(1966.73f,109.48f,40.0775f,40.0775f);
var fateConfirm = new UiBounds(1175,705,206,46);
Require(GameDetections.EmptyFatesTail("",0,0,0) &&
    !GameDetections.EmptyFatesTail("overlay",0,0,0) &&
    !GameDetections.EmptyFatesTail("",1,0,0) &&
    !GameDetections.EmptyFatesTail("",0,1,0) &&
    !GameDetections.EmptyFatesTail("",0,0,1), "Only an empty zero-size leaf can follow the Fates dialog");
Require(GameDetections.ConfirmGeometry(fateClose,fateConfirm) &&
    !GameDetections.ConfirmGeometry(fateClose,fateClose) &&
    !GameDetections.ConfirmGeometry(fateClose,new UiBounds(1409,712,34,34)) &&
    !GameDetections.ConfirmGeometry(fateClose,fateConfirm with { Y=660 }),
    "Invoke Fates confirm geometry must exclude close, option and shifted controls");
Require(GameDetections.JungleButtonState(false,1,0x61480ef1,true)==false &&
    GameDetections.JungleButtonState(true,2,0x61482ef1,false)==true &&
    GameDetections.JungleButtonState(true,1,0x61482ef1,false)==null &&
    GameDetections.JungleButtonState(true,2,0x61480ef1,false)==null &&
    GameDetections.JungleButtonState(true,2,0x61482ef1,true)==null &&
    GameDetections.JungleButtonState(false,2,0x61482ef1,false)==null,
    "Jungle Valley map slot and activation signals must agree");
JungleDeviceChecks.Run();
SkillBarChecks.Run();
PlayerReadinessChecks.Run();
ExperienceChecks.Run();
SkillCostChecks.Run();
ItemSizeChecks.Run();
BuffSourceChecks.Run();
LabelListChecks.Run();
LabelHoverChecks.Run();
GroundCatalogChecks.Run();

var assembly = typeof(ReaderSession).Assembly;
var banned = new[] { "ImGui", "Overlay", "Skia", "ExileCore", "AutoHotKeyTrigger", "Launcher" };
Require(assembly.GetReferencedAssemblies().All(reference =>
    !banned.Any(word => reference.Name!.Contains(word, StringComparison.OrdinalIgnoreCase))),
    "The reader references a desktop or legacy assembly.");
Require(!assembly.GetTypes().Any(t => t.Namespace?.StartsWith("GameHelper.Plugin", StringComparison.Ordinal) == true ||
    t.Name is "Program" or "GameOverlay" or "MiscHelper"), "A desktop entry point was compiled into the reader.");
Require(typeof(Core).Assembly == assembly && typeof(Actor).Assembly == assembly, "Models must live in the reader.");
Require(!Directory.GetFiles(AppContext.BaseDirectory, "*imgui*").Any(), "Unexpected native ImGui dependency.");
Throws<ArgumentOutOfRangeException>(() => new ReaderSession(0));
Throws<ArgumentOutOfRangeException>(() => new ReaderSession(null,new ReaderOptions(MaxParallelism:0)));
Require(assembly.GetType("GameHelper.Settings.State") == null, "Overlay settings leaked into the standalone reader.");
T ReadSetting<T>(string name)
{
    var settings = typeof(Core).GetProperty("GHSettings",BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
    return (T)settings.GetType().GetField(name)!.GetValue(settings)!;
}
var custom = new ReaderOptions(false,1,true,true,false);
using (var configured = new ReaderSession(Environment.ProcessId,custom))
{
    Require(configured.Options == custom && !ReadSetting<bool>("ProcessAllRenderableEntities") &&
        ReadSetting<int>("EntityReaderMaxDegreeOfParallelism") == 1 && ReadSetting<bool>("IsTaiwanClient") &&
        ReadSetting<bool>("EnableControllerMode") && !ReadSetting<bool>("SkipPreloadedFilesInHideout"),
        "Explicit reader configuration was ignored.");
}

// Specifying this process as the requested client cannot match any supported game executable.
long lastFrame = 0;
int? registrations = null;
for (var round = 0; round < 2; round++)
{
    using var session = new ReaderSession(Environment.ProcessId);
    Require(session.Options == new ReaderOptions() && ReadSetting<bool>("ProcessAllRenderableEntities") &&
        ReadSetting<int>("EntityReaderMaxDegreeOfParallelism") == -1 && !ReadSetting<bool>("IsTaiwanClient") &&
        !ReadSetting<bool>("EnableControllerMode") && ReadSetting<bool>("SkipPreloadedFilesInHideout"),
        "A new reader inherited the previous client's settings.");
    Throws<InvalidOperationException>(() => new ReaderSession());
    Task.Run(() => Throws<InvalidOperationException>(() => session.Advance())).GetAwaiter().GetResult();
    Require(!session.Advance() && !session.IsCurrent(), "An unrelated process was accepted.");
    Require(session.Status.StartsWith("No supported PoE1 client", StringComparison.Ordinal), session.Status);
    Require(session.FrameId > lastFrame && session.AreaEpoch == 0 && session.AreaHash == 0, "Invalid frame identity.");
    Require(session.WindowHandle == 0 && Core.Process.Pid == 0 && Core.States.GameCurrentState == GameStateTypes.GameNotLoaded,
        "An unattached session contains live state.");
    lastFrame = session.FrameId;
    var ticks = 0;
    Coroutine.CoroutineHandler.InvokeLater(new Coroutine.Wait(0d), () => ticks++);
    Require(!session.Advance() && session.FrameId == lastFrame + 1, "A waiting session lost its frame clock.");
    Require(ticks == 1, "The scheduler stopped while waiting for a client.");
    Require(!(bool)typeof(ReaderSession).GetProperty("ClientExited", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(session)!, "Waiting for a client signaled a process exit.");
    lastFrame = session.FrameId;
    registrations ??= Core.CoroutinesRegistrar.Count;
    Require(registrations > 0 && registrations == Core.CoroutinesRegistrar.Count, "Coroutine registrations multiplied.");
    session.Dispose();
    Require(!session.IsCurrent(), "A disposed session remained valid.");
    Throws<ObjectDisposedException>(() => session.Advance());
}

Require(GameDetections.MatchArenaEntrance("MapWorldsJungleValley", "The Loom Chamber") &&
    !GameDetections.MatchArenaEntrance("MapWorldsJungleValley", "Jungle Valley") &&
    !GameDetections.MatchArenaEntrance("MapWorldsJungleValley", null) &&
    !GameDetections.MatchArenaEntrance("MapWorldsJungleValley", "The Loom Chamber?") &&
    !GameDetections.MatchArenaEntrance("MapWorldsDunes", "The Loom Chamber"),
    "Only the verified area and exact local entrance may match.");
const string areaName = "Jungle Valley";
Require(GameDetections.MatchMapStatus(areaName, areaName, "Map Complete", true) == true,
    "The verified completion label was missed.");
foreach (var (title, last, visible) in new (string?,string?,bool)[]
{
    (areaName, "Map Complete", false), ("Dunes", "Map Complete", true),
    (null, "Map Complete", true), (areaName, null, true), (areaName, "", true),
    (areaName, "Map Incomplete", true), (areaName, "Map Complete?", true),
    (areaName, "Map Completed", true), (areaName, "Map Complete ", true)
})
    Require(GameDetections.MatchMapStatus(areaName, title, last, visible) == null,
        "An ambiguous, hidden or stale panel supplied completion evidence.");

// Empty, malformed and changing status collections must remain distinct.
var buffVector = new StdVector { First = 64, Last = 80, End = 96 };
Require(Buffs.EffectCount(default) == 0 &&
    Buffs.EffectCount(buffVector with { Last = 64 }) == 0 &&
    Buffs.EffectCount(buffVector) == 2 &&
    Buffs.EffectCount(new StdVector { First = 8, Last = 4104, End = 4104 }) == 512,
    "A valid buff collection was rejected.");
foreach (var malformed in new[]
{
    new StdVector { End = 16 }, buffVector with { First = 0 }, buffVector with { First = -8 },
    buffVector with { First = 65, Last = 65 }, buffVector with { Last = 79 },
    buffVector with { Last = 56 }, buffVector with { End = 79 }, buffVector with { End = 97 },
    new StdVector { First = 8, Last = 4112, End = 4112 },
})
    Require(Buffs.EffectCount(malformed) < 0, "A malformed or oversized buff table was accepted.");
var buffTable = new ActorData.BuffsOffsets { Header = new() { EntityPtr = 12 }, StatusEffectPtr = buffVector };
Require(Buffs.SameEffectTable(buffTable, buffTable) &&
    !Buffs.SameEffectTable(default, default) &&
    !Buffs.SameEffectTable(buffTable, buffTable with { Header = new() { EntityPtr = 14 } }) &&
    !Buffs.SameEffectTable(buffTable, buffTable with { StatusEffectPtr = buffVector with { Last = 64 } }) &&
    !Buffs.SameEffectTable(buffTable, buffTable with { StatusEffectPtr = buffVector with { End = 104 } }) &&
    !Buffs.SameEffectTable(buffTable, buffTable with { StatusEffectPtr = new() { First = 80, Last = 96, End = 112 } }),
    "Changed buff owner, capacity or table membership was ignored.");

// Exercise the metadata cache with synthetic keys and delegates only.
const int definitionKey = 701;
foreach (var badName in new[] { "", "   ", "wrong\nname", "bad\uFFFD", new string('A', 128) })
    Require(!Buffs.TryDefinition(definitionKey, _ => (badName, (byte)4), out _) &&
        !Core.GgpkObjectCache.Entries.ContainsKey(definitionKey), "An invalid status ID poisoned the cache.");
Require(Buffs.TryDefinition(definitionKey, _ => ("ground_ice_chill", (byte)4), out var recovered) &&
    recovered == ("ground_ice_chill", (byte)4) &&
    Buffs.TryDefinition(definitionKey, _ => throw new InvalidOperationException("Cache miss"), out var knownBuff) &&
    recovered == knownBuff, "A failed metadata read did not recover and cache the valid value.");
int definitionIndex = definitionKey;
foreach (var id in new[] { "ground_desecration", "ground_fire_burn", "ground_lightning_shock", "atlas_orion_meteor_ground",
    "righteous_fire", "righteous_fire_aura", "grace_period", "player_aura_armour_8AEA", "Mixed.Name-2" })
    Require(Buffs.TryDefinition(++definitionIndex, _ => (id, (byte)0), out var effect) && effect.Name == id,
        "An effect ID was filtered or rewritten.");

const string poolPath = "Metadata/Effects/Spells/ground_effects/ClientOnlyGroundEffect";
var invalidEntity = new Entity();
Require(GameDetections.ReadGroundPresence(invalidEntity, out var invalidGround) == null &&
    invalidGround == null && GameDetections.ReadGround(invalidEntity) == null &&
    GameDetections.GroundPresence(true, false, false, poolPath, out var clear) == false && clear == null &&
    GameDetections.GroundPresence(false, false, false, poolPath, out var uncertain) == null && uncertain == null &&
    GameDetections.GroundPresence(true, true, false, poolPath, out var foreign) == null && foreign == null &&
    GameDetections.GroundPresence(false, true, true, poolPath, out var pool) == true &&
    pool is { Path: poolPath, Type: null, Hostile: null, Duration: null, BaseSize: null },
    "A missing, incomplete or foreign effect table supplied ground evidence.");

// Synthetic actor rows are never dereferenced. Presence comes from a unique pointer
// match in both samples, independent of skill names, raw skill stage and use counters.
var chosen = new ActorData.ActiveSkillStructure { ActiveSkillPtr = 101 };
var other = new ActorData.ActiveSkillStructure { ActiveSkillPtr = 102 };
Require(GameDetections.UniqueActionSkill([other, chosen], 101) &&
    !GameDetections.UniqueActionSkill([chosen, chosen], 101) &&
    !GameDetections.UniqueActionSkill([other], 101) &&
    !GameDetections.UniqueActionSkill([default, chosen], 101) &&
    !GameDetections.UniqueActionSkill([chosen], 0) &&
    !GameDetections.UniqueActionSkill([], 101) &&
    !GameDetections.UniqueActionSkill(new ActorData.ActiveSkillStructure[513], 101),
    "Missing or ambiguous action membership was accepted.");
var actionRow = new ActorData.ActorActionStruct { ActiveSkillPtr = 101, UseStage = 0 };
var skillRow = new ActorData.ActiveSkillDetails
{
    UnknownIdAndEquipmentInfo = 0x81234567u, GrantedEffectsPerLevelDatRow = 201, UseStage = 8,
};
var selectedAction = GameDetections.MatchSelectedAction(actionRow, actionRow, skillRow, skillRow, "SyntheticSkill");
Require(selectedAction is { Active: true, Stage: 0, ActionId: 0x81234567u, Skill: "SyntheticSkill" },
    "A stage-zero selection was lost or replaced with the raw skill stage.");
Require(GameDetections.MatchSelectedAction(actionRow, actionRow with { UseStage = 1 }, skillRow, skillRow, null)
        is { Active: true, Stage: null, Skill: null } &&
    GameDetections.MatchSelectedAction(actionRow, actionRow with { ActiveSkillPtr = 102 }, skillRow, skillRow, null) == null &&
    GameDetections.MatchSelectedAction(actionRow, actionRow, skillRow, skillRow with { UnknownIdAndEquipmentInfo = 1 }, null) == null &&
    GameDetections.MatchSelectedAction(actionRow, actionRow, skillRow, skillRow with { GrantedEffectsPerLevelDatRow = 202 }, null) == null,
    "Changed action, stage or skill metadata was trusted.");

var acting = new ActorData.ActorOffset
{
    Header = new() { EntityPtr = 11 }, CurrentActionPtr = 301, AnimationId = (int)Animation.Melee,
    ActiveSkillsPtr = new() { First = 400, Last = 432, End = 464 },
};
var idleActor = acting with { CurrentActionPtr = 0, AnimationId = int.MaxValue };
Require(GameDetections.ActorEvidence(11, acting, acting, selectedAction) is { Active: true, Animation: "Melee" } &&
    GameDetections.ActorEvidence(11, idleActor, idleActor, null) is
        { Active: false, AnimationId: int.MaxValue, Animation: null, ActionId: null } &&
    GameDetections.ActorEvidence(11, acting, acting, null) is { Active: null, Animation: "Melee" } &&
    GameDetections.ActorEvidence(11, idleActor, acting, null) is { Active: null, AnimationId: null } &&
    GameDetections.ActorEvidence(11, acting, idleActor, selectedAction).Active == null &&
    GameDetections.ActorEvidence(11, acting, acting with { CurrentActionPtr = 302 }, selectedAction).ActionId == null &&
    GameDetections.ActorEvidence(11, acting, acting with { ActiveSkillsPtr = default }, selectedAction).Active == null &&
    GameDetections.ActorEvidence(11, acting, acting with { Header = default }, selectedAction) == new ActorActionFact() &&
    GameDetections.ActorEvidence(12, acting, acting, selectedAction) == new ActorActionFact(),
    "An ambiguous actor or unstable action supplied a definite observation.");

Require(GameDetections.ParseResource("5.585/5.607") == new HudResourceValue(5585, 5607) &&
    GameDetections.ParseResource("50/799") == new HudResourceValue(50, 799) &&
    GameDetections.ParseResource("0/119") == new HudResourceValue(0, 119) &&
    GameDetections.ParseResource("1.234.567/1.234.567") == new HudResourceValue(1234567, 1234567),
    "Resource labels were misread.");
foreach (var invalid in new string?[] { null, "", "/", "10", "50/799/2", "5.5/6", "5,585/5,607", "5.58/5607",
    "5.585 / 5.607", " 50/799", "50/799\n", "50/799%", "050/799", "0/0", "800/799", "-1/119", "+1/119",
    "1/2.147.483.648", "1/99999999999", "1/1..000", "1/1.00000", "1/1234.567", "1/0.119", "Life 50/799" })
    Require(GameDetections.ParseResource(invalid) == null, "An ambiguous resource label was accepted.");

var resources = new HudResources
{
    ExperienceBar = new(693.6f, 1334.5f, 1166.55f, 29.75f),
    LifeOrb = new(80, 1200, 220, 210),
    ManaOrb = new(2200, 1200, 220, 210),
    LifeLabel = new(80, 1150, 100, 25),
    ShieldLabel = new(80, 1125, 100, 25),
    ManaLabel = new(2200, 1150, 100, 25),
    Flasks = new(385.05f, 1232.5f, 289, 115.6f),
    Skills = new(1921, 1200.2f, 344.25f, 150.45f),
    Menu = new(350, 1250, 30, 30),
};
Require(resources.InputExclusions.Length == 9 && resources.InputExclusions.Contains(resources.ShieldLabel!) &&
    resources.InputExclusions.Contains(resources.ExperienceBar!) && resources.Life == null && resources.Mana == null,
    "Resource geometry was dropped or supplied invented readings.");
Require(new HudResources().InputExclusions.Length == 0 &&
    (resources with { Skills = null, LifeLabel = resources.ShieldLabel,
        Menu = new(0, 0, 0, 1), Flasks = new(float.NaN, 0, 1, 1) }).InputExclusions.Length == 5,
    "Missing, duplicate or invalid HUD bounds were included.");

// Component absence, measured size and missing evidence must remain distinguishable in a copied bag.
ComponentNameAndIndexStruct firstEntry = new() { NamePtr = 10, Index = 0 };
ComponentNameAndIndexStruct secondEntry = new() { NamePtr = 20, Index = 1 };
Require(Entity.CompleteComponentTable([secondEntry, firstEntry], [101, 102], 2),
    "A complete table can have names in a different order than its addresses.");
Require(!Entity.CompleteComponentTable([], [], 0) &&
    !Entity.CompleteComponentTable([firstEntry], [101, 102], 1) &&
    !Entity.CompleteComponentTable([firstEntry, secondEntry], [101], 2) &&
    !Entity.CompleteComponentTable([firstEntry, secondEntry], [101, 0], 2) &&
    !Entity.CompleteComponentTable([firstEntry, secondEntry], [101, 102], 1) &&
    !Entity.CompleteComponentTable([firstEntry, secondEntry with { NamePtr = 0 }], [101, 102], 2) &&
    !Entity.CompleteComponentTable([firstEntry, secondEntry with { Index = 0 }], [101, 102], 2) &&
    !Entity.CompleteComponentTable([firstEntry, secondEntry with { Index = -1 }], [101, 102], 2) &&
    !Entity.CompleteComponentTable([firstEntry, secondEntry with { Index = 2 }], [101, 102], 2),
    "An incomplete lookup could incorrectly prove a missing Stack component.");

var stackData = new GameDetections.StackData { Header = new() { EntityPtr = 101 }, Info = 102, Count = 38 };
var verified = GameDetections.StackReading.Measure(101, stackData, 40, stackData);
var absent = GameDetections.StackReading.Absent(true);
Require(verified is { State: StackState.Verified, Size: 38, Maximum: 40 } &&
    absent is { State: StackState.NonStackable, Size: null, Maximum: null },
    "A measured stack or confirmed non-stack was lost.");
var missing = GameDetections.StackReading.Absent(false);
foreach (var incomplete in new[]
{
    missing,
    GameDetections.StackReading.Measure(101, stackData, 0, stackData),
    GameDetections.StackReading.Measure(101, stackData, 37, stackData),
    GameDetections.StackReading.Measure(101, stackData with { Count = 0 }, 40, stackData with { Count = 0 }),
    GameDetections.StackReading.Measure(101, stackData with { Info = 0 }, 40, stackData with { Info = 0 }),
    GameDetections.StackReading.Measure(101, stackData, 40, stackData with { Info = 103 }),
    GameDetections.StackReading.Measure(101, stackData, 40, stackData with { Count = 37 }),
    GameDetections.StackReading.Measure(101, stackData, 40, stackData with { Header = default }),
    GameDetections.StackReading.Measure(100, stackData, 40, stackData),
})
    Require(incomplete is { State: StackState.Unknown, Size: null, Maximum: null },
        "Unreadable, inconsistent or foreign stack data supplied an item count.");
foreach (var reading in new[] { verified, absent, missing })
{
    var properties = new ItemProperties { StackState = reading.State, StackSize = reading.Size,
        MaxStackSize = reading.Maximum, Quality = 10, Rarity = "Normal" };
    var slot = properties.InSlot("Metadata/Items/Test", 1, 2, 1, 1, 9);
    Require(slot.StackState == reading.State && slot.StackSize == reading.Size && slot.MaxStackSize == reading.Maximum &&
        slot is { X: 1, Y: 2, Revision: 9, Quality: 10, Rarity: "Normal" }, "Inventory lost item evidence.");
}

const string dropPath = "Metadata/Items/Test";
var worldItem = new GameOffsets.Objects.Components.WorldItemOffsets { Header = new() { EntityPtr = 100 }, ItemEntity = 101 };
Require(GameDetections.SameWorldItem(100, dropPath, dropPath, worldItem, worldItem) &&
    !GameDetections.SameWorldItem(100, dropPath, dropPath + "Other", worldItem, worldItem) &&
    !GameDetections.SameWorldItem(100, "", "", worldItem, worldItem) &&
    !GameDetections.SameWorldItem(100, dropPath, dropPath, worldItem, worldItem with { ItemEntity = 102 }) &&
    !GameDetections.SameWorldItem(100, dropPath, dropPath, worldItem, worldItem with { Header = default }) &&
    !GameDetections.SameWorldItem(99, dropPath, dropPath, worldItem, worldItem),
    "World item ownership, path or identity was ignored.");

var bag = new InventoryFacts(3, 2, 1, [new ItemFact("Metadata/Test", 1, 0, 1, 2, 4)]);
Require(bag.FreeCells == 4 && bag.CanFit(1, 2) && !bag.CanFit(2, 2), "Inventory footprints were misread.");
// Test the private layout recognizer without opening a game client or manufacturing UI addresses.
var backpackGrid = typeof(GameDetections)
    .GetMethod("BackpackGridIndex", BindingFlags.NonPublic | BindingFlags.Static)!
    .CreateDelegate<Func<long, StdTuple2D<float>[], int>>();
foreach (var (count, index) in new[] { (31, 27), (33, 29), (37, 33), (39, 35) })
{
    var sizes = new StdTuple2D<float>[count];
    sizes[index - 1] = new(390, 156);
    sizes[index] = new(936, 390);
    sizes[index + 1] = new(312, 390);
    Require(backpackGrid(count, sizes) == index, $"Backpack in {count}-control equipment layout was lost.");
    Require(backpackGrid(count, sizes[..^1]) < 0, "A partial equipment read was accepted.");
    sizes[index + 1] = sizes[index];
    Require(backpackGrid(count, sizes) < 0, "An ambiguous grid was accepted.");
    sizes[index] = default;
    Require(backpackGrid(count, sizes) < 0, "A grid in an unverified position was accepted.");
    sizes[index + 1] = default;
    Require(backpackGrid(count, sizes) < 0, "An empty layout was mistaken for a closed backpack.");
}
foreach (int count in new[] { 37, 39 })
{
    var shifted = new StdTuple2D<float>[count];
    shifted[^4] = new(936, 390);
    shifted[^5] = new(390, 156);
    Require(backpackGrid(count, shifted) < 0, "Missing neighboring grid in the larger layout.");
    shifted[^3] = new(312, 390);
    shifted[^5] = new(390, 155);
    Require(backpackGrid(count, shifted) < 0, "Changed neighboring grid in the larger layout.");
}
// The last live transition appended two 56x112 controls before the same tail.
// Include longer synthetic sequences to guard against a per-area count whitelist.
foreach (int count in new[] { 35, 40, 41, 43, 121, 513 })
{
    var growing = new StdTuple2D<float>[count];
    Array.Fill(growing, new StdTuple2D<float>(56, 112), 6, count - 29);
    growing[^23] = growing[^22] = new(71, 38);
    growing[^21] = growing[^20] = new(1, 1);
    growing[^5] = new(390, 156);
    growing[^4] = new(936, 390);
    growing[^3] = new(312, 390);
    growing[^2] = growing[^1] = new(56, 112);
    Require(backpackGrid(count, growing) == (count == 40 || count > 512 ? -1 : count - 4),
        $"Unexpected backpack result for {count} controls.");
    Require(backpackGrid(count + 2, growing) < 0, "Incomplete equipment collection accepted.");
    foreach (var slot in new[] { 6, count - 24, count - 23, count - 20, count - 5, count - 3, count - 1 })
    {
        var original = growing[slot];
        growing[slot] = default;
        Require(backpackGrid(count, growing) < 0, "An altered growth or tail marker was ignored.");
        growing[slot] = original;
    }
    growing[2] = growing[^4];
    Require(backpackGrid(count, growing) < 0, "An ambiguous backpack survived the extended-layout check.");
}
var unknown = new StdTuple2D<float>[32];
unknown[^4] = new(936, 390);
Require(backpackGrid(unknown.Length, unknown) < 0, "An unknown equipment layout was accepted.");
// Keep the same iterator alive through a nested update fault. Identity is deliberately
// unchanged on every tick, as in a busy area followed by a reconnect to that same area.
var updates = new ModelFrame();
var states = Core.States;
var game = states.InGameStateObject;
var fault = new InvalidOperationException("interrupted entity update");
IEnumerable<bool> SimulateFrames()
{
    for (var i = 1; i <= 4; i++)
    {
        updates.Begin(i);
        updates.Refresh(states, _ => { });
        updates.Refresh(states.AreaLoading, _ => { });
        updates.Refresh(game, _ => { });
        updates.Refresh(game.GameUi, _ => { });
        if (i != 3)
            updates.Refresh(game.CurrentAreaInstance, _ => { if (i == 2) throw fault; });
        updates.Refresh(game.CurrentWorldInstance, _ => { });
        yield return updates.IsComplete(i);
    }
}
using (var frames = SimulateFrames().GetEnumerator())
{
    Require(frames.MoveNext() && frames.Current && !updates.IsComplete(2), "Wrong model frame accepted.");
    Require(frames.MoveNext() && !frames.Current && updates.Failure == fault, "Failed update was lost.");
    Require(frames.MoveNext() && !frames.Current && updates.Failure == null, "Stale area passed after reconnect.");
    Require(frames.MoveNext() && frames.Current, "The model loop did not recover.");
}

var visits = new AreaInstance.EntityVisits();
var winners = new int[32];
Parallel.For(0, 2048, i =>
{
    var id = i % winners.Length;
    if (visits.TryVisit(new() { id=(uint)id, pad_0x24=i }, new() { EntityPtr=i+1 }))
        Interlocked.Increment(ref winners[id]);
});
Require(winners.All(count => count == 1), "Concurrent writers reached the same cached entity.");
Require(!visits.IsComplete(winners.Length), "Torn snapshot with duplicate IDs was accepted.");
var next = new AreaInstance.EntityVisits();
for (uint id = 0; id < winners.Length; id++)
    Require(next.TryVisit(new() { id=id }, new() { EntityPtr=(int)id+1 }), "Entity leaked across traversals.");
Require(!next.IsComplete(winners.Length + 1) && next.IsComplete(winners.Length), "Incomplete tree or lost next frame.");
Require(!next.TryVisit(new() { id=42 }, default) && !next.IsComplete(winners.Length), "Null entity accepted.");
CheckEntityRecovery();
static void CheckEntityRecovery()
{
    static AreaInstanceOffsets Header(int count=2, uint hash=1, int server=2, int player=3, int head=4) => new()
    {
        CurrentAreaHash=hash,
        PlayerInfo=new(){ ServerDataPtr=server, LocalPlayerPtr=player },
        Entities=new(){ AwakeEntities=new(){ Head=head, Size=count } }
    };
    static AreaInstance.EntityVisits Tree(uint second=2, int pointer=22)
    {
        var copy=new AreaInstance.EntityVisits();
        copy.TryVisit(new(){ id=1 },new(){ EntityPtr=11 });
        copy.TryVisit(new(){ id=second },new(){ EntityPtr=pointer });
        return copy;
    }
    int reads=0, copies=0;
    var stable=Tree();
    Require(AreaInstance.TryRecoverEntities(Header(1), () => { reads++; return Header(); },
        map => { Require(map.Size==2,"Stale count after first copy."); return ++copies==1 ? Tree() : stable; },
        out var recovered) && ReferenceEquals(recovered,stable) && reads==3 && copies==2,
        "Expected two independent complete copies with stable ownership.");

    foreach (var changed in new[]{ default,Header(3),Header(hash:8),Header(server:8),Header(player:8),Header(head:8) })
    foreach (int when in new[]{ 2,3 })
    {
        reads=0;
        Require(!AreaInstance.TryRecoverEntities(Header(),()=>++reads==when ? changed : Header(),_=>Tree(),out var bad)
            && bad==null,"Entity tree owner or count changed during recovery.");
    }
    var duplicate=Tree();
    duplicate.TryVisit(new(){ id=1 },new(){ EntityPtr=11 });
    foreach (var bad in new[]{ Tree(3), Tree(pointer:33), Tree(pointer:0), duplicate, new AreaInstance.EntityVisits() })
    foreach (int when in new[]{ 1,2 })
    {
        copies=0;
        Require(!AreaInstance.TryRecoverEntities(Header(),()=>Header(),_=>++copies==when ? bad : Tree(),out var result)
            && result==null && copies<=2,"Recovery accepted incomplete, mismatched or duplicate entities.");
    }
    foreach (var changed in new[]{ default,Header(0),Header(100001),Header(head:5),Header(player:1),Header(hash:2) })
        Require(!AreaInstance.TryRecoverEntities(Header(),()=>changed,_=>throw new Exception("Invalid retry header"),out _),
            "Invalid initial retry header accepted.");
}
Console.WriteLine("Reader checks passed. Map status, model freshness, recovery, duplicate visits, stable entity recovery, dependency isolation, owner, detach, second start, clock, buff collection and recovery, ground presence, skill slots, player readiness, XP, skill costs, buff sources, label integrity, device and hover evidence, actor actions, HUD resources, item stacks, base dimensions, world items, inventory and backpack layouts.");
