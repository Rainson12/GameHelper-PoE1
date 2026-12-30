using GameHelper.Detections;
using GameOffsets.Natives;
using GameOffsets.Objects.Components;
using static GameHelper.Detections.GameDetections;

internal static class SkillCostChecks
{
    internal static void Run()
    {
        static void Check(bool ok,string why)
        {
            if (!ok) throw new InvalidOperationException("Skill costs: " + why);
        }
        static StatArrayStruct Row(int id,int value) => new() { key=id, value=value };
        foreach (var (amount,threshold) in new[] { (82,263), (46,23), (74,23), (26,23), (29,23) })
        {
            var cost=ParseCost([Row(14173,amount),Row(14199,1),Row(14246,threshold)]);
            Check(cost == new SkillCostFact(null,amount,null,null,true,true,false,false),
                "Lifetap threshold must never be treated as a cost");
        }
        Check(ParseCost([Row(8291,1),Row(14199,1),Row(14246,263)]) is
            { Life:null, Mana:null, Lifetap:true, Instant:true, OtherCost:false },"RF has no observed per-use amount");
        Check(ParseCost([Row(11884,9),Row(14208,4),Row(15009,5)]) is
            { Mana:9, Shield:5, Rage:4, Life:null, Lifetap:false },"keep resources separate");
        foreach (var special in new[] { 6459,7847,14181,14211,14213,14850,14853,14921,14922,15589,17706,20995,21154,21602,21644 })
            Check(ParseCost([Row(special,7)])?.OtherCost == true,"complex payment");
        Check(ParseCost([Row(14173,82),Row(14199,1),Row(14246,263),Row(21154,1)])?.OtherCost==true,
            "a known payment does not explain an additional percentage cost");
        Check(ParseCost([])==null && ParseCost([Row(0,5)])==null && ParseCost([Row(8291,3)])==null &&
            ParseCost([Row(14173,10),Row(14173,10)])==null && ParseCost([Row(14173,10),Row(11884,10)])==null &&
            ParseCost([Row(14173,-1)])==null && ParseCost([Row(11884,-1)])==null &&
            ParseCost(Enumerable.Range(1,513).Select(i=>Row(i,0)).ToArray())==null,
            "empty, unordered, duplicate, malformed and oversized collections");
        var vector=new StdVector { First=8, Last=32, End=48 };
        var first=new CostSample(200,vector,ParseCost([Row(14173,82)])!);
        Check(StableCost(first,first)==first.Values && StableCost(first,null)==null &&
            StableCost(first,first with { Stats=300 })==null &&
            StableCost(first,first with { Rows=new() { First=8, Last=32, End=64 } })==null &&
            StableCost(first,first with { Values=first.Values with { Life=81 } })==null,
            "changed cost, vector, stats pointer or missing observation");
    }
}
