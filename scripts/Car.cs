using Godot;

// One car: arcade physics, configurable senses and progress along the track. Same code for AI and player.
public class Car
{
    public const float MaxSpeed = 45, Accel = 18, Brake = 35, Drag = 0.3f, TurnRate = 2.2f;

    public Brain Brain;
    public Vector2 Pos;
    public float Heading, Speed, Clock, LastSteer, Offset;
    public int Idx, Prog, Best, Laps;   // Prog counts centerline points passed, Laps * N per full lap
    public float BestT, LapStart, LastLap = -1, BestLap = -1, Fit;
    public float Jerk, OffSum; public int Steps; // for the smooth-steering and stay-centered penalties
    public bool Alive = true;
    public float[] Rays = new float[0]; // 0 = wall touching, 1 = clear
    float[] input = new float[0];

    public Vector2 Dir => Vector2.FromAngle(Heading);

    public void Reset(Track t)
    {
        Pos = t.P[0]; Heading = t.Angle(0); Speed = Clock = BestT = LapStart = Fit = LastSteer = Offset = Jerk = OffSum = 0;
        Idx = Prog = Best = Laps = Steps = 0; LastLap = BestLap = -1; Alive = true;
    }

    public float[] Sense(Track t, AiConfig cfg)
    {
        if (input.Length != cfg.Inputs) input = new float[cfg.Inputs];
        if (Rays.Length != cfg.Rays) Rays = new float[cfg.Rays];
        int k = 0;
        for (int i = 0; i < cfg.Rays; i++)
            input[k++] = Rays[i] = t.Ray(Pos, Heading + Mathf.DegToRad(cfg.RayAngle(i)), cfg.Range) / cfg.Range;
        if (cfg.SenseSpeed) input[k++] = Speed / MaxSpeed;
        if (cfg.SenseSteer) input[k++] = LastSteer;
        if (cfg.SenseTrack)
        {
            input[k++] = Mathf.Clamp(Offset, -1, 1);
            input[k++] = Mathf.Wrap(Heading - t.Angle(Idx), -Mathf.Pi, Mathf.Pi) / Mathf.Pi;
        }
        for (int c = 1; c <= cfg.Curves; c++) input[k++] = t.Bend(Idx + c * AiConfig.CurveStep);
        return input;
    }

    // Returns true when this step finished a lap (its time is in LastLap).
    public bool Drive(float steer, float gas, float dt, Track t)
    {
        steer = Mathf.Clamp(steer, -1, 1); gas = Mathf.Clamp(gas, -1, 1);
        Clock += dt;
        Jerk += Mathf.Abs(steer - LastSteer); LastSteer = steer;
        Speed += (gas >= 0 ? gas * Accel : gas * Brake) * dt - Speed * Drag * dt;
        Speed = Mathf.Clamp(Speed, -8, MaxSpeed);
        // Needs some speed to turn, and turns wider when fast.
        float grip = Mathf.Clamp(Mathf.Abs(Speed) / 6, 0, 1) * (1 - 0.4f * Mathf.Abs(Speed) / MaxSpeed);
        Heading += steer * TurnRate * grip * Mathf.Sign(Speed) * dt;
        Pos += Dir * Speed * dt;

        int j = t.Nearest(Pos, Idx), d = j - Idx;
        if (d > t.N / 2) d -= t.N;
        if (d < -t.N / 2) d += t.N;
        Idx = j; Prog += d;
        Offset = (Pos - t.P[Idx]).Dot(t.Normal(Idx)) / t.HalfW;
        OffSum += Mathf.Abs(Offset); Steps++;
        if (Prog > Best) { Best = Prog; BestT = Clock; }
        if (Prog < (Laps + 1) * t.N) return false;
        Laps++; LastLap = Clock - LapStart; LapStart = Clock;
        if (BestLap < 0 || LastLap < BestLap) BestLap = LastLap;
        return true;
    }

    public void Respawn(Track t)
    {
        Pos = t.P[Idx]; Heading = t.Angle(Idx); Speed = 0;
    }
}
