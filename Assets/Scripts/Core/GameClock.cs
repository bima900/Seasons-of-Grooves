using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Satu-satunya sumber waktu game. Semua sistem simulasi (musim, pohon, api, intruder, spawner)
    /// memakai DeltaTime di sini, BUKAN Time.deltaTime. Input pemain (roh, klik-tahan, UI) tetap waktu nyata.
    /// Tidak memakai Time.timeScale, jadi DOTween/UI tidak ikut dipercepat.
    /// Kecepatan dipilih dari GameConfig.speedSteps (bawaan 1x, 2x, 3x, 4x, 8x).
    public class GameClock : MonoBehaviour
    {
        static readonly float[] DefaultSteps = { 1f, 2f, 3f, 4f, 8f };

        GameConfig cfg;
        int lastDay;
        int speedIndex;

        float[] Steps => cfg != null && cfg.speedSteps != null && cfg.speedSteps.Length > 0 ? cfg.speedSteps : DefaultSteps;

        /// Pilihan kecepatan yang tersedia (urut naik).
        public System.Collections.Generic.IReadOnlyList<float> SpeedSteps => Steps;
        public int SpeedIndex => Mathf.Clamp(speedIndex, 0, Steps.Length - 1);
        /// Kecepatan yang dipilih pemain (belum memperhitungkan jeda / penurunan otomatis).
        public float RequestedSpeed => Mathf.Max(0.1f, Steps[SpeedIndex]);

        public bool Paused { get; set; }
        public float TotalSeconds { get; private set; }

        public static bool ThreatActive => Intruder.Active.Count > 0 || TreeActor.Burning.Count > 0;
        /// Batas kecepatan saat ada ancaman (api / intruder), bila autoSlowOnThreat aktif.
        public float ThreatSpeed => cfg != null ? Mathf.Max(0.1f, cfg.threatMaxSpeed) : 1f;
        public bool SlowedByThreat =>
            cfg != null && cfg.autoSlowOnThreat && RequestedSpeed > ThreatSpeed + 0.001f && ThreatActive;

        /// Kecepatan efektif saat ini (0 saat jeda).
        public float Speed => Paused ? 0f : (SlowedByThreat ? ThreatSpeed : RequestedSpeed);
        /// Delta waktu game untuk frame ini.
        public float DeltaTime => Time.deltaTime * Speed;

        public int Day => cfg != null ? Mathf.FloorToInt(TotalSeconds / cfg.secondsPerDay) : 0;
        public float DayProgress01 => cfg != null ? (TotalSeconds % cfg.secondsPerDay) / cfg.secondsPerDay : 0f;

        public event System.Action<int> DayChanged;

        public void Init(GameConfig config) { cfg = config; lastDay = 0; SetSpeed(1f); }

        /// Pilih langkah kecepatan yang paling dekat dengan nilai s (dipakai juga saat memuat save lama).
        public void SetSpeed(float s)
        {
            var steps = Steps;
            int best = 0; float bestD = float.MaxValue;
            for (int i = 0; i < steps.Length; i++)
            {
                float d = Mathf.Abs(steps[i] - s);
                if (d < bestD) { bestD = d; best = i; }
            }
            speedIndex = best;
        }

        /// Naik / turun satu tingkat (berhenti di ujung).
        public void StepSpeed(int dir) => speedIndex = Mathf.Clamp(SpeedIndex + dir, 0, Steps.Length - 1);

        /// Naik satu tingkat, setelah yang tercepat kembali ke yang paling lambat.
        public void CycleSpeed() => speedIndex = (SpeedIndex + 1) % Steps.Length;

        /// Alias lama (sekarang berputar melalui semua tingkat).
        public void ToggleSpeed() => CycleSpeed();

        /// Pulihkan jam dari save (tanpa memicu DayChanged).
        public void Restore(float totalSeconds, float requestedSpeed)
        {
            TotalSeconds = totalSeconds;
            SetSpeed(requestedSpeed);
            lastDay = Day;
        }

        void Update()
        {
            if (cfg == null) return;
            TotalSeconds += DeltaTime;
            int d = Day;
            if (d != lastDay) { lastDay = d; DayChanged?.Invoke(d); }
        }
    }
}
