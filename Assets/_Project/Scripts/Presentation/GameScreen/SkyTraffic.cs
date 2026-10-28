using System;
using System.Collections.Generic;
using StarCartel.GameCore;
using StarCartel.Interaction;
using UnityEngine;
using UnityEngine.UI;
using Random = System.Random;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Plays what the <see cref="SkyTrafficPlanner"/> plans: ships crossing the sky of the game screen, Cartel and Pirate
    /// dogfights with laser bolts and bursts, and the Carrier launching its Fighters. It lies on the backdrop, behind every
    /// card, panel, Comm Pod and control, and draws ships at full strength with an engine glow behind each. It is silent and
    /// rule-free; with Reduce Motion on, nothing is planned and anything in the sky is gone.
    /// </summary>
    public sealed class SkyTraffic : MonoBehaviour
    {
        private sealed class Flyer
        {
            public RectTransform Body;
            public Image Glow;
            public Image Picture;
            public SkyPass Pass;
            public PlannedShip Ship;
            public FightRun Fight;
            public int Index;
            public float Age;
            public float Phase;
        }

        /// <summary>A dogfight in progress: the plan, its clock, and how many of its shots and bursts have happened.</summary>
        private sealed class FightRun
        {
            public SkyDogfight Plan;
            public float Age;
            public int NextShot;
            public int NextBurst;
            public Random Jitter;
            public readonly List<Flyer> Flyers = new List<Flyer>();
        }

        private enum FxKind { Bolt, Spark, Flash }

        /// <summary>A laser bolt, a spark of a burst, or the flash of one; on screen, in pixels.</summary>
        private sealed class Fx
        {
            public FxKind Kind;
            public Image Image;
            public Vector2 Position, Velocity, Direction;
            public float Life, MaxLife, Length, Width, Radius;
            public Color Colour;
        }

        /// <summary>A portrait screen is 720 wide at its reference size; ships are drawn at this share of their landscape size there.</summary>
        private const float PortraitShipScale = 0.7f;

        private static readonly Color CartelBolt = new Color(0.37f, 1f, 0.88f);
        private static readonly Color PirateBolt = new Color(1f, 0.36f, 0.525f);
        private static readonly Color BurstGold = new Color(1f, 0.9f, 0.63f);
        private static readonly Color BurstFlash = new Color(1f, 0.957f, 0.816f);

        private readonly List<Flyer> _flyers = new List<Flyer>();
        private readonly List<FightRun> _fights = new List<FightRun>();
        private readonly List<Fx> _fx = new List<Fx>();
        private readonly Stack<Image> _pool = new Stack<Image>();
        private RectTransform _ships;
        private RectTransform _effects;
        private Sprite[] _sprites;
        private Sprite _glow;
        private ScreenRenderer _renderer;
        private SkyTrafficPlanner _planner;
        private Random _look = new Random(1);
        private int _flown;

        /// <param name="ships">One picture per <see cref="ShipKind"/>, in the order of the enum.</param>
        /// <param name="glow">A soft round light, stretched into the engine glow, the bolts and the bursts.</param>
        public void Build(Sprite[] ships, Sprite glow)
        {
            _sprites = ships;
            _glow = glow;
            _renderer = GetComponentInParent<ScreenRenderer>();
            _planner = new SkyTrafficPlanner(new Pcg32((ulong)Environment.TickCount));
            _ships = Ui.Stretch(Ui.Rect("Ships", transform));
            _effects = Ui.Stretch(Ui.Rect("Bolts and bursts", transform));
        }

        /// <summary>Starts over with another random source, so a test or a tool gets the same sky every time.</summary>
        public void Seed(ulong seed)
        {
            Clear();
            _planner = new SkyTrafficPlanner(new Pcg32(seed));
            _look = new Random((int)(seed & 0x7fffffff));
        }

        /// <summary>The ships in the sky now.</summary>
        public int Flying => _flyers.Count;

        /// <summary>How many ships have taken off since the screen opened.</summary>
        public int ShipsFlown => _flown;

        /// <summary>Bolts, sparks and flashes on screen now.</summary>
        public int Effects => _fx.Count;

        public IEnumerable<RectTransform> Bodies
        {
            get
            {
                foreach (var flyer in _flyers) yield return flyer.Body;
            }
        }

        /// <summary>Puts a pass in the sky <paramref name="elapsed"/> seconds into its flight, without the planner's say.</summary>
        public void Show(SkyPass pass, float elapsed = 0f)
        {
            for (var i = 0; i < pass.Ships.Count; i++) Launch(pass, pass.Ships[i], elapsed, i);
            Place();
        }

        /// <summary>Puts a dogfight in the sky <paramref name="elapsed"/> seconds into it, bolts and bursts included.</summary>
        public void Show(SkyDogfight fight, float elapsed = 0f)
        {
            var run = new FightRun { Plan = fight, Jitter = new Random(fight.Id * 7919 + 13) };
            for (var i = 0; i < fight.Ships.Count; i++)
            {
                var flyer = Create(fight.Ships[i], null, default, run, i, i + fight.Id);
                if (flyer != null) run.Flyers.Add(flyer);
            }
            _fights.Add(run);
            var rect = ((RectTransform)transform).rect;
            for (var left = elapsed; left > 0f; left -= 1f / 60f)
            {
                var dt = Math.Min(1f / 60f, left);
                AdvanceEffects(run, dt, rect);
                MoveEffects(dt);
            }
            Place();
        }

        public void Clear()
        {
            foreach (var flyer in _flyers) Destroy(flyer.Body.gameObject);
            _flyers.Clear();
            _fights.Clear();
            foreach (var fx in _fx) Release(fx.Image);
            _fx.Clear();
        }

        private void Update()
        {
            if (_planner == null) return;
            var reduceMotion = _renderer != null && _renderer.ReduceMotion;
            if (reduceMotion && (_flyers.Count > 0 || _fx.Count > 0)) Clear();
            var dt = Time.deltaTime;
            var rect = ((RectTransform)transform).rect;
            var conditions = new SkyConditions
            {
                ReduceMotion = reduceMotion,
                DecisionOpen = _renderer != null && _renderer.DecisionOpen,
                Portrait = LayoutRule.ForShape(rect.width, rect.height) == ScreenLayout.Portrait,
            };
            var step = _planner.Step(dt, conditions);
            foreach (var pass in step.Passes) Show(pass);
            foreach (var fight in step.Dogfights) Show(fight);
            if (reduceMotion) return;
            for (var i = _fights.Count - 1; i >= 0; i--)
            {
                var run = _fights[i];
                AdvanceEffects(run, dt, rect);
                if (run.Age < run.Plan.Duration) continue;
                foreach (var flyer in run.Flyers)
                {
                    Destroy(flyer.Body.gameObject);
                    _flyers.Remove(flyer);
                }
                _fights.RemoveAt(i);
            }
            for (var i = _flyers.Count - 1; i >= 0; i--)
            {
                var flyer = _flyers[i];
                if (flyer.Fight != null) continue;
                flyer.Age += dt;
                if (flyer.Age < flyer.Pass.Duration) continue;
                Destroy(flyer.Body.gameObject);
                _flyers.RemoveAt(i);
            }
            MoveEffects(dt);
            Place();
        }

        private void Launch(SkyPass pass, PlannedShip ship, float elapsed, int index)
        {
            var flyer = Create(ship.Kind, pass, ship, null, index, pass.Id * 1.7f + index);
            if (flyer != null) flyer.Age = elapsed;
        }

        private Flyer Create(ShipKind kind, SkyPass pass, PlannedShip ship, FightRun fight, int index, float phase)
        {
            var sprite = _sprites != null && (int)kind < _sprites.Length ? _sprites[(int)kind] : null;
            if (sprite == null) return null;
            var body = Ui.Rect(kind + " flying", _ships);
            body.anchorMin = body.anchorMax = Vector2.zero;
            body.pivot = new Vector2(0.5f, 0.5f);
            var glow = Ui.Panel("Engine glow", body, GlowColour(ShipSpecs.GroupOf(kind)), _glow);
            glow.type = Image.Type.Simple;
            glow.raycastTarget = false;
            glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            glow.rectTransform.pivot = new Vector2(1f, 0.5f);
            var picture = Ui.Panel("Ship", body, Color.white, sprite);
            picture.type = Image.Type.Simple;
            picture.raycastTarget = false;
            Ui.Stretch(picture.rectTransform);
            var flyer = new Flyer { Body = body, Glow = glow, Picture = picture, Pass = pass, Ship = ship, Fight = fight, Index = index, Phase = phase };
            _flyers.Add(flyer);
            _flown++;
            return flyer;
        }

        private static Color GlowColour(ShipGroup group)
        {
            switch (group)
            {
                case ShipGroup.Cartel: return new Color(0.18f, 0.9f, 0.77f, 0.9f);
                case ShipGroup.Pirate: return new Color(0.89f, 0.27f, 0.42f, 0.9f);
                default: return new Color(0.37f, 0.66f, 0.83f, 0.85f);
            }
        }

        /// <summary>The size one pixel of the 1920 x 1080 mockup has on this screen.</summary>
        private float ScaleFor(Rect rect, bool portrait) =>
            portrait ? PortraitShipScale * rect.width / DeviceLayout.PortraitReference.x : rect.height / DeviceLayout.LandscapeReference.y;

        /// <summary>A place on the dogfight stage (1920 x 1080, y down) on this screen, in pixels from its bottom-left corner.</summary>
        private static Vector2 ToScreen(SkyDogfight fight, float x, float y, Rect rect, bool portrait)
        {
            var share = y / SkyDogfight.StageHeight;
            if (portrait && fight.Lane == SkyLane.Upper)
            {
                // The upper sky of the stage (90 to 440) is squeezed into the strip a portrait screen has.
                var lane = SkyLanes.For(SkyLane.Upper, true);
                share = lane.YMin + (y - 90f) / 350f * (lane.YMax - lane.YMin);
            }
            return new Vector2(x / SkyDogfight.StageWidth * rect.width, (1f - share) * rect.height);
        }

        // ---- dogfights: bolts and bursts -----------------------------------------------------------------------------------

        private void AdvanceEffects(FightRun run, float dt, Rect rect)
        {
            run.Age += dt;
            var portrait = LayoutRule.ForShape(rect.width, rect.height) == ScreenLayout.Portrait;
            var scale = ScaleFor(rect, portrait);
            var plan = run.Plan;
            while (run.NextShot < plan.Shots.Count && plan.Shots[run.NextShot].Time <= run.Age)
            {
                var shot = plan.Shots[run.NextShot++];
                var from = Sample(plan, shot.Shooter, shot.Time, rect, portrait);
                var to = Sample(plan, shot.Target, shot.Time, rect, portrait);
                Shoot(plan.Ships[shot.Shooter], from, to, scale, run, run.Age - shot.Time);
            }
            while (run.NextBurst < plan.Bursts.Count && plan.Bursts[run.NextBurst].Time <= run.Age)
            {
                var burst = plan.Bursts[run.NextBurst++];
                var at = Sample(plan, burst.Ship, burst.Time, rect, portrait);
                Burst(at, plan.Ships[burst.Ship], scale, run.Age - burst.Time);
            }
        }

        private static Vector2 Sample(SkyDogfight plan, int ship, float time, Rect rect, bool portrait)
        {
            var pose = plan.Sample(ship, time);
            return ToScreen(plan, pose.X, pose.Y, rect, portrait);
        }

        private float Between(float min, float max) => min + (max - min) * (float)_look.NextDouble();

        /// <summary>Heavy ships (Bomber, Gunship) fire thick, slow bolts; the Corvette fires twin bolts; the rest thin fast ones.</summary>
        private void Shoot(ShipKind shooter, Vector2 from, Vector2 to, float scale, FightRun run, float late)
        {
            var heavy = shooter == ShipKind.Bomber || shooter == ShipKind.Gunship;
            var twin = shooter == ShipKind.Corvette;
            var speed = (heavy ? 700f : 1100f) * scale;
            var width = (heavy ? 6f : 3f) * scale;
            var length = (heavy ? 18f : 26f) * scale;
            var colour = ShipSpecs.GroupOf(shooter) == ShipGroup.Cartel ? CartelBolt : PirateBolt;
            var angle = Mathf.Atan2(to.y - from.y, to.x - from.x) + (float)(run.Jitter.NextDouble() * 0.16 - 0.08);
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var side = new Vector2(-direction.y, direction.x);
            foreach (var offset in twin ? new[] { -6f, 6f } : new[] { 0f })
                AddFx(new Fx
                {
                    Kind = FxKind.Bolt, Position = from + direction * 24f * scale + side * offset * scale + direction * speed * late,
                    Velocity = direction * speed, Direction = direction, Life = 0.6f - late, MaxLife = 0.6f,
                    Length = length, Width = width, Colour = colour,
                });
        }

        /// <summary>A flash and a spray of sparks: 22, or 34 for the bigger Corvette and Gunship.</summary>
        private void Burst(Vector2 at, ShipKind ship, float scale, float late)
        {
            var big = ship == ShipKind.Corvette || ship == ShipKind.Gunship;
            var team = ShipSpecs.GroupOf(ship) == ShipGroup.Cartel ? CartelBolt : PirateBolt;
            for (var i = 0; i < (big ? 34 : 22); i++)
            {
                var angle = Between(0f, 6.2832f);
                var speed = Between(60f, big ? 320f : 260f) * scale;
                var life = Between(0.4f, 0.9f);
                AddFx(new Fx
                {
                    Kind = FxKind.Spark, Position = at, Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                    Life = life - late, MaxLife = 0.9f, Radius = 2.4f * scale, Colour = _look.NextDouble() < 0.5 ? BurstGold : team,
                });
            }
            AddFx(new Fx { Kind = FxKind.Flash, Position = at, Life = 0.25f - late, MaxLife = 0.25f, Radius = (big ? 80f : 60f) * scale, Colour = BurstFlash });
        }

        private void AddFx(Fx fx)
        {
            if (fx.Life <= 0f) return;
            if (_pool.Count > 0)
            {
                fx.Image = _pool.Pop();
                fx.Image.gameObject.SetActive(true);
            }
            else
            {
                fx.Image = Ui.Panel("Spark", _effects, Color.white, _glow);
                fx.Image.type = Image.Type.Simple;
                fx.Image.raycastTarget = false;
                fx.Image.rectTransform.anchorMin = fx.Image.rectTransform.anchorMax = Vector2.zero;
                fx.Image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }
            _fx.Add(fx);
            Draw(fx);
        }

        private void Release(Image image)
        {
            image.gameObject.SetActive(false);
            _pool.Push(image);
        }

        private void MoveEffects(float dt)
        {
            for (var i = _fx.Count - 1; i >= 0; i--)
            {
                var fx = _fx[i];
                fx.Life -= dt;
                if (fx.Life <= 0f)
                {
                    Release(fx.Image);
                    _fx.RemoveAt(i);
                    continue;
                }
                fx.Position += fx.Velocity * dt;
                if (fx.Kind == FxKind.Spark) fx.Velocity *= Mathf.Exp(-2.45f * dt);
                Draw(fx);
            }
        }

        private static void Draw(Fx fx)
        {
            var rect = fx.Image.rectTransform;
            var k = Mathf.Clamp01(fx.Life / fx.MaxLife);
            var colour = fx.Colour;
            switch (fx.Kind)
            {
                case FxKind.Bolt:
                    // A soft light stretched into a streak behind the head of the bolt.
                    rect.sizeDelta = new Vector2(fx.Length * 1.8f, fx.Width * 3.2f);
                    rect.anchoredPosition = fx.Position - fx.Direction * fx.Length * 0.5f;
                    rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(fx.Direction.y, fx.Direction.x) * Mathf.Rad2Deg);
                    colour.a = Mathf.Min(1f, k * 3f);
                    break;
                case FxKind.Spark:
                    rect.sizeDelta = Vector2.one * fx.Radius * 3.4f;
                    rect.anchoredPosition = fx.Position;
                    rect.localRotation = Quaternion.identity;
                    colour.a = k;
                    break;
                default:
                    rect.sizeDelta = Vector2.one * fx.Radius * 2f;
                    rect.anchoredPosition = fx.Position;
                    rect.localRotation = Quaternion.identity;
                    colour.a = k;
                    break;
            }
            fx.Image.color = colour;
        }

        // ---- placing the ships ---------------------------------------------------------------------------------------------

        private void Place()
        {
            var rect = ((RectTransform)transform).rect;
            var portrait = LayoutRule.ForShape(rect.width, rect.height) == ScreenLayout.Portrait;
            var scale = ScaleFor(rect, portrait);
            foreach (var flyer in _flyers)
            {
                if (flyer.Fight != null) PlaceInFight(flyer, rect, portrait, scale);
                else PlaceInPass(flyer, rect, portrait, scale);
                var kind = flyer.Fight != null ? flyer.Fight.Plan.Ships[flyer.Index] : flyer.Ship.Kind;
                var width = ShipSpecs.WidthOf(kind) * scale;
                flyer.Body.sizeDelta = new Vector2(width, width * 0.5f);
                var glow = ShipSpecs.GlowOf(kind) * scale;
                flyer.Glow.rectTransform.sizeDelta = new Vector2(glow * 2.2f, glow * 0.9f);
                flyer.Glow.rectTransform.anchoredPosition = new Vector2(width * 0.12f, 0f);
            }
        }

        private static void Pulse(Flyer flyer, float alpha)
        {
            var colour = flyer.Glow.color;
            colour.a = (0.7f + 0.3f * Mathf.Sin(flyer.Age * 18f + flyer.Phase)) * alpha;
            flyer.Glow.color = colour;
        }

        private void PlaceInFight(Flyer flyer, Rect rect, bool portrait, float scale)
        {
            var run = flyer.Fight;
            flyer.Age = run.Age;
            var pose = run.Plan.Sample(flyer.Index, run.Age);
            flyer.Body.gameObject.SetActive(!pose.Gone);
            flyer.Body.anchoredPosition = ToScreen(run.Plan, pose.X, pose.Y, rect, portrait);
            flyer.Body.localScale = new Vector3(pose.Flip ? -1f : 1f, 1f, 1f);
            flyer.Body.localRotation = Quaternion.Euler(0f, 0f, -pose.Angle * Mathf.Rad2Deg);
            var colour = flyer.Picture.color;
            colour.a = pose.Alpha;
            flyer.Picture.color = colour;
            Pulse(flyer, pose.Dying ? 0f : 1f);
        }

        private void PlaceInPass(Flyer flyer, Rect rect, bool portrait, float scale)
        {
            var pass = flyer.Pass;
            var kind = flyer.Ship.Kind;
            var launching = pass.Role == SkyPassRole.Launch;
            flyer.Body.gameObject.SetActive(!launching || flyer.Age >= flyer.Ship.Delay);
            var lane = SkyLanes.For(pass.Lane, portrait);
            var across = pass.Height + flyer.Ship.Across;
            var x = pass.AlongAt(flyer.Age, flyer.Ship);
            var y = lane.YMin + (lane.YMax - lane.YMin) * across;
            var tilt = 0f;
            var alpha = 1f;
            if (launching)
            {
                // Out of the hangar (a dark slot low in the Carrier) and down a little, before levelling off.
                var since = flyer.Age - flyer.Ship.Delay;
                y += (14f + 120f * Mathf.Min(since, 0.5f + 0.1f * flyer.Index)) * scale / rect.height;
                alpha = Mathf.Clamp01(since / 0.15f);
            }
            if (kind == ShipKind.Fighter || kind == ShipKind.Interceptor)
            {
                var wave = flyer.Age * 1.6f + flyer.Phase;
                y += Mathf.Sin(wave) * 12f * scale / rect.height;
                tilt = Mathf.Cos(wave) * 0.05f * Mathf.Rad2Deg * -pass.Direction;
            }
            flyer.Body.anchoredPosition = new Vector2(x * rect.width, (1f - y) * rect.height);
            flyer.Body.localScale = new Vector3(pass.Direction, 1f, 1f);
            flyer.Body.localRotation = Quaternion.Euler(0f, 0f, tilt);
            var colour = flyer.Picture.color;
            colour.a = alpha;
            flyer.Picture.color = colour;
            Pulse(flyer, alpha);
        }
    }
}
