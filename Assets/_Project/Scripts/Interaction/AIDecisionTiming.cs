using System.Globalization;

namespace StarCartel.Interaction
{
    /// <summary>How long one AI Player decision took and which policy made it, for the developer tools' timing log.</summary>
    public sealed class AIDecisionTiming
    {
        public string Policy { get; }
        public double Milliseconds { get; }

        public AIDecisionTiming(string policy, double milliseconds)
        {
            Policy = policy;
            Milliseconds = milliseconds;
        }

        /// <summary>One greppable line: <c>[AI timing] policy=HardPolicy ms=12.3</c>.</summary>
        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "[AI timing] policy={0} ms={1:0.0}", Policy, Milliseconds);
    }
}
