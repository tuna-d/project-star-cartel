namespace StarCartel.GameCore
{
    public enum CardKind
    {
        Money,
        Planet,
        DualPlanet,
        RoguePlanet,
        RegionalTaxLevy,
        UniversalTaxLevy,
        Action,
    }

    /// <summary>Action cards other than the Tax Levies.</summary>
    public enum ActionType
    {
        SystemInvasion,
        SpySatellite,
        PlanetSwap,
        Bounty,
        GalacticGala,
        DoubleTax,
        SpaceStation,
        OrbitalColony,
        RaiseShields,
        WarpJump,
    }
}
