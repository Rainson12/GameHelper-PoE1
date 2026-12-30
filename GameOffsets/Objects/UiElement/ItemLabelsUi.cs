namespace GameOffsets.Objects.UiElement
{
    using System;
    using System.Runtime.InteropServices;
    using Natives;

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct ItemLabelsUiOffsets
    {
        [FieldOffset(0x728)] public IntPtr LabelRoot;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct ItemLabelRootOffsets
    {
        [FieldOffset(0x518)] public StdList Labels; // LabelOnGroundStruct
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct LabelOnGroundStruct
    {
        public IntPtr Label;
        public IntPtr Entity;
    }
}
