using System;
using System.Runtime.InteropServices;

namespace Hanabi.Core
{
    /// <summary>画面の決まった高さ。1単位は画面の高さの1/100。</summary>
    public static class Scene
    {
        public const float WaterLine = 28;
        public const float BridgeCenter = 21, BridgeHalfWidth = 21, BridgeDeck = 36;
    }

    [Serializable, StructLayout(LayoutKind.Sequential)]
    public struct Float2
    {
        public float x, y;

        public Float2(float x, float y)
        {
            this.x = x;
            this.y = y;
        }

        public static Float2 operator +(Float2 left, Float2 right) =>
            new Float2(left.x + right.x, left.y + right.y);

        public static Float2 operator -(Float2 left, Float2 right) =>
            new Float2(left.x - right.x, left.y - right.y);

        public static Float2 operator *(Float2 value, float scale) =>
            new Float2(value.x * scale, value.y * scale);

        public float Lerp(float fraction) => x + (y - x) * fraction;
    }

    [Serializable, StructLayout(LayoutKind.Sequential)]
    public struct Rgb
    {
        public float r, g, b;

        public Rgb(float r, float g, float b)
        {
            this.r = r;
            this.g = g;
            this.b = b;
        }
    }
}
