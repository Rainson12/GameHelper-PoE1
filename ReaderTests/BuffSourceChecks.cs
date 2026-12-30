using GameHelper.RemoteObjects.Components;
using GameOffsets.Objects.Components;

internal static class BuffSourceChecks
{
    internal static void Run()
    {
        static void Require(bool ok, string why)
        {
            if (!ok) throw new InvalidOperationException(why);
        }

        Require(Buffs.SourceCapture.ForPlayer(0,0,2) == null &&
            Buffs.SourceCapture.ForPlayer(1,2,2) == null &&
            Buffs.SourceCapture.ForPlayer(1,1,-1) == null &&
            Buffs.SourceCapture.ForPlayer(1,1,513) == null, "Reject unknown owners, other entities and invalid counts.");
        var empty = Buffs.SourceCapture.ForPlayer(8,8,0)!;
        Require(empty.Finish(false) == null && empty.Finish(true) is { Length:0 },
            "An unreadable player table must be distinct from an observed empty table.");

        var sample = Buffs.SourceCapture.ForPlayer(8,8,3)!;
        var raw = new StatusEffectStruct
        {
            BuffDefinationPtr=77, SourceEntityId=0xc0000300, UnknownIdAndEquipmentInfo=0x81234567, Charges=9
        };
        sample.Add("example",in raw);
        raw.SourceEntityId=11;
        sample.Add("example",in raw);
        Require(sample.Finish(true) == null, "A partial source list must not be published.");
        raw.SourceEntityId=uint.MaxValue;
        raw.UnknownIdAndEquipmentInfo=0;
        sample.Add("unrelated",in raw);
        Require(sample.Finish(false) == null, "Discard observations on a failed final table check.");
        Require(sample.Finish(true) is [var first,var second,var third] &&
            first == new Buffs.EffectSource("example",0xc0000300,0x81234567) &&
            second == first with { SourceId=11 } && third == new Buffs.EffectSource("unrelated",uint.MaxValue,0),
            "Preserve raw names, full IDs, duplicate occurrences and sentinel values without decoration.");
        Require(typeof(Buffs.EffectSource).GetProperties().All(p => p.PropertyType == typeof(string) ||
            p.PropertyType == typeof(uint)), "Effect evidence leaked a pointer or a mutable remote object.");
    }
}
