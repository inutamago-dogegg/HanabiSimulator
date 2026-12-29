using System.Collections.Generic;

namespace Hanabi.Core
{
    public static partial class BuiltinCatalog
    {
        static Rgb Gold => new Rgb(1, .64f, .13f);
        static Rgb Amber => new Rgb(1, .34f, .08f);
        static Rgb Silver => new Rgb(.86f, .93f, 1);
        static Rgb Red => new Rgb(1, .07f, .045f);
        static Rgb Green => new Rgb(.12f, 1, .22f);
        static Rgb Blue => new Rgb(.1f, .26f, 1);
        static Rgb Violet => new Rgb(.55f, .14f, 1);
        static Rgb Pink => new Rgb(1, .2f, .46f);
        static Rgb Lemon => new Rgb(1, .8f, .16f);
        static Rgb Cyan => new Rgb(.16f, .8f, 1);

        public static List<FireworkSpec> Create()
        {
            var catalog = new List<FireworkSpec>(33);
            Small(catalog);
            Classics(catalog);
            Oddities(catalog);
            Giants(catalog);
            return catalog;
        }

        static FireworkSpec Add(List<FireworkSpec> catalog, string id, FireworkClass cls, int weight, string cue, ShowEffect effect = ShowEffect.None)
        {
            int size = cls switch
            {
                FireworkClass.Shoboi => 0,
                FireworkClass.Big => 2,
                FireworkClass.Ultra => 3,
                _ => 1
            };
            var spec = new FireworkSpec
            {
                id = id, displayName = Texts[id].name, note = Texts[id].note,
                cls = cls, weight = weight, shellSize = size, effect = effect,
                distanceMeters = size switch { 0 => 210, 1 => 410, 2 => 625, _ => 823.2f },
                launch = new LaunchSpec
                {
                    riseSeconds = size switch { 0 => 2.5f, 1 => 3.6f, 2 => 4.6f, _ => 5 },
                    thickness = .32f + .22f * size,
                    style = size >= 2 ? LaunchStyle.Tiger : LaunchStyle.Comet
                }
            };
            if (cue != null)
                Audio(spec, cue, 0);
            catalog.Add(spec);
            return spec;
        }

        static void Audio(FireworkSpec spec, string cue, float time, float volume = 0, float pan = 0, float pitch = 1)
        {
            spec.sounds.Add(new SoundCue
            {
                cue = cue, time = time, volumeDb = volume, pan = pan, pitch = pitch
            });
        }

        static StarLayer Layer(FireworkSpec spec, string label, int count, float radius, float life,
            Rgb color, Pattern pattern = Pattern.Sphere, float delay = 0)
        {
            var layer = new StarLayer
            {
                label = label, count = count, radius = radius, life = life, pattern = pattern,
                delay = delay, color0 = color, color1 = color, color2 = color,
                flash = spec.layers.Count == 0 ? 1 : 0, smoke = spec.layers.Count == 0 ? 1 : 0
            };
            spec.layers.Add(layer);
            return layer;
        }

        static void Fade(StarLayer layer, Rgb next, float seconds, Rgb last, float finish)
        {
            layer.color1 = next;
            layer.color2 = last;
            layer.changeAt = new Float2(seconds / layer.life, finish / layer.life);
        }

