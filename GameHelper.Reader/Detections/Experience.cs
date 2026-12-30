#nullable enable
using System.Collections.Generic;
using GameHelper.RemoteEnums;
using GameHelper.RemoteObjects.Components;
using GameOffsets.Objects.Components;
using GameOffsets.Objects.States.InGameState;

namespace GameHelper.Detections;

public static partial class GameDetections
{
    private static long? ReadExperience(int? characterLevel)
    {
        if (characterLevel is not (>= 1 and <= 100))
            return null;

        var area = Core.States.InGameStateObject.CurrentAreaInstance;
        var player = area.Player;
        var owner = player.Address;
        var reader = Core.Process.Handle;
        if (area.Address <= 0 || owner <= 0 ||
            !player.TryGetComponentAddress("Player", out var address) ||
            !reader.TryReadMemory(address, out PlayerProgressOffsets first) ||
            !player.TryGetComponent<Stats>(out var stats) || !stats.IsParentValid(owner) ||
            !player.TryGetComponentAddress("Stats", out var statsAddress) || statsAddress != stats.Address ||
            !reader.TryReadMemory(address, out PlayerProgressOffsets last) ||
            !reader.TryReadMemory(area.Address + OwnerOffset, out LocalPlayerStruct current) ||
            current.LocalPlayerPtr != owner || !player.IsValid || player.Address != owner)
            return null;

        return VerifiedExperience(owner, characterLevel, stats.AllStats, in first, in last);
    }

    // Only the accumulated unsigned XP value leaves the reader. Both attribute triples
    // must independently match the owned Stats component (330.11 GameStat IDs).
    internal static long? VerifiedExperience(nint owner, int? characterLevel, IReadOnlyDictionary<GameStats, int> stats,
        in PlayerProgressOffsets first, in PlayerProgressOffsets last)
    {
        if (owner <= 0 || first.Header.EntityPtr != owner || last.Header.EntityPtr != owner ||
            characterLevel is not int level || level is < 1 or > 100 ||
            !stats.TryGetValue((GameStats)1, out var statLevel) || statLevel != level ||
            first.Level != level || last.Level != level || first.Experience != last.Experience ||
            !ExperienceTable.Matches(level, first.Experience) ||
            !AttributeMatches(stats, 575, first.Strength, first.StrengthCopy, last.Strength, last.StrengthCopy) ||
            !AttributeMatches(stats, 581, first.Dexterity, first.DexterityCopy, last.Dexterity, last.DexterityCopy) ||
            !AttributeMatches(stats, 578, first.Intelligence, first.IntelligenceCopy, last.Intelligence, last.IntelligenceCopy))
            return null;
        return first.Experience;
    }

    // The upper bound filters implausible reads without asserting a game limit.
    private static bool AttributeMatches(IReadOnlyDictionary<GameStats, int> stats, int id,
        int first, int firstCopy, int last, int lastCopy) =>
        first is > 0 and <= ushort.MaxValue && stats.TryGetValue((GameStats)id, out var value) &&
        first == value && firstCopy == value && last == value && lastCopy == value;
}
