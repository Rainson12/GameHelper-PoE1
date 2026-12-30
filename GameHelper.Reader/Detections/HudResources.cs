#nullable enable
using System;

namespace GameHelper.Detections;

public static partial class GameDetections
{
    private static HudResources ReadResources(UiNode[] hud, UiNode skills)
    {
        if (Core.GHSettings.EnableControllerMode || hud.Length == 0)
            return new();

        var experience = Find(hud, "experience_bar");
        var left = Children(Find(hud, "HUDLeft"));
        var lifeOrb = Find(hud, "life_orb");
        var manaOrb = Find(hud, "mana_orb");
        var player = Core.States.InGameStateObject.CurrentAreaInstance.Player;
        var owner = player.Address;
        var owned = player.TryGetComponentAddress("Life", out var component);
        var life = ReadOrb(lifeOrb, includeShield: true);
        var mana = ReadOrb(manaOrb, includeShield: false);
        // Keep the label values independent of the model's current/total values so
        // callers can detect a discrepancy. Require the same player and Life owner.
        var current = Core.States.InGameStateObject.CurrentAreaInstance.Player;
        var stable = owned && current.Address == owner &&
            current.TryGetComponentAddress("Life", out var after) && component == after;
        return new()
        {
            ExperienceBar = experience.Children.TotalElements(8) == 0 ? Bounds(experience) : null,
            LifeOrb = Bounds(lifeOrb),
            ManaOrb = Bounds(manaOrb),
            LifeLabel = life.Label,
            ManaLabel = mana.Label,
            ShieldLabel = life.Shield,
            Flasks = Bounds(Find(left, "flask_bar")),
            Menu = Bounds(Find(left, "menu_button")),
            Skills = Bounds(skills),
            Life = stable ? life.Value : null,
            Mana = stable ? mana.Value : null,
        };
    }

    private static (UiBounds? Label, UiBounds? Shield, HudResourceValue? Value) ReadOrb(UiNode orb, bool includeShield)
    {
        // Only these descendants under the named orbs supplied verified numeric labels.
        var rows = OrbChild(OrbChild(orb, 0), 0);
        var shield = includeShield ? Bounds(OrbChild(OrbChild(rows, 3), 1)) : null;
        var row = OrbChild(rows, 4);
        var label = OrbChild(row, 1);
        var bounds = Bounds(label);
        if (bounds == null)
            return (null, shield, null);

        var text = ReadLabelText(label);
        var value = ParseResource(text);
        if (value == null)
            return (bounds, shield, null);
        var check = OrbChild(row, 1);
        return (bounds, shield, check.Address == label.Address && ReadLabelText(check) == text ? value : null);
    }

    private static UiNode OrbChild(UiNode parent, int index)
    {
        // Children() can skip unreadable entries. Index the original vector so a
        // missing sibling cannot silently turn a different label into a life value.
        return parent.Visible && TryVector(parent.Children, 512, out nint[] children) &&
            (uint)index < children.Length && TryNode(children[index], parent.Address, true, out var child) &&
            child.Visible ? child : default;
    }

    internal static HudResourceValue? ParseResource(string? text)
    {
        // Exact integer pair with optional groups of three separated by dots.
        if (text == null || text.Length is < 3 or > 27)
            return null;
        var slash = text.IndexOf('/');
        return slash > 0 && TryResourceNumber(text.AsSpan(0, slash), out int current) &&
            TryResourceNumber(text.AsSpan(slash + 1), out int total) && total > 0 && current <= total
            ? new(current, total) : null;
    }

    private static bool TryResourceNumber(ReadOnlySpan<char> digits, out int value)
    {
        value = 0;
        if (digits.Length is < 1 or > 13 || digits.Length > 1 && digits[0] == '0')
            return false;
        int dot = digits.IndexOf('.');
        if (dot is 0 or > 3)
            return false;
        for (int i = 0; i < digits.Length; i++)
        {
            if (dot >= 0 && (digits.Length - i) % 4 == 0)
            {
                if (digits[i] != '.') return false;
                continue;
            }

            int digit = digits[i] - '0';
            if ((uint)digit > 9 || value > (int.MaxValue - digit) / 10)
                return false;
            value = value * 10 + digit;
        }
        return true;
    }
}
