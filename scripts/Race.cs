using System;
using System.Collections.Generic;
using System.Linq;

// One population on one track. A generation ends when every car has crashed or stalled,
// time runs out or the leader has done 3 laps; then the best breed the next one.
public class Race
{
    public const float MaxTime = 60, StallTime = 3;

    public readonly Track T;
    public readonly AiConfig Cfg; // read live: evolution and reward changes apply from the next generation
    public readonly List<Car> Cars = new();
    public readonly List<float> History = new(); // best progress per finished generation, in laps
    public readonly List<float> Scores = new();  // best score per finished generation
    public int Gen;
    public float Time, BestLap = -1;
    public Brain Champion;   // best of the last finished generation
    public Car Leader { get; private set; }
    public Action<float> OnLap;
    public Action OnGen;
    readonly Random rng;

    public Race(Track t, AiConfig cfg, int gen, Brain seed, Random rng)
    {
        T = t; Cfg = cfg; Gen = gen; this.rng = rng;
        var b = new List<Brain>();
        if (seed != null)
        {
            b.Add(seed.Clone());
            while (b.Count < cfg.Pop * 5 / 6) b.Add(seed.Child(seed, rng, cfg.MutRate, cfg.MutStrength, 0));
        }
        while (b.Count < cfg.Pop) b.Add(Brain.New(cfg.Shape, rng));
        Start(b);
    }

    void Start(List<Brain> brains)
    {
        Cars.Clear();
        foreach (var br in brains)
        {
            var c = new Car { Brain = br };
            c.Reset(T);
            Cars.Add(c);
        }
        Time = 0;
        Leader = Cars[0];
    }

    public float Score(Car c)
    {
        float prog = c.Best / (float)T.N;
        float lap = c.BestLap > 0 ? Math.Clamp(1 - c.BestLap / MaxTime, 0, 1) : 0;
        float jerk = c.Steps > 0 ? c.Jerk / c.Steps : 0, off = c.Steps > 0 ? c.OffSum / c.Steps : 0;
        var k = Cfg;
        return 10 * (k.WProgress * prog + k.WFinish * c.Laps + k.WLapTime * lap + k.WSurvive * c.Clock / MaxTime
                     - k.WSmooth * jerk * 5 - k.WCenter * off)
               - 0.001f * c.BestT; // same score: whoever got there first
    }

    public void Step(float dt)
    {
        Time += dt;
        Car lead = null, any = Cars[0];
        foreach (var c in Cars)
        {
            if (c.Alive)
            {
                var o = c.Brain.Think(c.Sense(T, Cfg));
                if (c.Drive(o[0], o[1], dt, T) && (BestLap < 0 || c.LastLap < BestLap))
                {
                    BestLap = c.LastLap;
                    OnLap?.Invoke(BestLap);
                }
                if (!T.On(c.Pos) || c.Clock - c.BestT > StallTime) c.Alive = false;
                c.Fit = Score(c);
                if (lead == null || c.Fit > lead.Fit) lead = c;
            }
            if (c.Fit > any.Fit) any = c;
        }
        Leader = lead ?? any;
        if (lead == null || Time >= MaxTime || Leader.Laps >= 3) Evolve();
    }

    void Evolve()
    {
        var k = Cfg;
        var ranked = Cars.OrderByDescending(c => c.Fit).ToList();
        Champion = ranked[0].Brain.Clone();
        History.Add(ranked[0].Best / (float)T.N);
        Scores.Add(ranked[0].Fit);
        var pool = ranked.Take(Math.Max(2, ranked.Count / 5)).Select(c => c.Brain).ToList();
        var next = ranked.Take(Math.Min(k.Elites, k.Pop)).Select(c => c.Brain.Clone()).ToList();
        while (next.Count < k.Pop - k.Fresh)
            next.Add(pool[rng.Next(pool.Count)].Child(pool[rng.Next(pool.Count)], rng, k.MutRate, k.MutStrength, k.Crossover));
        while (next.Count < k.Pop) next.Add(Brain.New(k.Shape, rng));
        Gen++;
        Start(next);
        OnGen?.Invoke();
    }
}
