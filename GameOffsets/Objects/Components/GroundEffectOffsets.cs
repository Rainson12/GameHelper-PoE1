namespace GameOffsets.Objects.Components;

using System;
using System.Runtime.InteropServices;

// A relocated GroundEffects row, confirmed against both ends of a PoE1 Frostblink.
[StructLayout(LayoutKind.Explicit, Pack=1)]
public struct GroundEffectOffsets
{
    [FieldOffset(0)] public ComponentHeader Header;
    [FieldOffset(0x28)] public IntPtr Variant;
    [FieldOffset(0x44)] public float Countdown;
}
