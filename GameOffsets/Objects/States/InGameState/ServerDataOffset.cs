namespace GameOffsets.Objects.States.InGameState
{
    using System;
    using System.Runtime.InteropServices;
    using Natives;

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct ServerDataStructure
    {
        public const int SKIP = 0xAD00; // for reducing struct size.
        // Keyboard HUD on the verified PoE1 build. The array consists of 13 little-endian ushort actor keys.
        public const int SkillBarOffset = 0xCC50;
        public const int SkillSlotCount = 13;
        [FieldOffset(0xCE70 - SKIP)] public StdVector PlayerInventories; // InventoryArrayStruct
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct InventoryArrayStruct
    {
        [FieldOffset(0x00)] public int InventoryId;
        [FieldOffset(0x04)] public int PAD_0;
        [FieldOffset(0x08)] public IntPtr InventoryPtr0; // InventoryStruct
        [FieldOffset(0x10)] public IntPtr InventoryPtr1; // this points to 0x10 bytes before InventoryPtr0
    }
}
