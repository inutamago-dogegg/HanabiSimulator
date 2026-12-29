using System;
using System.Collections.Generic;
using static System.MathF;

namespace Hanabi.Core
{
    internal static class Shapes
    {
        // Independent strokes prevent bright connecting segments between eyes, letters and accents.
        public static (Float2 point, bool accent)[] Sample(ShapeId shape, int count)
        {
            var segments = new List<(Float2 from, Float2 to, float end, bool accent)>();
            float total = 0;

            void Stroke(bool accent, params Float2[] points)
            {
                for (int index = 1; index < points.Length; index++)
                {
                    var delta = points[index] - points[index - 1];
                    total += Sqrt(delta.x * delta.x + delta.y * delta.y);
                    segments.Add((points[index - 1], points[index], total, accent));
                }
            }

            void Arc(float x, float y, float width, float height, float start, float end, bool accent)
            {
                var points = new Float2[33];
                for (int index = 0; index < points.Length; index++)
                {
                    float angle = (start + (end - start) * index / 32) * PI / 180;
                    points[index] = new Float2(x + width * Cos(angle), y + height * Sin(angle));
                }
                Stroke(accent, points);
            }

            switch (shape)
            {
                case ShapeId.Smile:
                    Arc(0, 0, 1, 1, 0, 360, false);
                    Arc(0, -.02f, .58f, .6f, 200, 340, true);
                    Arc(-.36f, .34f, .07f, .17f, 0, 360, true);
                    Arc(.36f, .34f, .07f, .17f, 0, 360, true);
                    break;
                case ShapeId.Duck:
                    Stroke(false, new(-.02f,.12f), new(-.14f,.36f), new(-.12f,.68f),
                        new(.08f,.92f), new(.36f,.95f), new(.6f,.78f), new(.66f,.5f),
                        new(.56f,.24f), new(.76f,-.28f), new(.6f,-.58f), new(.28f,-.74f),
                        new(-.3f,-.76f), new(-.72f,-.6f), new(-.96f,-.26f), new(-1,.16f),
                        new(-.8f,.04f), new(-.5f,.02f), new(-.02f,.12f));
                    Stroke(true, new(.64f,.66f), new(.92f,.62f), new(1,.5f), new(.9f,.42f), new(.66f,.44f));
                    Arc(.36f, .66f, .06f, .08f, 0, 360, true);
                    Stroke(false, new(-.56f,-.2f), new(-.3f,-.42f), new(.06f,-.4f), new(.26f,-.18f),
                        new(-.1f,-.12f), new(-.56f,-.2f));
                    break;
                case ShapeId.Mada:
                    Stroke(false, new(-1.5f,.52f), new(-.38f,.52f));
                    Stroke(false, new(-1.42f,.16f), new(-.46f,.16f));
                    Stroke(false, new(-.92f,.9f), new(-.92f,-.42f), new(-1,-.64f), new(-1.2f,-.72f),
                        new(-1.4f,-.6f), new(-1.4f,-.42f), new(-1.2f,-.32f), new(-.92f,-.36f),
                        new(-.62f,-.48f), new(-.38f,-.72f));
                    Stroke(false, new(.24f,.56f), new(1.04f,.6f));
                    Stroke(false, new(.68f,.92f), new(.56f,.3f), new(.3f,-.68f));
                    Stroke(false, new(.84f,.16f), new(1.4f,.18f));
                    Stroke(false, new(.82f,-.3f), new(.86f,-.54f), new(1.08f,-.64f), new(1.5f,-.6f));
                    Stroke(true, new(1.24f,.9f), new(1.34f,.7f));
                    Stroke(true, new(1.44f,.98f), new(1.54f,.78f));
                    break;
            }

            var result = new (Float2, bool)[count];
            int segment = 0;
            float scale = shape == ShapeId.Mada ? 1 / 1.55f : 1;
            for (int index = 0; index < count; index++)
            {
                float distance = total * (index + .5f) / count;
                while (segments[segment].end < distance)
                    segment++;
                var line = segments[segment];
                float start = segment == 0 ? 0 : segments[segment - 1].end;
                float fraction = (distance - start) / (line.end - start);
                result[index] = ((line.from + (line.to - line.from) * fraction) * scale, line.accent);
            }
            return result;
        }
    }
}
