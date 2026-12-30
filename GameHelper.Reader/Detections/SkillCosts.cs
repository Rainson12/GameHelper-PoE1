#nullable enable
using System;
using GameOffsets.Natives;
using GameOffsets.Objects.Components;

namespace GameHelper.Detections;

/// <summary>Per-use stat values. Missing amounts were absent in the sparse table, not measured zeros.</summary>
public sealed record SkillCostFact(int? Mana, int? Life, int? Shield, int? Rage,
    bool LifeInsteadOfMana, bool Lifetap, bool Instant, bool OtherCost);

public static partial class GameDetections
{
    internal readonly record struct CostSample(nint Stats, StdVector Rows, SkillCostFact Values);

    private static CostSample? ReadCost(nint address)
    {
        if (address <= 0 ||
            !Core.Process.Handle.TryReadMemory(address, out StatsStructInternal data) ||
            !TryVector(data.Stats,512,out StatArrayStruct[] rows) || ParseCost(rows) is not { } cost)
            return null;
        return new(address,data.Stats,cost);
    }

    // Bracketed by two actor reads. A changing pointer, vector or cost invalidates only this skill.
    internal static SkillCostFact? StableCost(CostSample? first, CostSample? last) =>
        first is { } a && last is { } b && a.Stats > 0 && a.Stats == b.Stats &&
        SamePlayerVector(a.Rows,b.Rows) && a.Values == b.Values ? a.Values : null;

    // IDs from the local 330.11 GameStat enum. Reject malformed or duplicate rows before
    // interpreting absence in the sorted sparse table. Do not infer a cost from damage or DPS.
    internal static SkillCostFact? ParseCost(ReadOnlySpan<StatArrayStruct> entries)
    {
        if (entries.Length is 0 or > 512) return null;
        int previous = 0;
        int? mana = null, life = null, shield = null, rage = null;
        bool instead = false, lifetap = false, instant = false, other = false;
        foreach (ref readonly var stat in entries)
        {
            if (stat.key <= previous || stat.key > ushort.MaxValue) return null;
            previous = stat.key;
            int value = stat.value;
            switch (stat.key)
            {
                case 11884: mana = value; break; // ManaCost
                case 14173: life = value; break; // LifeCost
                case 15009: shield = value; break; // EsCost
                case 14208: rage = value; break; // RageCost
                case 8291: // SkillIsInstant
                    if (value is not (0 or 1)) return null;
                    instant = value == 1;
                    break;
                case 14197: // SkillCostLifeInsteadOfMana
                case 14199: // BaseSkillCostLifeInsteadOfMana
                    if (value is not (0 or 1)) return null;
                    instead |= value == 1;
                    break;
                case 14246: // SupportLifetapSpentLifeThreshold
                    if (value < 0) return null;
                    lifetap = value > 0;
                    break;
                // Reservations and cost exceptions, channelled skills, costs over time,
                // alternate payments and partial conversions need separate handling.
                case 846 or 1987 or 2959 or 4209 or 6459 or 7847 or 11954 or 12316 or
                     >= 14175 and <= 14178 or 14181 or 14182 or 14186 or 14188 or 14211 or 14213 or
                     >= 14847 and <= 14854 or >= 14919 and <= 14922 or >= 15586 and <= 15591 or
                     17705 or 17706 or 20995 or 21154 or >= 21602 and <= 21607 or 21644:
                    other |= value != 0;
                    break;
            }
        }

        if (mana < 0 || life < 0 || shield < 0 || rage < 0) return null;
        return new(mana,life,shield,rage,instead,lifetap,instant,other);
    }
}
