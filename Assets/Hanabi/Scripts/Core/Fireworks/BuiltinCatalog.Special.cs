using System.Collections.Generic;

namespace Hanabi.Core
{
    public static partial class BuiltinCatalog
    {
        static void Oddities(List<FireworkSpec> catalog)
        {
            const FireworkClass odd = FireworkClass.Odd;
            var bees = Add(catalog, "hachi", odd, 7, "buzz", ShowEffect.PerchOnFan);
            bees.effectTiming = new Float2(3, 1.1f);
            foreach (bool perch in new[] { false, true })
            {
                var swarm = Layer(bees, perch ? "うちわ" : "群れ", perch ? 1 : 13, 12,
                    perch ? 4.1f : 3, Lemon, Pattern.Scatter);
                swarm.motion = Motion.Bee;
                swarm.motionArgs = new Float2(5, 8);
                swarm.motionExtra = perch ? 3 : 0;
                swarm.trail = .22f;
                if (perch)
                {
                    swarm.size = .82f;
                    swarm.brightness = 12;
                    swarm.flicker = .45f;
                }
            }

            var freeze = Add(catalog, "tomaru", odd, 5, "burst_mid", ShowEffect.Freeze);
            freeze.effectTiming = new Float2(1.2f, 3);
            var frozen = Layer(freeze, "静止", 270, 21, 4, Cyan);
            Chrysanthemum(frozen);
            frozen.trail = 1.55f;
            Fade(frozen, Silver, 1.5f, Blue, 3.3f);
            frozen.sparks = 16;
            Audio(freeze, "crackle_sparse", 1.5f);

            var rewind = Add(catalog, "makimodoshi", odd, 5, "burst_small", ShowEffect.Rewind);
            rewind.effectTiming = new Float2(1.6f, 2);
            Layer(rewind, "一度目", 160, 13, 1.7f, Pink).trail = .6f;
            var encore = Layer(rewind, "やり直し", 430, 25, 4, Gold);
            encore.secondAct = true;
            encore.trail = 1.1f;
            Fade(encore, Red, 1.25f, Silver, 3);
            Audio(rewind, "rewind", 1.6f);
            Audio(rewind, "burst_mid", 2.6f);

            var jelly = Add(catalog, "kurage", odd, 6, "underwater_burst");
            jelly.launch.height = 62;
            var cap = Layer(jelly, "傘と触手", 340, 15, 7, Cyan, Pattern.Bell);
            cap.motion = Motion.Jellyfish;
            cap.motionArgs = new Float2(.36f, 67);
            cap.gravity = 0;
            cap.trail = .5f;
            cap.trailBright = .45f;
            Fade(cap, Violet, 2.8f, Pink, 5.6f);

            var eye = Add(catalog, "medama", odd, 5, "burst_mid", ShowEffect.Eye);
            eye.effectTiming = new Float2(3, 3);
            var lid = Layer(eye, "まぶた", 210, 22, 6, Silver, Pattern.Lid);
            lid.motion = Motion.Eye;
            lid.radiusJitter = 0;
            lid.size = .47f;
            lid.gravity = 0;
            var iris = Layer(eye, "虹彩", 348, 8, 6, Cyan, Pattern.Iris);
            iris.motion = Motion.Pupil;
            iris.motionArgs = new Float2(6, 0);
            iris.gravity = 0;
            iris.size = .29f;
            iris.brightness = 3.2f;
            var glint = Layer(eye, "瞳の光", 1, 0, 6, Silver, Pattern.Point);
            glint.motion = Motion.Pupil;
            glint.motionArgs = iris.motionArgs;
            glint.velocity = new Float2(-1.5f, 1.65f) * glint.drag;
            glint.size = 1.15f;
            glint.gravity = 0;
            Audio(eye, "blink", 4.45f);

            var duck = Add(catalog, "ahiru", odd, 5, "burst_small", ShowEffect.FloatOnWater);
            duck.effectTiming = new Float2(4, 8);
            var outline = Layer(duck, "輪郭", 180, 15, 4, Lemon, Pattern.Shape);
            outline.shape = ShapeId.Duck;
            outline.color1 = Amber;
            outline.radiusJitter = 0;
            outline.gravity = 0;
            Audio(duck, "squeak", .9f);

            var text = Add(catalog, "mada", odd, 4, "puff");
            var letters = Layer(text, "まだ", 210, 21, 4.6f, Silver, Pattern.Shape);
            letters.shape = ShapeId.Mada;
            letters.color1 = Red;
            letters.radiusJitter = 0;

            var lost = Add(catalog, "maigo", odd, 5, "burst_mid", ShowEffect.LostStar);
            lost.effectTiming = new Float2(20, 1);
            var petals = Layer(lost, "菊", 240, 20, 2, Gold);
            Chrysanthemum(petals);
            petals.trail = 1.1f;
            Fade(petals, Red, 1.3f, Amber, 1.85f);
            var wanderer = Layer(lost, "一人", 1, 0, 20, Lemon, Pattern.Point);
            wanderer.motion = Motion.LostStar;
            wanderer.motionArgs = new Float2(9, 7);
            wanderer.gravity = 0;
            wanderer.trail = 1.1f;
            wanderer.sparks = 10;
            Fade(wanderer, Amber, 10, Silver, 18);
            Audio(lost, "bell", 20);

            var bounce = Add(catalog, "hanekaeri", odd, 5, "burst_small", ShowEffect.EdgeBounce);
            var walls = Layer(bounce, "反射", 13, 760, 4, Green, Pattern.Ring);
            walls.motion = Motion.EdgeBounce;
            walls.drag = .19f;
            walls.gravity = 0;
            walls.trail = .21f;

            var reflection = Add(catalog, "sakasa", odd, 5, "underwater_burst", ShowEffect.WaterOnly);
            reflection.launch.style = LaunchStyle.None;
            reflection.effectTiming = new Float2(0, 4);
            Layer(reflection, "水鏡", 230, 21, 4, Blue).trail = .8f;

            var outside = Add(catalog, "yosomi", odd, 4, "burst_mid", ShowEffect.OffScreen);
            outside.launch.style = LaunchStyle.None;
            outside.effectTiming = new Float2(0, 3);
            var indirect = Layer(outside, "照り返し", 1, 0, 2, Amber, Pattern.Point);
            indirect.brightness = 0;
            indirect.flash = 2.5f;
            indirect.glow = 1.3f;

            var name = Add(catalog, "nanori", odd, 4, "burst_mid", ShowEffect.NameLaunch);
            name.launch.whistle = true;
            var bloom = Layer(name, "文字から菊", 280, 23, 3.5f, Pink);
            Chrysanthemum(bloom);
            bloom.trail = 1.5f;
            Fade(bloom, Gold, 1.45f, Red, 3);
        }

