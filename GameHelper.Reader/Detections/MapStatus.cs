#nullable enable
using System;
using GameOffsets.Natives;
using GameOffsets.Objects.States.InGameState;

namespace GameHelper.Detections;

public static partial class GameDetections
{
    // Only the English keyboard map status panel has a verified positive sample.
    // The title and completion label must be visible together in the current area.
    private static bool? ReadMapCompletion()
    {
        var game = Core.States.InGameStateObject;
        var area = game.CurrentWorldInstance.AreaDetails;
        var ui = game.GameUi;
        var reader = Core.Process.Handle;
        if (Core.GHSettings.EnableControllerMode || area.IsTown || area.IsHideout ||
            !area.Id.StartsWith("MapWorlds", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(area.Name) ||
            !reader.TryReadMemory(ui.Address, out ImportantUiElementsOffsets fields) ||
            !TryNode(fields.MapParentPtr, 0, true, out var panel) || !panel.Visible)
            return null;

        var map = Children(panel);
        if (map.Length != 4 || panel.Children.TotalElements(8) != map.Length ||
            map[0].Address != ui.LargeMap.Address || map[1].Address != ui.MiniMap.Address || !map[2].Visible)
            return null;
        var groups = Children(map[2]);
        if (groups.Length != 4 || map[2].Children.TotalElements(8) != groups.Length || !groups[0].Visible)
            return null;
        var rows = Children(groups[0]);
        if (rows.Length is < 2 or > 16 || groups[0].Children.TotalElements(8) != rows.Length)
            return null;

        var title = ReadLabelText(rows[0]);
        var last = ReadLabelText(rows[^1]);
        if (title == null || last == null) return null;
        // A live UI can replace its children between reads. Require the same two
        // endpoints after the copy. ReaderSession separately rechecks area identity.
        if (!TryNode(groups[0].Address, map[2].Address, true, out var current) || !current.Visible)
            return null;
        var check = Children(current);
        if (check.Length != rows.Length || current.Children.TotalElements(8) != check.Length ||
            check[0].Address != rows[0].Address || check[^1].Address != rows[^1].Address)
            return null;
        return MatchMapStatus(area.Name, title, last, check[0].Visible && check[^1].Visible);
    }

    internal static bool? MatchMapStatus(string area, string? title, string? last, bool visible) =>
        visible && !string.IsNullOrWhiteSpace(area) && title == area && last == "Map Complete" ? true : null;

    private static string? ReadLabelText(UiNode node)
    {
        if (!node.Visible) return null;
        // PoE1 text, verified on the map status panel and a Jungle Valley passage label.
        // Never export arbitrary label text into snapshots or recordings.
        var reader = Core.Process.Handle;
        if (!reader.TryReadMemory(node.Address + 0x360, out StdWString header) ||
            header.PAD_14 != 0 || header.PAD_1C != 0 || header.Length is <= 0 or > 128 ||
            header.Capacity < header.Length || header.Capacity is < 7 or 8 or > 512 ||
            header.Capacity > 8 && (header.Buffer <= 0 || (header.Buffer & 1) != 0))
            return null;
        var value = reader.ReadStdWString(header);
        return value.Length == header.Length ? value : null;
    }
}
