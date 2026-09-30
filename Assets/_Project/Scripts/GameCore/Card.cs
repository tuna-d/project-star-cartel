namespace StarCartel.GameCore
{
    /// <summary>One physical card in a game: a definition plus an id that tells copies of the same definition apart.</summary>
    public sealed class Card
    {
        public int InstanceId { get; }
        public CardDefinition Definition { get; }

        public Card(int instanceId, CardDefinition definition)
        {
            InstanceId = instanceId;
            Definition = definition;
        }

        public override string ToString() => $"{Definition.Id}#{InstanceId}";
    }
}
