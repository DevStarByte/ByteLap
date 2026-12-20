using System.Collections.Generic;
using System.Linq;

// How one AI sees, thinks and learns. Sensor and brain fields change the network's shape, so they need a
// fresh brain; evolution and reward fields apply from the next generation.
public class AiConfig
{
    // Sensors
    public int Rays { get; set; } = 7;
    public float Fov { get; set; } = 180;      // degrees the rays fan out over
    public float Range { get; set; } = 40;     // metres
    public bool SenseSpeed { get; set; } = true;
    public bool SenseSteer { get; set; }
    public bool SenseTrack { get; set; }       // offset from the center line + angle to the road
    public int Curves { get; set; }            // how many bends ahead it can feel
    // Brain
    public int[] Hidden { get; set; } = { 12 };
    // Evolution
    public int Pop { get; set; } = 60;
    public int Elites { get; set; } = 4;
    public int Fresh { get; set; } = 3;
    public float MutRate { get; set; } = 0.1f;
    public float MutStrength { get; set; } = 0.5f;
    public float Crossover { get; set; } = 0.5f;
    // Rewards: score = sum of weight x measurement
    public float WProgress { get; set; } = 1;
    public float WFinish { get; set; } = 1;
    public float WLapTime { get; set; } = 2;
    public float WSurvive { get; set; }
    public float WSmooth { get; set; } = 0.5f;
    public float WCenter { get; set; }

    public const int CurveStep = 10; // centerline points (20 m) between curve probes

    public int Inputs => Rays + (SenseSpeed ? 1 : 0) + (SenseSteer ? 1 : 0) + (SenseTrack ? 2 : 0) + Curves;
    public int[] Shape => Hidden.Prepend(Inputs).Append(2).ToArray();
    public int Weights => Enumerable.Range(1, Shape.Length - 1).Sum(l => Shape[l] * (Shape[l - 1] + 1));
    public string BrainKey => $"{Rays}|{Fov}|{Range}|{SenseSpeed}|{SenseSteer}|{SenseTrack}|{Curves}|{string.Join(",", Hidden)}";
    public float RayAngle(int i) => Rays == 1 ? 0 : -Fov / 2 + Fov * i / (Rays - 1); // degrees, + is right

    public string[] InputNames()
    {
        var n = new List<string>();
        for (int i = 0; i < Rays; i++)
        {
            float a = RayAngle(i);
            n.Add(Mathf0(a) == 0 ? "Ahead" : $"{(a < 0 ? "Left" : "Right")} {Mathf0(System.Math.Abs(a))}");
        }
        if (SenseSpeed) n.Add("Speed");
        if (SenseSteer) n.Add("Steer");
        if (SenseTrack) { n.Add("Offset"); n.Add("Angle"); }
        for (int i = 1; i <= Curves; i++) n.Add($"Curve {i}");
        return n.ToArray();
    }

    static int Mathf0(float a) => (int)System.MathF.Round(a);

    public AiConfig Clone()
    {
        var c = (AiConfig)MemberwiseClone();
        c.Hidden = (int[])Hidden.Clone();
        return c;
    }

    public record Style(string Name, string Desc, float Progress, float Finish, float LapTime, float Survive, float Smooth, float Center);
    public static readonly Style[] Styles =
    {
        new("Balanced", "Get round the track first, then get faster.", 1, 1, 2, 0, 0.5f, 0),
        new("Time attack", "Lap time above everything else.", 1, 2, 5, 0, 0, 0),
        new("Clean driver", "Punishes jerky steering and wandering off the racing line.", 1, 1, 1, 0, 3, 2),
        new("Explorer", "Rewards distance and staying alive.", 2, 0.5f, 0, 2, 0, 0),
    };

    public void Apply(Style s) => (WProgress, WFinish, WLapTime, WSurvive, WSmooth, WCenter) = (s.Progress, s.Finish, s.LapTime, s.Survive, s.Smooth, s.Center);
    public bool Is(Style s) => (WProgress, WFinish, WLapTime, WSurvive, WSmooth, WCenter) == (s.Progress, s.Finish, s.LapTime, s.Survive, s.Smooth, s.Center);

    public record Learning(string Name, string Desc, float Rate, float Strength);
    public static readonly Learning[] LearningStyles =
    {
        new("Bold", "Big changes on every try. Finds new ideas, loses some good ones.", 0.25f, 0.8f),
        new("Balanced", "Medium changes.", 0.1f, 0.5f),
        new("Careful", "Small tweaks to the best drivers. Polishes lap times.", 0.05f, 0.2f),
    };

    public void Apply(Learning l) => (MutRate, MutStrength) = (l.Rate, l.Strength);
    public bool Is(Learning l) => MutRate == l.Rate && MutStrength == l.Strength;
}
