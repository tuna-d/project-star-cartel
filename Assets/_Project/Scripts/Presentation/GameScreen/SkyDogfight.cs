using System;
using System.Collections.Generic;
using System.Linq;

namespace StarCartel.Presentation
{
    /// <summary>A: one side chases the other across the sky. B: a circling duel beside the Holo Floor. C: a head-on joust.</summary>
    public enum DogfightStyle { Chase, Duel, Joust }

    /// <summary>
    /// Where a ship of a dogfight is, <see cref="SkyDogfight.Sample"/>d at a moment. In the stage: 1920 x 1080 pixels of the
    /// mockup, y down; the player maps the stage onto the screen. <see cref="Angle"/> is in radians, clockwise on screen.
    /// </summary>
    public struct DogfightPose
    {
        public float X, Y, Angle;
        public bool Flip;

        /// <summary>1 while flying, fading to 0 as a burst ship falls.</summary>
        public float Alpha;

        /// <summary>The ship has burst and tumbles away.</summary>
        public bool Dying;

        /// <summary>Off the stage or faded out: nothing to draw any more.</summary>
        public bool Gone;
    }

    /// <summary>A laser bolt fired at <see cref="Time"/> from one ship at another (indices into <see cref="SkyDogfight.Ships"/>).</summary>
    public readonly struct DogfightShot
    {
        public readonly float Time;
        public readonly int Shooter, Target;

        public DogfightShot(float time, int shooter, int target)
        {
            Time = time;
            Shooter = shooter;
            Target = target;
        }
    }

    /// <summary>A ship bursts at <see cref="Time"/>.</summary>
    public readonly struct DogfightBurst
    {
        public readonly float Time;
        public readonly int Ship;

        public DogfightBurst(float time, int ship)
        {
            Time = time;
            Ship = ship;
        }
    }

    /// <summary>
    /// A dogfight between a Cartel ship and a Pirate side, planned: who, which style, who loses, and the choreography as a pure
    /// function of time (the mockup's, in closed form, so it is the same on every machine and can be tested). Ship 0 is the
    /// Cartel ship, the others the Pirates. It runs about four seconds up to the burst of the losing side, then the winners fly
    /// off and the losers tumble away; <see cref="Duration"/> is when the last ship is gone.
    /// </summary>
    public sealed class SkyDogfight
    {
        public const float StageWidth = 1920f;
        public const float StageHeight = 1080f;

        private const float ChaseSpeed = 300f;
        private const float JoustSpeed = 420f;
        private const float DuelHit = 3.6f;
        private const float DuelStart = 1.2f;
        private const float DuelRadius = 95f;
        private const float ExitSpeed = 320f;
        private const float BurstGap = 0.5f;
        private const float Eps = 1f / 60f;

        public int Id { get; }
        public DogfightStyle Style { get; }

        /// <summary>Ship 0 is the Cartel ship, the rest the Pirate side (one Raider or Gunship, or two Drones).</summary>
        public IReadOnlyList<ShipKind> Ships { get; }

        public ShipKind Cartel => Ships[0];
        public IReadOnlyList<ShipKind> Pirates => Ships.Skip(1).ToList();

        /// <summary>The side that loses and bursts.</summary>
        public ShipGroup Loser { get; }

        /// <summary>The upper sky, or either side of the Holo Floor for the circling duel.</summary>
        public SkyLane Lane { get; }

        /// <summary>The chase: +1 flies left to right, -1 right to left.</summary>
        public int Direction { get; }

        public IReadOnlyList<DogfightShot> Shots { get; }
        public IReadOnlyList<DogfightBurst> Bursts { get; }

        /// <summary>Seconds until the last ship is gone.</summary>
        public float Duration { get; }

        private readonly bool _cartelLeads;
        private readonly float _baseY;
        private readonly float _centerX, _centerY;
        private readonly bool _rightSide;
        private readonly float _chaseHit;
        private readonly IReadOnlyList<float> _spins;
        private readonly float _hit;
        private readonly float[] _killAt;

