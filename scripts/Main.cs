using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

// Builds the world in code, runs the race at a fixed 60 Hz step (times the sim speed), handles input,
// the camera and switching between AIs and tracks.
public partial class Main : Node3D
{
    public static readonly int[] Speeds = { 1, 4, 16 };
    const float Dt = 1 / 60f;

    public Race Race;
    public Car Player;
    public SaveData Data;
    public bool Driving, Paused, Overview, MenuOpen;
    public int SpeedIdx;
    public string Toast = "";
    public float ToastT;

    public AiSlot Slot => Data.Slots[Data.Active];
    public Car ViewCar => Driving ? Player : Race.Leader;

    readonly Random rng = new();
    readonly List<CarModel> models = new();
    AiSlot raceSlot;   // the AI the running race belongs to, so progress saves to the right one
    int builtTrack = -1;
    CarModel playerModel;
    Node3D trackRoot;
    Camera3D cam;
    ImmediateMesh rays;
    Label3D bestTag;
    Hud hud;
    Menu menu;
    Vector3 camEye, camTarget;
    float acc;
    StandardMaterial3D liveMat, deadMat, leadMat, playerMat, wheelMat;

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--selftest")) { GetTree().Quit(SelfTest.Run()); return; }
        if (args.Contains("--calibrate")) { SelfTest.Calibrate(int.TryParse(args.LastOrDefault(), out int n) ? n : 0); GetTree().Quit(); return; }

        Data = SaveData.Load();
        BuildEnvironment();
        liveMat = Models.Mat(new Color(0.2f, 0.85f, 0.78f, 0.55f));
        deadMat = Models.Mat(new Color(0.45f, 0.47f, 0.52f, 0.18f));
        leadMat = Models.Mat(Colors.White);
        playerMat = Models.Mat(new Color(0.96f, 0.96f, 1f));
        wheelMat = Models.Mat(new Color(0.07f, 0.07f, 0.09f));

