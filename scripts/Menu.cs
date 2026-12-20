using System.Collections.Generic;
using System;
using System.Linq;
using Godot;

// Full-screen menu over the running race: Home (your AIs and the current track), Tracks (campaign and medals)
// and AI Lab (style, sensors and brain, evolution and rewards). Pages rebuild from save data on every change.
public partial class Menu : Control
{
    public Main M;
    string tab = "Home", lab = "Style";
    AiConfig draft;   // Brain page edits wait here until Apply & restart
    bool armDelete, armRestart;
    HBoxContainer tabs;
    ScrollContainer scroll;
    VBoxContainer page;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); // already in the tree: plain SetAnchorsPreset would keep the zero rect
        Theme = Ui.MakeTheme();
        var bg = new ColorRect { Color = new Color(0.035f, 0.045f, 0.06f, 0.92f) };
        bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(bg);
        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 28);
        AddChild(margin);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 18);
        margin.AddChild(col);

        var top = Ui.Row(col, 8);
        Ui.Text(top, "ByteLap", 38, Ui.Accent);
        Ui.Spacer(top);
        tabs = Ui.Row(top, 8);
        Ui.Spacer(top);
        Ui.Btn(top, "Back to race (Esc)", M.CloseMenu, hot: true);

        scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        col.AddChild(scroll);
        page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        page.AddThemeConstantOverride("separation", 18);
        scroll.AddChild(page);
        Rebuild();
    }

    public void Show(string t)
    {
        tab = t;
        draft = null;
        armDelete = armRestart = false;
        if (scroll != null) { scroll.ScrollVertical = 0; Rebuild(); }
    }

    async void Rebuild()
    {
        int keep = scroll.ScrollVertical;
        Ui.Clear(tabs);
        foreach (var t in new[] { "Home", "Tracks", "AI Lab" }) Ui.Tab(tabs, t, t == tab, () => Show(t));
        Ui.Clear(page);
        switch (tab)
        {
            case "Home": Home(); break;
            case "Tracks": Tracks(); break;
            default: Lab(); break;
        }
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        scroll.ScrollVertical = keep;
    }

    // ---------- Home ----------

    void Home()
    {
        var d = M.Data;
        var s = M.Slot;
        Ui.Text(page, "Your AIs", 15, Ui.Dim);
        var row = Ui.Row(page);
        for (int i = 0; i < SaveData.MaxSlots; i++)
        {
            int k = i;
            if (i < d.Slots.Count)
            {
                var x = d.Slots[i];
                Ui.Card(row, $"AI {i + 1}", x.Name, $"Generation {x.Gen}  ·  {x.MedalCount()} medals", i == d.Active,
                    () => { M.SelectSlot(k); Rebuild(); }, 100, AiSlot.Paints[x.Paint]);
            }
            else Ui.Card(row, $"AI {i + 1}", "+ New AI", "Starts from random brains.", false, () => { M.NewSlot(); Rebuild(); }, 100);
        }

        var cols = Ui.Row(page, 18);
        var left = Ui.Panel(cols);
        var t = Track.Get(d.Track);
        var cfg = s.Config;
        Ui.Text(left, "Spec sheet", 15, Ui.Dim);
        var nameRow = Ui.Row(left);
        var name = new LineEdit { Text = s.Name, MaxLength = 16, CustomMinimumSize = new Vector2(280, 48), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        name.AddThemeFontSizeOverride("font_size", 26);
        name.TextSubmitted += v => Rename(v);
        name.FocusExited += () => Rename(name.Text);
        nameRow.AddChild(name);
        Ui.Text(nameRow, "Rename by typing", 14, Ui.Dim);

        var paints = Ui.Row(left, 8);
        Ui.Text(paints, "Paint", 15, Ui.Dim);
        for (int i = 0; i < AiSlot.Paints.Length; i++)
        {
            int k = i;
            var b = new Button { CustomMinimumSize = new Vector2(44, 44), FocusMode = FocusModeEnum.None };
            var c = AiSlot.Paints[i];
            b.AddThemeStyleboxOverride("normal", Ui.Box(c, 22, s.Paint == i ? Ui.Ink : null));
            b.AddThemeStyleboxOverride("hover", Ui.Box(c.Lightened(0.15f), 22, Ui.Ink));
            b.Pressed += () => { s.Paint = k; M.RefreshPaint(); Rebuild(); };
            paints.AddChild(b);
        }

        var facts = Ui.Grid(left, 2, 8);
        void Fact(string k, string v) { Ui.Text(facts, k, 16, Ui.Dim); Ui.Text(facts, v, 18); }
        Fact("Generation", s.Gen.ToString());
        Fact("Brain", $"{string.Join(" > ", cfg.Shape)}  ·  {cfg.Weights} weights");
        Fact("Sensors", $"{cfg.Rays} rays  ·  {cfg.Fov:0} deg  ·  {cfg.Range:0} m");
        Fact("Cars per generation", cfg.Pop.ToString());
        Fact("Driving style", AiConfig.Styles.FirstOrDefault(cfg.Is)?.Name ?? "Custom mix");
        Fact("Medals", $"{s.MedalCount()} / {Track.All.Length * 3}  ·  same AI on every track");
        var actions = Ui.Row(left);
        Ui.Btn(actions, "Open AI Lab", () => Show("AI Lab"));
        if (d.Slots.Count > 1)
            Ui.Btn(actions, armDelete ? $"Click again to delete {s.Name}" : "Delete this AI", () =>
            {
                if (armDelete) M.DeleteSlot();
                armDelete = !armDelete;
                Rebuild();
            });

        var right = Ui.Panel(cols);
        Ui.Text(right, "Training track", 15, Ui.Dim);
        Ui.Text(right, t.D.Name, 28);
        Ui.Text(right, $"Circuit  ·  {t.Length / 1000:0.00} km", 15, Ui.Dim);
        right.AddChild(new TrackPreview { T = t, CustomMinimumSize = new Vector2(0, 170) });
        float best = s.BestOn(t);
        var bestRow = Ui.Row(right);
        Ui.Text(bestRow, "AI best lap", 16, Ui.Dim);
        Ui.Spacer(bestRow);
        Ui.Text(bestRow, Main.Fmt(best), 26);
        Ui.MedalRows(right, t, best);
        Ui.Text(right, M.NextGoal(), 17, Ui.Teal, wrap: true);
        var go = Ui.Row(right);
        Ui.Btn(go, "Change track", () => Show("Tracks"));
        Ui.Btn(go, "Race it yourself", () => { M.CloseMenu(); M.StartDriving(); });
        var train = Ui.Btn(right, $"Start training  ·  {cfg.Pop} cars", M.CloseMenu, hot: true);
        train.CustomMinimumSize = new Vector2(0, 64);
        train.AddThemeFontSizeOverride("font_size", 24);
    }

    void Rename(string v)
    {
        if (string.IsNullOrWhiteSpace(v) || v.Trim() == M.Slot.Name) return;
        M.Slot.Name = v.Trim();
        M.Data.Store();
    }

    // ---------- Tracks ----------

    void Tracks()
    {
        var d = M.Data;
        Ui.Text(page, "Campaign. Bronze on a track opens the next one. The selected AI drives every track with the same brain.", 16, Ui.Dim, wrap: true);
        var grid = Ui.Grid(page, 3, 14);
        for (int i = 0; i < Track.All.Length; i++)
        {
            int k = i;
            var t = Track.Get(i);
            bool open = d.Unlocked(i), current = d.Track == i;
            var c = Ui.Panel(grid);
            var head = Ui.Row(c);
            Ui.Text(head, $"{i + 1:00}", 18, Ui.Dim);
            Ui.Text(head, t.D.Name, 22, open ? Ui.Ink : Ui.Dim);
            Ui.Text(c, $"Circuit  ·  {t.Length / 1000:0.00} km  ·  {t.D.Width:0} m wide", 14, Ui.Dim);
            c.AddChild(new TrackPreview { T = t, Col = open ? Ui.Ink : new Color(Ui.Dim, 0.4f), CustomMinimumSize = new Vector2(0, 150) });
            float best = M.Slot.BestOn(t), mine = d.YourBest.GetValueOrDefault(t.D.Name, -1);
            Ui.MedalRows(c, t, best);
            var g = Ui.Grid(c, 2, 4);
            Ui.Text(g, "AI best lap", 15, Ui.Dim); Ui.Text(g, Main.Fmt(best), 20);
            Ui.Text(g, "Your best lap", 15, Ui.Dim); Ui.Text(g, Main.Fmt(mine), 20);
            var b = Ui.Btn(c, current ? "Selected" : open ? "Select" : $"Locked: bronze on {Track.All[i - 1].Name}", () => { M.SetTrack(k); Rebuild(); }, hot: open && !current);
            b.Disabled = !open || current;
        }
    }

    // ---------- AI Lab ----------

    void Lab()
    {
        var cfg = M.Slot.Config;
        var bar = Ui.Row(page, 8);
        foreach (var t in new[] { "Style", "Brain", "Fine tuning" }) Ui.Tab(bar, t, t == lab, () => { lab = t; draft = null; scroll.ScrollVertical = 0; Rebuild(); });
        Ui.Spacer(bar);
        if (lab == "Brain")
        {
            draft ??= cfg.Clone();
            bool changed = draft.BrainKey != cfg.BrainKey;
            Ui.Text(bar, changed ? "Sensor and brain changes start this AI over from scratch." : "Change sensors or brain, then apply.", 15, Ui.Dim);
            var discard = Ui.Btn(bar, "Discard", () => { draft = null; Rebuild(); });
            var apply = Ui.Btn(bar, "Apply & restart", () => { M.ApplyBrain(draft); draft = null; Rebuild(); }, hot: true);
            discard.Disabled = apply.Disabled = !changed;
            BrainPage(apply, discard);
            return;
        }
        Ui.Text(bar, "Changes apply from the next generation.", 15, Ui.Dim);
        Ui.Btn(bar, armRestart ? "Click again: wipes what it learned" : "Start this AI over", () =>
        {
            if (armRestart) M.RestartAi();
            armRestart = !armRestart;
            Rebuild();
        });
        if (lab == "Style") StylePage(cfg);
        else TuningPage(cfg);
    }

    void StylePage(AiConfig cfg)
    {
        var p = Ui.Panel(page);
        Ui.Text(p, "Driving style", 26);
        Ui.Text(p, "What should your AI care about?", 16, Ui.Dim);
        var g = Ui.Grid(p, 2);
        for (int i = 0; i < AiConfig.Styles.Length; i++)
        {
            var st = AiConfig.Styles[i];
            Ui.Card(g, $"Style {i + 1}", st.Name, st.Desc, cfg.Is(st), () => { cfg.Apply(st); Rebuild(); });
        }
        if (!AiConfig.Styles.Any(cfg.Is)) Ui.Text(p, "Custom mix: you set it in Fine tuning.", 16, Ui.Teal);

        var q = Ui.Panel(page);
        Ui.Text(q, "Learning style", 26);
        Ui.Text(q, "How different is each new try from your best drivers?", 16, Ui.Dim);
        var g2 = Ui.Grid(q, 3);
        for (int i = 0; i < AiConfig.LearningStyles.Length; i++)
        {
            var ls = AiConfig.LearningStyles[i];
            Ui.Card(g2, $"Learn {i + 1}", ls.Name, ls.Desc, cfg.Is(ls), () => { cfg.Apply(ls); Rebuild(); });
        }
        if (!AiConfig.LearningStyles.Any(cfg.Is)) Ui.Text(q, "Custom mutation settings from Fine tuning.", 16, Ui.Teal);
    }

    void BrainPage(Button apply, Button discard)
    {
        var x = draft;
        var cfg = M.Slot.Config;
        var cols = Ui.Row(page, 18);
        var left = Ui.Panel(cols);
        var right = Ui.Panel(cols);
        Label summary = null;
        var fan = new RayFan { Cfg = x, CustomMinimumSize = new Vector2(0, 200) };
        void Changed()
        {
            fan.QueueRedraw();
            summary.Text = $"{string.Join(" > ", x.Shape)}  ·  {x.Weights} weights";
            apply.Disabled = discard.Disabled = x.BrainKey == cfg.BrainKey;
        }

        Ui.Text(left, "Sensors", 26);
        left.AddChild(fan);
        Ui.Slider(left, "Rays", "Distance sensors that measure how far away the edge of the road is.", 1, 15, 1, x.Rays, v => $"{v:0}", v => { x.Rays = (int)v; Changed(); });
        Ui.Slider(left, "Field of view", "How wide the rays fan out in front of the car.", 30, 270, 5, x.Fov, v => $"{v:0} deg", v => { x.Fov = (float)v; Changed(); });
        Ui.Slider(left, "Range", "How far each ray can see.", 15, 80, 5, x.Range, v => $"{v:0} m", v => { x.Range = (float)v; Changed(); });
        Ui.Text(left, "Extra senses", 15, Ui.Dim);
        var senses = Ui.Grid(left, 3);
        Ui.Card(senses, x.SenseSpeed ? "On" : "Off", "Speed", "Knows how fast it is going.", x.SenseSpeed, () => { x.SenseSpeed = !x.SenseSpeed; Rebuild(); }, 135);
        Ui.Card(senses, x.SenseSteer ? "On" : "Off", "Steering", "Feels where its wheel is turned.", x.SenseSteer, () => { x.SenseSteer = !x.SenseSteer; Rebuild(); }, 135);
        Ui.Card(senses, x.SenseTrack ? "On" : "Off", "Track position", "Distance to the center line and angle to the road.", x.SenseTrack, () => { x.SenseTrack = !x.SenseTrack; Rebuild(); }, 135);
        Ui.Slider(left, "Curve preview", $"How many bends ahead (every {AiConfig.CurveStep * Track.Spacing:0} m) the car feels coming.", 0, 3, 1, x.Curves, v => $"{v:0}", v => { x.Curves = (int)v; Changed(); });

        Ui.Text(right, "Brain", 26);
        summary = Ui.Text(right, "", 22, Ui.Accent);
        Ui.Text(right, "Hidden layers. More layers can learn trickier driving, but learn more slowly.", 15, Ui.Dim, wrap: true);
        var layers = Ui.Grid(right, 3);
        string[] kinds = { "Direct", "Standard", "Deep" }, descs = { "Senses steer the car directly.", "One layer of neurons in between.", "Trickier moves, slower to learn." };
        for (int n = 0; n < 3; n++)
        {
            int k = n;
            Ui.Card(layers, kinds[n], n == 0 ? "None" : $"{n} layer{(n > 1 ? "s" : "")}", descs[n], x.Hidden.Length == n, () =>
            {
                x.Hidden = Enumerable.Range(0, k).Select(i => i < x.Hidden.Length ? x.Hidden[i] : 12).ToArray();
                Rebuild();
            }, 135);
        }
        for (int i = 0; i < x.Hidden.Length; i++)
        {
            int k = i;
            Ui.Slider(right, $"Layer {i + 1} neurons", i == 0 ? "More neurons can hold more ideas about driving." : "A second layer combines what the first one found.",
                2, 32, 1, x.Hidden[i], v => $"{v:0}", v => { x.Hidden[k] = (int)v; Changed(); });
        }
        Changed();
    }

    void TuningPage(AiConfig cfg)
    {
        var cols = Ui.Row(page, 18);
        var left = Ui.Panel(cols);
        var lh = Ui.Row(left);
        Ui.Text(lh, "Evolution", 26);
        Ui.Spacer(lh);
        Ui.Btn(lh, "Defaults", () =>
        {
            var d = new AiConfig();
            (cfg.Pop, cfg.Elites, cfg.Fresh, cfg.MutRate, cfg.MutStrength, cfg.Crossover) = (d.Pop, d.Elites, d.Fresh, d.MutRate, d.MutStrength, d.Crossover);
            Rebuild();
        });
        Ui.Slider(left, "Cars per generation", "More cars try more ideas at once, but each generation takes longer to simulate.", 10, 150, 5, cfg.Pop, v => $"{v:0} cars", v => cfg.Pop = (int)v);
        Ui.Slider(left, "Elites", "Best cars copied unchanged, so good drivers are never lost.", 0, 10, 1, cfg.Elites, v => $"{v:0}", v => cfg.Elites = (int)v);
        Ui.Slider(left, "Mutation rate", "Share of weights that change in each child.", 0.01, 0.5, 0.01, cfg.MutRate, v => $"{v * 100:0}%", v => cfg.MutRate = (float)v);
        Ui.Slider(left, "Mutation strength", "How far a changed weight moves. Big steps explore, small steps fine-tune.", 0.05, 1.5, 0.05, cfg.MutStrength, v => $"{v:0.00}", v => cfg.MutStrength = (float)v);
        Ui.Slider(left, "Crossover", "Chance a child mixes two parents instead of copying one.", 0, 1, 0.05, cfg.Crossover, v => $"{v * 100:0}%", v => cfg.Crossover = (float)v);
        Ui.Slider(left, "Fresh blood", "Brand-new random brains each generation, to escape dead ends.", 0, 10, 1, cfg.Fresh, v => $"{v:0}", v => cfg.Fresh = (int)v);

        var right = Ui.Panel(cols);
        var rh = Ui.Row(right);
        Ui.Text(rh, "Rewards", 26);
        Ui.Spacer(rh);
        Ui.Btn(rh, "Defaults", () => { cfg.Apply(AiConfig.Styles[0]); Rebuild(); });
        var presets = Ui.Row(right, 6);
        foreach (var st in AiConfig.Styles) Ui.Tab(presets, st.Name, cfg.Is(st), () => { cfg.Apply(st); Rebuild(); });
        var mix = Ui.Text(right, "", 15, Ui.Teal);
        void Mix() => mix.Text = AiConfig.Styles.Any(cfg.Is) ? "Preset: " + AiConfig.Styles.First(cfg.Is).Name : "Custom: your own mix.";
        Mix();
        Ui.Text(right, "Score = sum of weight x measurement. The best scores become the parents of the next generation.", 15, Ui.Dim, wrap: true);
        Ui.Text(right, "Rewards", 15, Ui.Dim);
        Ui.Slider(right, "Progress", "Points for every bit of the lap the car covers.", 0, 5, 0.1, cfg.WProgress, v => $"{v:0.0}", v => { cfg.WProgress = (float)v; Mix(); });
        Ui.Slider(right, "Finish bonus", "Bonus for every lap completed.", 0, 5, 0.1, cfg.WFinish, v => $"{v:0.0}", v => { cfg.WFinish = (float)v; Mix(); });
        Ui.Slider(right, "Lap time", "Rewards finishing well under the time limit.", 0, 10, 0.1, cfg.WLapTime, v => $"{v:0.0}", v => { cfg.WLapTime = (float)v; Mix(); });
        Ui.Slider(right, "Survival", "Rewards driving for longer before crashing or stalling.", 0, 5, 0.1, cfg.WSurvive, v => $"{v:0.0}", v => { cfg.WSurvive = (float)v; Mix(); });
        Ui.Text(right, "Penalties", 15, Ui.Dim);
        Ui.Slider(right, "Smooth steering", "Penalty for jerky, nervous steering.", 0, 10, 0.1, cfg.WSmooth, v => $"{v:0.0}", v => { cfg.WSmooth = (float)v; Mix(); });
        Ui.Slider(right, "Stay centered", "Penalty for drifting away from the center line.", 0, 10, 0.1, cfg.WCenter, v => $"{v:0.0}", v => { cfg.WCenter = (float)v; Mix(); });
    }
}
