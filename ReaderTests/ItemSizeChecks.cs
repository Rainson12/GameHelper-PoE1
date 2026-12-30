using GameHelper.Detections;
using GameOffsets.Objects.Components;

internal static class ItemSizeChecks
{
    internal static void Run()
    {
        var info = new BaseOffsets { Header = new() { EntityPtr = 84 }, ItemInfo = 96 };
        foreach (var (w,h) in new[] { (1,1),(2,3),(2,2),(2,4),(1,3) })
        {
            var size = new ItemInfoDimensions { Width = (byte)w, Height = (byte)h };
            if (GameDetections.VerifiedFootprint(84,info,info,size,size) != new ItemFootprint(w,h))
                throw new InvalidOperationException("Measured item dimensions changed");
        }

        var good = new ItemInfoDimensions { Width = 2, Height = 3 };
        var other = new ItemInfoDimensions { Width = 2, Height = 4 };
        var replaced = info;
        replaced.ItemInfo++;
        var invalid = new ItemInfoDimensions { Width = 3, Height = 8 };
        if (GameDetections.VerifiedFootprint(83,info,info,good,good) != null ||
            GameDetections.VerifiedFootprint(84,info,replaced,good,good) != null ||
            GameDetections.VerifiedFootprint(84,info,info,good,other) != null ||
            GameDetections.VerifiedFootprint(84,info,info,invalid,invalid) != null ||
            GameDetections.VerifiedFootprint(84,info,info,default,default) != null)
            throw new InvalidOperationException("Ambiguous item dimensions accepted");
    }
}
