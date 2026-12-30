using GameHelper.Detections;
using GameOffsets.Objects.States.InGameState;
using Bar = GameHelper.Detections.GameDetections.BarSnapshot;

internal static class SkillBarChecks
{
    internal static void Run()
    {
        static void Check(bool ok,string reason)
        {
            if (!ok) throw new InvalidOperationException("Server skill bar: " + reason);
        }

        static SkillFact Skill(string name,uint id) => new(name,id,null,true,0,0,null,null,null,null,null);
        var skills = new[]
        {
            Skill("RighteousFire",0x77b48401), Skill("FireTrap",0x21d28004), Skill("EnduringCry",0xc3208002),
            Skill("PurityOfFire",0x4e628008), Skill("ShieldCharge",0x2bc08009), Skill("Punishment",0xe8b78402),
            Skill("Determination",0x8aea8408), Skill("SummonSkitterbots",0x39818808), Skill("Frostblink",0x24048c09),
            Skill("PlayerMelee",0xb1884000)
        };
        var ids = skills.Select(s=>s.Id).ToArray();
        var bar = new Bar(1,2,3,[0x2909,0,0x8004,0x8c09,0x8009,0x8402,0x8002,0,0x8408,0x8008,0x8401,0x8808,0]);
        Bar Copy() => bar with { Slots=bar.Slots.ToArray() };
        var mapped = GameDetections.ApplyBar(bar,Copy(),ids,skills);
        Check(ServerDataStructure.SkillSlotCount==13 && mapped.Known &&
            mapped.Skills.Select(s=>s.SlotIndex).SequenceEqual(new int?[] { 10,2,6,9,4,5,8,11,3,null }) &&
            mapped.Skills.Select(s=>s.Id).SequenceEqual(ids) && skills.All(s=>s.SlotIndex==null),
            "all nine captured assignments and stable full actor IDs");
        var primary = GameDetections.ApplyBar(bar,Copy(),[..ids,0x29092909u],skills);
        Check(primary is { Known:true, UnnamedPrimaryId:0x29092909u } &&
            mapped.UnnamedPrimaryId==null && primary.Skills.All(s=>s.SlotIndex!=0),
            "Expose only an observed full internal action ID");
        Check(GameDetections.ApplyBar(bar,Copy(),[..ids,0x44442909u],skills).UnnamedPrimaryId==0x44442909u &&
            GameDetections.ApplyBar(bar,Copy(),[..ids,0x29092909u,0x44442909u],skills).UnnamedPrimaryId==null &&
            GameDetections.ApplyBar(bar,Copy(),[..ids,0x29092909u],[..skills,Skill("Other",0x29092909u)]).UnnamedPrimaryId==null,
            "Do not infer an internal action from a low word, collisions or a named skill");
        var cleared = Copy();
        cleared.Slots[0] = 0;
        Check(GameDetections.ApplyBar(cleared,cleared,[..ids,0x29092909u],skills).UnnamedPrimaryId==null &&
            GameDetections.ApplyBar(bar,cleared,[..ids,0x29092909u],skills).UnnamedPrimaryId==null,
            "An absent or changed first slot cancels the observation");
        var swapped = Copy();
        (swapped.Slots[5],swapped.Slots[10])=(swapped.Slots[10],swapped.Slots[5]);
        var conflict = Copy();
        conflict.Slots[3]=0x1234;
        var empty = bar with { Slots=new ushort[13] };
        foreach (var other in new Bar?[] { null, swapped, bar with { Slots=bar.Slots[..12] },
            bar with { Area=2 }, bar with { Player=5 }, bar with { Server=4 } })
        {
            var mismatch = GameDetections.ApplyBar(bar,other,ids,mapped.Skills);
            Check(!mismatch.Known && mismatch.Skills.All(s=>s.SlotIndex==null),"unstable ownership or assignment");
        }
        Check(!GameDetections.ApplyBar(empty,empty,ids,skills).Known &&
              !GameDetections.ApplyBar(conflict,conflict,ids,skills).Known &&
              !GameDetections.ApplyBar(bar,bar,ids[1..],skills).Known,
              "empty, unmatched or stale actor table");
        var moved = GameDetections.ApplyBar(swapped,swapped,ids,skills);
        Check(moved.Known && moved.Skills[0].SlotIndex==5 && moved.Skills[5].SlotIndex==10,"follow stable swap");
        var duplicate = Copy();
        duplicate.Slots[12]=bar.Slots[10];
        foreach (var ambiguous in new[]
        {
            GameDetections.ApplyBar(duplicate,duplicate,ids,skills),
            GameDetections.ApplyBar(bar,bar,[..ids,0x88888401u],skills),
            GameDetections.ApplyBar(bar,bar,ids,[..skills,skills[0]])
        })
            Check(ambiguous.Known && ambiguous.Skills[0].SlotIndex==null && ambiguous.Skills[1].SlotIndex==2,
                "duplicate slot or low key, including internal actions, invalidates only the affected skill");
    }
}
