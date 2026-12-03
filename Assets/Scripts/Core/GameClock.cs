using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Satu-satunya sumber waktu game. Semua sistem simulasi (musim, pohon, api, intruder, spawner)
    /// memakai DeltaTime di sini, BUKAN Time.deltaTime. Input pemain (roh, klik-tahan, UI) tetap waktu nyata.
    /// Tidak memakai Time.timeScale, jadi DOTween/UI tidak ikut dipercepat.
    public class GameClock : MonoBehaviour
    {
        GameConfig cfg;
        int lastDay;

        public float RequestedSpeed { get; private set; } = 1f;
        public bool Paused { get; set; }
        public float TotalSeconds { get; private set; }

        public static bool ThreatActive => Intruder.Active.Count > 0 || TreeActor.Burning.Count > 0;
        public bool SlowedByThreat => cfg != null && cfg.autoSlowOnThreat && RequestedSpeed > 1f && ThreatActive;

        /// Kecepatan efektif saat ini (0 saat jeda).
        public float Speed => Paused ? 0f : (SlowedByThreat ? 1f : RequestedSpeed);
        /// Delta waktu game untuk frame ini.
        public float DeltaTime => Time.deltaTime * Speed;

        public int Day => cfg != null ? Mathf.FloorToInt(TotalSeconds / cfg.secondsPerDay) : 0;
        public float DayProgress01 => cfg != null ? (TotalSeconds % cfg.secondsPerDay) / cfg.secondsPerDay : 0f;

        public event System.Action<int> DayChanged;

        public void Init(GameConfig config) { cfg = config; lastDay = 0; }

        public void SetSpeed(float s) => RequestedSpeed = s >= 1.5f ? 2f : 1f;

        /// Pulihkan jam dari save (tanpa memicu DayChanged).
        public void Restore(float totalSeconds, float requestedSpeed)
        {
            TotalSeconds = totalSeconds;
            SetSpeed(requestedSpeed);
            lastDay = Day;
        }
        public void ToggleSpeed() => SetSpeed(RequestedSpeed > 1f ? 1f : 2f);

        void Update()
        {
            if (cfg == null) return;
            TotalSeconds += DeltaTime;
            int d = Day;
            if (d != lastDay) { lastDay = d; DayChanged?.Invoke(d); }
        }
    }
}
