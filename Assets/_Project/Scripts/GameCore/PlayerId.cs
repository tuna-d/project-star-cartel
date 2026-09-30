using System;

namespace StarCartel.GameCore
{
    /// <summary>Seat of a player in a game, 0-based in turn order.</summary>
    public readonly struct PlayerId : IEquatable<PlayerId>
    {
        public int Index { get; }

        public PlayerId(int index) => Index = index;

        public bool Equals(PlayerId other) => Index == other.Index;
        public override bool Equals(object obj) => obj is PlayerId other && Equals(other);
        public override int GetHashCode() => Index;
        public override string ToString() => $"P{Index}";

        public static bool operator ==(PlayerId a, PlayerId b) => a.Equals(b);
        public static bool operator !=(PlayerId a, PlayerId b) => !a.Equals(b);
    }
}
