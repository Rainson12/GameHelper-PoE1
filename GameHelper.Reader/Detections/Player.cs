#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using GameHelper.RemoteEnums;
using GameHelper.RemoteObjects.Components;
using GameOffsets.Natives;
using GameOffsets.Objects.Components;
using GameOffsets.Objects.FilesStructures;

namespace GameHelper.Detections;

public static partial class GameDetections
{
    /// <summary>
    /// Read actor entries directly. The overlay dictionary is keyed by name, which would merge
    /// duplicate skills. XP has separate level, attribute and ownership checks.
    /// </summary>
    public static PlayerFacts ReadPlayer()
    {
        var player = Core.States.InGameStateObject.CurrentAreaInstance.Player;
        var owner = player.Address;
        var reader = Core.Process.Handle;
        const GameStats levelStat = (GameStats)1; // 330.11 GameStat.Level
        int? characterLevel = player.IsValid && player.TryGetComponent<Stats>(out var stats) &&
            stats.IsParentValid(owner) && stats.AllStats.TryGetValue(levelStat, out var value) &&
            value is >= 1 and <= 100 ? value : null;

        var experience = ReadExperience(characterLevel);
        var initialBar = ReadBar();
        if (owner <= 0 || !player.TryGetComponentAddress("Actor", out var address) ||
            !reader.TryReadMemory(address, out ActorOffset actor) || actor.Header.EntityPtr != owner)
            return new(characterLevel, experience, [], false);

        var stable = TryVector(actor.ActiveSkillsPtr, 512, out ActiveSkillStructure[] skills) && skills.Length > 0;
        var actorIds = new uint[skills.Length];
        var rows = new PlayerSkillRow[skills.Length];
        var complete = true;
        var action = default(ActorActionStruct);
        if (actor.CurrentActionPtr > 0)
            reader.TryReadMemory(actor.CurrentActionPtr, out action);
        var usage = stable ? ReadUsage(in actor, in actor) : default;
        for (var i = 0; stable && i < skills.Length; i++)
        {
            if (!TryPlayerSkill(skills[i].ActiveSkillPtr, out var observed))
            {
                stable = false;
                break;
            }

            var skill = observed.Details;
            // Internal actions still participate in slot collision detection.
            actorIds[i] = skill.UnknownIdAndEquipmentInfo;
            ref var row = ref rows[i];
            row.EffectRow = skill.GrantedEffectsPerLevelDatRow;
            row.Restricted = skill.CannotBeUsed;
            if (row.EffectRow == 0)
                continue;
            if (!reader.TryReadMemory(row.EffectRow, out GrantedEffectsPerLevelDatOffset level) ||
                !reader.TryReadMemory(level.GrantedEffectDatPtr, out GrantedEffectsDatOffset effect) ||
                !reader.TryReadMemory(level.GrantedEffectDatPtr, out nint nameAddress) ||
                ReadId(nameAddress) is not { } name)
            {
                complete = false;
                continue;
            }

            row.Name = name;
            row.SoulKey = effect.ActiveSkillDatPtr;
            row.CostBefore = ReadCost(observed.StatsPtr);
        }

        // A pointer list alone misses in-place replacement. Recheck even unnamed rows,
        // without repeating the metadata chain or sampling timers for each skill.
        for (var i = 0; stable && i < skills.Length; i++)
        {
            stable = TryPlayerSkill(skills[i].ActiveSkillPtr, out var check) &&
                rows[i].Confirm(actorIds[i], in check.Details);
            if (stable && rows[i].CostBefore is { } cost && cost.Stats == check.StatsPtr)
                rows[i].Costs = StableCost(cost, ReadCost(check.StatsPtr));
        }

        if (!player.IsValid || player.Address != owner ||
            !reader.TryReadMemory(address, out ActorOffset last) || last.Header.EntityPtr != owner)
            return new(characterLevel, experience, [], false);
        int? animationId = actor.AnimationId == last.AnimationId ? actor.AnimationId : null;
        var animation = animationId.HasValue ? Enum.GetName((Animation)animationId.Value) : null;
        if (!stable || !SamePlayerVector(actor.ActiveSkillsPtr, last.ActiveSkillsPtr) ||
            !TryVector(last.ActiveSkillsPtr, 512, out ActiveSkillStructure[] after) ||
            !after.Select(s => s.ActiveSkillPtr).SequenceEqual(skills.Select(s => s.ActiveSkillPtr)))
            return new(characterLevel, experience, [], false) { AnimationId = animationId, Animation = animation };

        var finalUsage = ReadUsage(in actor, in last);
        var finalAction = default(ActorActionStruct);
        if (last.CurrentActionPtr > 0 && last.CurrentActionPtr == actor.CurrentActionPtr)
            reader.TryReadMemory(last.CurrentActionPtr, out finalAction);
        var selected = PlayerSelection(skills, rows, actor.CurrentActionPtr, last.CurrentActionPtr,
            action.ActiveSkillPtr, finalAction.ActiveSkillPtr);

        var result = new List<SkillFact>(skills.Length);
        for (var i = 0; i < skills.Length; i++)
        {
            ref var row = ref rows[i];
            if (row.Name is not { } name)
                continue;
            var id = actorIds[i];
            bool? casting = selected.HasValue ? selected.Value == i : null;
            var state = PlayerReadiness(id, row.SoulKey, selected.HasValue, row.Restricted, usage, finalUsage);
            result.Add(new(name, id, null, state.Ready, casting == true ? finalAction.UseStage : 0,
                row.TotalUses, state.Used, state.Max, state.Souls, state.Required, null)
            {
                Casting = casting,
                ActorStage = row.Stage,
                Costs = row.Costs,
            });
        }

        var current = result.Find(skill => skill.Casting == true);
        var mapped = ApplyBar(initialBar, ReadBar(), actorIds, result.ToArray());
        return new(characterLevel, experience, mapped.Skills, complete && result.Count > 0)
        {
            SkillBarKnown = mapped.Known,
            UnnamedPrimaryId = complete ? mapped.UnnamedPrimaryId : null,
            AnimationId = animationId,
            Animation = animation,
            CastingSkillId = current?.Id,
            CastingSkillName = current?.Name,
        };
    }

