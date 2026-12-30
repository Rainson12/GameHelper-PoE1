namespace GameOffsets.Natives
{
    using System.Runtime.InteropServices;

    /// <summary>
    ///     Native bucket shared by the loaded file and component lookup tables.
    ///     Keep its layout in sync with SafeMemoryHandle.ReadStdBucket.
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct StdBucket
    {
        public StdVector Data;
        public StdVector Index;
        public int Capacity;
        public int PAD_0x34;
        public float MaxLoadFactor;
        public int Unknown0;
    }
}
