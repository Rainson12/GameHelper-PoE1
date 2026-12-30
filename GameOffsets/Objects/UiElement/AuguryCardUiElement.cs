namespace GameOffsets.Objects.UiElement
{
    using System;
    using System.Runtime.InteropServices;

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct AuguryCardUiElementOffset
    {
        [FieldOffset(0x000)] public UiElementBaseOffset UiElementBase;
        [FieldOffset(0x4A0)] public IntPtr CardDatRow;
        [FieldOffset(0x4B0)] public IntPtr Reward0DatRow;
        [FieldOffset(0x4C0)] public IntPtr Reward1DatRow;
        [FieldOffset(0x4D0)] public IntPtr Reward2DatRow;
        [FieldOffset(0x4E0)] public IntPtr TierDatRow;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct AuguryCardsDatOffsets
    {
        [FieldOffset(0x00)] public IntPtr IdPtr;
        [FieldOffset(0x24)] public IntPtr NamePtr;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct AuguryRewardOutcomesDatOffsets
    {
        [FieldOffset(0x00)] public IntPtr IdPtr;
        [FieldOffset(0x08)] public long ComboSize;
        [FieldOffset(0x10)] public IntPtr DescriptionPtr;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct AuguryCardTiersDatOffsets
    {
        [FieldOffset(0x10)] public int Tier;
    }
}
