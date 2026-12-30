namespace GameHelper.RemoteObjects.UiElement
{
    using System;
    using System.Collections.Generic;
    using GameHelper.Cache;
    using GameOffsets.Objects.UiElement;
    using ImGuiNET;

    /// <summary>
    ///     Reads a card in the Augury selection window.
    /// </summary>
    public class AuguryCardUiElement : UiElementBase
    {
        internal AuguryCardUiElement(IntPtr address, UiElementParents parents)
            : base(address, parents) { }

        /// <summary>Gets the card identifier.</summary>
        public string CardId { get; private set; } = string.Empty;

        /// <summary>Gets the card's display name.</summary>
        public string CardName { get; private set; } = string.Empty;

        /// <summary>Gets the tier of the card.</summary>
        public int Tier { get; private set; }

        /// <summary>Gets the possible outcomes for this card.</summary>
        public List<AuguryReward> Rewards { get; private set; } = new();

        /// <summary>Gets the address of the card's data row.</summary>
        public IntPtr CardRow { get; private set; }

        internal static bool LooksLikeCard(IntPtr address)
        {
            var reader = Core.Process.Handle;
            var data = reader.ReadMemory<AuguryCardUiElementOffset>(address);
            if (data.CardDatRow == IntPtr.Zero || data.TierDatRow == IntPtr.Zero)
            {
                return false;
            }

            var id = reader.ReadUnicodeString(reader.ReadMemory<AuguryCardsDatOffsets>(data.CardDatRow).IdPtr);
            return id.Length >= 3 && id.Length <= 40 && IsPlainId(id);
        }

        /// <inheritdoc />
        internal override void ToImGui()
        {
            base.ToImGui();
            ImGui.Text($"Fate: {this.CardName} ({this.CardId}), Tier {this.Tier}");
            foreach (var reward in this.Rewards)
            {
                ImGui.Text($"  {reward.Id} (set {reward.ComboSize}): {reward.Description}");
            }
        }

        /// <inheritdoc />
        protected override void CleanUpData()
        {
            base.CleanUpData();
            this.CardId = string.Empty;
            this.CardName = string.Empty;
            this.Tier = 0;
            this.Rewards = new();
            this.CardRow = IntPtr.Zero;
        }

        /// <inheritdoc />
        protected override void UpdateData(bool hasAddressChanged)
        {
            var reader = Core.Process.Handle;
            var data = reader.ReadMemory<AuguryCardUiElementOffset>(this.Address);
            this.UpdateData(data.UiElementBase, hasAddressChanged);
            this.CardRow = data.CardDatRow;
            if (data.CardDatRow == IntPtr.Zero)
            {
                this.CardId = this.CardName = string.Empty;
                this.Tier = 0;
                this.Rewards = new();
                return;
            }

            var card = reader.ReadMemory<AuguryCardsDatOffsets>(data.CardDatRow);
            this.CardId = reader.ReadUnicodeString(card.IdPtr);
            this.CardName = reader.ReadUnicodeString(card.NamePtr);
            this.Tier = data.TierDatRow == IntPtr.Zero
                ? 0
                : reader.ReadMemory<AuguryCardTiersDatOffsets>(data.TierDatRow).Tier;

            var rewards = new List<AuguryReward>();
            foreach (var row in new[] { data.Reward0DatRow, data.Reward1DatRow, data.Reward2DatRow })
            {
                if (row == IntPtr.Zero)
                {
                    continue;
                }

                var reward = reader.ReadMemory<AuguryRewardOutcomesDatOffsets>(row);
                var id = reader.ReadUnicodeString(reward.IdPtr);
                if (id.Length > 0 && IsPlainId(id))
                {
                    rewards.Add(new AuguryReward(
                        id,
                        (int)Math.Clamp(reward.ComboSize, 1L, 9L),
                        reader.ReadUnicodeString(reward.DescriptionPtr)));
                }
            }

            this.Rewards = rewards;
        }

        private static bool IsPlainId(string id)
        {
            foreach (var character in id)
            {
                if (!char.IsAsciiLetterOrDigit(character))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
