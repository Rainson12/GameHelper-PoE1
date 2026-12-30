#nullable enable
using GameHelper.RemoteObjects.States.InGameStateObjects;
using GameOffsets.Objects.UiElement;

namespace GameHelper.Detections;

public static partial class GameDetections
{
    /// <summary>
    /// Compare a known area name to a visible, owner-checked portal label. Never
    /// return the raw text, which could contain another player's character name.
    /// This does not establish hover, portal ownership or arrival.
    /// </summary>
    public static bool HasPortalCaption(Entity entity, LabelFact expectedLabel, string expectedName)
    {
        if (expectedLabel is not { Visible:true } || string.IsNullOrWhiteSpace(expectedName) ||
            entity.Path != "Metadata/MiscellaneousObjects/MultiplexPortal" || entity.HasComponent("AreaTransition") ||
            !entity.TryGetComponentAddress("Portal",out var portal)) return false;

        var ui = Core.States.InGameStateObject.GameUi;
        if (!ui.ItemLabelListComplete || !ui.TryGetItemLabel(entity.Address,out var label) ||
            label.Address <= 0 || !Core.Process.Handle.TryReadMemory(label.Address,out UiElementBaseOffset row) ||
            row.Self != label.Address || row.ParentPtr <= 0) return false;

        bool Matches() =>
            TryNode(label.Address,row.ParentPtr,true,out var node) && node.Visible &&
            node.Children.TotalElements(8) == 0 && ReadLabelText(node) == expectedName;

        return Matches() && ReadLabel(entity) == expectedLabel &&
            entity.TryGetComponentAddress("Portal",out var fresh) && fresh == portal &&
            ui.TryGetItemLabel(entity.Address,out var check) && check.Address == label.Address && Matches();
    }
}