        static void Giants(List<FireworkSpec> catalog)
        {
            const FireworkClass big = FireworkClass.Big;
            const FireworkClass ultra = FireworkClass.Ultra;
            var flower = Add(catalog, "shakukiku", big, 10, "burst_big");
            flower.launch.thickness = 1.1f;
            var giant = Layer(flower, "花弁", 640, 46, 7, Gold);
            giant.drag = 1.35f;
            Chrysanthemum(giant);
            giant.trail = 1.55f;
            giant.trailBright = .32f;
            giant.brightness = 5;
            giant.smoke = 1.4f;
            Fade(giant, Red, 2.66f, Lemon, 5.04f);
            Layer(flower, "中", 330, 35, 4.5f, Silver).glow = .3f;
            Layer(flower, "芯", 130, 16, 3.2f, Green).glow = .3f;

            var gold = Add(catalog, "shakukamuro", big, 8, "burst_big");
            var crown = Layer(gold, "冠", 410, 46, 8, Gold, Pattern.Canopy);
            crown.drag = 1.05f;
            crown.motion = Motion.Droop;
            crown.motionArgs = new Float2(1.3f, 35);
            crown.motionExtra = 1;
            crown.gravity = 0;
            crown.size = .48f;
            crown.trail = 2.2f;
            crown.trailBright = .32f;
            crown.sparks = 17;
            crown.sparkLife = 2;
            crown.crackle = .35f;
            crown.strobeHz = 4;
            crown.strobeFrom = 7.1f;
            crown.smoke = 2;
            Fade(crown, Gold, 4, Amber, 6.56f);
            Audio(gold, "crackle_sparse", 5);

            var barrage = Add(catalog, "starmine", big, 7, "burst_small");
            barrage.shots = 17;
            barrage.sounds[0].volleyOnly = true;
            barrage.shotInterval = .27f;
            barrage.shotSpread = 30;
            // The last tail ends .9 s before the finale: .27 + 2.64 - 1.65 - .36.
            barrage.finaleDelay = 2.64f;
            barrage.palettes.Add(new Palette(Pink, Lemon));
            barrage.palettes.Add(new Palette(Cyan, Silver));
            barrage.palettes.Add(new Palette(Gold, Red));
            var volley = Layer(barrage, "小玉", 80, 12, 1.65f, Gold);
            volley.volleyOnly = true;
            volley.usePalette = true;
            volley.changeAt = new Float2(.55f, 2);
            volley.trail = .36f;
            volley.glow = .15f;
            volley.flash = .55f;
            var finale = Layer(barrage, "尺玉", 640, 46, 3.5f, Gold);
            finale.finaleOnly = true;
            Chrysanthemum(finale);
            finale.trail = .95f;
            finale.trailBright = .32f;
            finale.flash = 1.6f;
            finale.smoke = 1.5f;
            Audio(barrage, "burst_big", 0);
            barrage.sounds[1].finaleOnly = true;

            var giantShell = Add(catalog, "yonshaku", ultra, 10, "burst_giant");
            giantShell.launch.thickness = 1.65f;
            var center = Layer(giantShell, "白芯", 1, 0, .3f, Silver, Pattern.Point);
            center.size = 4;
            center.brightness = 14;
            center.flash = 1.2f;
            var canopy = Layer(giantShell, "大輪", 1700, 94, 16, Gold);
            canopy.drag = .95f;
            canopy.gravity = 7.2f;
            canopy.trail = 1.95f;
            canopy.trailBright = .23f;
            canopy.sparks = 16;
            canopy.sparkLife = 2.3f;
            canopy.sparkSpread = 4;
            canopy.crackle = .5f;
            canopy.glow = .85f;
            canopy.smoke = 2;
            Fade(canopy, Gold, 8, Amber, 13.6f);
            var inside = Layer(giantShell, "内の紅", 560, 56, 5.6f, Silver);
            inside.trail = .5f;
            Fade(inside, Red, 1.55f, Violet, 4.2f);
            Audio(giantShell, "sizzle_rain", 4);

            var dawn = Add(catalog, "yoake", ultra, 6, "burst_giant", ShowEffect.Dawn);
            dawn.effectTiming = new Float2(1, 12);
            var sun = Layer(dawn, "朝日", 1, 0, 13, Gold, Pattern.Point);
            sun.size = 2;
            sun.glow = 3;
            sun.brightness = 4;
            sun.gravity = 0;
            Fade(sun, Amber, 4, Red, 10);
            var rays = Layer(dawn, "光条", 1100, 92, 7.5f, Amber);
            rays.drag = 1.1f;
            rays.gravity = 5;
            rays.trail = 1.45f;
            rays.trailBright = .26f;
            rays.sparks = 14;
            rays.sparkLife = 2;
            Fade(rays, Lemon, 2.625f, Pink, 5.625f);
            Audio(dawn, "birds", 4.6f);

            var mirror = Add(catalog, "mangekyo", ultra, 6, "burst_giant", ShowEffect.Kaleidoscope);
            mirror.effectTiming = new Float2(0, 14);
            mirror.effectValue = 6;
            var first = Layer(mirror, "一の輪", 620, 38, 4.2f, Violet, Pattern.Ring);
            first.trail = .7f;
            first.flash = 1.6f;
            Fade(first, Cyan, 1.68f, Silver, 3.36f);
            var second = Layer(mirror, "二の輪", 900, 58, 4.6f, Cyan, Pattern.Spiral, 1.7f);
            second.args = new Float2(6, .85f);
            second.trail = .7f;
            Fade(second, Pink, 1.84f, Lemon, 3.68f);
            var third = Layer(mirror, "三の輪", 1300, 89, 5.2f, Pink, Pattern.Sphere, 3.5f);
            third.trail = 1;
            Fade(third, Gold, 1.87f, Blue, 3.9f);
            var cascade = Layer(mirror, "花の雨", 90, 66, 1, Amber, Pattern.Scatter, 5.4f);
            cascade.stagger = 2.2f;
            cascade.brightness = .4f;
            cascade.split = 32;
            cascade.splitRainbow = true;
            cascade.splitRadius = 6;
            cascade.splitBrightness = 8;
            var closing = Layer(mirror, "最後の金", 500, 48, 6.6f, Gold, Pattern.Sphere, 7.4f);
            closing.trail = 2.6f;
            closing.sparks = 24;
            closing.crackle = .7f;
            closing.gravity = 9;
            Audio(mirror, "burst_big", 1.7f, 0, -.85f);
            Audio(mirror, "burst_giant", 3.5f, 0, .85f);
            Audio(mirror, "burst_big", 7.4f, 0, -.6f);
        }
    }
}
