namespace StarCartel.GameCore
{
    /// <summary>
    /// A Wildcard Planet that changed hands and waits for its receiver to choose a Star System, after the receivers
    /// asked before them (see <see cref="PlacementDecision"/>).
    /// </summary>
    public sealed class ReceivedPlanet
    {
        public PlayerId Receiver { get; }
        public Card Card { get; }

        /// <summary>The Star System it left, where it stays if the game ends before its receiver is asked.</summary>
        public StarSystemId From { get; }

        public ReceivedPlanet(PlayerId receiver, Card card, StarSystemId from)
        {
            Receiver = receiver;
            Card = card;
            From = from;
        }
    }
}
