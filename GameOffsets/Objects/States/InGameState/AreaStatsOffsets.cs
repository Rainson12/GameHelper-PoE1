namespace GameOffsets.Objects.States.InGameState
{
    using System.Runtime.InteropServices;
    using Natives;

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct AreaStatsOffsets
    {
        [FieldOffset(0x138)] public StdVector Stats;
    }
}
