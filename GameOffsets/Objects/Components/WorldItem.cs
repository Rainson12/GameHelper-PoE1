namespace GameOffsets.Objects.Components
{
    using System;
    using System.Runtime.InteropServices;
    using Natives;

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct WorldItemOffsets
    {
        [FieldOffset(0x00)] public ComponentHeader Header;
        [FieldOffset(0x28)] public IntPtr ItemEntity;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct RenderItemOffsets
    {
        [FieldOffset(0x00)] public ComponentHeader Header;
        [FieldOffset(0x28)] public StdWString ResourcePath;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct BaseOffsets
    {
        [FieldOffset(0x00)] public ComponentHeader Header;
        [FieldOffset(0x10)] public IntPtr ItemInfo;
        [FieldOffset(0x18)] public IntPtr VisualIdentity;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct ItemInfoDimensions
    {
        [FieldOffset(0x10)] public byte Width;
        [FieldOffset(0x11)] public byte Height;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct SocketsOffsets
    {
        [FieldOffset(0x00)] public ComponentHeader Header;
        [FieldOffset(0x28)] public StdVector LinkGroups;
    }
}