        playerModel = new CarModel();
        playerModel.Paint(playerMat, wheelMat);
        AddChild(playerModel.Root);
        rays = new ImmediateMesh();
        AddChild(new MeshInstance3D { Mesh = rays, MaterialOverride = Models.Mat(Colors.White, unshaded: true, vertexColor: true), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        bestTag = new Label3D { FontSize = 64, OutlineSize = 12, PixelSize = 0.02f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, Modulate = new Color(1, 0.85f, 0.4f) };
        AddChild(bestTag);
        AddChild(cam = new Camera3D { Fov = 65, Far = 4000 });

        StartRace();
        AddChild(hud = new Hud { M = this });
        var layer = new CanvasLayer { Layer = 2 };
        AddChild(layer);
        layer.AddChild(menu = new Menu { M = this });
        OpenMenu("Home");
    }

    void BuildEnvironment()
    {
        var sky = new Sky { SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = new Color(0.18f, 0.42f, 0.85f), SkyHorizonColor = new Color(0.7f, 0.82f, 0.95f) } };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky, Sky = sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            SsaoEnabled = true, // contact shadows under cars, barriers and stands (Forward+)
            FogEnabled = true, FogLightColor = new Color(0.7f, 0.8f, 0.92f), FogDensity = 0.0003f, // light enough that the overview camera stays clear
            AdjustmentEnabled = true, AdjustmentContrast = 1.1f, AdjustmentSaturation = 1.15f, // Filmic flattens colour a bit
        };
        AddChild(new WorldEnvironment { Environment = env });
        var sun = new DirectionalLight3D { ShadowEnabled = true, LightEnergy = 1.15f, DirectionalShadowMaxDistance = 160 };
        sun.RotationDegrees = new Vector3(-50, -35, 0);
        AddChild(sun);
        var grass = Models.Mat(new Color(0.42f, 0.62f, 0.3f));
        AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(4000, 4000) }, Position = new Vector3(0, -0.05f, 0), MaterialOverride = grass });
        AddChild(new Mood { M = this, Env = env, Sun = sun, Ground = grass });
    }

    // ---------- AIs and tracks ----------

    void SaveProgress()
    {
        if (Race?.Champion == null || raceSlot == null) return;
        raceSlot.Brain = Race.Champion.W;
        raceSlot.Gen = Race.Gen;
    }

    void StartRace()
    {
        var s = raceSlot = Slot;
        var t = Track.Get(Data.Track);
        Race = new Race(t, s.Config, s.Gen, Brain.FromWeights(s.Brain, s.Config.Shape), rng)
        {
            BestLap = s.BestOn(t),
            OnLap = lap => LapRecord(s, t, lap),
            OnGen = () => { SaveProgress(); Data.Store(); },
        };
        if (builtTrack != Data.Track)
        {
            trackRoot?.QueueFree();
            AddChild(trackRoot = Models.Track(t, rng));
            builtTrack = Data.Track;
        }
        Player?.Reset(t);
        RefreshPaint();
        Data.Store();
    }

    void LapRecord(AiSlot s, Track t, float lap)
    {
        int before = t.Medal(s.BestOn(t)), now = t.Medal(lap);
        s.Best[t.D.Name] = lap;
        if (now > before)
        {
            int next = Data.Track + 1;
            Say($"{s.Name} won {Track.MedalNames[now - 1]} on {t.D.Name}: {Fmt(lap)}" + (before == 0 && next < Track.All.Length ? $". {Track.All[next].Name} is open!" : ""));
            Data.Store();
        }
        else Say($"{s.Name} best lap: {Fmt(lap)}");
    }

    public void SetTrack(int i)
    {
        if (!Data.Unlocked(i)) return;
        SaveProgress();
        Data.Track = i;
        StartRace();
    }

    public void SelectSlot(int i)
    {
        if (i == Data.Active) return;
        SaveProgress();
        Data.Active = i;
        StartRace();
    }

    public void NewSlot()
    {
        if (Data.Slots.Count >= SaveData.MaxSlots) return;
        SaveProgress();
        int n = Data.Slots.Count;
        Data.Slots.Add(new AiSlot { Name = AiSlot.Names.FirstOrDefault(x => Data.Slots.All(s => s.Name != x)) ?? $"AI {n + 1}", Paint = n % AiSlot.Paints.Length });
        Data.Active = n;
        StartRace();
    }

    public void DeleteSlot()
    {
        if (Data.Slots.Count < 2) return;
        Data.Slots.RemoveAt(Data.Active);
        Data.Active = Math.Min(Data.Active, Data.Slots.Count - 1);
        Race = null;   // don't save the deleted AI's progress anywhere
        if (!Data.Unlocked(Data.Track)) Data.Track = 0;
        StartRace();
    }

    // Wipe what the current AI learned; keeps its name and settings.
    public void RestartAi()
    {
        var s = Slot;
        s.Brain = null; s.Gen = 1; s.Best.Clear();
        Race = null;
        if (!Data.Unlocked(Data.Track)) Data.Track = 0;
        StartRace();
        Say($"{s.Name} starts over with random brains.");
    }

    public void ApplyBrain(AiConfig d)
    {
        var c = Slot.Config;
        (c.Rays, c.Fov, c.Range, c.SenseSpeed, c.SenseSteer, c.SenseTrack, c.Curves, c.Hidden) =
            (d.Rays, d.Fov, d.Range, d.SenseSpeed, d.SenseSteer, d.SenseTrack, d.Curves, (int[])d.Hidden.Clone());
        RestartAi();
    }

    public void RefreshPaint() => leadMat.AlbedoColor = AiSlot.Paints[raceSlot.Paint];

    public string NextGoal()
    {
        var t = Track.Get(Data.Track);
        int m = t.Medal(Slot.BestOn(t));
        return m < 3 ? $"Next goal: beat {Fmt(t.D.Medals[m])} for {Track.MedalNames[m]}" : "Gold! Now beat your own record.";
    }

    // ---------- Menu, driving, input ----------

    public void OpenMenu(string tab)
    {
        MenuOpen = true;
        menu.Visible = true;
        hud.Visible = false;
        menu.Show(tab);
    }

    public void CloseMenu()
    {
        MenuOpen = false;
        menu.Visible = false;
        hud.Visible = true;
        Data.Store();   // sliders in the lab change the config without saving each tick
    }

    public void StartDriving() { if (!Driving) ToggleDrive(); }

    public void ToggleDrive()
    {
        Driving = !Driving;
        if (Driving) { Player = new Car(); Player.Reset(Race.T); Overview = false; }
        Say(Driving ? $"You drive: WASD / arrows or a gamepad. Beat {Slot.Name}'s lap." : $"Back to watching {Slot.Name}.");
    }

    public void Say(string s) { Toast = s; ToastT = 4; }

    public static string Fmt(float s) => s < 0 ? "--:--.--" : $"{(int)s / 60}:{s % 60:00.00}";

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (MenuOpen)
        {
            if (k.PhysicalKeycode is Key.Escape or Key.Tab) { CloseMenu(); GetViewport().SetInputAsHandled(); }
            return;
        }
        switch (k.PhysicalKeycode)
        {
            case Key.F: ToggleDrive(); break;
            case Key.C: Overview = !Overview; break;
            case Key.Space: Paused = !Paused; break;
            case Key.Key1: SpeedIdx = 0; break;
            case Key.Key2: SpeedIdx = 1; break;
            case Key.Key3: SpeedIdx = 2; break;
            case Key.Escape when Driving: ToggleDrive(); break;
            case Key.Escape or Key.Tab: OpenMenu("Home"); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    // ---------- Simulation and drawing ----------

    public override void _Process(double delta)
    {
        if (Race == null) return;
        float d = (float)delta;
        if (!Paused)
        {
            acc += d;
            for (int n = 0; acc >= Dt && n < 4; n++) { acc -= Dt; Tick(); }
            acc = Mathf.Min(acc, Dt); // drop time we couldn't simulate instead of spiralling
        }
        ToastT -= d;
        UpdateVisuals(d);
    }

    void Tick()
    {
        int k = Driving ? 1 : Speeds[SpeedIdx];
        for (int s = 0; s < k; s++) Race.Step(Dt);
        if (Driving) StepPlayer();
    }

    void StepPlayer()
    {
        float steer = Held(Key.D, Key.Right) - Held(Key.A, Key.Left) + Input.GetJoyAxis(0, JoyAxis.LeftX);
        float gas = Held(Key.W, Key.Up) - Held(Key.S, Key.Down) + Input.GetJoyAxis(0, JoyAxis.TriggerRight) - Input.GetJoyAxis(0, JoyAxis.TriggerLeft);
        if (Mathf.Abs(steer) < 0.1f) steer = 0;
        if (MenuOpen) steer = gas = 0;
        Player.Sense(Race.T, Race.Cfg);
        if (Player.Drive(steer, gas, Dt, Race.T))
        {
            string name = Race.T.D.Name;
            float lap = Player.LastLap, mine = Data.YourBest.GetValueOrDefault(name, -1);
            string vsAi = Race.BestLap < 0 ? "" : lap < Race.BestLap ? $", faster than {Slot.Name}!" : $", {Slot.Name} is {lap - Race.BestLap:0.00}s faster";
            if (mine < 0 || lap < mine) { Data.YourBest[name] = lap; Data.Store(); Say($"New personal best {Fmt(lap)}{vsAi}"); }
            else Say($"Lap {Fmt(lap)}{vsAi}");
        }
        if (!Race.T.On(Player.Pos)) Player.Respawn(Race.T);
    }

    static float Held(Key a, Key b) => Input.IsPhysicalKeyPressed(a) || Input.IsPhysicalKeyPressed(b) ? 1 : 0;

    void UpdateVisuals(float d)
    {
        while (models.Count < Race.Cars.Count) { var m = new CarModel(); models.Add(m); AddChild(m.Root); }
        var lead = Race.Leader;
        for (int i = 0; i < models.Count; i++)
        {
            bool used = i < Race.Cars.Count;
            models[i].Root.Visible = used;
            if (!used) continue;
            var c = Race.Cars[i];
            models[i].Place(c);
            models[i].Paint(c == lead ? leadMat : c.Alive ? liveMat : deadMat, c.Alive ? wheelMat : deadMat);
        }
        playerModel.Root.Visible = Driving;
        if (Driving) playerModel.Place(Player);
        bestTag.Text = raceSlot.Name;
        bestTag.Position = new Vector3(lead.Pos.X, 2.8f, lead.Pos.Y);

        // Sensor lines of the car the camera follows: green when clear, red when the edge is close.
        var v = ViewCar;
        var cfg = Race.Cfg;
        rays.ClearSurfaces();
        if (v.Rays.Length == cfg.Rays && cfg.Rays > 0)
        {
            rays.SurfaceBegin(Mesh.PrimitiveType.Lines);
            var from = new Vector3(v.Pos.X, 0.6f, v.Pos.Y);
            for (int i = 0; i < cfg.Rays; i++)
            {
                var dir = Vector2.FromAngle(v.Heading + Mathf.DegToRad(cfg.RayAngle(i))) * v.Rays[i] * cfg.Range;
                var col = new Color(1, 0.2f, 0.2f).Lerp(new Color(0.3f, 1, 0.5f), v.Rays[i]);
                rays.SurfaceSetColor(col); rays.SurfaceAddVertex(from);
                rays.SurfaceSetColor(col); rays.SurfaceAddVertex(from + new Vector3(dir.X, 0, dir.Y));
            }
            rays.SurfaceEnd();
        }

        Vector3 eye, target;
        if (Overview)
        {
            var t = Race.T;
            var c = (t.Min + t.Max) / 2;
            float ext = Mathf.Max(t.Max.X - t.Min.X, t.Max.Y - t.Min.Y);
            target = new Vector3(c.X, 0, c.Y);
            eye = target + new Vector3(0, ext * 0.8f, ext * 0.45f);
        }
        else
        {
            var p = new Vector3(v.Pos.X, 0, v.Pos.Y);
            var f = new Vector3(v.Dir.X, 0, v.Dir.Y);
            eye = p - f * 12 + Vector3.Up * 4.5f;
            target = p + f * 8 + Vector3.Up;
        }
        float k = camEye == Vector3.Zero ? 1 : 1 - Mathf.Exp(-5 * d);
        camEye = camEye.Lerp(eye, k);
        camTarget = camTarget.Lerp(target, k);
        cam.LookAtFromPosition(camEye, camTarget, Vector3.Up);
    }
}
