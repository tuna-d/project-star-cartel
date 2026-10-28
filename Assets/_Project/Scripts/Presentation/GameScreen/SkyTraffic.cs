using System;
using System.Collections.Generic;
using StarCartel.GameCore;
using StarCartel.Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Plays what the <see cref="SkyTrafficPlanner"/> plans: ships crossing the sky of the game screen. It lies on the
    /// backdrop, behind every card, panel, Comm Pod and control, and draws ships at full strength with an engine glow behind
    /// each. It is silent and rule-free; with Reduce Motion on, no ship is planned and any ship in the sky is gone.
    /// </summary>
    public sealed class SkyTraffic : MonoBehaviour
    {
        private sealed class Flyer
        {
            public RectTransform Body;
            public Image Glow;
            public SkyPass Pass;
            public PlannedShip Ship;
            public float Age;
            public float Phase;
        }

        /// <summary>A portrait screen is 720 wide at its reference size; ships are drawn at this share of their landscape size there.</summary>
        private const float PortraitShipScale = 0.7f;

        private readonly List<Flyer> _flyers = new List<Flyer>();
        private Sprite[] _ships;
        private Sprite _glow;
        private ScreenRenderer _renderer;
        private SkyTrafficPlanner _planner;
        private int _flown;

        /// <param name="ships">One picture per <see cref="ShipKind"/>, in the order of the enum.</param>
        /// <param name="glow">A soft round light, stretched into the engine glow.</param>
        public void Build(Sprite[] ships, Sprite glow)
        {
            _ships = ships;
            _glow = glow;
            _renderer = GetComponentInParent<ScreenRenderer>();
            _planner = new SkyTrafficPlanner(new Pcg32((ulong)Environment.TickCount));
        }

        /// <summary>Starts over with another random source, so a test or a tool gets the same sky every time.</summary>
        public void Seed(ulong seed)
        {
            Clear();
            _planner = new SkyTrafficPlanner(new Pcg32(seed));
        }

        /// <summary>The ships in the sky now.</summary>
        public int Flying => _flyers.Count;

        /// <summary>How many ships have taken off since the screen opened.</summary>
        public int ShipsFlown => _flown;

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

        public void Clear()
        {
            foreach (var flyer in _flyers) Destroy(flyer.Body.gameObject);
            _flyers.Clear();
        }

        private void Update()
        {
            if (_planner == null) return;
            var reduceMotion = _renderer != null && _renderer.ReduceMotion;
            if (reduceMotion && _flyers.Count > 0) Clear();
            var dt = Time.deltaTime;
            var conditions = new SkyConditions
            {
                ReduceMotion = reduceMotion,
                DecisionOpen = _renderer != null && _renderer.DecisionOpen,
            };
            foreach (var pass in _planner.Step(dt, conditions)) Show(pass);
            if (reduceMotion) return;
            for (var i = _flyers.Count - 1; i >= 0; i--)
            {
                var flyer = _flyers[i];
                flyer.Age += dt;
                if (flyer.Age < flyer.Pass.Duration) continue;
                Destroy(flyer.Body.gameObject);
                _flyers.RemoveAt(i);
            }
            Place();
        }

        private void Launch(SkyPass pass, PlannedShip ship, float elapsed, int index)
        {
            var sprite = _ships != null && (int)ship.Kind < _ships.Length ? _ships[(int)ship.Kind] : null;
            if (sprite == null) return;
            var body = Ui.Rect(ship.Kind + " flying", transform);
            body.anchorMin = body.anchorMax = Vector2.zero;
            body.pivot = new Vector2(0.5f, 0.5f);
            var glow = Ui.Panel("Engine glow", body, GlowColour(ShipSpecs.GroupOf(ship.Kind)), _glow);
            glow.type = Image.Type.Simple;
            glow.raycastTarget = false;
            glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            glow.rectTransform.pivot = new Vector2(1f, 0.5f);
            var picture = Ui.Panel("Ship", body, Color.white, sprite);
            picture.type = Image.Type.Simple;
            picture.raycastTarget = false;
            Ui.Stretch(picture.rectTransform);
            _flyers.Add(new Flyer { Body = body, Glow = glow, Pass = pass, Ship = ship, Age = elapsed, Phase = pass.Id * 1.7f + index });
            _flown++;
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

        private void Place()
        {
            var rect = ((RectTransform)transform).rect;
            var portrait = LayoutRule.ForShape(rect.width, rect.height) == ScreenLayout.Portrait;
            var scale = ScaleFor(rect, portrait);
            foreach (var flyer in _flyers)
            {
                var pass = flyer.Pass;
                var kind = flyer.Ship.Kind;
                var lane = SkyLanes.For(pass.Lane, portrait);
                var across = pass.Height + flyer.Ship.Across;
                var x = pass.AlongAt(flyer.Age, flyer.Ship);
                var y = lane.YMin + (lane.YMax - lane.YMin) * across;
                var tilt = 0f;
                if (kind == ShipKind.Fighter || kind == ShipKind.Interceptor)
                {
                    var wave = flyer.Age * 1.6f + flyer.Phase;
                    y += Mathf.Sin(wave) * 12f * scale / rect.height;
                    tilt = Mathf.Cos(wave) * 0.05f * Mathf.Rad2Deg * -pass.Direction;
                }
                var width = ShipSpecs.WidthOf(kind) * scale;
                flyer.Body.sizeDelta = new Vector2(width, width * 0.5f);
                flyer.Body.anchoredPosition = new Vector2(x * rect.width, (1f - y) * rect.height);
                flyer.Body.localScale = new Vector3(pass.Direction, 1f, 1f);
                flyer.Body.localRotation = Quaternion.Euler(0f, 0f, tilt);
                var glow = ShipSpecs.GlowOf(kind) * scale;
                flyer.Glow.rectTransform.sizeDelta = new Vector2(glow * 2.2f, glow * 0.9f);
                flyer.Glow.rectTransform.anchoredPosition = new Vector2(width * 0.12f, 0f);
                var colour = flyer.Glow.color;
                colour.a = 0.7f + 0.3f * Mathf.Sin(flyer.Age * 18f + flyer.Phase);
                flyer.Glow.color = colour;
            }
        }
    }
}
