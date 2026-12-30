namespace GameHelper.Ui
{
    using System;
    using GameHelper.RemoteObjects;
    using GameHelper.RemoteObjects.Components;
    using GameHelper.RemoteObjects.FilesStructures;
    using GameHelper.RemoteObjects.States;
    using GameHelper.RemoteObjects.States.InGameStateObjects;
    using GameHelper.RemoteObjects.UiElement;
    using GameHelper.Utils;
    using ImGuiNET;

    /// <summary>Desktop presentation of models owned by the shared reader.</summary>
    internal static partial class ModelDebug
    {
        internal static void DrawCore(Type facade)
        {
            foreach (var property in RemoteObjectPropertyDetail.Enumerate(facade, null))
            {
                if (ImGui.CollapsingHeader(property.Name))
                    property.Value.ToImGui();
            }
        }

        // Dispatch in descending inheritance depth. Each renderer can include its base
        // details by calling the corresponding Draw overload without re-entering this switch.
        internal static void ToImGui(this RemoteObjectBase model)
        {
            switch (model)
            {
                case LargeMapUiElement value: Draw(value); break;
                case Actor value: Draw(value); break;
                case Animated value: Draw(value); break;
                case AuguryCardUiElement value: Draw(value); break;
                case Buffs value: Draw(value); break;
                case Charges value: Draw(value); break;
                case ChatParentUiElement value: Draw(value); break;
                case Chest value: Draw(value); break;
                case Life value: Draw(value); break;
                case MapUiElement value: Draw(value); break;
                case Mods value: Draw(value); break;
                case ObjectMagicProperties value: Draw(value); break;
                case Player value: Draw(value); break;
                case Positioned value: Draw(value); break;
                case Render value: Draw(value); break;
                case Shrine value: Draw(value); break;
                case SkillTreeNodeUiElement value: Draw(value); break;
                case Stats value: Draw(value); break;
                case Targetable value: Draw(value); break;
                case Transitionable value: Draw(value); break;
                case TriggerableBlockage value: Draw(value); break;
                case WorldItem value: Draw(value); break;
                case AreaChangeCounter value: Draw(value); break;
                case AreaInstance value: Draw(value); break;
                case AreaLoadingState value: Draw(value); break;
                case ComponentBase value: Draw(value); break;
                case Entity value: Draw(value); break;
                case GameStates value: Draw(value); break;
                case GameWindowCull value: Draw(value); break;
                case GameWindowScale value: Draw(value); break;
                case ImportantUiElements value: Draw(value); break;
                case InGameState value: Draw(value); break;
                case Inventory value: Draw(value); break;
                case LoadedFiles value: Draw(value); break;
                case ServerData value: Draw(value); break;
                case TerrainHeightHelper value: Draw(value); break;
                case UiElementBase value: Draw(value); break;
                case WorldAreaDat value: Draw(value); break;
                case WorldData value: Draw(value); break;
                default: Draw(model); break;
            }
        }

        private static void Draw(RemoteObjectBase model)
        {
            ImGuiHelper.IntPtrToImGui("Address", model.Address);
            foreach (var property in RemoteObjectPropertyDetail.Enumerate(model.GetType(), model))
            {
                if (ImGui.TreeNode(property.Name))
                {
                    property.Value.ToImGui();
                    ImGui.TreePop();
                }
            }
        }
    }
}
