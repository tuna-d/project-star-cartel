using System;
using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;

namespace StarCartel.Presentation
{
    /// <summary>What the screen says about the sky right now.</summary>
    public struct SkyConditions
    {
        /// <summary>Reduce Motion: no ship is planned, and the ships in the sky are gone.</summary>
        public bool ReduceMotion;

        /// <summary>
        /// The Payment Ledger or a choice panel is open. Dogfights (not planned yet) never start while it is; ambient passes,
        /// which are calm, carry on.
        /// </summary>
        public bool DecisionOpen;
    }

    /// <summary>One ship of a pass: where it flies relative to the pass's leader.</summary>
    public readonly struct PlannedShip
    {
        public readonly ShipKind Kind;

        /// <summary>How far behind the leader along the flight, as a share of the screen width.</summary>
        public readonly float Behind;

        /// <summary>How far from the leader across the lane, as a share of the lane's height (down is positive).</summary>
        public readonly float Across;

        public PlannedShip(ShipKind kind, float behind, float across)
        {
            Kind = kind;
            Behind = behind;
            Across = across;
        }
    }

    /// <summary>
    /// An ambient pass: ships crossing a lane together. Straight across, from off-screen to off-screen. Lengths are shares of
    /// the screen (the width along the flight, the lane's height across), so the pass is the same on any screen.
    /// </summary>
    public sealed class SkyPass
    {
        /// <summary>How far past the screen edge the leader starts and ends, as a share of the screen width.</summary>
        public const float Margin = 0.12f;

        public int Id { get; }
        public IReadOnlyList<PlannedShip> Ships { get; }

        /// <summary>+1 flies left to right, -1 right to left.</summary>
        public int Direction { get; }

        public SkyLane Lane { get; }

        /// <summary>The leader's height in the lane, 0 at its top and 1 at its bottom.</summary>
        public float Height { get; }

        /// <summary>Screen widths per second.</summary>
        public float Speed { get; }

        /// <summary>Seconds until the last ship is off-screen.</summary>
        public float Duration { get; }

        public SkyPass(int id, IReadOnlyList<PlannedShip> ships, int direction, SkyLane lane, float height, float speed)
        {
            Id = id;
            Ships = ships;
            Direction = direction;
            Lane = lane;
            Height = height;
            Speed = speed;
            Duration = (1f + 2f * Margin + ships.Max(s => s.Behind)) / speed;
        }

        /// <summary>The ship's place along the screen <paramref name="elapsed"/> seconds in: 0 at the left edge, 1 at the right.</summary>
        public float AlongAt(float elapsed, PlannedShip ship)
        {
            var leader = Direction > 0 ? -Margin : 1f + Margin;
            return leader + Direction * (Speed * elapsed - ship.Behind);
        }
    }

    /// <summary>
    /// Decides what flies in the sky of the game screen. Pure: the random numbers and the passing time come from outside, and
    /// it knows nothing of the screen but its <see cref="SkyConditions"/>. It plans the ambient passes (a flight of Fighters,
    /// a pair of Interceptors, a lone Bomber, Corvette, Scout or Cruiser) and counts the places the sky has taken: at most
    /// three ships at once (a pair of Drones is one), and never two big ships. Dogfights and the Carrier add their ships
    /// with <see cref="Occupy"/> and <see cref="CanFit"/>, so these limits hold for them as well.
    /// </summary>
    public sealed class SkyTrafficPlanner
    {
        public const int MaxShips = 3;

        private sealed class Group
        {
            public int Id;
            public int Places;
            public bool Big;
            public float Remaining;
        }

        private readonly IRandom _random;
        private readonly List<Group> _groups = new List<Group>();
        private int _nextId = 1;
        private float _untilAmbient;

        public SkyTrafficPlanner(IRandom random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _untilAmbient = Range(3f, 6f);
        }

        /// <summary>The places taken in the sky right now (a pair of Drones is one).</summary>
        public int ShipsInSky => _groups.Sum(g => g.Places);

        public bool BigShipInSky => _groups.Any(g => g.Big);

        /// <summary>The places a Drone pair counts as: all Drones of a group are one place, every other ship its own.</summary>
        public static int PlacesOf(IEnumerable<ShipKind> ships)
        {
            var list = ships.ToList();
            return list.Count(k => k != ShipKind.Drone) + (list.Contains(ShipKind.Drone) ? 1 : 0);
        }

        /// <summary>Whether <paramref name="places"/> more places, one of them a big ship if <paramref name="big"/>, fit in the sky.</summary>
        public bool CanFit(int places, bool big) => ShipsInSky + places <= MaxShips && !(big && BigShipInSky);

