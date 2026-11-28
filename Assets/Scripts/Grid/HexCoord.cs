using System;
using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Koordinat aksial (q, r) untuk grid hexagonal pointy-top.
    [Serializable]
    public struct HexCoord : IEquatable<HexCoord>
    {
        public int q, r;
        public HexCoord(int q, int r) { this.q = q; this.r = r; }

        public int S => -q - r;
        public int Length => (Mathf.Abs(q) + Mathf.Abs(r) + Mathf.Abs(S)) / 2;

        public static readonly HexCoord[] Directions =
        {
            new HexCoord(1, 0), new HexCoord(1, -1), new HexCoord(0, -1),
            new HexCoord(-1, 0), new HexCoord(-1, 1), new HexCoord(0, 1)
        };

        public HexCoord Neighbor(int dir) => this + Directions[((dir % 6) + 6) % 6];

        public static int Distance(HexCoord a, HexCoord b) => (a - b).Length;

        /// Pembulatan koordinat hex pecahan ke hex terdekat (algoritma cube-round).
        public static HexCoord Round(float fq, float fr)
        {
            float fs = -fq - fr;
            int rq = Mathf.RoundToInt(fq), rr = Mathf.RoundToInt(fr), rs = Mathf.RoundToInt(fs);
            float dq = Mathf.Abs(rq - fq), dr = Mathf.Abs(rr - fr), ds = Mathf.Abs(rs - fs);
            if (dq > dr && dq > ds) rq = -rr - rs;
            else if (dr > ds) rr = -rq - rs;
            return new HexCoord(rq, rr);
        }

        public static HexCoord operator +(HexCoord a, HexCoord b) => new HexCoord(a.q + b.q, a.r + b.r);
        public static HexCoord operator -(HexCoord a, HexCoord b) => new HexCoord(a.q - b.q, a.r - b.r);
        public static bool operator ==(HexCoord a, HexCoord b) => a.q == b.q && a.r == b.r;
        public static bool operator !=(HexCoord a, HexCoord b) => !(a == b);

        public bool Equals(HexCoord o) => q == o.q && r == o.r;
        public override bool Equals(object obj) => obj is HexCoord o && Equals(o);
        public override int GetHashCode() => q * 73856093 ^ r * 19349663;
        public override string ToString() => $"({q},{r})";
    }
}
