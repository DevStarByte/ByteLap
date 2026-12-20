using System;
using System.Linq;
using Godot;

// A closed track in the XZ plane (Vector2.Y is world Z): centerline points 2 m apart, a width,
// and an on-track grid the sensors and crash checks read.
public class Track
{
    // Medal times in seconds: bronze, silver, gold. Bronze on a track opens the next one.
    // From `-- --calibrate` (time attack, 120 generations, best B): gold = B, silver = B x 1.07, bronze = B x 1.3.
    public record Def(string Name, float Width, float[] Medals, Vector2[] Ctrl);

    public static readonly Def[] All =
    {
        new("Sunset Loop", 16, new[] { 25.3f, 20.8f, 19.4f }, new Vector2[] { new(50, 140), new(70, 60), new(160, 36), new(260, 66), new(340, 44), new(364, 124), new(310, 210), new(220, 180), new(150, 240), new(66, 220) }),
        new("Kettle Bay", 15, new[] { 31.6f, 26.0f, 24.2f }, new Vector2[] { new(60, 60), new(340, 60), new(390, 150), new(340, 240), new(250, 240), new(200, 150), new(150, 240), new(60, 240), new(20, 150) }),
        new("Hairpin Pass", 15, new[] { 46.3f, 38.1f, 35.6f }, new Vector2[] { new(50, 50), new(350, 50), new(356, 112), new(140, 120), new(140, 170), new(350, 176), new(350, 236), new(50, 236) }),
        new("Crown Ridge", 14, new[] { 42.7f, 35.1f, 32.8f }, new Vector2[] { new(40, 240), new(40, 60), new(110, 150), new(180, 50), new(250, 150), new(320, 60), new(390, 60), new(390, 240) }),
        new("Switchback", 14, new[] { 51.6f, 42.4f, 39.6f }, new Vector2[] { new(40, 240), new(40, 50), new(120, 50), new(120, 190), new(190, 190), new(190, 50), new(270, 50), new(270, 190), new(340, 190), new(340, 50), new(380, 80), new(380, 250) }),
        new("Serpent", 13, new[] { 42.4f, 34.9f, 32.5f }, new Vector2[] { new(30, 50), new(100, 105), new(170, 35), new(240, 105), new(310, 35), new(390, 70), new(390, 240), new(310, 185), new(240, 255), new(170, 185), new(100, 255), new(30, 220) }),
    };

    static readonly Track[] cache = new Track[All.Length];
    public static Track Get(int i) => cache[i] ??= new Track(All[i]);
    public static string[] MedalNames = { "Bronze", "Silver", "Gold" };

    // 0 none, 1 bronze, 2 silver, 3 gold.
    public int Medal(float lap) => lap <= 0 ? 0 : D.Medals.Count(m => lap <= m);
    public float Length => N * Spacing;

    public const float Spacing = 2f, Cell = 0.5f;
    public readonly Def D;
    public readonly Vector2[] P;
    public readonly Vector2 Min, Max; // bounds of the centerline
    public int N => P.Length;
    public float HalfW => D.Width / 2;

    readonly bool[] grid;
    readonly int gw, gh;
    readonly Vector2 g0;

    public Track(Def d)
    {
        D = d;
        P = Resample(Spline(d.Ctrl, 24), Spacing);
        Min = Max = P[0];
        foreach (var p in P) { Min = Min.Min(p); Max = Max.Max(p); }

        g0 = Min - Vector2.One * d.Width;
        var size = Max - Min + Vector2.One * d.Width * 2;
        gw = (int)(size.X / Cell) + 1;
        gh = (int)(size.Y / Cell) + 1;
        grid = new bool[gw * gh];
        for (int i = 0; i < N; i++)
        {
            Vector2 a = P[i], b = P[(i + 1) % N];
            var lo = ((a.Min(b) - Vector2.One * HalfW - g0) / Cell).Floor();
            var hi = ((a.Max(b) + Vector2.One * HalfW - g0) / Cell).Ceil();
            for (int y = Math.Max(0, (int)lo.Y); y <= Math.Min(gh - 1, (int)hi.Y); y++)
                for (int x = Math.Max(0, (int)lo.X); x <= Math.Min(gw - 1, (int)hi.X); x++)
                    if (SegDist(g0 + new Vector2(x + 0.5f, y + 0.5f) * Cell, a, b) <= HalfW) grid[y * gw + x] = true;
        }
    }

    public bool On(Vector2 p)
    {
        int x = (int)((p.X - g0.X) / Cell), y = (int)((p.Y - g0.Y) / Cell);
        return x >= 0 && y >= 0 && x < gw && y < gh && grid[y * gw + x];
    }

    // Distance along `angle` to the track edge, capped at max.
    public float Ray(Vector2 from, float angle, float max)
    {
        var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        for (float d = 0.5f; d < max; d += 1f)
            if (!On(from + dir * d)) return d;
        return max;
    }

    // Closest centerline index, searched near the last one so crossing lanes can't confuse it.
    public int Nearest(Vector2 p, int hint)
    {
        int best = hint; float bd = float.MaxValue;
        for (int k = -12; k <= 12; k++)
        {
            int j = ((hint + k) % N + N) % N;
            float d = p.DistanceSquaredTo(P[j]);
            if (d < bd) { bd = d; best = j; }
        }
        return best;
    }

    public float DistTo(Vector2 p)
    {
        float bd = float.MaxValue;
        foreach (var q in P) bd = Math.Min(bd, p.DistanceSquaredTo(q));
        return Mathf.Sqrt(bd);
    }

    // How sharply the road bends around index i: -1 hard left .. +1 hard right.
    public float Bend(int i)
    {
        float a = Mathf.Wrap(Angle(i + 5) - Angle(i - 5), -Mathf.Pi, Mathf.Pi);
        return Mathf.Clamp(a / (Mathf.Pi / 4), -1, 1);
    }

    public Vector2 Tangent(int i) => (P[((i + 1) % N + N) % N] - P[((i - 1) % N + N) % N]).Normalized();
    public float Angle(int i) => Tangent(i).Angle();
    public Vector2 Normal(int i) { var t = Tangent(i); return new Vector2(-t.Y, t.X); }

    static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float t = Mathf.Clamp((p - a).Dot(ab) / Math.Max(ab.LengthSquared(), 1e-6f), 0, 1);
        return p.DistanceTo(a + ab * t);
    }

    // Closed Catmull-Rom through the control points.
    static Vector2[] Spline(Vector2[] c, int per)
    {
        int n = c.Length;
        var o = new Vector2[n * per];
        for (int i = 0; i < n; i++)
        {
            Vector2 p0 = c[(i - 1 + n) % n], p1 = c[i], p2 = c[(i + 1) % n], p3 = c[(i + 2) % n];
            for (int k = 0; k < per; k++)
            {
                float t = (float)k / per, t2 = t * t, t3 = t2 * t;
                o[i * per + k] = 0.5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (3 * p1 - p0 - 3 * p2 + p3) * t3);
            }
        }
        return o;
    }

    static Vector2[] Resample(Vector2[] p, float step)
    {
        var o = new System.Collections.Generic.List<Vector2>();
        float d = 0;
        for (int i = 0; i < p.Length; i++)
        {
            Vector2 a = p[i], b = p[(i + 1) % p.Length];
            float len = a.DistanceTo(b);
            for (; d < len; d += step) o.Add(a.Lerp(b, d / len));
            d -= len;
        }
        return o.ToArray();
    }
}
