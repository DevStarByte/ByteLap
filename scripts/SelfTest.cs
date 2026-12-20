using System;
using System.Linq;
using System.Text.Json;
using Godot;

// godot-mono --headless --path . -- --selftest     checks; exit code = failures
// godot-mono --headless --path . -- --calibrate [n] trains on every track (or track n, from 1) and prints lap times, to set medal times
public static class SelfTest
{
    public static int Run()
    {
        int fails = 0;
        void Check(bool ok, string what) { GD.Print((ok ? "ok   " : "FAIL ") + what); if (!ok) fails++; }

        for (int k = 0; k < Track.All.Length; k++)
        {
            var d = Track.All[k];
            var t = Track.Get(k);
            Check(t.On(t.P[0]) && !t.On(t.P[0] + t.Normal(0) * (t.HalfW + 2)), $"{d.Name}: start is on track, beside it is not");
            // Parts of the loop that are far apart along the track must not touch on the ground.
            int gap = (int)(d.Width * 3 / Track.Spacing);
            bool apart = true;
            for (int i = 0; i < t.N; i++)
                for (int j = i + gap; j < t.N && j < i + t.N - gap; j++)
                    if (t.P[i].DistanceTo(t.P[j]) < d.Width + 4) apart = false;
            Check(apart, $"{d.Name}: {t.Length:0} m, no overlapping sections");
            Check(d.Medals[0] > d.Medals[1] && d.Medals[1] > d.Medals[2] && d.Medals[2] > 0, $"{d.Name}: medals bronze > silver > gold > 0");
        }

        var rng = new Random(7);
        foreach (var cfg in new[]
        {
            new AiConfig(),
            new AiConfig { Hidden = new int[0], Rays = 3 },
            new AiConfig { Hidden = new[] { 24, 24 }, Rays = 15, Fov = 270, SenseSteer = true, SenseTrack = true, Curves = 3 },
        })
        {
            var b = Brain.New(cfg.Shape, rng);
            var car = new Car { Brain = b };
            car.Reset(Track.Get(0));
            var input = car.Sense(Track.Get(0), cfg);
            var o = b.Think(input);
            Check(input.Length == cfg.Inputs && cfg.InputNames().Length == cfg.Inputs && o.Length == 2 && o.All(x => x >= -1 && x <= 1),
                $"brain {string.Join(">", cfg.Shape)}: senses and outputs fit, {cfg.Weights} weights");
            Check(Brain.FromWeights(b.W, cfg.Shape) != null && Brain.FromWeights(b.W, new AiConfig { Rays = cfg.Rays + 1 }.Shape) == null, "saved weights validate by shape");
        }

        var save = new SaveData();
        save.Slots.Add(new AiSlot { Name = "Test", Config = new AiConfig { Rays = 9, Hidden = new[] { 8, 6 }, WCenter = 2 }, Brain = Brain.New(new[] { 2, 3, 2 }, rng).W });
        var back = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(save));
        Check(back.Slots[0].Config.BrainKey == save.Slots[0].Config.BrainKey && back.Slots[0].Config.WCenter == 2 && back.Slots[0].Brain[0][2][2] == save.Slots[0].Brain[0][2][2],
            "save round-trips AI settings and weights");

        var race = new Race(Track.Get(0), new AiConfig(), 1, null, rng);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (race.Gen <= 30 && sw.Elapsed.TotalSeconds < 120) race.Step(1 / 60f);
        var h = race.History;
        GD.Print($"     progress per generation (laps): {string.Join(" ", h.Select(x => x.ToString("0.00")))}  [{sw.Elapsed.TotalSeconds:0.0}s]");
        Check(h.Count >= 10 && h.Skip(h.Count - 5).Max() > h[0] + 0.1f, "population learns: best progress grows over generations");
        var s = race.Scores;
        Check(s.Zip(s.Skip(1)).All(p => p.Second >= p.First - 0.001f), "elitism: best score never gets worse");
        return fails;
    }

    public static void Calibrate(int only)
    {
        var cfg = new AiConfig();
        cfg.Apply(AiConfig.Styles[1]); // time attack
        for (int k = 0; k < Track.All.Length; k++)
        {
            if (only > 0 && k != only - 1) continue;
            var race = new Race(Track.Get(k), cfg, 1, null, new Random(k + 1));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var marks = new System.Collections.Generic.List<string>();
            while (race.Gen <= 120 && sw.Elapsed.TotalSeconds < 150)
            {
                int g = race.Gen;
                race.Step(1 / 60f);
                if (race.Gen != g && race.Gen % 20 == 1) marks.Add($"g{race.Gen - 1}:{Main.Fmt(race.BestLap)}");
            }
            GD.Print($"{Track.All[k].Name,-14} {Track.Get(k).Length,5:0} m  best {Main.Fmt(race.BestLap)} after {race.Gen - 1} gens  [{string.Join(" ", marks)}]");
        }
    }
}