    // The optional stats pointer follows the original skill details. A read failure
    // in the tail may still allow us to identify this actor and its current selection.
    private static bool TryPlayerSkill(nint address, out PlayerSkillObservation observation)
    {
        var reader = Core.Process.Handle;
        if (reader.TryReadMemory(address, out observation)) return true;
        observation = default;
        return reader.TryReadMemory(address, out observation.Details);
    }

    internal struct PlayerSkillRow
    {
        internal nint EffectRow, SoulKey;
        internal string? Name;
        internal bool? Restricted;
        internal int Stage, TotalUses;
        internal CostSample? CostBefore;
        internal SkillCostFact? Costs;

        internal bool Confirm(uint id, in ActiveSkillDetails check)
        {
            if (id != check.UnknownIdAndEquipmentInfo || EffectRow < 0 ||
                EffectRow != check.GrantedEffectsPerLevelDatRow)
                return false;
            if (Restricted != check.CannotBeUsed)
                Restricted = null;
            Stage = check.UseStage & byte.MaxValue;
            TotalUses = check.TotalUses;
            return true;
        }
    }

    // -1 means no action. An unclassified internal action can accompany a stable
    // run, so retain motion and slot evidence but leave Casting and Ready unknown.
    internal static int? PlayerSelection(ReadOnlySpan<ActiveSkillStructure> skills, ReadOnlySpan<PlayerSkillRow> rows,
        nint before, nint after, nint selected, nint confirmed)
    {
        if (before == 0 && after == 0)
            return -1;
        if (before <= 0 || before != after || selected != confirmed || skills.Length != rows.Length ||
            !UniqueActionSkill(skills, selected))
            return null;
        for (var i = 0; i < skills.Length; i++)
            if (skills[i].ActiveSkillPtr == selected && rows[i].Name != null)
                return i;
        return null;
    }

    internal readonly record struct PlayerUsage(ActiveSkillCooldown[]? Cooldowns, VaalSoulStructure[]? Souls);

