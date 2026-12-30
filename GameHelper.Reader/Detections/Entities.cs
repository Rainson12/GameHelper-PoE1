#nullable enable
using System;
using GameHelper.RemoteObjects.States.InGameStateObjects;
using GameOffsets.Objects.Components;
using GameOffsets.Objects.FilesStructures;
using GameOffsets.Objects.UiElement;

namespace GameHelper.Detections;

public static partial class GameDetections
{
    // Public 330.11 Portal.Area getter references the WorldArea row pointer at +48.
    private const int PortalArea = 48;

    public static EntityFacts ReadEntity(Entity entity)
    {
        if (!entity.IsValid)
            return new(false, false, null, null, null);

        var reader = Core.Process.Handle;
        var portal = entity.TryGetComponentAddress("Portal", out var address);
        var transition = entity.TryGetComponentAddress("AreaTransition", out _);
        string? destination = null;
        if (portal && reader.TryReadMemory(address + PortalArea, out nint row) &&
            reader.TryReadMemory(row, out WorldAreaDatOffsets area) && area.NamePtr > 0)
            destination = ReadId(area.IdPtr);

        bool? blocked = null;
        if (entity.TryGetComponentAddress("TriggerableBlockage", out var door) &&
            reader.TryReadMemory(door, out TriggerableBlockageOffsets blockage) &&
            blockage.Header.EntityPtr == entity.Address)
            blocked = blockage.IsBlocked;

        // Targetable (can be selected) is distinct from Targeted (actually under the cursor).
        return new(portal, transition, blocked, null, destination);
    }

    /// <summary>
    /// A table match supplies a type and an optional base size. It does not give a grid
    /// radius, expiry or owner. Preserve unclassified objects when the table is unavailable.
    /// </summary>
    public static GroundFact? ReadGround(Entity entity)
    {
        ReadGroundPresence(entity, out var ground);
        return ground;
    }

    /// <summary>False requires a complete component table. A failed owner check leaves presence unknown.</summary>
    public static bool? ReadGroundPresence(Entity entity, out GroundFact? ground)
    {
        ground = null;
        if (!entity.IsValid || entity.Address <= 0)
            return null;
        bool present = entity.HasComponent("GroundEffect");
        nint address=0;
        var seen=GroundPresence(entity.HasCompleteComponentTable, present,
            present && entity.TryGetComponentAddress("GroundEffect", out address), entity.Path, out ground);
        if (seen!=true || ground==null) return seen;
        var reader=Core.Process.Handle;
        if (!reader.TryReadMemory(address,out GroundEffectOffsets before) || before.Header.EntityPtr!=entity.Address)
        {
            ground=null;
            return null;
        }
        var variant=ReaderSession.Ground.Match(before.Variant);
        byte? reaction=null;
        if (entity.TryGetComponentAddress("Positioned",out var positioned) &&
            reader.TryReadMemory(positioned,out PositionedOffsets pos) && pos.Header.EntityPtr==entity.Address &&
            reader.TryReadMemory(positioned,out PositionedOffsets check) && check.Header.EntityPtr==entity.Address &&
            check.Reaction==pos.Reaction) reaction=pos.Reaction;
        if (!reader.TryReadMemory(address,out GroundEffectOffsets after) ||
            !SameGround(entity.Address,before,after))
        {
            ground=null;
            return null;
        }
        ground=ground with
        {
            Type=variant?.Type, BaseSize=variant?.Size, Variant=variant?.Row, Reaction=reaction,
            Duration=GroundCountdown(variant,ground.Path,before.Countdown,after.Countdown)
        };
        return true;
    }

    // The timer can stop at zero while an effect remains visible. It is an observation,
    // never an expiry deadline. Do not extrapolate to untested variants.
    internal static float? GroundCountdown(GroundCatalog.Variant? variant, string? path, float before, float after)
    {
        const string prefix="Metadata/Effects/Spells/ground_effects/";
        const string visual=prefix+"ClientOnlyGroundEffect", fill=prefix+"FillGroundEffect";
        if (before!=after || before!=0 && (!float.IsNormal(before) || before<0 || before>60)) return null;
        return (variant,path) switch
        {
            ({ Row:33, Type:"Ice", Size:250 }, visual) => before,
            ({ Row:1, Type:"Fire", Size:175 }, visual or fill) => before,
            _ => null
        };
    }

    internal static bool SameGround(nint owner, GroundEffectOffsets before, GroundEffectOffsets after) =>
        owner>0 && before.Header.EntityPtr==owner && after.Header.EntityPtr==owner &&
        before.Header.StaticPtr==after.Header.StaticPtr && before.Variant==after.Variant;

    internal static bool? GroundPresence(bool complete, bool present, bool owned, string path, out GroundFact? ground)
    {
        ground = null;
        if (!present)
            return complete ? false : null;
        if (!owned)
            return null;
        ground = new(null, null, null, null, null, null, null) { Path = path };
        return true;
    }

    internal static bool MatchArenaEntrance(string areaId, string? caption) =>
        areaId == "MapWorldsJungleValley" && caption == "The Loom Chamber";

    /// <summary>Returns client-relative pixel bounds. A visible label is not proof of allocation rights.</summary>
    public static LabelFact? ReadLabel(Entity entity)
    {
        var ui = Core.States.InGameStateObject.GameUi;
        if (!entity.IsValid || entity.Address == 0 || ui.Address == 0 ||
            !ui.TryGetItemLabel(entity.Address, out var label) || label.Address == 0 ||
            !Core.Process.Handle.TryReadMemory(label.Address, out UiElementBaseOffset data) ||
            data.Self != label.Address)
            return null;

        var pos = label.Postion;
        var size = label.Size;
        if (!float.IsFinite(pos.X) || !float.IsFinite(pos.Y) || !float.IsFinite(size.X) ||
            !float.IsFinite(size.Y) || size.X <= 0 || size.Y <= 0)
            return null;
        var result = new LabelFact(pos.X, pos.Y, size.X, size.Y, label.IsVisible, null);
        // Keep a named local entrance distinct from a portal's world area ID.
        // Never expose arbitrary ground text (it may contain a character name).
        if (result.Visible && entity.Path == "Metadata/MiscellaneousObjects/AreaTransition" &&
            entity.TryGetComponentAddress("AreaTransition", out _) && !entity.HasComponent("Portal") &&
            TryNode(label.Address, data.ParentPtr, true, out var node) && node.Visible &&
            node.Children.TotalElements(8) == 0 &&
            MatchArenaEntrance(Core.States.InGameStateObject.CurrentWorldInstance.AreaDetails.Id, ReadLabelText(node)) &&
            TryNode(label.Address, data.ParentPtr, true, out var check) && check.Visible &&
            check.Children.TotalElements(8) == 0 && ReadLabelText(check) == "The Loom Chamber")
            result = result with { ArenaEntrance = true };
        return result;
    }
}
