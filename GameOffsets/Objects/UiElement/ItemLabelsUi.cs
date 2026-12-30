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
        // A world object under its label can also set this pair. Require the exact UI element separately.
        [FieldOffset(0x500)] public LabelOnGroundStruct Hover;
        [FieldOffset(0x518)] public StdList Labels; // LabelOnGroundStruct
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct LabelOnGroundStruct
    {
        public IntPtr Label;
        public IntPtr Entity;
    }
}
