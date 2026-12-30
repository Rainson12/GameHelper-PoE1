#nullable enable
using GameHelper.RemoteObjects.States.InGameStateObjects;
using GameOffsets.Natives;
using GameOffsets.Objects.States;
using GameOffsets.Objects.States.InGameState;
using GameOffsets.Objects.UiElement;
using LabelHeader = GameHelper.RemoteObjects.States.InGameStateObjects.ImportantUiElements.LabelListHeader;

namespace GameHelper.Detections;

public static partial class GameDetections
{
    // Private to this observation. No pointers leave the reader.
    internal readonly record struct LabelSample(LabelHeader List, nint Label, nint Owner, nint Element,
        nint Parent, nint Details, uint Id);

    private static LabelSample? ReadLabelSample()
    {
        var current = ReadRawLabelSample();
        // An update can briefly clear the hovered UI element while the same
        // owned label pair remains. Re-read all fields once in this call. Never
        // bridge a frame, substitute the pair alone or retry a conflicting owner.
        return current is { Element:0 } empty ? ConfirmLabelRetry(empty,ReadRawLabelSample()) : current;
    }

    internal static LabelSample? ConfirmLabelRetry(LabelSample empty, LabelSample? fresh)
    {
        if (empty.Element != 0 || empty.Label <= 0 || empty.Owner <= 0 ||
            fresh != (empty with { Element=empty.Label })) return null;
        return fresh;
    }

    private static LabelSample? ReadRawLabelSample()
    {
        var game = Core.States.InGameStateObject;
        var ui = game.GameUi;
        var area = game.CurrentAreaInstance;
        var reader = Core.Process.Handle;
        // Only the standard PoE1 layout has been observed. The pair alone can remain
        // selected over the world model several pixels above the UI label.
        if (Core.GHSettings.IsTaiwanClient || !area.EntitySnapshotComplete || game.Address <= 0 ||
            !reader.TryReadMemory(game.Address, out InGameStateOffset state) ||
            state.AreaInstanceData != area.Address || state.IngameUi != ui.Address ||
            state.HoveredElement < 0 || !reader.TryReadMemory(ui.Address, out ItemLabelsUiOffsets fields) ||
            fields.LabelRoot <= 0 || !reader.TryReadMemory(fields.LabelRoot, out ItemLabelRootOffsets root) ||
            root.Hover.Label <= 0 || root.Hover.Entity <= 0 ||
            state.HoveredElement != 0 && root.Hover.Label != state.HoveredElement ||
            root.Labels.Head <= 0 || root.Labels.Size is <= 0 or > 20_000 ||
            !reader.TryReadMemory(root.Labels.Head, out StdListNode head))
            return null;

        var header = new LabelHeader(fields.LabelRoot, root.Labels.Head, root.Labels.Size, head.Next, head.Previous);
        var pair = root.Hover;
        if (!ui.MatchesItemLabel(header, pair.Entity, pair.Label) ||
            !reader.TryReadMemory(pair.Label, out UiElementBaseOffset row) || row.Self != pair.Label ||
            !UiElementBaseFuncs.IsVisibleChecker(row.Flags) ||
            !reader.TryReadMemory(pair.Entity, out EntityOffsets entity) || !EntityHelper.IsValidEntity(entity.IsValid))
            return null;
        return new(header, pair.Label, pair.Entity, state.HoveredElement, row.ParentPtr,
            entity.ItemBase.EntityDetailsPtr, entity.Id);
    }

    private static LabelHoverFact? ReadLabelHover()
    {
        if (ReadLabelSample() is not { } first) return null;
        var area = Core.States.InGameStateObject.CurrentAreaInstance;
        Entity? matched = null;
        int valid = 0;
        foreach (var (key, entity) in area.AwakeEntities)
        {
            if (!entity.IsValid) continue;
            valid++;
            if (entity.Id != first.Id && key.id != first.Id && entity.Address != first.Owner) continue;
            if (matched != null || entity.Id != first.Id || key.id != first.Id || entity.Address != first.Owner)
                return null;
            matched = entity;
        }
        if (matched == null || valid != area.ExpectedEntityCount || ReadLabel(matched) is not { Visible:true } label)
            return null;
        return VerifyLabelHover(first, ReadLabelSample(), matched.Address, matched.Id, label);
    }

    internal static LabelHoverFact? VerifyLabelHover(LabelSample first, LabelSample? last,
        nint owner, uint id, LabelFact label)
    {
        if (first != last || id is 0 or uint.MaxValue || first.Id != id || owner <= 0 || first.Owner != owner ||
            first.Label <= 0 || first.Label == owner || first.Element != first.Label || first.Parent <= 0 ||
            first.Details <= 0 || !label.Visible || !(label.Width > 0 && label.Height > 0) ||
            !float.IsFinite(label.X + label.Width) || !float.IsFinite(label.Y + label.Height))
            return null;
        return new(id, label);
    }
}
