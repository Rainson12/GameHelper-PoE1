#nullable enable
using System;
using GameHelper.RemoteEnums;
using GameHelper.RemoteObjects.States.InGameStateObjects;
using GameOffsets.Objects.Components;
using GameOffsets.Objects.FilesStructures;

namespace GameHelper.Detections;

/// <summary>ActionId is the actor's raw skill instance value, never a global skill identifier.</summary>
public sealed record ActorActionFact(int? AnimationId = null, string? Animation = null, bool? Active = null,
    uint? ActionId = null, string? Skill = null, int? Stage = null);

public static partial class GameDetections
{
    private static readonly ActorActionFact UnknownAction = new();

    /// <summary>Read the selected actor skill without creating or iterating the model's name-keyed skill cache.</summary>
    public static ActorActionFact ReadActorAction(Entity entity)
    {
        var owner = entity.Address;
        if (!entity.TryGetComponentAddress("Actor", out var address))
            return UnknownAction;
        var reader = Core.Process.Handle;
        if (!reader.TryReadMemory(address, out ActorOffset before) || before.Header.EntityPtr != owner)
            return UnknownAction;

        var selected = before.CurrentActionPtr > 0 ? ReadSelectedAction(in before) : null;
        if (!entity.IsValid || entity.Address != owner || !reader.TryReadMemory(address, out ActorOffset after))
            return UnknownAction;
        return ActorEvidence(owner, in before, in after, selected);
    }

    internal static ActorActionFact ActorEvidence(nint owner, in ActorOffset before, in ActorOffset after,
        ActorActionFact? selected)
    {
        if (owner <= 0 || before.Header.EntityPtr != owner || after.Header.EntityPtr != owner)
            return UnknownAction;
        int? animation = before.AnimationId == after.AnimationId ? before.AnimationId : null;
        var name = animation.HasValue ? Enum.GetName((Animation)animation.Value) : null;
        if (before.CurrentActionPtr == 0 && after.CurrentActionPtr == 0)
            return new(animation, name, false);
        if (selected == null || before.CurrentActionPtr <= 0 || before.CurrentActionPtr != after.CurrentActionPtr ||
            before.ActiveSkillsPtr.First != after.ActiveSkillsPtr.First ||
            before.ActiveSkillsPtr.Last != after.ActiveSkillsPtr.Last ||
            before.ActiveSkillsPtr.End != after.ActiveSkillsPtr.End)
            return new(animation, name);
        return selected with { AnimationId = animation, Animation = name };
    }

    private static ActorActionFact? ReadSelectedAction(in ActorOffset actor)
    {
        var reader = Core.Process.Handle;
        if (!reader.TryReadMemory(actor.CurrentActionPtr, out ActorActionStruct action) ||
            action.ActiveSkillPtr <= 0 || !TryVector(actor.ActiveSkillsPtr, 512, out ActiveSkillStructure[] entries) ||
            !UniqueActionSkill(entries, action.ActiveSkillPtr) ||
            !reader.TryReadMemory(action.ActiveSkillPtr, out ActiveSkillDetails skill))
            return null;

        var token = ReadActionToken(skill.GrantedEffectsPerLevelDatRow);
        if (!reader.TryReadMemory(action.ActiveSkillPtr, out ActiveSkillDetails lastSkill) ||
            !TryVector(actor.ActiveSkillsPtr, 512, out ActiveSkillStructure[] after) ||
            !reader.TryReadMemory(actor.CurrentActionPtr, out ActorActionStruct lastAction) ||
            !UniqueActionSkill(after, lastAction.ActiveSkillPtr))
            return null;
        return MatchSelectedAction(action, lastAction, in skill, in lastSkill, token);
    }

    internal static bool UniqueActionSkill(ReadOnlySpan<ActiveSkillStructure> entries, nint selected)
    {
        if (selected <= 0 || entries.Length is < 1 or > 512)
            return false;
        bool found = false;
        foreach (var entry in entries)
        {
            if (entry.ActiveSkillPtr <= 0)
                return false;
            if (entry.ActiveSkillPtr != selected)
                continue;
            if (found)
                return false;
            found = true;
        }

        return found;
    }

    internal static ActorActionFact? MatchSelectedAction(ActorActionStruct before, ActorActionStruct after,
        in ActiveSkillDetails skill, in ActiveSkillDetails lastSkill, string? token)
    {
        if (before.ActiveSkillPtr <= 0 || before.ActiveSkillPtr != after.ActiveSkillPtr ||
            skill.UnknownIdAndEquipmentInfo != lastSkill.UnknownIdAndEquipmentInfo ||
            skill.GrantedEffectsPerLevelDatRow != lastSkill.GrantedEffectsPerLevelDatRow)
            return null;
        // A stage of zero still identifies the selected skill. A stage transition during
        // the copy leaves only the identity known, never an inferred hit or target.
        return new(Active: true, ActionId: skill.UnknownIdAndEquipmentInfo, Skill: token,
            Stage: before.UseStage == after.UseStage ? before.UseStage : null);
    }

    private static string? ReadActionToken(nint row)
    {
        var reader = Core.Process.Handle;
        if (!reader.TryReadMemory(row, out GrantedEffectsPerLevelDatOffset level) ||
            !reader.TryReadMemory(level.GrantedEffectDatPtr, out GrantedEffectsDatOffset effect) ||
            effect.ActiveSkillDatPtr <= 0 || !reader.TryReadMemory(level.GrantedEffectDatPtr, out nint name))
            return null;
        // Only the granted-effect metadata identifier follows this path. Internal actions
        // without such a row can still have a verified actor-local ID.
        return ReadId(name);
    }
}
