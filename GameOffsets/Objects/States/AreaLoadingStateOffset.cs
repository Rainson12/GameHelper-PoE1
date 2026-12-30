namespace GameOffsets.Objects.States
{
    using System.Runtime.InteropServices;
    using Natives;

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct AreaLoadingStateOffset
    {
        [FieldOffset(0x4D0)] public int IsLoading;
        [FieldOffset(0xA00)] public uint TotalLoadingScreenTimeMs;
        [FieldOffset(0xA58)] public StdWString CurrentAreaName; // use isloading/totalLoadingScreenTimeMs offset diff
    }
}