    private static PlayerUsage ReadUsage(in ActorOffset initial, in ActorOffset current) => new(
        SamePlayerVector(initial.CooldownsPtr, current.CooldownsPtr) &&
        TryVector(current.CooldownsPtr, 512, out ActiveSkillCooldown[] cooldowns) ? cooldowns : null,
        SamePlayerVector(initial.VaalSoulsPtr, current.VaalSoulsPtr) &&
        TryVector(current.VaalSoulsPtr, 512, out VaalSoulStructure[] souls) ? souls : null);

    internal static bool SamePlayerVector(StdVector a, StdVector b) =>
        a.First == b.First && a.Last == b.Last && a.End == b.End;

    // Compare the matching resource state only. The cooldown timer, padding and
    // unrelated skills can change between copies without invalidating this skill.
    internal static (bool? Ready, int? Used, int? Max, int? Souls, int? Required) PlayerReadiness(
        uint id, nint soulKey, bool selectionKnown, bool? restricted, PlayerUsage before, PlayerUsage after)
    {
        var cooldown = CooldownFor(before.Cooldowns, id);
        if (!Nullable.Equals(cooldown, CooldownFor(after.Cooldowns, id)))
            cooldown = null;
        var souls = SoulsFor(before.Souls, soulKey);
        if (!Nullable.Equals(souls, SoulsFor(after.Souls, soulKey)))
            souls = null;

        // The old weapon bit is false even on equipped spells. Readiness covers
        // observed actor restrictions only, never inferred weapon compatibility.
        bool? ready = null;
        if (selectionKnown && restricted.HasValue && cooldown.HasValue && souls.HasValue)
            ready = !restricted.Value && !(cooldown.Value.Used >= cooldown.Value.Max) &&
                !(souls.Value.Current < souls.Value.Required);
        return (ready, cooldown?.Used, cooldown?.Max, souls?.Current, souls?.Required);
    }

    // A verified absence has empty fields. A failed or contradictory read has no tuple.
    private static (int? DataId, int? Used, int? Max)? CooldownFor(ActiveSkillCooldown[]? entries, uint id)
    {
        if (entries == null)
            return null;
        (int? DataId, int? Used, int? Max) result = (null, null, null);
        foreach (ref readonly var cd in entries.AsSpan())
        {
            if (cd.UnknownIdAndEquipmentInf0 != id)
                continue;
            if (result.Max.HasValue || cd.MaxUses <= 0 || !TryCooldownCount(cd.CooldownsList, out var used) ||
                used > cd.MaxUses)
                return null;
            result = (cd.ActiveSkillsDatId, used, cd.MaxUses);
        }
        return result;
    }

    private static (int? Current, int? Required)? SoulsFor(VaalSoulStructure[]? entries, nint key)
    {
        if (entries == null || key <= 0)
            return null;
        (int? Current, int? Required) result = (null, null);
        foreach (ref readonly var vaal in entries.AsSpan())
        {
            if (vaal.ActiveSkillsDatPtr <= 0)
                return null;
            if (vaal.ActiveSkillsDatPtr != key)
                continue;
            if (result.Required.HasValue || vaal.RequiredSouls <= 0 || vaal.CurrentSouls < 0)
                return null;
            result = (vaal.CurrentSouls, vaal.RequiredSouls);
        }
        return result;
    }

    private static bool TryCooldownCount(StdVector vector, out int used)
    {
        var bytes = (long)vector.Last - (long)vector.First;
        used = (int)(bytes / 16);
        return vector.First >= 0 && vector.Last >= vector.First && vector.End >= vector.Last &&
            bytes is >= 0 and <= 16 * 1024 && bytes % 16 == 0 && (vector.First != 0 || vector.End == 0);
    }

    // Only metadata identifiers are expected at these pointers, never localized text or player names.
    private static string? ReadId(nint address)
    {
        if (address <= 0)
            return null;
        var value = Core.Process.Handle.ReadUnicodeString(address);
        return value.Length > 0 && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.')
            ? value
            : null;
    }
}
