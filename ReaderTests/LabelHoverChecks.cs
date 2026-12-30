using GameHelper.Detections;
using Sample = GameHelper.Detections.GameDetections.LabelSample;

internal static class LabelHoverChecks
{
    internal static void Run()
    {
        var point = new Sample(new(4,5,2,6,7),11,12,11,13,14,155);
        var orb = point with { Id=2328 };
        var blank = orb with { Element=0 };
        var drop = new LabelFact(1155.7521f,638.8741f,245.65001f,48.45f,true,null);
        var retry = GameDetections.ConfirmLabelRetry(blank,orb);
        if (retry != orb || GameDetections.VerifyLabelHover(orb,retry,12,2328,drop)
            is not { EntityId:2328, Label.CanPickUp:null })
            throw new InvalidOperationException("A fresh Chromatic Orb owner check can recover hover only.");
        foreach (var next in new Sample?[] { null, blank, orb with { Id=2329 }, orb with { Parent=1 },
            orb with { Label=22,Element=22 }, orb with { Owner=4 }, orb with { Element=7 },
            orb with { Details=78 }, orb with { List=orb.List with { Count=3 } } })
            if (GameDetections.ConfirmLabelRetry(blank,next) != null)
                throw new InvalidOperationException("A retry cannot repair a missing, changed or conflicting owner.");
        if (GameDetections.ConfirmLabelRetry(blank with { Element=7 }, orb)!=null ||
            GameDetections.VerifyLabelHover(orb,blank,12,2328,drop)!=null)
            throw new InvalidOperationException("Both UI observations need a current element.");

        var caption = new LabelFact(2391,343,244,28,true,null) { ArenaEntrance=true };
        LabelHoverFact? Check(Sample? end) => GameDetections.VerifyLabelHover(point,end,12,155,caption);
        if (Check(point) is not { EntityId:155, Label.ArenaEntrance:true, Label.CanPickUp:null })
            throw new InvalidOperationException("Stable label identity must preserve its independent facts.");
        foreach (var end in new Sample?[] { null, point with { Element=99 }, point with { Label=42,Element=42 },
            point with { Owner=11 }, point with { Id=154 }, point with { Parent=55 }, point with { Details=77 },
            point with { List=point.List with { Head=99 } }, point with { List=point.List with { Count=1 } } })
            if (Check(end) != null) throw new InvalidOperationException("Torn hover sample.");
        foreach (var sample in new[] { point with { Element=99 }, point with { Element=0 }, point with { Details=0 },
            point with { Owner=11 }, point with { Id=uint.MaxValue }, point with { Id=0 } })
            if (GameDetections.VerifyLabelHover(sample,sample,sample.Owner,sample.Id,caption) != null)
                throw new InvalidOperationException("An owner pair alone cannot establish label hover.");
        foreach (var label in new[] { caption with { Visible=false }, caption with { Width=0 }, caption with { Y=float.NaN } })
            if (GameDetections.VerifyLabelHover(point,point,12,155,label) != null)
                throw new InvalidOperationException("Hidden or invalid hover label.");
        if (GameDetections.VerifyLabelHover(point,point,10,155,caption) != null ||
            GameDetections.VerifyLabelHover(point,point,12,156,caption) != null)
            throw new InvalidOperationException("Label owner mismatch.");
    }
}
