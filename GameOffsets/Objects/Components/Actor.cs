namespace GameOffsets.Objects.Components
{
    using GameOffsets.Natives;
    using System;
    using System.Runtime.InteropServices;

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct ActorOffset
    {
        [FieldOffset(0x000)] public ComponentHeader Header;
        [FieldOffset(0x1B0)] public IntPtr CurrentActionPtr; // ActorActionStruct
        [FieldOffset(0x248)] public int AnimationId;
        [FieldOffset(0x6F0)] public StdVector ActiveSkillsPtr; // ActiveSkillStructure
        [FieldOffset(0x708)] public StdVector CooldownsPtr;
        [FieldOffset(0x720)] public StdVector VaalSoulsPtr;
        [FieldOffset(0x740)] public StdVector DeployedEntityArray; // DeployedEntityStructure
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct ActorActionStruct
    {
        [FieldOffset(0x0F0)] public IntPtr ActiveSkillPtr;
        [FieldOffset(0x120)] public byte UseStage;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct ActiveSkillStructure
    {
        public IntPtr ActiveSkillPtr; // ActiveSkillDetails
        public IntPtr UselessPtr0;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct ActiveSkillDetails
    {
        [FieldOffset(0x08)] public int UseStage;
        [FieldOffset(0x0C)] public int CastType;
        [FieldOffset(0x40)] public uint UnknownIdAndEquipmentInfo;
        [FieldOffset(0x58)] public IntPtr GrantedEffectsPerLevelDatRow;

        // The caller fills in these two values after reading the skill.
        [FieldOffset(0x20)] public IntPtr ActiveSkillsDatPtr;
        [FieldOffset(0x28)] public int CurrentVaalSouls;

        [FieldOffset(0x60)] public IntPtr GrantedEffectStatSetsPerLevelDatRow;
        [FieldOffset(0xB0)] public bool CanBeUsedWithWeapon;
        [FieldOffset(0xB1)] public bool CannotBeUsed;
        [FieldOffset(0xB2)] public byte UnknownByte0;
        [FieldOffset(0xB3)] public byte UnknownByte1;
        [FieldOffset(0xB4)] public int TotalUses;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct PlayerSkillObservation
    {
        // Preserve the existing plugin-facing ActiveSkillDetails size.
        [FieldOffset(0x00)] public ActiveSkillDetails Details;
        [FieldOffset(0x118)] public IntPtr StatsPtr; // StatsStructInternal
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct ActiveSkillCooldown
    {
        [FieldOffset(0x00)] public int Unknown0;
        [FieldOffset(0x04)] public int Unknown1;
        [FieldOffset(0x08)] public int ActiveSkillsDatId;
        [FieldOffset(0x0C)] public int Unknown2;
        [FieldOffset(0x10)] public StdVector CooldownsList;
        [FieldOffset(0x28)] public IntPtr PtrToActorComponentPlusOffset;
        [FieldOffset(0x30)] public int MaxUses;
        [FieldOffset(0x34)] public int TotalCooldownTimeInMs;
        //[FieldOffset(0x38)] public int ActiveSkillsDatId;
        [FieldOffset(0x3C)] public uint UnknownIdAndEquipmentInf0; // same as in ActiveSkillDetails.
        //[FieldOffset(0x40)] public int Unknown2;
        [FieldOffset(0x44)] public int PAD_0x44;

        public int TotalActiveCooldowns()
        {
            return (int)this.CooldownsList.TotalElements(0x10);
        }

        public bool CannotBeUsed()
        {
            return this.TotalActiveCooldowns() >= this.MaxUses;
        }
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct VaalSoulStructure
    {
        [FieldOffset(0x00)] public IntPtr ActiveSkillsDatPtr;
        [FieldOffset(0x08)] public IntPtr UselessPtr;
        [FieldOffset(0x10)] public int RequiredSouls;
        [FieldOffset(0x14)] public int CurrentSouls;
        [FieldOffset(0x18)] public long PAD_0x18;

        public readonly bool CannotBeUsed()
        {
            return this.CurrentSouls < this.RequiredSouls;
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct DeployedEntityStructure
    {
        public int EntityId;
        public ushort ActiveSkillsDatId;
        public ushort PAD_0x0C;
        public ushort DeployedObjectType;
        public ushort PAD_0x014;

        public override readonly string ToString()
        {
            return $"{this.DeployedObjectType} - {this.ActiveSkillsDatId} - {this.EntityId}";
        }
    }
}
