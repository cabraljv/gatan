#nullable enable
using Camitan.Game.Rules;
using UnityEngine.UIElements;

namespace Camitan.Presentation.UI
{
    /// <summary>One seat sticker. It is built once per match and updated in place, so heads and numbers can animate.</summary>
    internal sealed class HudSeatView
    {
        private int _points = -1;

        public HudSeatView(PlayerId player, bool isHuman, int rivalRow)
        {
            Player = player;
            var seat = ((player.Value % 4) + 4) % 4;
            Root = Element("hud-seat");
            Root.pickingMode = PickingMode.Ignore;
            Root.EnableInClassList("hud-seat--me", isHuman);
            Root.EnableInClassList("hud-seat--dark-text", seat == 2);
            if (!isHuman) Root.style.top = 40f + rivalRow * 170f;

            var plate = Element("hud-seat__plate");
            plate.AddToClassList(HudSeats.ColorClass(player));
            var rim = Element("hud-seat__rim");
            rim.pickingMode = PickingMode.Ignore;
            plate.Add(rim);
            var text = new VisualElement();
            Name = Text("hud-seat__name");
            text.Add(Name);
            var stats = Element("hud-seat__stats");
            Cards = new Stat("glyph--cards", false);
            Development = new Stat("glyph--log", true);
            Guards = new Stat("glyph--guard", false);
            Road = new Stat("glyph--road", false);
            foreach (var stat in new[] { Cards, Development, Guards, Road }) stats.Add(stat.Root);
            text.Add(stats);
            plate.Add(text);
            var score = Element("hud-seat__score");
            Points = Text("hud-seat__points");
            PointsUnit = new Label();
            PointsUnit.AddToClassList("hud-seat__unit");
            score.Add(Points);
            score.Add(PointsUnit);
            plate.Add(score);
            Root.Add(plate);

            Head = Element("hud-seat__head");
            Head.pickingMode = PickingMode.Ignore;
            var cat = Element("cm-cat");
            cat.AddToClassList("cat--" + seat);
            cat.AddToClassList("hud-seat__cat");
            Head.Add(cat);
            Timer = new CatTimerElement();
            if (isHuman) Timer.name = "turnClock";
            Timer.AddToClassList("hud-seat__timer");
            Head.Add(Timer);
            Root.Add(Head);

            Say = new Label { pickingMode = PickingMode.Ignore };
            Say.AddToClassList("cm-sticker");
            Say.AddToClassList("hud-seat__say");
            Say.AddToClassList("cm-hidden");
            if (!isHuman) Root.Add(Say);
        }

        public PlayerId Player { get; }
        public VisualElement Root { get; }
        public VisualElement Head { get; }
        public CatTimerElement Timer { get; }
        public Label Name { get; }
        public Label PointsUnit { get; }
        /// <summary>The rival's speech bubble.</summary>
        public Label Say { get; }
        public Stat Cards { get; }
        public Stat Development { get; }
        public Stat Guards { get; }
        public Stat Road { get; }
        private Label Points { get; }

        public void SetPoints(int points)
        {
            if (_points == points) return;
            var grew = _points >= 0 && points > _points;
            _points = points;
            Points.text = points.ToString();
            if (grew) HudMotion.Punch(Points, 0.6f, 480);
        }

        public void SetActive(bool active)
        {
            if (Root.ClassListContains("hud-seat--active") == active) return;
            Root.EnableInClassList("hud-seat--active", active);
            if (active) HudMotion.Wobble(Head);
        }

        private static VisualElement Element(string className)
        {
            var element = new VisualElement();
            element.AddToClassList(className);
            return element;
        }

        private static Label Text(string className)
        {
            var label = new Label();
            label.AddToClassList("cm-display");
            label.AddToClassList(className);
            return label;
        }

        /// <summary>Glyph plus number; the holder of an award gets it on a dark pill.</summary>
        internal sealed class Stat
        {
            private readonly Label _value = new Label();

            public Stat(string glyph, bool optional)
            {
                Root = Element("hud-stat");
                if (optional) Root.AddToClassList("hud-stat--optional");
                var icon = Element("cm-glyph");
                icon.AddToClassList("hud-stat__glyph");
                icon.AddToClassList(glyph);
                Root.Add(icon);
                _value.AddToClassList("hud-stat__value");
                Root.Add(_value);
            }

            public VisualElement Root { get; }

            public void Set(int value, bool award = false)
            {
                _value.text = value.ToString();
                Root.EnableInClassList("hud-stat--award", award);
            }
        }
    }
}
