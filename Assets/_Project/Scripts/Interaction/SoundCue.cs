namespace StarCartel.Interaction
{
    /// <summary>
    /// The sound effects the game can play. <see cref="Feedback"/> decides which one a moment plays; the audio service looks
    /// each up in its cue table. Values are only added at the end, as the cue table stores them by number.
    /// </summary>
    public enum SoundCue
    {
        ButtonHover,
        ButtonPress,

        /// <summary>Cards drawn or dealt.</summary>
        CardDraw,

        /// <summary>A card played to a Vault, or an action card played that has no sound of its own.</summary>
        CardPlay,

        /// <summary>A Planet or add-on placed, or a Planet moved on the Table.</summary>
        CardPlace,

        CardDiscard,
        CrystalsPaid,
        CrystalsReceived,
        TaxLevy,
        SystemInvasion,
        SpySatellite,
        PlanetSwap,
        RaiseShields,
        Bounty,
        GalacticGala,
        CompleteSystem,
        TurnStart,

        /// <summary>An opponent arrived at Match Point.</summary>
        MatchPoint,

        /// <summary>One second of the Turn Timer's last ten went by.</summary>
        TurnTimerTick,
    }
}
