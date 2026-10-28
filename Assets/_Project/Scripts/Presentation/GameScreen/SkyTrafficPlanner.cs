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
        /// The Payment Ledger or a choice panel is open. Dogfights never start while it is; ambient passes and the Carrier,
        /// which are calm, carry on.
        /// </summary>
        public bool DecisionOpen;

        /// <summary>A portrait screen has no side lanes, so no circling duel beside the Holo Floor.</summary>
        public bool Portrait;
    }

    /// <summary>One ship of a pass: where it flies relative to the pass's leader.</summary>
    public readonly struct PlannedShip
    {
        public readonly ShipKind Kind;

        /// <summary>How far behind the leader along the flight, as a share of the screen width.</summary>
        public readonly float Behind;

        /// <summary>How far from the leader across the lane, as a share of the lane's height (down is positive).</summary>
        public readonly float Across;

        /// <summary>Seconds after the pass starts that the ship appears (ships launched from a hangar come one by one).</summary>
        public readonly float Delay;

        public PlannedShip(ShipKind kind, float behind, float across, float delay = 0f)
        {
            Kind = kind;
            Behind = behind;
            Across = across;
            Delay = delay;
        }
    }

    /// <summary>What a pass is: ambient traffic, the Carrier, or the Fighters the Carrier launches from its hangar.</summary>
    public enum SkyPassRole { Ambient, Carrier, Launch }

    /// <summary>What one <see cref="SkyTrafficPlanner.Step"/> starts.</summary>
    public readonly struct SkyStep
    {
        public readonly IReadOnlyList<SkyPass> Passes;
        public readonly IReadOnlyList<SkyDogfight> Dogfights;

        public SkyStep(IReadOnlyList<SkyPass> passes, IReadOnlyList<SkyDogfight> dogfights)
        {
            Passes = passes;
            Dogfights = dogfights;
        }

        public static readonly SkyStep Nothing = new SkyStep(Array.Empty<SkyPass>(), Array.Empty<SkyDogfight>());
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

        public SkyPassRole Role { get; }

        /// <summary>The Carrier: seconds into its flight when it launches its Fighters.</summary>
        public float LaunchAt { get; }

        /// <summary>A launch: where the ships appear along the screen (the hangar).</summary>
        public float StartAlong { get; }

        public SkyPass(int id, IReadOnlyList<PlannedShip> ships, int direction, SkyLane lane, float height, float speed,
            SkyPassRole role = SkyPassRole.Ambient, float launchAt = -1f, float startAlong = 0f)
        {
            Role = role;
            LaunchAt = launchAt;
            StartAlong = startAlong;
            Id = id;
            Ships = ships;
            Direction = direction;
            Lane = lane;
            Height = height;
            Speed = speed;
            Duration = role == SkyPassRole.Launch
                ? ships.Max(s => s.Delay) + (direction > 0 ? 1f + Margin - startAlong : startAlong + Margin) / speed
                : (1f + 2f * Margin + ships.Max(s => s.Behind)) / speed;
        }

        /// <summary>The ship's place along the screen <paramref name="elapsed"/> seconds in: 0 at the left edge, 1 at the right.</summary>
        public float AlongAt(float elapsed, PlannedShip ship)
        {
            if (Role == SkyPassRole.Launch) return StartAlong + Direction * Speed * (elapsed - ship.Delay);
            var leader = Direction > 0 ? -Margin : 1f + Margin;
            return leader + Direction * (Speed * elapsed - ship.Behind);
        }
    }

    /// <summary>
    /// Decides what flies in the sky of the game screen. Pure: the random numbers and the passing time come from outside, and
    /// it knows nothing of the screen but its <see cref="SkyConditions"/>. It plans the ambient passes (a flight of Fighters,
    /// a pair of Interceptors, a lone Bomber, Corvette, Scout or Cruiser) and counts the places the sky has taken: at most
    /// three ships at once (a pair of Drones is one), and never two big ships. Dogfights (every 40 to 90 s, never while a
    /// decision is open) and the Carrier (every few minutes, launching up to two Fighters on the way) are planned from the
    /// same count, so these limits hold for them as well.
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
        private float _untilDogfight;
        private float _untilCarrier;
        private SkyPass _carrier;
        private float _carrierElapsed;
        private bool _launched;

        public SkyTrafficPlanner(IRandom random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _untilAmbient = Range(3f, 6f);
            _untilDogfight = Range(40f, 90f);
            _untilCarrier = Range(180f, 300f);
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
        public int Occupy(int places, bool big, float duration) => Occupy(places, big, duration, _nextId++);

        private int Occupy(int places, bool big, float duration, int id)
        {
            _groups.Add(new Group { Id = id, Places = places, Big = big, Remaining = duration });
            return id;
        }

        public void Free(int id) => _groups.RemoveAll(g => g.Id == id);

        /// <summary>Lets <paramref name="dt"/> seconds pass and returns the passes and dogfights that start now.</summary>
        public SkyStep Step(float dt, SkyConditions conditions)
        {
            if (conditions.ReduceMotion)
            {
                _groups.Clear();
                _carrier = null;
                _untilAmbient = Range(4f, 8f);
                _untilDogfight = Range(40f, 90f);
                _untilCarrier = Range(180f, 300f);
                return SkyStep.Nothing;
            }
            foreach (var group in _groups) group.Remaining -= dt;
            _groups.RemoveAll(g => g.Remaining <= 0f);

            var passes = new List<SkyPass>();
            var dogfights = new List<SkyDogfight>();
            _untilAmbient -= dt;
            if (_untilAmbient <= 0f)
            {
                var pass = PlanAmbient();
                _untilAmbient = pass != null ? Range(12f, 22f) : 3f;
                if (pass != null) passes.Add(pass);
            }

            if (_carrier != null)
            {
                _carrierElapsed += dt;
                if (_carrierElapsed >= _carrier.Duration) _carrier = null;
                else if (!_launched && _carrierElapsed >= _carrier.LaunchAt)
                {
                    _launched = true;
                    var launch = PlanLaunch(_carrier, _carrierElapsed);
                    if (launch != null) passes.Add(launch);
                }
            }
            else
            {
                _untilCarrier -= dt;
                if (_untilCarrier <= 0f)
                {
                    var pass = PlanCarrier();
                    _untilCarrier = pass != null ? Range(180f, 300f) : 3f;
                    if (pass != null) passes.Add(pass);
                }
            }

            _untilDogfight -= dt;
            if (_untilDogfight <= 0f)
            {
                var fight = conditions.DecisionOpen ? null : PlanDogfight(conditions.Portrait);
                _untilDogfight = fight != null ? fight.Duration + Range(40f, 90f) : 1f;
                if (fight != null) dogfights.Add(fight);
            }
            return new SkyStep(passes, dogfights);
        }

        /// <summary>The huge Carrier drifts across the upper sky and launches its Fighters on the way.</summary>
        private SkyPass PlanCarrier()
        {
            if (!CanFit(1, big: true)) return null;
            var direction = _random.NextInt(2) == 0 ? 1 : -1;
            var height = Range(0.17f, 0.6f);
            const float speed = 30f / 1920f;
            var launchAt = Range(500f, 1400f) / 30f;
            var pass = new SkyPass(_nextId++, Single(ShipKind.Carrier), direction, SkyLane.Upper, height, speed, SkyPassRole.Carrier, launchAt);
            Occupy(1, true, pass.Duration, pass.Id);
            _carrier = pass;
            _carrierElapsed = 0f;
            _launched = false;
            return pass;
        }

        /// <summary>
        /// The Fighters leaving the hangar: up to two, only as many as the places left allow (the Carrier itself holds one),
        /// or null when the sky is full.
        /// </summary>
        private SkyPass PlanLaunch(SkyPass carrier, float elapsed)
        {
            var count = Math.Min(2, MaxShips - ShipsInSky);
            if (count < 1) return null;
            var ships = Enumerable.Range(0, count).Select(i => new PlannedShip(ShipKind.Fighter, 0f, 0f, i * 0.35f)).ToList();
            var start = carrier.AlongAt(elapsed, carrier.Ships[0]);
            var speed = Range(240f, 270f) / 1920f;
            var pass = new SkyPass(_nextId++, ships, carrier.Direction, SkyLane.Upper, carrier.Height, speed, SkyPassRole.Launch,
                startAlong: start);
            Occupy(count, false, pass.Duration, pass.Id);
            return pass;
        }

        private static readonly ShipKind[] CartelFighters = { ShipKind.Fighter, ShipKind.Interceptor, ShipKind.Bomber, ShipKind.Corvette };
        private static readonly ShipKind[] PirateSides = { ShipKind.Raider, ShipKind.Drone, ShipKind.Gunship };

        /// <summary>
        /// A random Cartel ship against a random Pirate side (two Drones, or a Raider or Gunship), in a random style and with
        /// a random loser. Needs two free places; the caller has checked that no decision is open.
        /// </summary>
        private SkyDogfight PlanDogfight(bool portrait)
        {
            if (!CanFit(2, big: false)) return null;
            var styles = portrait
                ? new[] { DogfightStyle.Chase, DogfightStyle.Joust }
                : new[] { DogfightStyle.Chase, DogfightStyle.Duel, DogfightStyle.Joust };
            var style = styles[_random.NextInt(styles.Length)];
            var cartel = CartelFighters[_random.NextInt(CartelFighters.Length)];
            var pirate = PirateSides[_random.NextInt(PirateSides.Length)];
            var pirates = pirate == ShipKind.Drone ? new[] { ShipKind.Drone, ShipKind.Drone } : new[] { pirate };
            var loser = _random.NextInt(2) == 0 ? ShipGroup.Cartel : ShipGroup.Pirate;
            var direction = _random.NextInt(2) == 0 ? 1 : -1;
            var cartelLeads = _random.NextInt(2) == 0;
            var baseY = Range(130f, 360f);
            var rightSide = _random.NextInt(2) == 0;
            var centerY = Range(520f, 620f);
            var chaseHit = Range(2.6f, 3.4f);
            var spins = Enumerable.Range(0, 3).Select(_ => (_random.NextInt(2) == 0 ? 1f : -1f) * Range(1.5f, 5f)).ToList();
            var fight = new SkyDogfight(_nextId++, style, cartel, pirates, loser, direction, cartelLeads, baseY, rightSide, centerY, chaseHit, spins);
            Occupy(2, false, fight.Duration, fight.Id);
            return fight;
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