        /// <param name="cartelLeads">Chase: the Cartel ship flies ahead and the Pirates chase it (else the other way round).</param>
        /// <param name="baseY">Chase and joust: the height of the fight in the stage (the upper sky is 246 to 440).</param>
        /// <param name="rightSide">Duel: beside the right edge of the Holo Floor, else the left.</param>
        /// <param name="centerY">Duel: the height of the circle in the stage.</param>
        /// <param name="chaseHit">Chase: the second the losers are hit.</param>
        /// <param name="spins">The tumble of each ship once it bursts, radians per second.</param>
        public SkyDogfight(int id, DogfightStyle style, ShipKind cartel, IReadOnlyList<ShipKind> pirates, ShipGroup loser, int direction,
            bool cartelLeads, float baseY, bool rightSide, float centerY, float chaseHit, IReadOnlyList<float> spins)
        {
            Id = id;
            Style = style;
            Ships = new[] { cartel }.Concat(pirates).ToList();
            Loser = loser;
            Direction = direction;
            _cartelLeads = cartelLeads;
            _baseY = baseY;
            _rightSide = rightSide;
            _centerY = centerY;
            _centerX = rightSide ? 1720f : 200f;
            _chaseHit = chaseHit;
            _spins = spins;
            Lane = style == DogfightStyle.Duel ? (rightSide ? SkyLane.RightSide : SkyLane.LeftSide) : SkyLane.Upper;

            // The joust: the two lead ships start 2040 px apart and close at 840 px/s; the loser bursts at 60 px.
            _hit = style == DogfightStyle.Chase ? chaseHit : style == DogfightStyle.Duel ? DuelHit : (2040f - 60f) / (2f * JoustSpeed);
            _killAt = new float[Ships.Count];
            var order = 0;
            var bursts = new List<DogfightBurst>();
            for (var i = 0; i < Ships.Count; i++)
            {
                _killAt[i] = float.PositiveInfinity;
                if (!IsLoser(i)) continue;
                _killAt[i] = _hit + order++ * BurstGap;
                bursts.Add(new DogfightBurst(_killAt[i], i));
            }
            Bursts = bursts;
            Shots = PlanShots();
            Duration = FindEnd();
        }

        private bool IsLoser(int i) => ShipSpecs.GroupOf(Ships[i]) == Loser;
        private bool IsCartel(int i) => i == 0;

        /// <summary>The ship <paramref name="i"/> <paramref name="t"/> seconds into the fight.</summary>
        public DogfightPose Sample(int i, float t)
        {
            if (t >= _killAt[i])
            {
                var tau = t - _killAt[i];
                var at = Flying(i, _killAt[i]);
                var vx = Style == DogfightStyle.Joust ? 0.3f * (IsCartel(i) ? JoustSpeed : -JoustSpeed) : 0f;
                var alpha = 1f - 0.8f * tau;
                var y = at.Y + 40f * tau + 80f * tau * tau;
                return new DogfightPose
                {
                    X = at.X + vx * tau, Y = y, Angle = at.Angle + _spins[i % _spins.Count] * tau, Flip = at.Flip,
                    Alpha = Math.Max(alpha, 0f), Dying = true, Gone = alpha <= 0f || y > 1200f,
                };
            }
            var pose = Flying(i, t);
            pose.Alpha = 1f;
            pose.Gone = pose.X < -300f || pose.X > 2220f || pose.Y > 1200f || pose.Y < -200f;
            return pose;
        }

        private DogfightPose Flying(int i, float t)
        {
            switch (Style)
            {
                case DogfightStyle.Chase: return FlyingChase(i, t);
                case DogfightStyle.Duel: return FlyingDuel(i, t);
                default: return FlyingJoust(i, t);
            }
        }

        private DogfightPose FlyingChase(int i, float t)
        {
            var lead = IsCartel(i) == _cartelLeads;
            var k = IsCartel(i) ? 0 : i - 1;
            var x0 = lead ? (Direction > 0 ? -60f - k * 40f : 1980f + k * 40f) : (Direction > 0 ? -240f - k * 50f : 2160f + k * 50f);
            var oy = lead ? k * 26f : 10f + k * 26f;
            var phase = lead ? 0f : 0.9f;
            var vy = (float)Math.Cos(3f * t + phase) * 78f;
            return new DogfightPose
            {
                X = x0 + Direction * ChaseSpeed * t,
                Y = _baseY + (float)Math.Sin(3f * t + phase) * 26f + oy,
                Angle = (float)Math.Atan2(vy * 0.15f, ChaseSpeed) * Direction,
                Flip = Direction < 0,
            };
        }

        private (float X, float Y) DuelPlace(int i, float t)
        {
            var p0x = _rightSide ? 2000f + i * 50f : -80f - i * 50f;
            var p0y = _centerY + (i % 2 == 1 ? 90f : -90f);
            var offset = IsCartel(i) ? 0f : (float)Math.PI + (i - 1) * 0.55f;
            var a = (t - DuelStart) * 2.2f + offset;
            var ox = _centerX + (float)Math.Cos(a) * DuelRadius * 1.3f;
            var oy = _centerY + (float)Math.Sin(a) * DuelRadius * 0.8f;
            // Arriving: eased in from off-screen over the first 1.2 s, then circling.
            var w = 1f - Math.Min(t / DuelStart, 1f);
            w *= w;
            return (ox + (p0x - ox) * w, oy + (p0y - oy) * w);
        }

