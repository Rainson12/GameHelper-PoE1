#nullable enable
using System.Linq;

namespace GameHelper.Detections;

/// <summary>One actor instance, including duplicates. Ready only covers the reader's observed restrictions.</summary>
public sealed record SkillFact(string Name, uint Id, int? SlotIndex, bool? Ready, int Stage, int TotalUses,
    int? CooldownUses, int? MaxUses, int? Souls, int? SoulsRequired, bool? WeaponAllowed)
{
    /// <summary>Exact match with the observed current action, independent of cooldown or stage.</summary>
    public bool? Casting { get; init; }

    /// <summary>Raw skill stage byte. Stage separately reports the matched action's stage.</summary>
    public int? ActorStage { get; init; }
    public SkillCostFact? Costs { get; init; }
}

public sealed record PlayerFacts(int? Level, long? Experience, SkillFact[] Skills, bool SkillsComplete)
{
    /// <summary>Stable server slot observations are independent of input bindings and cast permission.</summary>
    public bool SkillBarKnown { get; init; }

    /// <summary>Full ID of a uniquely matched internal action on the first button. This does not identify its function.</summary>
    public uint? UnnamedPrimaryId { get; init; }
    public int? AnimationId { get; init; }
    public string? Animation { get; init; }
    public uint? CastingSkillId { get; init; }
    public string? CastingSkillName { get; init; }
}

/// <summary>Only a fully resolved component table can establish that an item lacks Stack.</summary>
public enum StackState { Unknown, NonStackable, Verified }

public sealed record ItemFootprint(int Width, int Height);

public record ItemProperties
{
    /// <summary>Stable allocation of the world item. Does not establish label visibility or hover.</summary>
    public bool? CanPickUp { get; init; }
    /// <summary>Independent of occupied inventory cells, nullable if the Base row was unavailable.</summary>
    public ItemFootprint? Footprint { get; init; }
    /// <summary>Size and normal cap are provided together only for a verified stack.</summary>
    public StackState StackState { get; init; }
    public int? StackSize { get; init; }
    public int? MaxStackSize { get; init; }
    public int? Quality { get; init; }
    public int? MapTier { get; init; }
    public string? Rarity { get; init; }
    public string[]? ModIds { get; init; }

    internal ItemFact InSlot(string path, int x, int y, int width, int height, int revision) =>
        new(path, x, y, width, height, revision)
        {
            Footprint = this.Footprint,
            StackState = this.StackState,
            StackSize = this.StackSize,
            MaxStackSize = this.MaxStackSize,
            Quality = this.Quality,
            MapTier = this.MapTier,
            Rarity = this.Rarity,
            ModIds = this.ModIds,
        };
}

public sealed record ItemFact(string Path, int X, int Y, int Width, int Height, int Revision) : ItemProperties;

public sealed record UiBounds(float X, float Y, float Width, float Height);

public sealed record LabelFact(float X, float Y, float Width, float Height, bool Visible, bool? CanPickUp)
{
    /// <summary>Observed local entrance label only. Does not verify hover or a portal destination.</summary>
    public bool ArenaEntrance { get; init; }
}

/// <summary>Duration is the observed countdown in seconds on calibrated variants. Zero does
/// not establish that the object is gone or that the ground is safe.</summary>
public sealed record GroundFact(string? Type, float? BaseSize, int? Scale, int? Growth, float? Duration,
    float? MaxDuration, bool? Hostile)
{
    public string? Path { get; init; }
    public int? Variant { get; init; }
    public byte? Reaction { get; init; }
}

public sealed record EntityFacts(bool IsPortal, bool IsTransition, bool? IsBlocked, bool? Targeted, string? Destination);

public sealed record StashFacts(bool? Visible, int? ActiveTab, int? TabCount, InventoryFacts? Contents);

