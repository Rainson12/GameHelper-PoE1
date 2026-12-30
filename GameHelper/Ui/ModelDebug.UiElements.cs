namespace GameHelper.Ui
{
    using System;
    using System.Runtime.CompilerServices;
    using GameHelper.RemoteObjects;
    using GameHelper.RemoteObjects.UiElement;
    using GameHelper.Utils;
    using ImGuiNET;

    internal static partial class ModelDebug
    {
        private static readonly ConditionalWeakTable<UiElementBase, ElementView> ElementViews = new();

        private sealed class ElementView
        {
            public IntPtr Address;
            public bool Show;
        }

        private static void Draw(AuguryCardUiElement model)
        {
            Draw((UiElementBase)model);
            ImGui.Text($"Fate: {model.CardName} ({model.CardId}), Tier {model.Tier}");
            foreach (var reward in model.Rewards)
            {
                ImGui.Text($"  {reward.Id} (set {reward.ComboSize}): {reward.Description}");
            }
        }

        private static void Draw(ChatParentUiElement model)
        {
            Draw((UiElementBase)model);
            ImGui.Text($"IsChatActive: {model.IsChatActive} ({model.BackgroundColor.W * 255})");
        }

        private static void Draw(LargeMapUiElement model)
        {
            Draw((MapUiElement)model);
            ImGui.Text($"Center (without shift/default-shift) {model.Center}");
        }

        private static void Draw(MapUiElement model)
        {
            Draw((UiElementBase)model);
            ImGui.Text($"Shift {model.Shift}");
            ImGui.Text($"Default Shift {model.DefaultShift}");
            ImGui.Text($"Zoom {model.Zoom}");
        }

        private static void Draw(SkillTreeNodeUiElement model)
        {
            Draw((UiElementBase)model);
            ImGui.Text($"SkillGraphId = {model.SkillGraphId}");
        }

        private static void Draw(UiElementBase model)
        {
            var state = ElementViews.GetOrCreateValue(model);
            if (state.Address != model.Address)
            {
                state.Address = model.Address;
                state.Show = false;
            }

            ImGui.Checkbox("Show", ref state.Show);
            ImGui.SameLine();
            if (ImGui.Button("Explore"))
            {
                GameUiExplorer.AddUiElement(model);
            }

            Draw((RemoteObjectBase)model);
            if (state.Show)
            {
                ImGuiHelper.DrawRect(model.Postion, model.Size, 255, 255, 0);
            }

            ImGui.Text($"Position  {model.Postion}");
            ImGui.Text($"Size  {model.Size}");
            ImGui.Text($"Unscaled Size {model.UnscaledSize}");
            ImGui.Text($"IsVisible  {model.IsVisible}");
            ImGui.Text($"Total Childrens  {model.TotalChildrens}");
            ImGui.Text($"Parent  {model.ParentAddress.ToInt64():X}");
            ImGui.Text($"Position Modifier {model.PositionModifier}");
            ImGui.Text($"Scale Index {model.ScaleIndex}");
            ImGui.Text($"Local Scale Multiplier {model.LocalScaleMultiplier}");
            ImGui.Text($"Flags: {model.Flags:X}");
            ImGui.Text("Background Color");
            ImGui.SameLine();
            ImGui.ColorButton("##UiElementBackgroundColor", model.BackgroundColor);
        }
    }
}
