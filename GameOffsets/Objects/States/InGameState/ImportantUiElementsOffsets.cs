namespace GameOffsets.Objects.States.InGameState
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    ///     All offsets over here are UiElements.
    /// </summary>
    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct ImportantUiElementsOffsets
    {
        [FieldOffset(0x570)] public IntPtr ChatParentPtr;
        [FieldOffset(0x690)] public IntPtr PassiveSkillTreePanel;
        [FieldOffset(0x720)] public IntPtr MapParentPtr;
        [FieldOffset(0xA30)] public IntPtr ControllerModeMapParentPtr;
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct MapParentStruct
    {
        [FieldOffset(0xD8)] public IntPtr LargeMapPtr; // 1st child ~ reading from cache location
        [FieldOffset(0xE0)] public IntPtr MiniMapPtr; // 2nd child ~ reading from cache location
    }

    [StructLayout(LayoutKind.Explicit, Pack = 1)]
    public struct PassiveSkillTreeStruct
    {
        [FieldOffset(0xE0)] public IntPtr SkillTreeNodeUiElements; // 2nd child ~ reading from cache location
    }
}
