using GameHelper.Detections;
using GameHelper.RemoteEnums;
using GameOffsets.Objects.Components;

internal static class ExperienceChecks
{
    internal static void Run()
    {
        const uint observed = 1_160_399_342;
        const uint cap = 4_250_334_444;
        var stats = new Dictionary<GameStats, int>
        {
            [(GameStats)1] = 83,
            [(GameStats)575] = 320,
            [(GameStats)581] = 140,
            [(GameStats)578] = 201,
        };
        var first = new PlayerProgressOffsets
        {
            Header = new ComponentHeader { EntityPtr = 1 },
            Experience = observed, Level = 83,
            Strength = 320, StrengthCopy = 320,
            Dexterity = 140, DexterityCopy = 140,
            Intelligence = 201, IntelligenceCopy = 201,
        };
        long? Read(PlayerProgressOffsets a, PlayerProgressOffsets b, int? level = 83, int owner = 1) =>
            GameDetections.VerifiedExperience(owner, level, stats, in a, in b);

        Require(Read(first, first) == observed, "Verified progress lost.");
        Require(Read(first, first, null) == null && Read(first, first, 82) == null &&
            Read(first, first, owner: 0) == null, "Missing or inconsistent level or owner accepted.");
        var other = first;
        other.Header.EntityPtr = 2;
        Require(Read(first, other) == null && Read(other, first) == null, "Changed Player owner accepted.");
        other = first;
        other.Experience++;
        Require(Read(first, other) == null, "Changing XP accepted.");
        other = first;
        other.Level++;
        Require(Read(first, other) == null && Read(other, other) == null, "Inconsistent level accepted.");
        other = first;
        other.StrengthCopy++;
        Require(Read(other, first) == null, "Torn first strength copy accepted.");
        other = first;
        other.Dexterity--;
        Require(Read(first, other) == null, "Torn second dexterity accepted.");
        other = first;
        other.IntelligenceCopy--;
        Require(Read(other, other) == null, "Inconsistent attribute triples accepted.");

        foreach (var key in stats.Keys.ToArray())
        {
            var value = stats[key];
            stats.Remove(key);
            Require(Read(first, first) == null, "Missing Stats anchor accepted.");
            stats[key] = value + 1;
            Require(Read(first, first) == null, "Contradictory Stats anchor accepted.");
            stats[key] = value;
        }

        foreach (var value in new[] { -1, 0, int.MaxValue })
        {
            other = first;
            stats[(GameStats)575] = other.Strength = other.StrengthCopy = value;
            Require(Read(other, other) == null, "Implausible attribute accepted.");
        }
        stats[(GameStats)575] = first.Strength;
        foreach (var xp in new uint[] { 1_096_169_525, 1_189_918_241 })
        {
            other = first;
            other.Experience = xp;
            Require(Read(other, other) == xp, "Valid level 83 boundary rejected.");
        }
        foreach (var xp in new uint[] { 0, 1_096_169_524, 1_189_918_242, uint.MaxValue })
        {
            other = first;
            other.Experience = xp;
            Require(Read(other, other) == null, "XP outside the observed level accepted.");
        }

        other = first;
        other.Level = 99;
        stats[(GameStats)1] = 99;
        other.Experience = cap - 1;
        Require(Read(other, other, 99) == 4_250_334_443L, "Unsigned XP was truncated.");
        other.Experience = cap;
        Require(Read(other, other, 99) == null, "Cap XP accepted at level 99.");
        other.Level = 100;
        stats[(GameStats)1] = 100;
        Require(Read(other, other, 100) == 4_250_334_444L, "Level 100 cap lost.");
        other.Experience++;
        Require(Read(other, other, 100) == null, "XP above the cap accepted.");
        other.Experience = cap - 1;
        Require(Read(other, other, 100) == null, "XP below the cap accepted at level 100.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
