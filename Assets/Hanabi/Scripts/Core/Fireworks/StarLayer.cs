using System;

namespace Hanabi.Core
{
    public enum Pattern { Sphere, Half, Ring, Palm, Cone, Point, Shape, Line, Spiral, Bell, Scatter, Canopy, Lid, Iris }
    public enum ShapeId { Smile, Duck, Mada }
    public enum Motion
    {
        Ballistic, Helix, Bee, Flutter, Jellyfish, Eye, Pupil, LostStar,
        EdgeBounce, WaterRunner, TurnToFront, Droop
    }

    [Serializable]
    public sealed class StarLayer
    {
        public string label = "";
        public Pattern pattern;
        public Float2 args;
        public ShapeId shape;
        public int count = 200;
        public float delay, stagger;
        public bool secondAct, finaleOnly, volleyOnly;
        public float radius = 23;
        public float radiusJitter = .015f;
        public float drag = 2.6f;
        public float gravity = 1;
        public float life = 3.2f;
        public float lifeJitter;
        public float size = .36f;
        public float brightness = 6;
        public Float2 offset, velocity;
        public Rgb color0 = new Rgb(1, 1, 1);
        public Rgb color1 = new Rgb(1, 1, 1);
        public Rgb color2 = new Rgb(1, 1, 1);
        public Float2 changeAt = new Float2(2, 2); // Fractions of life. Values > 1 disable a transition.
        public bool usePalette;
        public float trail;
        public float trailBright = .5f;
        public Rgb ember = new Rgb(1, .42f, .12f);
        public int sparks;
        public float sparkLife = 1.2f;
        public float sparkSpread = 1;
        public float sparkFall = 3;
        public float flicker = .15f;
        public float strobeHz, strobeFrom, crackle;
        public Motion motion;
        public Float2 motionArgs;
        public float motionExtra;
        public int split;
        public float splitAt = 1;
        public bool splitCross, splitRainbow;
        public float splitRadius = 4;
        public float splitLife = 1.2f;
        public float splitTrail = .35f;
        public float splitSize = .3f;
        public float splitBrightness = 6;
        public Rgb splitColor = new Rgb(1, 1, 1);
        public float splitCrackle;
        public string splitSound = "";
        public float flash = 1;
        public float glow = 1;
        public float smoke = 1;

        // Serialized shells and freshly built catalogs share these rendering adjustments.
        // Work on a copy so a replay never compounds the changes on the source asset.
        internal StarLayer ForPicture(FireworkSpec spec)
        {
            if (spec.shellSize < 2 && spec.id != "senrin" && spec.id != "strobe" &&
                spec.effect != ShowEffect.EdgeBounce && spec.effect != ShowEffect.WaterOnly)
                return this;

            var layer = (StarLayer)MemberwiseClone();
            if (spec.shellSize >= 2 && motion == Motion.Droop && pattern == Pattern.Sphere)
            {
                layer.radiusJitter = .012f;
                layer.motionExtra = 0;
                layer.gravity = .5f;
            }
            if (spec.id == "senrin" && count == 1 && split > 0)
            {
                layer.splitAt = .91f;
                layer.split = 64;
                layer.splitRadius = 6.4f;
                layer.splitSize = .43f;
                layer.splitBrightness = 9;
            }
            if (spec.id == "strobe" && count > 1)
            {
                layer.count = 260;
                layer.radiusJitter = .015f;
                layer.size = .53f;
                layer.brightness = 10;
                layer.strobeHz = 4.7f;
                layer.color0 = new Rgb(1, 1, 1);
            }
            if (spec.effect == ShowEffect.EdgeBounce)
            {
                layer.trail = .32f;
                layer.trailBright = .95f;
            }
            if (spec.effect == ShowEffect.WaterOnly)
            {
                layer.brightness *= 2;
                layer.size *= 1.35f;
                layer.trailBright = .85f;
                layer.color0 = new Rgb(.14f, .64f, 1);
            }
            return layer;
        }
    }
}
