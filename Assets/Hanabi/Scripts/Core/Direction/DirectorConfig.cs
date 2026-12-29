using System;

namespace Hanabi.Core
{
    [Serializable]
    public sealed class DirectorConfig
    {
        [Serializable]
        public struct Band
        {
            public string label;
            public Float2 seconds;
            public float weight;
            public bool isLong;

            public Band(string label, float min, float max, float weight, bool isLong = false)
            {
                this.label = label;
                seconds = new Float2(min, max);
                this.weight = weight;
                this.isLong = isLong;
            }
        }

        public int seed;
        public Band[] bands =
        {
            new Band("すぐ", 11, 26, .44f),
            new Band("ふつう", 30, 75, .45f),
            new Band("長い", 80, 140, .25f, true),
            new Band("忘れたころ", 150, 210, .07f, true)
        };
        public float longAfterLong = .3f;
        public float shortAfterShorts = .25f;
        public Float2 firstWait = new Float2(11, 16);
        // The first few minutes stay close together, so nobody leaves before the night has shown itself.
        public Float2[] openingWaits = { new Float2(18, 32), new Float2(30, 55), new Float2(45, 75) };
        public float tensionFullAt = 150;
        public Float2 shoboiWeight = new Float2(.30f, .42f);
        public Float2 classicWeight = new Float2(.42f, .16f);
        public Float2 oddWeight = new Float2(.16f, .22f);
        public Float2 bigWeight = new Float2(.03f, .17f);
        public Float2 dudWeight = new Float2(.035f, .08f);
        public Float2 feintWeight = new Float2(.02f, .10f);
        public int maxLetdowns = 3;
        public float bigPerLetdown = 1.5f;
        public Float2 firstUltraMinutes = new Float2(5, 12);
        public float ultraMinMinutes = 9;
        public float ultraGuaranteeMinutes = 28;
        public float ultraCurve = 2.2f;
        public Float2 ultraSilence = new Float2(75, 135);
        public Float2 ultraHang = new Float2(2.6f, 4.4f);
        public float ultraFalseStart = .35f;
        public Float2 ultraRest = new Float2(55, 95);
        public float shoboiAfterUltra = .6f;
        public Float2 omenSeconds = new Float2(5, 15);
        public float bluff = .22f;
        public Float2 bigHang = new Float2(.7f, 1.9f);
        public int recentMemory = 6;
        public float undiscoveredBoost = 1.8f;
    }
}
