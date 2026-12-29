using System;
using System.Collections.Generic;

namespace Hanabi.Core
{
    [Serializable]
    public struct PlanRequest
    {
        public int seed;
        public float hangSeconds;
        public bool isDud;
        public float aspect, wind, density;
    }

    [Serializable]
    public sealed class StarBatch
    {
        public StarInstance[] stars;
        public int trailSegments, sparks;
        public bool isLaunch;
    }

    [Serializable]
    public struct LightEvent
    {
        public float time;
        public Float2 position;
        public Rgb color;
        public float peak, decay, glow, duration;
    }

    [Serializable]
    public struct SmokePuff
    {
        public float time;
        public Float2 position, velocity;
        public float life, startRadius, endRadius, density;
    }

    [Serializable]
    public struct PlannedSound
    {
        public string cue;
        public float sourceTime, arrivalTime, distanceMeters, pan, volumeDb, pitch;
    }

    public enum StageKind { Zoom, Shake, Dawn, Kaleidoscope, Gaze, Fan, Name, WaterOnly, Duck, LostStar }

    [Serializable]
    public struct StageCue
    {
        public float time, duration;
        public StageKind kind;
        public float value;
        public Float2 position;
    }

    [Serializable]
    public sealed class ShotPlan
    {
        public string specId;
        // Stars, light and smoke use picture seconds. Sound, stage and public bounds use real seconds.
        public List<StarBatch> batches = new List<StarBatch>();
        public List<LightEvent> lights = new List<LightEvent>();
        public List<SmokePuff> smoke = new List<SmokePuff>();
        public List<PlannedSound> sounds = new List<PlannedSound>();
        public List<StageCue> stage = new List<StageCue>();
        public TimeWarp warp;
        public float burstTime, endTime;
        public Float2 center;
    }
}