public sealed record DeviceFacts(bool? Visible, bool? AtlasVisible, string? SelectedNode, string? Title,
    InventoryFacts? Storage, ItemFact? Map, LabelFact? Activate)
{
    public UiBounds? StorageGrid { get; init; }
    public UiBounds? Search { get; init; }
    public UiBounds? TitleBounds { get; init; }
    public UiBounds? MapSlot { get; init; }
    public UiBounds? SelectedNodeBounds { get; init; }
    public int? SelectedCanvasIndex { get; init; }
    public bool? CanActivate { get; init; }
    public int? DeviceCount { get; init; }
    internal DeviceSample? Sample { get; init; }
}

// Test-only comparison. Neither slot child counts nor inventory 14 establish occupancy.
internal sealed record DeviceSample(InventoryFacts? Map1, (int Total, int Visible)[] Slots,
    string? KnownCaption, uint? ButtonFlags);

/// <summary>Values copied from a visible orb label, independently of the player's vital values.</summary>
public sealed record HudResourceValue(int Current, int Total);

public sealed record HudResources
{
    /// <summary>Geometry only. The bar supplies no verified numeric XP.</summary>
    public UiBounds? ExperienceBar { get; init; }
    public UiBounds? LifeOrb { get; init; }
    public UiBounds? ManaOrb { get; init; }
    public UiBounds? LifeLabel { get; init; }
    public UiBounds? ShieldLabel { get; init; }
    public UiBounds? ManaLabel { get; init; }
    public UiBounds? Flasks { get; init; }
    public UiBounds? Skills { get; init; }
    public UiBounds? Menu { get; init; }
    public HudResourceValue? Life { get; init; }
    public HudResourceValue? Mana { get; init; }

    /// <summary>Visible control rectangles in client pixels. Missing controls contribute no geometry.</summary>
    public UiBounds[] InputExclusions => new[] { ExperienceBar, LifeOrb, ManaOrb, LifeLabel, ShieldLabel, ManaLabel,
            Flasks, Skills, Menu }.OfType<UiBounds>()
        .Where(b => b.Width > 0 && b.Height > 0 && float.IsFinite(b.X + b.Width) && float.IsFinite(b.Y + b.Height))
        .Distinct().ToArray();
}

/// <summary>One UI label with a verified owning entity. This says nothing about model targeting or allocation.</summary>
public sealed record LabelHoverFact(uint EntityId, LabelFact Label);

public sealed record HudFacts(bool? Keyboard, bool? Chat, bool? Inventory, bool? Dialog, bool? Resurrection,
    bool? LargeMap, bool? CursorItem, uint? HoveredEntity, bool? Completed, StashFacts Stash, DeviceFacts Device)
{
    /// <summary>Verified close button on the Invoke Fates dialog. This never identifies a card or invocation control.</summary>
    public UiBounds? InvokeFatesClose { get; init; }
    public UiBounds? InvokeFatesConfirm { get; init; }
    public bool DeviceMouseOnly { get; init; }
    public HudResources Resources { get; init; } = new();
    public LabelHoverFact? HoveredLabel { get; init; }

    /// <summary>True when a text entry control is active. Unknown when focus cannot be confirmed.</summary>
    public bool? KeyboardCaptured { get; init; }

    /// <summary>Visible keyboard buttons on the main row. This does not identify their assignments.</summary>
    public int? VisibleSkillSlots { get; init; }

    /// <summary>Client pixels, sorted left-to-right within each row, top row first.</summary>
    public UiBounds[] SkillButtons { get; init; } = [];

    public UiBounds? InventoryGrid { get; init; }
}

/// <summary>The container revision and per-item revisions are independent of Item.Id (always zero).</summary>
public sealed record InventoryFacts(int Width, int Height, int Revision, ItemFact[] Items)
{
    public int FreeCells => Width * Height - Items.Sum(item => item.Width * item.Height);

    public bool CanFit(int width, int height)
    {
        if (width <= 0 || height <= 0 || width > Width || height > Height || width * height > FreeCells)
            return false;
        for (var y = 0; y <= Height - height; y++)
        for (var x = 0; x <= Width - width; x++)
        {
            if (!Items.Any(item => x < item.X + item.Width && x + width > item.X &&
                                   y < item.Y + item.Height && y + height > item.Y))
                return true;
        }

        return false;
    }
}
