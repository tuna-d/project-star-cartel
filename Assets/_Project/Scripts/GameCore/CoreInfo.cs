namespace StarCartel.GameCore
{
    /// <summary>
    /// GameCore assembly'sinin temel sabitleri. Bu assembly Unity'ye referans vermez
    /// (asmdef: noEngineReferences = true); buraya UnityEngine kullanan kod eklenemez.
    /// </summary>
    public static class CoreInfo
    {
        public const int TotalCardCount = 106;
        public const int StartingHandSize = 5;
        public const int CardsDrawnPerTurn = 2;
        public const int CardsDrawnWithEmptyHand = 5;
        public const int CardsDrawnByWarpJump = 2;
        public const int BountyAmount = 5;
        public const int GalacticGalaAmount = 2;
        public const int SpaceStationTax = 3;
        public const int OrbitalColonyTax = 4;
        public const int MaxPlaysPerTurn = 3;
        public const int MaxHandSizeAtTurnEnd = 7;
        public const int CompleteSystemsToWin = 3;
        public const int MinPlayers = 2;
        public const int MaxPlayers = 5;

        /// <summary>Whether a player with <paramref name="completeSystems"/> counted Complete Systems is at Match Point: one short of winning.</summary>
        public static bool IsMatchPoint(int completeSystems) => completeSystems == CompleteSystemsToWin - 1;

        /// <summary>The Tax an add-on adds to the Complete System it is placed on: Space Station or Orbital Colony.</summary>
        public static int AddOnTaxOf(CardDefinition addOn) => addOn.ActionType == GameCore.ActionType.SpaceStation ? SpaceStationTax : OrbitalColonyTax;
    }
}
