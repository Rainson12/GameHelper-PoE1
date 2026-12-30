namespace GameHelper.RemoteObjects.UiElement
{
    /// <summary>
    ///     Describes an outcome available from a set of Augury cards.
    /// </summary>
    /// <param name="Id">The reward identifier.</param>
    /// <param name="ComboSize">The number of matching cards required.</param>
    /// <param name="Description">The in-game reward description.</param>
    public sealed record AuguryReward(string Id, int ComboSize, string Description);
}
