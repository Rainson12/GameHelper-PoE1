namespace GameHelper.Ui
{
    using System;
    using System.Collections.Concurrent;
    using System.IO;
    using System.Linq;
    using System.Numerics;
    using System.Runtime.CompilerServices;
    using GameHelper.RemoteEnums;
    using GameHelper.RemoteEnums.Entity;
    using GameHelper.RemoteObjects;
    using GameHelper.RemoteObjects.Components;
    using GameHelper.RemoteObjects.States.InGameStateObjects;
    using GameHelper.Utils;
    using GameOffsets.Objects.States.InGameState;
    using ImGuiNET;

    internal static partial class ModelDebug
    {
        // Per-object controls belong to the desktop and must not keep old areas alive.
        private static readonly ConditionalWeakTable<AreaInstance, EntityFilters> Filters = new();
        private static readonly ConditionalWeakTable<LoadedFiles, PreloadView> PreloadViews = new();
        private static readonly ConditionalWeakTable<ServerData, InventoryView> InventoryViews = new();

        private sealed class EntityFilters
        {
            public string EntityIdFilter = string.Empty;
            public string EntityPathFilter = string.Empty;
            public Rarity EntityRarityFilter;
            public byte FilterBy;
        }

        private sealed class PreloadView
        {
            public long Revision = -1;
            public bool AreaAlreadyDone;
            public string Filename = string.Empty;
            public string SearchText = string.Empty;
            public string[] SearchTextSplit = Array.Empty<string>();
        }

        private sealed class InventoryView
        {
            public IntPtr ServerAddress;
            public InventoryName Selection = InventoryName.NoInvSelected;
            public readonly Inventory Inventory = new(IntPtr.Zero, "CurrentlySelected");

            public void Clear()
            {
                this.Selection = InventoryName.NoInvSelected;
                this.Inventory.Address = IntPtr.Zero;
            }
        }

        private static void Draw(AreaInstance model)
        {
            Draw((RemoteObjectBase)model);
            if (ImGui.TreeNode("Environment Info"))
            {
                ImGuiHelper.IntPtrToImGui("Address", model.EnvironmentAddress);
                if (ImGui.TreeNode($"All Environments ({model.Environments.Count})###AllEnvironments"))
                {
                    for (var i = 0; i < model.Environments.Count; i++)
                    {
                        if (ImGui.Selectable($"{model.Environments[i]}"))
                        {
                            ImGui.SetClipboardText($"{model.Environments[i]}");
                        }
                    }

                    ImGui.TreePop();
                }

                foreach (var eCache in model.EntityCaches)
                {
                    eCache.ToImGui();
                }

                ImGui.TreePop();
            }

            ImGui.Text($"Area Hash: {model.AreaHash}");
            ImGui.Text($"Monster Level: {model.CurrentAreaLevel}");
            ImGui.Text($"Area stats: {model.AreaStats.Count}");
            if (ImGui.TreeNode("Terrain Metadata"))
            {
                ImGui.Text($"Total Tiles: {model.TerrainMetadata.TotalTiles}");
                ImGui.Text($"Tiles Data Pointer: {model.TerrainMetadata.TileDetailsPtr}");
                ImGui.Text($"Tiles Height Multiplier: {model.TerrainMetadata.TileHeightMultiplier}");
                ImGui.Text($"Grid Walkable Data: {model.TerrainMetadata.GridWalkableData}");
                ImGui.Text($"Grid Landscape Data: {model.TerrainMetadata.GridLandscapeData}");
                ImGui.Text($"Data Bytes Per Row (for Walkable/Landscape Data): {model.TerrainMetadata.BytesPerRow}");
                ImGui.TreePop();
            }

            if (model.Player.TryGetComponent<Render>(out var pPos))
            {
                var y = (int)pPos.GridPosition.Y;
                var x = (int)pPos.GridPosition.X;
                if ((uint)y < model.GridHeightData.Length)
                {
                    if ((uint)x < model.GridHeightData[y].Length)
                    {
                        ImGui.Text($"Player Pos (y:{y / TileStructure.TileToGridConversion}, x:{x / TileStructure.TileToGridConversion}) to Terrain Height: " +
                                   $"{model.GridHeightData[y][x]}");
                    }
                }
            }

            ImGui.Text($"Total Entity Removed Per Area: {model.TotalEntityRemoved}");
            ImGui.Text($"Entities in network bubble: {model.NetworkBubbleEntityCount}");
            EntitiesWidget("Awake", model.AwakeEntities, Filters.GetOrCreateValue(model));
        }

        private static void EntitiesWidget(string label, ConcurrentDictionary<EntityNodeKey, Entity> data, EntityFilters state)
        {
            if (ImGui.TreeNode($"{label} Entities ({data.Count})###${label} Entities"))
            {
                if (ImGui.RadioButton("Filter by Id           ", state.FilterBy == 0))
                {
                    state.FilterBy = 0;
                }

                ImGui.SameLine();
                if (ImGui.RadioButton("Filter by Path           ", state.FilterBy == 1))
                {
                    state.FilterBy = 1;
                }

                ImGui.SameLine();
                if (ImGui.RadioButton("Filter by Rarity", state.FilterBy == 2))
                {
                    state.FilterBy = 2;
                }

                switch (state.FilterBy)
                {
                    case 0:
                        ImGui.InputText("Entity Id Filter", ref state.EntityIdFilter, 10, ImGuiInputTextFlags.CharsDecimal);
                        break;
                    case 1:
                        ImGui.InputText("Entity Path Filter", ref state.EntityPathFilter, 100);
                        break;
                    case 2:
                        ImGuiHelper.EnumComboBox("Entity Rarity Filter", ref state.EntityRarityFilter);
                        break;
                    default:
                        break;
                }

                foreach (var entity in data)
                {
                    switch (state.FilterBy)
                    {
                        case 0:
                            if (!(string.IsNullOrEmpty(state.EntityIdFilter) ||
                                $"{entity.Key.id}".Contains(state.EntityIdFilter)))
                            {
                                continue;
                            }

                            break;
                        case 1:
                            if (!(string.IsNullOrEmpty(state.EntityPathFilter) ||
                                entity.Value.Path.ToLower().Contains(state.EntityPathFilter.ToLower())))
                            {
                                continue;
                            }

                            break;
                        case 2:
                            if (!(entity.Value.TryGetComponent(out ObjectMagicProperties omp) &&
                                omp.Rarity == state.EntityRarityFilter))
                            {
                                continue;
                            }

                            break;
                        default:
                            break;
                    }

                    var isClicked = ImGui.TreeNode($"{entity.Value.Id} {entity.Value.Path}");
                    ImGui.SameLine();
                    if (ImGui.SmallButton($"dump##{entity.Key}"))
                    {
                        var filename = entity.Value.Path.Replace("/", "_") + ".txt";
                        var contentToWrite = "============Path============\n";
                        contentToWrite += entity.Value.Path + "\n";
                        contentToWrite += "============OMP Mods========\n";
                        if (entity.Value.TryGetComponent<ObjectMagicProperties>(out var omp))
                        {
                            foreach (var (name, _) in omp.Mods)
                            {
                                contentToWrite += name + "\n";
                            }

                            contentToWrite += "==========Mods Stats============\n";
                            foreach (var stat in omp.ModStats)
                            {
                                contentToWrite += $"{stat.Key}: {stat.Value}\n";
                            }
                        }

                        contentToWrite += "============BUFF===========\n";
                        if (entity.Value.TryGetComponent<Buffs>(out var buf))
                        {
                            foreach (var se in buf.StatusEffects)
                            {
                                contentToWrite += se.Key + "\n";
                            }
                        }

                        contentToWrite += "=========Component List====\n";
                        foreach (var compName in entity.Value.GetComponentNames())
                        {
                            contentToWrite += compName + "\n";
                        }

                        contentToWrite += "==========Stats Component============\n";
                        if (entity.Value.TryGetComponent<Stats>(out var stats))
                        {
                            foreach (var stat in stats.AllStats)
                            {
                                contentToWrite += $"{stat.Key}: {stat.Value}\n";
                            }
                        }

                        contentToWrite += "===========================\n";
                        Directory.CreateDirectory("entity_dumps");
                        File.AppendAllText(Path.Join("entity_dumps", filename), contentToWrite);
                    }

                    ImGuiHelper.ToolTip("Dump entity mods and buffs to file (if they exists).");
                    if (isClicked)
                    {
                        entity.Value.ToImGui();
                        ImGui.TreePop();
                    }

                    if (entity.Value.IsValid &&
                        entity.Value.TryGetComponent<Render>(out var eRender))
                    {
                        switch (state.FilterBy)
                        {
                            case 0:
                                ImGuiHelper.DrawText(eRender.WorldPosition, $"ID: {entity.Key.id}");
                                break;
                            case 1:
                                ImGuiHelper.DrawText(eRender.WorldPosition, $"Path: {entity.Value.Path}");
                                break;
                            default:
                                break;
                        }
                    }
                }

                ImGui.TreePop();
            }
        }

        private static void Draw(Entity model)
        {
            Draw((RemoteObjectBase)model);
            ImGui.Text($"Path: {model.Path}");
            ImGui.Text($"Id: {model.Id}");
            ImGui.Text($"Is Valid: {model.IsValid}");
            ImGui.Text($"Nearby Zone: {model.Zones}");
            ImGui.Text($"Entity Type: {model.EntityType}");
            ImGui.Text($"Entity SubType: {model.EntitySubtype}");
            if (model.EntitySubtype == EntitySubtypes.POIMonster)
            {
                ImGui.Text($"Entity Old SubType: {model.OriginalSubtype}");
            }

            ImGui.Text($"Entity Custom Group: {model.EntityCustomGroup}");
            ImGui.Text($"Entity State: {model.EntityState}");
            if (ImGui.TreeNode("Components"))
            {
                foreach (var kv in model.ComponentAddresses)
                {
                    if (model.CachedComponents.TryGetValue(kv.Key, out var value))
                    {
                        if (ImGui.TreeNode($"{kv.Key}"))
                        {
                            value.ToImGui();
                            ImGui.TreePop();
                        }
                    }
                    else
                    {
                        var componentType = typeof(NPC).Assembly.GetType($"{typeof(NPC).Namespace}.{kv.Key}");
                        if (componentType != null && typeof(ComponentBase).IsAssignableFrom(componentType) &&
                            !componentType.IsAbstract && componentType.GetConstructor([typeof(IntPtr)]) != null)
                        {
                            if (ImGui.SmallButton($"Load##{kv.Key}"))
                            {
                                model.LoadComponent(componentType);
                            }

                            ImGui.SameLine();
                        }

                        ImGuiHelper.IntPtrToImGui(kv.Key, kv.Value);
                    }
                }

                ImGui.TreePop();
            }
        }

        private static void Draw(ImportantUiElements model)
        {
            model.RootCache.ToImGui();
            model.PassiveSkillTreeCache.ToImGui();
            Draw((RemoteObjectBase)model);
            ImGui.Text($"Passive Skill Tree Panel Visible: {model.PassiveTreeVisible}");
            ImGui.Text($"Total Skill Tree Nodes: {model.SkillTreeNodesUiElements.Count}");
            if (ImGui.TreeNode("Skill Tree Nodes"))
            {
                for (var i = 0; i < model.SkillTreeNodesUiElements.Count; i++)
                {
                    var skillId = model.SkillTreeNodesUiElements[i].SkillGraphId;
                    ImGuiHelper.DisplayTextAndCopyOnClick($"index: {i}, skillId: {skillId}", $"{skillId}");
                    ImGui.GetForegroundDrawList().AddText(model.SkillTreeNodesUiElements[i].Postion, 0xFF0000FF, $"{i}");
                }

                ImGui.TreePop();
            }
        }

        private static void Draw(Inventory model)
        {
            Draw((RemoteObjectBase)model);
            ImGui.Text($"Total Boxes: {model.TotalBoxes}");
            ImGui.Text($"Server Request Counter: {model.ServerRequestCounter}");
            if (ImGui.TreeNode("Inventory Slots"))
            {
                for (var y = 0; y < model.TotalBoxes.Y; y++)
                {
                    var data = string.Empty;
                    for (var x = 0; x < model.TotalBoxes.X; x++)
                    {
                        if (model[y, x].Address != IntPtr.Zero)
                        {
                            data += " 1";
                        }
                        else
                        {
                            data += " 0";
                        }
                    }

                    ImGui.Text(data);
                }

                ImGui.TreePop();
            }

            if (ImGui.TreeNode("Items"))
            {
                foreach (var item in model.Items)
                {
                    if (ImGui.TreeNode($"{item.Value.Path}##{item.Value.Address.ToInt64()}"))
                    {
                        item.Value.ToImGui();
                        ImGui.TreePop();
                    }
                }

                ImGui.TreePop();
            }
        }

        private static void Draw(LoadedFiles model)
        {
            var state = PreloadViews.GetOrCreateValue(model);
            if (state.Revision != model.Revision)
            {
                state.Revision = model.Revision;
                state.AreaAlreadyDone = false;
                state.Filename = model.AreaHash.Length == 0 ? string.Empty : $"{model.AreaName}_{model.AreaHash}.txt";
            }

            Draw((RemoteObjectBase)model);
            ImGui.Text($"Total Loaded Files in current area: {model.PathNames.Count}");
            ImGui.TextWrapped("NOTE: The Overlay caches the preloads when you enter a new map. " +
                              "This cache is only cleared & updated when you enter a new Map. Going to town or " +
                              "hideout isn't considered a new Map. So basically you can find important preloads " +
                              "even after you have completed the whole map/gone to town/hideouts and " +
                              "entered the same Map again.");

            ImGui.Text("File Name: ");
            ImGui.SameLine();
            ImGui.InputText("##filename", ref state.Filename, 100);
            ImGui.SameLine();
            if (!state.AreaAlreadyDone)
            {
                if (ImGui.Button("Save"))
                {
                    var dir_name = "preload_dumps";
                    Directory.CreateDirectory(dir_name);
                    var dataToWrite = model.PathNames.Keys.ToList();
                    dataToWrite.Sort();
                    File.WriteAllText(
                        Path.Join(dir_name, state.Filename),
                        string.Join("\n", dataToWrite));
                    state.AreaAlreadyDone = true;
                }
            }
            else
            {
                ImGuiHelper.DrawDisabledButton("Save");
            }

            ImGui.Text("Search:    ");
            ImGui.SameLine();
            if (ImGui.InputText("##LoadedFiles", ref state.SearchText, 50))
            {
                state.SearchTextSplit = state.SearchText.ToLower().Split(",", StringSplitOptions.RemoveEmptyEntries);
            }

            ImGui.Text("NOTE: Search is Case-Insensitive. Use commas (,) to narrow down the resulting files.");
            if (!string.IsNullOrEmpty(state.SearchText))
            {
                if (ImGui.BeginChild("Result##loadedfiles", Vector2.Zero, ImGuiChildFlags.Borders))
                {
                    ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0, 0, 0, 0));
                    foreach (var kv in model.PathNames)
                    {
                        var containsAll = true;
                        for (var i = 0; i < state.SearchTextSplit.Length; i++)
                        {
                            if (!kv.Key.ToLower().Contains(state.SearchTextSplit[i]))
                            {
                                containsAll = false;
                            }
                        }

                        if (containsAll)
                        {
                            if (ImGui.SmallButton($"AreaId: {kv.Value} Path: {kv.Key}"))
                            {
                                ImGui.SetClipboardText(kv.Key);
                            }
                        }
                    }

                    ImGui.PopStyleColor();
                }

                ImGui.EndChild();
            }
        }

        private static void Draw(ServerData model)
        {
            var state = InventoryViews.GetOrCreateValue(model);
            if (state.ServerAddress != model.Address || !model.PlayerInventories.ContainsKey(state.Selection))
            {
                state.ServerAddress = model.Address;
                state.Clear();
            }

            ImGuiHelper.IntPtrToImGui("Address", model.Address);
            if (ImGui.TreeNode("FlaskInventory"))
            {
                model.FlaskInventory.ToImGui();
                ImGui.TreePop();
            }

            ImGuiHelper.IEnumerableComboBox("###Inventory Selector", model.PlayerInventories.Keys, ref state.Selection);
            ImGui.SameLine();
            if (ImGui.Button("Clear Selected"))
                state.Clear();

            if (state.Selection != InventoryName.NoInvSelected &&
                model.PlayerInventories.TryGetValue(state.Selection, out var address) &&
                ImGui.TreeNode("Currently Selected Inventory"))
            {
                // Inventory refresh is synchronous in the shared reader. Never attach a second scheduler.
                state.Inventory.Address = address;
                state.Inventory.ToImGui();
                ImGui.TreePop();
            }
        }
    }
}
