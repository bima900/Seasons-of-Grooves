using System;
using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Snapshot LENGKAP keadaan game pada saat disimpan (JsonUtility).
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public string savedAtUtc;
        public int tileCount;
        public int gridSignature;

        public ClockSave clock = new ClockSave();
        public SeasonSave season = new SeasonSave();
        public WeatherSave weather = new WeatherSave();
        public FireSave fire = new FireSave();
        public SpawnerSave spawner = new SpawnerSave();
        public PlanterSave planter = new PlanterSave();
        public bool hasCamera;
        public CameraSave camera = new CameraSave();

        /// Hanya petak yang BUKAN default (Overgrown tanpa pohon/dekorasi tidak disimpan).
        public List<TileSave> tiles = new List<TileSave>();
        public List<IntruderSave> intruders = new List<IntruderSave>();
    }

    [Serializable] public class ClockSave { public float totalSeconds; public float speed = 1f; }
    [Serializable] public class SeasonSave { public int index; public float timer; public int totalElapsed; }
    [Serializable] public class WeatherSave { public int kind, display; public bool inEpisode; public float timer, intensity, rainMultiplier = 1f; }
    [Serializable] public class FireSave { public float timer; public int tickCount; }
    [Serializable] public class SpawnerSave { public float timer, warnTimer, pendingX, pendingZ; public bool warning; }
    [Serializable] public class PlanterSave { public Vector3 position; }
    [Serializable] public class CameraSave { public Vector3 position; public float yaw, pitch; }

    [Serializable] public class TreeSave { public int stage; public float stageTimer, age, hp, fireMeter; public bool burning; }

    [Serializable]
    public class TileSave
    {
        public int q, r, state;
        public bool hasDecor;
        public int decorSeed;
        public int treeSeed;
        public bool hasTree;
        public TreeSave tree = new TreeSave();
    }

    [Serializable]
    public class IntruderSave
    {
        public string defName;
        public int kind;
        public Vector3 pos;
        public int phase;
        public float actionTimer, searchTimer, noTargetTimer;
        public Vector2 fleeDir;
        public bool hasTarget;
        public int targetQ, targetR;
    }
}
