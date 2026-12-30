// <copyright file="Actor.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace GameHelper.RemoteObjects.Components
{
    using System;
    using System.Collections.Generic;
    using GameHelper.Utils;
    using GameOffsets.Objects.Components;
    using GameOffsets.Objects.FilesStructures;
    using RemoteEnums;

    /// <summary>
    ///     The <see cref="Actor" /> component in the entity.
    /// </summary>
    public class Actor : ComponentBase
    {
        private Dictionary<IntPtr, VaalSoulStructure> ActiveSkillsVaalSouls { get; } = new();

        private Dictionary<uint, ActiveSkillCooldown> ActiveSkillCooldowns { get; } = new();

        /// <summary>
        ///     Initializes a new instance of the <see cref="Actor" /> class.
        /// </summary>
        /// <param name="address">address of the <see cref="Actor" /> component.</param>
        public Actor(IntPtr address)
            : base(address) { }

        /// <summary>
        ///     Gets a value indicating what the player is doing.
        /// </summary>
        public Animation Animation { get; private set; } = Animation.Idle;

        /// <summary>
        ///     Gets the details of all known Active Skills.
        /// </summary>
        public Dictionary<string, ActiveSkillDetails> ActiveSkills { get; } = new();

        /// <summary>
        ///     Gets a value indicating if the skill can be used or not.
        /// </summary>
        public HashSet<string> IsSkillUsable { get; } = new();

        /// <summary>
        ///     Gets the total number of entities of a given DeployedObjectType is deployed by this entity.
        /// </summary>
        public int[] DeployedEntities { get; private set; } = new int[256];

        /// <inheritdoc />
        protected override void UpdateData(bool hasAddressChanged)
        {
            var reader = Core.Process.Handle;
            var data = reader.ReadMemory<ActorOffset>(this.Address);
            this.OwnerEntityAddress = data.Header.EntityPtr;
            this.Animation = (Animation)data.AnimationId;
            this.IsSkillUsable.Clear();
            this.ActiveSkills.Clear();
            this.ActiveSkillsVaalSouls.Clear();
            this.ActiveSkillCooldowns.Clear();
            var skillsvaalsouls = reader.ReadStdVector<VaalSoulStructure>(data.VaalSoulsPtr);
            for (var i = 0; i < skillsvaalsouls.Length; i++)
            {
                this.ActiveSkillsVaalSouls[skillsvaalsouls[i].ActiveSkillsDatPtr] = skillsvaalsouls[i];
            }

            var cooldowns = reader.ReadStdVector<ActiveSkillCooldown>(data.CooldownsPtr);
            for (var i = 0; i < cooldowns.Length; i++)
            {
                this.ActiveSkillCooldowns[cooldowns[i].UnknownIdAndEquipmentInf0] = cooldowns[i];
            }

            var action = data.CurrentActionPtr != IntPtr.Zero
                ? reader.ReadMemory<ActorActionStruct>(data.CurrentActionPtr)
                : default;
            var activeSkills = reader.ReadStdVector<ActiveSkillStructure>(data.ActiveSkillsPtr);
            for (var i = 0; i < activeSkills.Length; i++)
            {
                var skillDetails = reader.ReadMemory<ActiveSkillDetails>(activeSkills[i].ActiveSkillPtr);
                skillDetails.UseStage = activeSkills[i].ActiveSkillPtr == action.ActiveSkillPtr ? action.UseStage : 0;
                if (skillDetails.GrantedEffectsPerLevelDatRow == IntPtr.Zero)
                {
                    // No usecase for these skills.
                    // this.ActiveSkills[i.ToString()] = skillDetails;
                }
                else
                {
                    (var name, skillDetails.ActiveSkillsDatPtr) = ((string, IntPtr))Core.GgpkObjectCache.
                        AddOrGetExisting(skillDetails.GrantedEffectsPerLevelDatRow, (key) =>
                        {
                            return (reader.ReadUnicodeString(
                                reader.ReadMemory<IntPtr>(reader.ReadMemory<IntPtr>(key))),
                                reader.ReadMemory<GrantedEffectsDatOffset>(
                                    reader.ReadMemory<GrantedEffectsPerLevelDatOffset>(
                                        key).GrantedEffectDatPtr).ActiveSkillDatPtr);
                        });

                    skillDetails.CurrentVaalSouls = -1;
                    var cannotbeused = skillDetails.CannotBeUsed;
                    if (this.ActiveSkillCooldowns.TryGetValue(skillDetails.UnknownIdAndEquipmentInfo, out var cooldownInfo))
                    {
                        cannotbeused |= cooldownInfo.CannotBeUsed();
                    }
                    else if (this.ActiveSkillsVaalSouls.TryGetValue(skillDetails.ActiveSkillsDatPtr, out var vaalSoulInfo))
                    {
                        skillDetails.CurrentVaalSouls = vaalSoulInfo.CurrentSouls;
                        cannotbeused |= vaalSoulInfo.CannotBeUsed();
                    }

                    this.ActiveSkills[name] = skillDetails;
                    if (!cannotbeused)
                    {
                        this.IsSkillUsable.Add(name);
                    }
                }
            }

            Array.Fill(this.DeployedEntities, 0);
            var deployedEntities = reader.ReadStdVector<DeployedEntityStructure>(data.DeployedEntityArray);
            for (var i = 0; i < deployedEntities.Length; i++)
            {
                if (deployedEntities[i].DeployedObjectType < this.DeployedEntities.Length)
                {
                    this.DeployedEntities[deployedEntities[i].DeployedObjectType]++;
                }
            }
        }

        internal IReadOnlyDictionary<IntPtr, VaalSoulStructure> VaalSouls => this.ActiveSkillsVaalSouls;
        internal IReadOnlyDictionary<uint, ActiveSkillCooldown> Cooldowns => this.ActiveSkillCooldowns;
    }
}
