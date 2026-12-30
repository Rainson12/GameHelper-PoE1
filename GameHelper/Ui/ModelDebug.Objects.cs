namespace GameHelper.Ui
{
    using System;
    using GameHelper.Cache;
    using GameHelper.RemoteObjects;
    using GameHelper.RemoteObjects.FilesStructures;
    using GameHelper.RemoteObjects.States;
    using GameHelper.RemoteObjects.States.InGameStateObjects;
    using GameHelper.Utils;
    using ImGuiNET;

    internal static partial class ModelDebug
    {
        private static void Draw(AreaChangeCounter model)
        {
            Draw((RemoteObjectBase)model);
            ImGui.Text($"Area Change Counter: {model.Value}");
        }

        private static void Draw(AreaLoadingState model)
        {
            Draw((RemoteObjectBase)model);
            ImGui.Text($"Current Area Name: {model.CurrentAreaName}");
            ImGui.Text($"Is Loading Screen: {model.IsLoading}");
            ImGui.Text($"Total Loading Time(ms): {model.TotalLoadingTimeMs}");
        }

        internal static void ToImGui(this DisappearingEntity model)
        {
            if (ImGui.TreeNode(model.Name))
            {
                ImGui.Text($"Is Activated: {model.IsActivated}");
                ImGui.Text($"Total Entities: {model.CachedCount}");
                ImGui.TreePop();
            }
        }

        private static void Draw(GameStates model)
        {
            Draw((RemoteObjectBase)model);
            if (ImGui.TreeNode("All States Info"))
            {
                foreach (var state in model.AllStates)
                {
                    ImGuiHelper.IntPtrToImGui($"{state.Value}", state.Key);
                }

                ImGui.TreePop();
            }

            ImGui.Text($"Current State: {model.GameCurrentState}");
        }

        private static void Draw(GameWindowCull model)
        {
            Draw((RemoteObjectBase)model);
            ImGui.Text($"Game Window Cull Size: {model.Value}");
        }

        private static void Draw(GameWindowScale model)
        {
            Draw((RemoteObjectBase)model);
            ImGui.Text($"Index 1: width, height {model.GetScaleValue(1, 1)} ratio");
            ImGui.Text($"Index 2: width, height {model.GetScaleValue(2, 1)} ratio");
            ImGui.Text($"Index 3: width, height {model.GetScaleValue(3, 1)} ratio");
        }

        internal static void ToImGui<T>(this GgpkAddresses<T> model)
        {
            ImGui.Text($"Total Size: {model.Entries.Count}");
            if (ImGui.TreeNode("GGPK Addresses"))
            {
                foreach(var (key, value) in model.Entries)
                {
                    var addr = $"0x{key.ToInt64():X}";
                    ImGuiHelper.DisplayTextAndCopyOnClick($"{addr} - {value}", addr);
                }

                ImGui.TreePop();
            }
        }

        private static void Draw(InGameState model)
        {
            Draw((RemoteObjectBase)model);
            ImGuiHelper.IntPtrToImGui("UiRoot", model.UiRootAddress);
        }

        private static void Draw(TerrainHeightHelper model)
        {
            Draw((RemoteObjectBase)model);
            ImGui.Text(string.Join(' ', model.Values));
        }

        internal static void ToImGui(this UiElementParents model)
        {
            ImGui.Text($"Total Size: {model.Entries.Count}");
            if (ImGui.TreeNode("Parent UiElements"))
            {
                foreach (var (key, value) in model.Entries)
                {
                    if (ImGui.TreeNode($"0x{key.ToInt64():X}"))
                    {
                        value.ToImGui();
                        ImGui.TreePop();
                    }
                }

                ImGui.TreePop();
            }
        }

        private static void Draw(WorldAreaDat model)
        {
            Draw((RemoteObjectBase)model);
            ImGui.Text($"Id: {model.Id}");
            ImGui.Text($"Name: {model.Name}");
            ImGui.Text($"Is Town: {model.IsTown}");
            ImGui.Text($"Is Hideout: {model.IsHideout}");
            ImGui.Text($"Is BattleRoyale: {model.IsBattleRoyale}");
            ImGui.Text($"Has Waypoint: {model.HasWaypoint}");
        }

        private static void Draw(WorldData model)
        {
            Draw((RemoteObjectBase)model);
            if (ImGui.TreeNode("WindowToScreenMatrix"))
            {
                var d = model.Projection;
                ImGui.Text($"{d.M11:0.00}\t{d.M12:0.00}\t{d.M13:0.00}\t{d.M14:0.00}");
                ImGui.Text($"{d.M21:0.00}\t{d.M22:0.00}\t{d.M23:0.00}\t{d.M24:0.00}");
                ImGui.Text($"{d.M31:0.00}\t{d.M32:0.00}\t{d.M33:0.00}\t{d.M34:0.00}");
                ImGui.Text($"{d.M41:0.00}\t{d.M42:0.00}\t{d.M43:0.00}\t{d.M44:0.00}");
                ImGui.TreePop();
            }
        }
    }
}
