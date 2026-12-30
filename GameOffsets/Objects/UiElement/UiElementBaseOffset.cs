namespace GameOffsets.Objects.UiElement
{
    using System;
    using System.Runtime.InteropServices;
    using Natives;

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct UiElementBaseOffset
    {
        [FieldOffset(0x000)] public IntPtr Vtable;
        [FieldOffset(0x0B8)] public IntPtr Self;

        [FieldOffset(0x0C0)] public StdVector ChildrensPtr;

        [FieldOffset(0x138)] public StdTuple2D<float> PositionModifier;
        [FieldOffset(0x140)] public byte ScaleIndex; // root = 3, child of root = 3 and first child of that child = 2

        [FieldOffset(0x144)] public StdTuple2D<float> RelativePosition; // variable

        [FieldOffset(0x15C)] public float LocalScaleMultiplier;

        [FieldOffset(0x1B8)] public StdWString StringIdPtr;
        // TODO: 0x08 byte gap....not sure what's there
        [FieldOffset(0x1E0)] public IntPtr ParentPtr; // UiElement.
        [FieldOffset(0x1E8)] public uint Flags; // variable

        [FieldOffset(0x268)] public StdTuple2D<float> UnscaledSize; // variable

        // public uint BorderColor; // BackgroundColor - 0x04
        [FieldOffset(0x2BC)] public uint BackgroundColor;
    }

    public static class UiElementBaseFuncs
    {
        private const int SHOULD_MODIFY_BINARY_POS = 0x0A;
        private const int IS_VISIBLE_BINARY_POS = 0x0B;

        /// <summary>
        ///     This value is extracted from GGPK -> Metadata -> UI -> UISettings.xml
        /// </summary>
        public static readonly StdTuple2D<double> BaseResolution = new(2560, 1600);

        public static Func<uint, bool> IsVisibleChecker = param =>
        {
            return Util.isBitSetUint(param, IS_VISIBLE_BINARY_POS);
        };

        public static Func<uint, bool> ShouldModifyPos = param =>
        {
            return Util.isBitSetUint(param, SHOULD_MODIFY_BINARY_POS);
        };
    }
}