        /// <summary>
        /// Takes places in the sky for <paramref name="duration"/> seconds; returns an id to give them back early with
        /// <see cref="Free"/>. The caller checks <see cref="CanFit"/> first.
        /// </summary>
        public int Occupy(int places, bool big, float duration)
        {
            var group = new Group { Id = _nextId++, Places = places, Big = big, Remaining = duration };
            _groups.Add(group);
            return group.Id;
        }

        public void Free(int id) => _groups.RemoveAll(g => g.Id == id);

        /// <summary>Lets <paramref name="dt"/> seconds pass and returns the passes that start now.</summary>
        public IReadOnlyList<SkyPass> Step(float dt, SkyConditions conditions)
        {
            if (conditions.ReduceMotion)
            {
                _groups.Clear();
                _untilAmbient = Range(4f, 8f);
                return Array.Empty<SkyPass>();
            }
            foreach (var group in _groups) group.Remaining -= dt;
            _groups.RemoveAll(g => g.Remaining <= 0f);

            var started = new List<SkyPass>();
            _untilAmbient -= dt;
            if (_untilAmbient <= 0f)
            {
                var pass = PlanAmbient();
                _untilAmbient = pass != null ? Range(12f, 22f) : 3f;
                if (pass != null) started.Add(pass);
            }
            return started;
        }

        private enum Ambient { Flight, Interceptors, Bomber, Corvette, Scout, Cruiser }

        /// <summary>Weights of the ambient passes; the Cruiser is rare, the Scout common.</summary>
        private static readonly (Ambient Kind, int Weight)[] AmbientWeights =
        {
            (Ambient.Flight, 3), (Ambient.Interceptors, 2), (Ambient.Bomber, 2), (Ambient.Corvette, 2), (Ambient.Scout, 2), (Ambient.Cruiser, 1),
        };

        private SkyPass PlanAmbient()
        {
            var room = MaxShips - ShipsInSky;
            var options = AmbientWeights.Where(o => Fits(o.Kind, room)).ToList();
            if (options.Count == 0) return null;
            var pick = _random.NextInt(options.Sum(o => o.Weight));
            var kind = options.First(o => (pick -= o.Weight) < 0).Kind;

            var direction = _random.NextInt(2) == 0 ? 1 : -1;
            var height = Range(0.08f, 0.8f);
            List<PlannedShip> ships;
            float speed;
            switch (kind)
            {
                case Ambient.Flight:
                {
                    var count = Math.Min(room, _random.NextInt(2) == 0 ? 2 : 3);
                    ships = Enumerable.Range(0, count)
                        .Select(i => new PlannedShip(ShipKind.Fighter, i * 55f / 1920f, (i % 2 == 1 ? 0.05f : -0.01f) + i * 0.017f)).ToList();
                    speed = Range(230f, 280f) / 1920f;
                    break;
                }
                case Ambient.Interceptors:
                    ships = new List<PlannedShip>
                    {
                        new PlannedShip(ShipKind.Interceptor, 0f, 0f),
                        new PlannedShip(ShipKind.Interceptor, 70f / 1920f, 0.06f),
                    };
                    speed = Range(380f, 440f) / 1920f;
                    break;
                case Ambient.Bomber:
                    ships = Single(ShipKind.Bomber);
                    speed = Range(140f, 160f) / 1920f;
                    break;
                case Ambient.Corvette:
                    ships = Single(ShipKind.Corvette);
                    speed = Range(100f, 120f) / 1920f;
                    break;
                case Ambient.Scout:
                    ships = Single(ShipKind.Scout);
                    speed = Range(360f, 420f) / 1920f;
                    break;
                default:
                    ships = Single(ShipKind.Cruiser);
                    speed = Range(35f, 50f) / 1920f;
                    break;
            }
            var pass = new SkyPass(_nextId++, ships, direction, SkyLane.Upper, height, speed);
            _groups.Add(new Group
            {
                Id = pass.Id,
                Places = PlacesOf(ships.Select(s => s.Kind)),
                Big = ships.Any(s => ShipSpecs.IsBig(s.Kind)),
                Remaining = pass.Duration,
            });
            return pass;
        }

        private bool Fits(Ambient kind, int room)
        {
            switch (kind)
            {
                case Ambient.Flight:
                case Ambient.Interceptors: return room >= 2;
                case Ambient.Cruiser: return room >= 1 && !BigShipInSky;
                default: return room >= 1;
            }
        }

        private static List<PlannedShip> Single(ShipKind kind) => new List<PlannedShip> { new PlannedShip(kind, 0f, 0f) };

        private float Range(float min, float max) => min + (max - min) * (_random.NextInt(1 << 20) / (float)(1 << 20));
    }
}