        static void Small(List<FireworkSpec> catalog)
        {
            const FireworkClass small = FireworkClass.Shoboi;
            var snack = Add(catalog, "ponkashi", small, 10, "pop");
            snack.launch.thickness = .65f;
            var grains = Layer(snack, "粒", 6, 6, .9f, Gold, Pattern.Ring);
            grains.drag = 6;
            grains.gravity = 32;
            grains.trail = .21f;
            grains.flash = .25f;

            var sparkler = Add(catalog, "senko", small, 6, "senko");
            sparkler.launch.height = 74;
            var ball = Layer(sparkler, "火球", 1, 0, 4.2f, Amber, Pattern.Point);
            ball.size = 1.15f;
            ball.brightness = 10;
            ball.flash = .25f;
            ball.gravity = 0;
            ball.flicker = .55f;
            var sparks = Layer(sparkler, "火花", 98, 5, .22f, Gold, Pattern.Ring, .5f);
            sparks.stagger = 3.4f;
            sparks.radiusJitter = .16f;
            sparks.size = .25f;
            sparks.brightness = 10;
            sparks.glow = 0;
            sparks.split = 3;
            sparks.splitAt = .46f;
            sparks.splitRadius = 2.5f;
            sparks.splitLife = .16f;
            sparks.splitTrail = .14f;
            sparks.splitSize = .2f;
            sparks.splitBrightness = 9;
            sparks.splitColor = Lemon;
            sparks.drag = 9;
            sparks.trail = .16f;
            sparks.crackle = .6f;
            var drop = Layer(sparkler, "落下", 1, 0, 1.15f, Amber, Pattern.Point, 4.2f);
            drop.size = ball.size;
            drop.brightness = ball.brightness;
            drop.glow = 0;
            drop.gravity = 28;
            drop.drag = .6f;
            drop.trail = .25f;

            var smoke = Add(catalog, "kemuri", small, 6, "puff", ShowEffect.SmokeRing);
            smoke.effectTiming = new Float2(1, 13);
            smoke.launch.style = LaunchStyle.Bare;

            var wobble = Add(catalog, "hyoro", small, 6, null, ShowEffect.OffScreen);
            wobble.launch.style = LaunchStyle.Wobble;
            wobble.effectTiming = new Float2(1.5f, .5f);
            Audio(wobble, "burst_tiny", 1.5f, 0, 1);

            var half = Add(catalog, "hanbun", small, 5, "burst_small");
            var right = Layer(half, "右", 100, 6.4f, 2.2f, Gold, Pattern.Half);
            right.args = new Float2(1, 0);
            right.trail = .72f;
            right.radiusJitter = .065f;
            var left = Layer(half, "左", 12, .78f, .48f, Silver, Pattern.Half, 2.4f);
            left.args = new Float2(-1, 0);
            left.drag = 7;
            Audio(half, "squeak", 2.4f, -6, -.2f, 1.35f);

            var runner = Add(catalog, "nezumi", small, 5, "spin");
            runner.launch.style = LaunchStyle.None;
            runner.launch.height = Scene.WaterLine;
            var wheel = Layer(runner, "水面", 1, 0, 5, Gold, Pattern.Point);
            wheel.motion = Motion.WaterRunner;
            wheel.trail = .24f;
            wheel.sparks = 24;
            var pop = Layer(runner, "終点", 27, 5, .75f, Red, Pattern.Sphere, 5);
            pop.drag = 5;
            pop.flash = .5f;
            Audio(runner, "burst_tiny", 5);
        }

        static void Chrysanthemum(StarLayer layer)
        {
            layer.radiusJitter = .07f;
            layer.motion = Motion.Droop;
            layer.motionArgs = new Float2(2, 1.65f);
            layer.motionExtra = .65f;
            layer.ember = new Rgb(1, .19f, .045f);
        }

