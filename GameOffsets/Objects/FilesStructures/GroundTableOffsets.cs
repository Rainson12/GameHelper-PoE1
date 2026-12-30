namespace GameOffsets.Objects.FilesStructures;

using System;
using System.Runtime.InteropServices;
using GameOffsets.Natives;

// PoE1 packed tables. The current client has 42 type rows and 211 variants.
// Use both independent lengths to reject version or language layout mismatches.
[StructLayout(LayoutKind.Sequential, Pack=1)]
public struct GroundTableOffsets
{
    public const int RecordTable = 0x28;
    public const int TypeStride = 64;
    public const int VariantStride = 219;
    public const int TypeIndexSize = 24;
    public const int VariantIndexSize = 32;
    public const int TypeReference = 0;
    public const int BaseSize = 0x28;
    public StdVector Rows;
    public IntPtr Strings;
    public StdVector Index;
}
