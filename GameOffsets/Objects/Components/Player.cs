namespace GameOffsets.Objects.Components
{
    using System.Runtime.InteropServices;
    using Natives;

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct PlayerOffsets
    {
        [FieldOffset(0x000)] public ComponentHeader Header;
        [FieldOffset(0x168)] public StdWString Name;
    }

    // Observed PoE1 layout. Keep the desktop PlayerOffsets read unchanged.
    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct PlayerProgressOffsets
    {
        [FieldOffset(0x000)] public ComponentHeader Header;
        [FieldOffset(0x18C)] public uint Experience;
        [FieldOffset(0x190)] public int Strength;
        [FieldOffset(0x194)] public int Dexterity;
        [FieldOffset(0x198)] public int Intelligence;
        [FieldOffset(0x19C)] public int StrengthCopy;
        [FieldOffset(0x1A0)] public int DexterityCopy;
        [FieldOffset(0x1A4)] public int IntelligenceCopy;
        [FieldOffset(0x1AC)] public byte Level;
    }
}