        private DogfightPose FlyingDuel(int i, float t)
        {
            if (!IsLoser(i) && t > DuelHit)
            {
                // The winner peels off towards the near edge.
                var from = DuelPlace(i, DuelHit);
                var vx = _rightSide ? ExitSpeed : -ExitSpeed;
                const float vy = -60f;
                var dt = t - DuelHit;
                return new DogfightPose
                {
                    X = from.X + vx * dt, Y = from.Y + vy * dt,
                    Angle = vx < 0 ? (float)Math.Atan2(-vy, -vx) : (float)Math.Atan2(vy, vx), Flip = vx < 0,
                };
            }
            var now = DuelPlace(i, t);
            var before = DuelPlace(i, t - Eps);
            return new DogfightPose { X = now.X, Y = now.Y, Angle = (float)Math.Atan2(now.Y - before.Y, now.X - before.X) };
        }

        private DogfightPose FlyingJoust(int i, float t)
        {
            var cartel = IsCartel(i);
            var k = cartel ? 0 : i - 1;
            var x0 = cartel ? -60f : 1980f + k * 40f;
            var y0 = cartel ? _baseY : _baseY + 6f + k * 28f;
            var phase = cartel ? 0f : 2f;
            return new DogfightPose
            {
                X = x0 + (cartel ? JoustSpeed : -JoustSpeed) * t,
                Y = y0 + 7.5f * ((float)Math.Cos(phase) - (float)Math.Cos(4f * t + phase)),
                Flip = !cartel,
            };
        }

        private (float X, float Y) Place(int i, float t)
        {
            var p = Sample(i, t);
            return (p.X, p.Y);
        }

        private int Nearest(int from, IEnumerable<int> foes, float t)
        {
            var me = Place(from, t);
            return foes.Where(f => !Sample(f, t).Dying)
                .OrderBy(f =>
                {
                    var p = Place(f, t);
                    return (p.X - me.X) * (p.X - me.X) + (p.Y - me.Y) * (p.Y - me.Y);
                }).DefaultIfEmpty(-1).First();
        }

        private IEnumerable<int> Side(bool cartel) => Enumerable.Range(0, Ships.Count).Where(i => IsCartel(i) == cartel);

        private IReadOnlyList<DogfightShot> PlanShots()
        {
            var shots = new List<DogfightShot>();
            void Fire(float t, int shooter, bool targetCartel)
            {
                var target = Nearest(shooter, Side(targetCartel), t);
                if (target >= 0) shots.Add(new DogfightShot(t, shooter, target));
            }
            switch (Style)
            {
                case DogfightStyle.Chase:
                {
                    var chaseIsCartel = !_cartelLeads;
                    for (var t = 0.6f; t < _chaseHit; t += 0.34f)
                        foreach (var s in Side(chaseIsCartel)) Fire(t, s, !chaseIsCartel);
                    // On the hit the leaders shoot back, if it is the chasers who lose.
                    var chasersLose = (Loser == ShipGroup.Cartel) == chaseIsCartel;
                    if (chasersLose)
                        foreach (var s in Side(!chaseIsCartel)) Fire(_chaseHit, s, chaseIsCartel);
                    break;
                }
                case DogfightStyle.Duel:
                {
                    var n = 0;
                    for (var t = DuelStart; t < DuelHit; t += 0.28f, n++)
                    {
                        var shooter = n % Ships.Count;
                        Fire(t, shooter, !IsCartel(shooter));
                    }
                    break;
                }
                default:
                {
                    // They open fire inside 900 px and cease inside 120 px.
                    var from = (2040f - 900f) / (2f * JoustSpeed);
                    var to = (2040f - 120f) / (2f * JoustSpeed);
                    for (var t = from; t < to; t += 0.3f)
                    {
                        Fire(t, 0, false);
                        foreach (var s in Side(false)) Fire(t, s, true);
                    }
                    break;
                }
            }
            return shots;
        }

        private float FindEnd()
        {
            for (var t = Math.Max(_hit, 1f); t < 15f; t += 1f / 30f)
                if (Enumerable.Range(0, Ships.Count).All(i => Sample(i, t).Gone)) return t + 0.1f;
            return 15f;
        }
    }
}
