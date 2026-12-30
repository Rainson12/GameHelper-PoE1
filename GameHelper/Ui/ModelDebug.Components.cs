namespace GameHelper.Ui
{
    using System;
    using System.Collections.Generic;
    using GameHelper.RemoteEnums;
    using GameHelper.RemoteObjects;
    using GameHelper.RemoteObjects.Components;
    using GameHelper.Utils;
    using GameOffsets.Objects.Components;
    using ImGuiNET;

    internal static partial class ModelDebug
    {
        private static void Draw(Actor model)
        {
            Draw((ComponentBase)model);
            ImGui.Text($"AnimationId: {(int)model.Animation}, Animation: {model.Animation}");
            if (ImGui.TreeNode("Vaal Souls"))
            {
                foreach(var (skillNamePtr, skillDetails) in model.VaalSouls)
                {
                    if (ImGui.TreeNode($"{skillNamePtr.ToInt64():X}"))
                    {
                        ImGui.Text($"Required Souls: {skillDetails.RequiredSouls}");
                        ImGui.Text($"Current Souls: {skillDetails.CurrentSouls}");
                        ImGui.TreePop();
                    }
                }

                ImGui.TreePop();
            }

            if (ImGui.TreeNode("Cooldowns"))
            {
                foreach(var (skillId, skillDetails) in model.Cooldowns)
                {
                    if (ImGui.TreeNode($"{skillId:X}"))
                    {
                        ImGui.Text($"Active Skill Id: {skillDetails.ActiveSkillsDatId}");
                        ImGuiHelper.IntPtrToImGui(
                            $"Cooldowns Vector (Length {skillDetails.TotalActiveCooldowns()})",
                            skillDetails.CooldownsList.First);
                        ImGui.Text($"Max Uses: {skillDetails.MaxUses}");
                        ImGui.Text($"Total Cooldown Time (ms): {skillDetails.TotalCooldownTimeInMs}");
                        ImGui.TreePop();
                    }
                }

                ImGui.TreePop();
            }

            if (ImGui.TreeNode("Active Skills"))
            {
                foreach (var (skillname, skilldetails) in model.ActiveSkills)
                {
                    if (ImGui.TreeNode($"{skillname}"))
                    {
                        ImGui.Text($"Use Stage: {skilldetails.UseStage}");
                        ImGui.Text($"Cast Type: {skilldetails.CastType}");
                        ImGui.Text($"Skill UnknownIdAndEquipmentInfo: {skilldetails.UnknownIdAndEquipmentInfo:X}");
                        MiscHelper.ActiveSkillGemDataParser(
                            skilldetails.UnknownIdAndEquipmentInfo,
                            out var iue,
                            out var iu,
                            out var si,
                            out var li,
                            out var inv,
                            out var uid);
                        ImGui.Text($"Can skill be on player item: {iue}");
                        ImGui.Text($"Not sure what this does (something related to vaal skill): {iu}");
                        ImGui.Text($"Skill Gem link Number: {li}");
                        ImGui.Text($"Skill Gem socket Number: {si}");
                        ImGui.Text($"Skill Gem Inventory Slot: {(InventoryName)inv}");
                        ImGui.Text($"Skill Gem Name Hash: {uid:X}");
                        ImGuiHelper.IntPtrToImGui("Granted Effects Per Level Ptr", skilldetails.GrantedEffectsPerLevelDatRow);
                        ImGuiHelper.IntPtrToImGui($"Active Skills Ptr", skilldetails.ActiveSkillsDatPtr);
                        ImGuiHelper.IntPtrToImGui("Granted Effect Stat Sets Per Level Ptr", skilldetails.GrantedEffectStatSetsPerLevelDatRow);
                        ImGui.Text($"Can be used with weapons: {skilldetails.CanBeUsedWithWeapon}");
                        ImGui.Text($"Can not be used: {skilldetails.CannotBeUsed}");
                        ImGui.Text($"Current Vaal Soul (-1 if not vaal skill): {skilldetails.CurrentVaalSouls}");
                        ImGui.Text($"Unknown0: {skilldetails.UnknownByte0}");
                        ImGui.Text($"Unknown1: {skilldetails.UnknownByte1}");
                        ImGui.Text($"Total Uses: {skilldetails.TotalUses}");
                        //ImGui.Text($"Cooldown Time (ms): {skilldetails.TotalCooldownTimeInMs}");
                        //ImGui.Text($"Souls per use: {skilldetails.SoulsPerUse}");
                        //ImGui.Text($"Total Vaal Uses: {skilldetails.TotalVaalUses}");
                        ImGui.TreePop();
                    }
                }

                ImGui.TreePop();
            }

            if (ImGui.TreeNode("Can use skills"))
            {
                foreach (var skill in model.IsSkillUsable)
                {
                    ImGui.Text($"Skill {skill} can be used.");
                }

                ImGui.TreePop();
            }

            if (ImGui.TreeNode("Deployed Objects"))
            {
                ImGui.Text("Please throw mines, totem, minons, traps, etc to populate the data over here.");
                for (var i = 0; i < model.DeployedEntities.Length; i++)
                {
                    if (model.DeployedEntities[i] > 0)
                    {
                        ImGui.Text($"Object Type: {i}, Total Count: {model.DeployedEntities[i]}");
                    }
                }

                ImGui.TreePop();
            }
        }

        private static void Draw(Animated model)
        {
            Draw((ComponentBase)model);
            ImGui.Text($"Path: {model.Path}");
            ImGui.Text($"Id: {model.Id}");
        }

        private static void Draw(Buffs model)
        {
            Draw((ComponentBase)model);
            if (ImGui.TreeNode("Status Effect (Buffs/Debuffs)"))
            {
                foreach (var kv in model.StatusEffects)
                {
                    if (ImGui.TreeNode($"{kv.Key}"))
                    {
                        ImGuiHelper.DisplayTextAndCopyOnClick($"Name: {kv.Key}", kv.Key);
                        ImGuiHelper.IntPtrToImGui("BuffDefinationPtr", kv.Value.BuffDefinationPtr);
                        ImGuiHelper.DisplayFloatWithInfinitySupport("Total Time:", kv.Value.TotalTime);
                        ImGuiHelper.DisplayFloatWithInfinitySupport("Time Left:", kv.Value.TimeLeft);
                        ImGui.Text($"Source Entity Id: {kv.Value.SourceEntityId}");
                        ImGui.Text($"Charges: {kv.Value.Charges}");
                        ImGui.Text($"Source FlaskSlot: {kv.Value.FlaskSlot}");
                        ImGui.Text($"Source Effectiveness: {100 + kv.Value.Effectiveness} (raw value: {kv.Value.Effectiveness})");
                        ImGui.Text($"Source UnknownIdAndEquipmentInfo: {kv.Value.UnknownIdAndEquipmentInfo:X}");
                        ImGui.TreePop();
                    }
                }

                ImGui.TreePop();
            }
        }

        private static void Draw(Charges model)
        {
            Draw((ComponentBase)model);
            ImGui.Text($"Current Charges: {model.Current}");
        }

        private static void Draw(Chest model)
        {
            Draw((ComponentBase)model);
            ImGui.Text($"IsOpened: {model.IsOpened}");
            ImGui.Text($"IsStrongbox: {model.IsStrongbox}");
            ImGui.Text($"IsLabelVisible: {model.IsLabelVisible}");
        }

        private static void Draw(ComponentBase model)
        {
            Draw((RemoteObjectBase)model);
            ImGuiHelper.IntPtrToImGui("Owner Address", model.OwnerAddress);
        }

        private static void Draw(Life model)
        {
            Draw((ComponentBase)model);

            if (ImGui.TreeNode("Health"))
            {
                VitalToImGui(model.Health);
                ImGui.TreePop();
            }

            if (ImGui.TreeNode("Energy Shield"))
            {
                VitalToImGui(model.EnergyShield);
                ImGui.TreePop();
            }

            if (ImGui.TreeNode("Mana"))
            {
                VitalToImGui(model.Mana);
                ImGui.TreePop();
            }
        }

        private static void VitalToImGui(VitalStruct data)
        {
            ImGuiHelper.IntPtrToImGui("PtrToSelf", data.PtrToLifeComponent);
            ImGui.Text($"Regeneration: {data.Regeneration}");
            ImGui.Text($"Total: {data.Total}");
            ImGui.Text($"ReservedFlat: {data.ReservedFlat}");
            ImGui.Text($"Current: {data.Current}");
            ImGui.Text($"Reserved(%%): {data.ReservedPercent}");
            ImGui.Text($"Current(%%): {data.CurrentInPercent()}");
        }

        private static void Draw(Mods model)
        {
            Draw((ComponentBase)model);
            ModsToImGui("ImplicitMods", model.ImplicitMods);
            ModsToImGui("ExplicitMods", model.ExplicitMods);
            ModsToImGui("EnchantMods", model.EnchantMods);
            ModsToImGui("HellscapeMods", model.HellscapeMods);
        }

        private static void Draw(ObjectMagicProperties model)
        {
            Draw((ComponentBase)model);
            ImGui.Text($"Rarity: {model.Rarity}");
            ModsToImGui("All Mods", model.Mods);
            if (ImGui.TreeNode("All Mod names"))
            {
                foreach (var mod in model.ModNames)
                {
                    ImGuiHelper.DisplayTextAndCopyOnClick($"{mod}", mod);
                }

                ImGui.TreePop();
            }

            ImGuiHelper.StatsWidget(model.ModStats, "Stats from Mods");
        }

        private static void ModsToImGui(string text, List<(string name, (float value0, float value1) values)> collection)
        {
            if (ImGui.TreeNode(text))
            {
                for (var i = 0; i < collection.Count; i++)
                {
                    var (name, values) = collection[i];
                    ImGuiHelper.DisplayTextAndCopyOnClick($"{name}: {values.value0} - {values.value1}", name);
                }

                ImGui.TreePop();
            }
        }

        private static void Draw(Player model)
        {
            Draw((ComponentBase)model);
            ImGui.Text($"Player Name: {model.Name}");
        }

        private static void Draw(Positioned model)
        {
            Draw((ComponentBase)model);
            ImGui.Text($"Flags: {model.Flags:X}");
            ImGui.Text($"IsFriendly: {model.IsFriendly}");
        }

        private static void Draw(Render model)
        {
            Draw((ComponentBase)model);
            ImGui.Text($"Grid Position: {model.GridPosition}");
            ImGui.Text($"World Position: {model.WorldPosition}");
            ImGui.Text($"Terrain Height (Z-Axis): {model.TerrainHeight}");
            ImGui.Text($"Model Bounds: {model.ModelBounds}");
        }

        private static void Draw(Shrine model)
        {
            Draw((ComponentBase)model);
            ImGui.Text($"Is Shrine Used: {model.IsUsed}");
        }

        private static void Draw(Stats model)
        {
            Draw((ComponentBase)model);
            ImGuiHelper.StatsWidget(model.AllStats, "Entity Stats");
        }

        private static void Draw(Targetable model)
        {
            Draw((ComponentBase)model);
            ImGui.Text($"Targetable Flag: {Convert.ToString(model.TargetableFlag, 2),8}");
            ImGui.Text($"Hidden Flag: {Convert.ToString(model.HiddenFlag, 2),8}");
            ImGui.Text($"Is Targetable {model.IsTargetable}");
        }

        private static void Draw(Transitionable model)
        {
            Draw((ComponentBase)model);
            ImGui.Text($"Current State: {model.CurrentState}");
        }

        private static void Draw(TriggerableBlockage model)
        {
            Draw((ComponentBase)model);
            ImGui.Text($"Is Blocked: {model.IsBlocked}");
        }

        private static void Draw(WorldItem model)
        {
            Draw((ComponentBase)model);
            ImGui.Text($"Item: {model.ItemPath}");
            ImGui.Text($"Art: {model.ArtPath}");
            ImGui.Text($"Visual: {model.VisualId}");
            ImGui.Text($"Rarity: {model.Rarity}");
            ImGui.Text($"Largest link: {model.LargestLink}");
        }
    }
}
