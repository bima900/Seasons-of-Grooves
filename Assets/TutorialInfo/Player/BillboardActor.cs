using UnityEngine;

namespace SeasonsOfGrooves
{
    public enum BillboardPose { Idle, Move, Work, Struggle, Flee, Scare }

    /// Karakter 2D sebagai billboard tegak yang selalu menghadap kamera (yaw saja).
    /// Animasi sederhana dari kode: bob (naik-turun), sway (goyang), squash/stretch, dan shake.
    /// Pivot sprite = tengah-bawah (kaki). Arah hadap kiri/kanan (flipX) otomatis dari arah gerak di layar.
    public class BillboardActor : MonoBehaviour
    {
        struct Motion
        {
            public float bobAmp, bobSpeed, swayDeg, swaySpeed, squash, squashSpeed, shake;
            public Motion(float ba, float bs, float sd, float ss, float sq, float sqs, float sh)
            { bobAmp = ba; bobSpeed = bs; swayDeg = sd; swaySpeed = ss; squash = sq; squashSpeed = sqs; shake = sh; }

            public static Motion Lerp(Motion a, Motion b, float k) => new Motion(
                Mathf.Lerp(a.bobAmp, b.bobAmp, k), Mathf.Lerp(a.bobSpeed, b.bobSpeed, k),
                Mathf.Lerp(a.swayDeg, b.swayDeg, k), Mathf.Lerp(a.swaySpeed, b.swaySpeed, k),
                Mathf.Lerp(a.squash, b.squash, k), Mathf.Lerp(a.squashSpeed, b.squashSpeed, k),
                Mathf.Lerp(a.shake, b.shake, k));

            public static Motion For(BillboardPose p)
            {
                switch (p)
                {
                    case BillboardPose.Move:     return new Motion(0.12f, 10f, 6f, 5f, 0.08f, 10f, 0f);
                    case BillboardPose.Work:     return new Motion(0.02f, 3f, 10f, 14f, 0.12f, 14f, 0f);
                    case BillboardPose.Struggle: return new Motion(0.05f, 20f, 14f, 30f, 0.15f, 28f, 0.06f);
                    case BillboardPose.Flee:     return new Motion(0.20f, 16f, 10f, 12f, 0.12f, 16f, 0f);
                    case BillboardPose.Scare:    return new Motion(0.15f, 6f, 8f, 24f, 0.20f, 22f, 0.10f);
                    default:                     return new Motion(0.05f, 2f, 3f, 1.5f, 0.03f, 2f, 0f);
                }
            }
        }

        public SpriteRenderer Renderer { get; private set; }
        /// Getaran tambahan (meter) di atas pose, mis. roh dalam wujud seram.
        public float ExtraShake { get; set; }

        Transform visual;
        Camera cam;
        Vector3 baseScale = Vector3.one;
        Vector3 lastPos;
        float phase;
        BillboardPose pose = BillboardPose.Idle;
        Motion cur, goal;

        void Awake()
        {
            phase = Random.value * 10f;
            cur = goal = Motion.For(BillboardPose.Idle);
            lastPos = transform.position;
        }

        public void Setup(Sprite sprite, Color tint, float scale)
        {
            if (visual == null)
            {
                var go = new GameObject("Billboard");
                go.transform.SetParent(transform, false);
                visual = go.transform;
                Renderer = go.AddComponent<SpriteRenderer>();
            }
            Renderer.sprite = sprite;
            Renderer.color = tint;
            baseScale = Vector3.one * scale;
        }

        /// Panggil setelah objek dipindah paksa (teleport) supaya arah hadap tidak terbalik oleh lompatan posisi.
        public void ResetTracking() => lastPos = transform.position;

        public void SetSprite(Sprite s) { if (Renderer && Renderer.sprite != s) Renderer.sprite = s; }
        public void SetTint(Color c) { if (Renderer) Renderer.color = c; }
        public void SetScale(float s) => baseScale = Vector3.one * s;

        public void SetPose(BillboardPose p)
        {
            if (p == pose) return;
            pose = p;
            goal = Motion.For(p);
        }

        void LateUpdate()
        {
            if (!Renderer) return;
            if (!cam) cam = Camera.main;

            cur = Motion.Lerp(cur, goal, 1f - Mathf.Exp(-8f * Time.deltaTime));
            float t = Time.time + phase;

            // Hadap kiri/kanan menurut arah gerak relatif kamera.
            Vector3 d = transform.position - lastPos;
            lastPos = transform.position;
            if (cam && d.sqrMagnitude > 1e-6f)
            {
                float side = Vector3.Dot(d, cam.transform.right);
                if (Mathf.Abs(side) > 1e-4f) Renderer.flipX = side < 0f;
            }

            // Orientasi: tegak, searah kamera (yaw saja).
            Quaternion face = Quaternion.identity;
            Vector3 right = Vector3.right;
            if (cam)
            {
                face = BillboardMath.Facing(cam);
                right = cam.transform.right;
            }
            float sway = cur.swayDeg * Mathf.Sin(t * cur.swaySpeed);
            visual.rotation = face * Quaternion.Euler(0f, 0f, sway);

            // Squash & stretch (kira-kira menjaga volume).
            float s = Mathf.Sin(t * cur.squashSpeed);
            visual.localScale = new Vector3(baseScale.x * (1f - cur.squash * s), baseScale.y * (1f + cur.squash * s), baseScale.z);

            // Bob + shake dalam ruang dunia.
            float bob = Mathf.Abs(Mathf.Sin(t * cur.bobSpeed)) * cur.bobAmp;
            float sh = cur.shake + ExtraShake;
            Vector3 jitter = sh > 0f ? right * (Random.Range(-1f, 1f) * sh) + Vector3.up * (Random.Range(-1f, 1f) * sh * 0.5f) : Vector3.zero;
            visual.position = transform.position + Vector3.up * bob + jitter;
        }
    }

    /// Sprite placeholder prosedural (tanpa file gambar): badan membulat + dua mata.
    public static class PlaceholderSprites
    {
        public static Sprite Make(Color body, Color eyes, bool wavyBottom, int w = 96, int h = 128)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            float cx = w * 0.5f, r = w * 0.42f, topY = h * 0.62f;
            float eyeY = topY + r * 0.05f, eyeR = r * 0.17f, eyeDX = r * 0.38f;
            Color32 clear = new Color32(0, 0, 0, 0), b32 = body, e32 = eyes;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx;
                    float bottom = wavyBottom ? h * 0.12f + Mathf.Sin(x * 0.28f) * h * 0.03f : h * 0.06f;
                    bool inside;
                    if (y < bottom) inside = false;
                    else if (y <= topY) inside = Mathf.Abs(dx) <= r;
                    else inside = dx * dx + (y - topY) * (y - topY) <= r * r;

                    Color32 c = inside ? b32 : clear;
                    if (inside)
                    {
                        float l = x - (cx - eyeDX), rr = x - (cx + eyeDX), ey = y - eyeY;
                        if (l * l + ey * ey <= eyeR * eyeR || rr * rr + ey * ey <= eyeR * eyeR) c = e32;
                    }
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            // 64 px per unit -> tinggi 2 m pada skala 1; pivot tengah-bawah.
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 64f);
        }
    }
}