        static void Classics(List<FireworkSpec> catalog)
        {
            const FireworkClass classic = FireworkClass.Classic;
            var chrysanthemum = Add(catalog, "kiku", classic, 10, "burst_mid");
            var core = Layer(chrysanthemum, "芯", 1, 0, .18f, Silver, Pattern.Point);
            core.size = 2;
            core.brightness = 14;
            var petals = Layer(chrysanthemum, "花弁", 360, 23, 3.2f, Gold);
            Chrysanthemum(petals);
            petals.drag = 3.25f;
            petals.trail = 1.65f;
            petals.sparks = 12;
            Fade(petals, Red, 1.4f, Amber, 2.8f);

            var peony = Add(catalog, "botan", classic, 9, "burst_mid");
            var dots = Layer(peony, "丸い粒", 145, 22, 3, Blue);
            dots.size = .76f;
            dots.brightness = 4;
            dots.flicker = 0;
            dots.radiusJitter = 0;
            Fade(dots, Pink, 1.3f, Pink, 3);

            var willow = Add(catalog, "yanagi", classic, 7, "burst_mid");
            var threads = Layer(willow, "金糸", 230, 22, 5.8f, Gold);
            threads.drag = 5;
            threads.motion = Motion.Droop;
            threads.motionArgs = new Float2(.8f, 35);
            threads.motionExtra = 1.6f;
            threads.lifeJitter = .055f;
            threads.gravity = 0;
            threads.size = .22f;
            threads.trail = 1.85f;
            threads.trailBright = .64f;
            threads.flash = .7f;
            threads.glow = .55f;
            threads.smoke = 1.3f;

            var crown = Add(catalog, "kamuro", classic, 7, "burst_mid");
            var rain = Layer(crown, "冠", 215, 24, 6, Gold, Pattern.Canopy);
            rain.drag = 1.4f;
            rain.motion = Motion.Droop;
            rain.motionArgs = new Float2(.85f, 20);
            rain.motionExtra = .7f;
            rain.gravity = 0;
            rain.size = .53f;
            rain.trail = 2;
            rain.trailBright = .42f;
            rain.sparks = 26;
            rain.sparkLife = 1.7f;
            rain.crackle = .55f;
            Fade(rain, Amber, 3, Silver, 5.75f);
            rain.strobeHz = 5;
            rain.strobeFrom = 5.15f;
            Audio(crown, "crackle_sparse", 5);

            var triple = Add(catalog, "yaeshin", classic, 6, "burst_mid");
            Layer(triple, "外", 380, 24, 3.2f, Red).trail = .7f;
            Layer(triple, "中", 170, 14, 3.4f, Green, Pattern.Sphere, .12f);
            Layer(triple, "芯", 70, 6, 3.65f, Silver, Pattern.Sphere, .24f);
            Audio(triple, "pop", .12f);
            Audio(triple, "pop", .24f);

            var flowers = Add(catalog, "senrin", classic, 7, "burst_mid");
            foreach (bool late in new[] { false, true })
            {
                var seeds = Layer(flowers, late ? "遅咲き" : "種", late ? 1 : 23, 20.5f,
                    late ? 3.9f : .9f, Amber, Pattern.Scatter);
                seeds.brightness = .45f;
                seeds.size = .16f;
                seeds.stagger = late ? 0 : .36f;
                seeds.drag = 3.6f;
                seeds.gravity = .4f;
                seeds.split = 38;
                seeds.splitRadius = 5;
                seeds.splitLife = 1.45f;
                seeds.splitRainbow = true;
                seeds.splitSound = "pop";
            }

            var strobe = Add(catalog, "strobe", classic, 5, "burst_mid");
            var flashes = Layer(strobe, "点滅", 210, 23, 3.5f, Silver);
            flashes.strobeHz = 3.4f;
            flashes.gravity = .1f;
            flashes.crackle = .45f;
            var last = Layer(strobe, "最後の一粒", 1, 0, 4.6f, Silver, Pattern.Point);
            last.offset = new Float2(9, 6);
            last.strobeHz = 2;
            Audio(strobe, "crackle_sparse", .9f);

            var falls = Add(catalog, "niagara", classic, 4, "sizzle_rain");
            falls.launch.style = LaunchStyle.None;
            falls.launch.height = Scene.BridgeDeck;
            falls.launch.fixedPlace = true;
            falls.launch.x = Scene.BridgeCenter;
            var curtain = Layer(falls, "鉄橋", 260, Scene.BridgeHalfWidth - 1, 8, Silver, Pattern.Line);
            curtain.sparks = 58;
            curtain.sparkLife = 3.1f;
            curtain.sparkFall = 17;
            curtain.gravity = .05f;
            curtain.radiusJitter = 0;
            curtain.flash = 0;
            curtain.glow = 1.1f;

            var smile = Add(catalog, "katamono", classic, 5, "burst_small");
            var face = Layer(smile, "笑顔", 220, 22, 4.4f, Gold, Pattern.Shape);
            face.shape = ShapeId.Smile;
            face.motion = Motion.TurnToFront;
            face.radiusJitter = 0;
            face.color1 = Red;
        }
    }
}
