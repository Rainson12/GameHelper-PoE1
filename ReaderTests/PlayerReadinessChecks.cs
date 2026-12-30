using GameHelper.Detections;
using GameOffsets.Natives;
using GameOffsets.Objects.Components;
using static GameHelper.Detections.GameDetections;

internal static class PlayerReadinessChecks
{
    internal static void Run()
    {
        const uint id = 0x1234_5678;
        var row = new PlayerSkillRow { Name = "Example", EffectRow = 44, Restricted = false };
        var detail = new ActiveSkillDetails
        {
            UnknownIdAndEquipmentInfo = id, GrantedEffectsPerLevelDatRow = 44, TotalUses = 17, UseStage = 0x103
        };
        Require(row.Confirm(id, in detail) && row.Stage == 3 && row.TotalUses == 17, "Stable row not retained.");
        Require(!row.Confirm(0x5678, in detail), "Actor identity truncated to the slot key.");
        detail.GrantedEffectsPerLevelDatRow++;
        Require(!row.Confirm(id, in detail), "In-place effect replacement accepted.");
        detail.GrantedEffectsPerLevelDatRow--;
        detail.CannotBeUsed = true;
        Require(row.Confirm(id, in detail) && row.Restricted == null, "A changing restriction replaced stable identity.");

        ActiveSkillStructure[] entries = [new() { ActiveSkillPtr = 10 }, new() { ActiveSkillPtr = 20 }];
        PlayerSkillRow[] rows = [row, default];
        Require(PlayerSelection(entries, rows, 0, 0, 0, 0) == -1, "Stable idle action not recognized.");
        Require(PlayerSelection(entries, rows, 4, 4, 10, 10) == 0, "Unique first skill was lost.");
        Require(PlayerSelection(entries, rows, 4, 4, 20, 20) == null, "Internal action was treated as idle.");
        Require(PlayerSelection(entries, rows, 4, 4, 0, 0) == null &&
            PlayerSelection(entries, rows, 4, 4, 30, 30) == null, "Missing action acquired a match.");
        Require(PlayerSelection(entries, rows, 4, 5, 10, 10) == null &&
            PlayerSelection(entries, rows, 4, 4, 10, 20) == null, "A torn action became a selection.");
        entries[1].ActiveSkillPtr = 10;
        Require(PlayerSelection(entries, rows, 4, 4, 10, 10) == null, "Duplicate selection accepted.");
        var list = new StdVector { First = 64, Last = 80, End = 96 };
        var moved = list;
        moved.End++;
        Require(SamePlayerVector(list, list) && !SamePlayerVector(list, moved), "Vector replacement ignored.");

        var empty = new PlayerUsage([], []);
        Require(PlayerReadiness(id, 66, true, false, empty, empty) is (true, null, null, null, null),
            "An absent resource record blocked a normal skill or invented counts.");
        Require(PlayerReadiness(id, 66, false, false, empty, empty).Ready == null &&
            PlayerReadiness(id, 66, true, null, empty, empty).Ready == null &&
            PlayerReadiness(id, 66, true, true, empty, empty).Ready == false,
            "An ambiguous action or restriction was treated as usable.");
        Require(PlayerReadiness(id, 66, true, false, empty, new(null, [])).Ready == null &&
            PlayerReadiness(id, 66, true, false, new([], null), empty).Ready == null &&
            PlayerReadiness(id, 0, true, false, empty, empty).Ready == null, "Missing evidence became an empty list.");

        var cooldown = new ActiveSkillCooldown
        {
            UnknownIdAndEquipmentInf0 = id, ActiveSkillsDatId = 12, CooldownsList = list, MaxUses = 2
        };
        var soul = new VaalSoulStructure { ActiveSkillsDatPtr = 66, CurrentSouls = 40, RequiredSouls = 20 };
        var usage = new PlayerUsage([cooldown], [soul]);
        var later = cooldown;
        later.TotalCooldownTimeInMs++;
        later.PAD_0x44++;
        var different = cooldown;
        different.UnknownIdAndEquipmentInf0 = 0x5678;
        different.MaxUses = 1;
        Require(PlayerReadiness(id, 66, true, false, usage, new([different, later], [soul])) is (true, 1, 2, 40, 20),
            "Timer changes, unrelated IDs or excess Vaal souls invalidated a stable skill.");
        Require(PlayerReadiness(id, 66, true, false, usage, new([cooldown, cooldown], [soul])) is (null, null, null, 40, 20) &&
            PlayerReadiness(id, 66, true, false, usage, new([cooldown], [soul, soul])) is (null, 1, 2, null, null),
            "Duplicate resources looked usable or invalidated unrelated counters.");
        Require(PlayerReadiness(id, 66, true, false, usage, empty).Ready == null,
            "Disappearing rows became verified absence.");
        later.CooldownsList.Last += 16;
        var spent = new PlayerUsage([later], [soul]);
        Require(PlayerReadiness(id, 66, true, false, usage, spent) is (null, null, null, 40, 20) &&
            PlayerReadiness(id, 66, true, false, spent, spent).Ready == false, "Unstable or spent charges looked usable.");
        later.CooldownsList = new StdVector { End = 16 };
        var malformed = new PlayerUsage([later], []);
        Require(PlayerReadiness(id, 66, true, false, malformed, malformed).Ready == null,
            "Null cooldown storage with nonzero capacity accepted.");
        soul.CurrentSouls = 10;
        var low = new PlayerUsage([cooldown], [soul]);
        Require(PlayerReadiness(id, 66, true, false, usage, low) is (null, 1, 2, null, null) &&
            PlayerReadiness(id, 66, true, false, low, low).Ready == false, "Changing or insufficient souls looked usable.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
