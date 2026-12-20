using System.Collections.Generic;
using System.Linq;
using Godot;

// Race overlay: stats on top, minimap bottom-left, the leader's live brain bottom-right, controls along the bottom.
public partial class Hud : CanvasLayer
{
    public Main M;
    Label ai, gen, lap, aiBest, goal, yourBest, alive, toast;
    Button cam, speed, pause, drive;
    Control brain, mini;

    public override void _Ready()
    {
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = Ui.MakeTheme() };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        var stats = new HBoxContainer();
        stats.AddThemeConstantOverride("separation", 30);
        ai = Stat(stats, "AI"); gen = Stat(stats, "Generation"); lap = Stat(stats, "Lap time"); aiBest = Stat(stats, "AI best lap");
        goal = Stat(stats, "Next medal"); yourBest = Stat(stats, "Your best"); alive = Stat(stats, "Cars running");
        Strip(root, 0, 12, 76, Panel(stats));

        toast = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        toast.AddThemeFontSizeOverride("font_size", 20);
        toast.AddThemeConstantOverride("outline_size", 8);
        toast.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.7f));
        Strip(root, 0, 100, 30, toast);

        mini = new MapView { M = M, CustomMinimumSize = new Vector2(240, 170) };
        Corner(root, Panel(mini), left: true, 268, 198);
        brain = new BrainView { M = M, CustomMinimumSize = new Vector2(400, 270) };
        Corner(root, Panel(brain), left: false, 428, 298);

        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 8);
        Ui.Btn(bar, "Menu (Tab)", () => M.OpenMenu("Home"));
        cam = Ui.Btn(bar, "", () => M.Overview = !M.Overview);
        speed = Ui.Btn(bar, "", () => M.SpeedIdx = (M.SpeedIdx + 1) % Main.Speeds.Length);
        pause = Ui.Btn(bar, "", () => M.Paused = !M.Paused);
        drive = Ui.Btn(bar, "", M.ToggleDrive, hot: true);
        Strip(root, 1, -72, 60, Panel(bar));
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        var r = M.Race;
        var v = M.ViewCar;
        var t = r.T;
        ai.Text = M.Slot.Name;
        gen.Text = r.Gen.ToString();
        lap.Text = Main.Fmt(v.Clock - v.LapStart);
        aiBest.Text = Main.Fmt(r.BestLap);
        int m = t.Medal(r.BestLap);
        goal.Text = m < 3 ? $"{Track.MedalNames[m]} {Main.Fmt(t.D.Medals[m])}" : "All won";
        goal.AddThemeColorOverride("font_color", m < 3 ? Ui.MedalColors[m] : Ui.Teal);
        yourBest.Text = Main.Fmt(M.Data.YourBest.GetValueOrDefault(t.D.Name, -1));
        alive.Text = $"{r.Cars.Count(c => c.Alive)} / {r.Cars.Count}";
        toast.Text = M.Toast;
        toast.Modulate = new Color(1, 1, 1, Mathf.Clamp(M.ToastT, 0, 1));

        cam.Text = M.Overview ? "Camera: overview (C)" : "Camera: follow (C)";
        speed.Text = M.Driving ? "Speed 1x" : $"Speed {Main.Speeds[M.SpeedIdx]}x (1-3)";
        speed.Disabled = M.Driving;
        pause.Text = M.Paused ? "Resume (Space)" : "Pause (Space)";
        drive.Text = M.Driving ? "Stop driving (F)" : "Drive (F)";
        brain.QueueRedraw();
        mini.QueueRedraw();
    }

    static Label Stat(Container parent, string caption)
    {
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 0);
        Ui.Text(col, caption, 13, Ui.Dim);
        var v = Ui.Text(col, "-", 24);
        parent.AddChild(col);
        return v;
    }

    static PanelContainer Panel(Control content)
    {
        var p = new PanelContainer();
        p.AddChild(content);
        return p;
    }

    // Centered horizontally across the screen; anchorY 0 = from the top, 1 = from the bottom.
    static void Strip(Control root, float anchorY, float y, float h, Control c)
    {
        var cc = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore, AnchorRight = 1, AnchorTop = anchorY, AnchorBottom = anchorY, OffsetTop = y, OffsetBottom = y + h };
        cc.AddChild(c);
        root.AddChild(cc);
    }

    static void Corner(Control root, Control c, bool left, float w, float h)
    {
        c.AnchorLeft = c.AnchorRight = left ? 0 : 1;
        c.AnchorTop = c.AnchorBottom = 1;
        c.OffsetLeft = left ? 12 : -12 - w;
        c.OffsetRight = c.OffsetLeft + w;
        c.OffsetTop = -84 - h;
        c.OffsetBottom = -84;
        root.AddChild(c);
    }
}

// The leader's network as it drives: senses on the left, hidden layers, steer and gas on the right.
// Lines are weights (teal positive, pink negative), brighter when the signal through them is strong.
public partial class BrainView : Control
{
    public Main M;
    string key;
    string[] names;

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        var cfg = M.Race.Cfg;
        if (key != cfg.BrainKey) { key = cfg.BrainKey; names = cfg.InputNames(); }
        DrawString(font, new Vector2(0, 14), $"{M.Slot.Name}'s brain, live  ·  {string.Join(" > ", cfg.Shape)}", HorizontalAlignment.Left, -1, 15, Ui.Dim);
        var b = M.Race.Leader.Brain;
        var shape = b.Shape;
        int layers = shape.Length;
        float x0 = 72, x1 = Size.X - 90, top = 28, h = Size.Y - top;
        Vector2 P(int l, int i) => new(x0 + (x1 - x0) * l / (layers - 1), top + h * (i + 0.5f) / shape[l]);
        float r = Mathf.Clamp(h / shape.Max() * 0.38f, 2.5f, 6.5f);

        for (int l = 0; l < layers - 1; l++)
            for (int j = 0; j < shape[l + 1]; j++)
                for (int i = 0; i < shape[l]; i++)
                {
                    float w = b.W[l][j][i], s = Mathf.Clamp(Mathf.Abs(w * b.Act[l][i]), 0.04f, 1);
                    DrawLine(P(l, i), P(l + 1, j), new Color(w > 0 ? Ui.Teal : Ui.Pink, s * 0.8f), 0.8f + s * 1.6f, true);
                }
        for (int l = 0; l < layers; l++)
            for (int i = 0; i < shape[l]; i++)
            {
                float a = b.Act[l][i];
                DrawCircle(P(l, i), r, new Color(0.25f, 0.27f, 0.3f).Lerp(a > 0 ? Ui.Teal : Ui.Pink, Mathf.Abs(a)));
            }
        int fs = h / shape[0] >= 12 ? 12 : 0;
        if (fs > 0)
            for (int i = 0; i < shape[0] && i < names.Length; i++)
                DrawString(font, P(0, i) + new Vector2(-70, 4), names[i], HorizontalAlignment.Left, 60, fs, Ui.Dim);
        string[] outs = { "Steer", "Gas" };
        for (int i = 0; i < 2; i++)
            DrawString(font, P(layers - 1, i) + new Vector2(14, 5), $"{outs[i]} {b.Act[^1][i]:+0.00;-0.00}", HorizontalAlignment.Left, -1, 14, Colors.White);
    }
}

public partial class MapView : Control
{
    public Main M;

    public override void _Draw()
    {
        var t = M.Race.T;
        var pts = Ui.Fit(t, new Rect2(Vector2.Zero, Size));
        DrawPolyline(pts, new Color(1, 1, 1, 0.85f), 5, true);
        DrawCircle(pts[0], 4, Colors.Black);
        var ext = t.Max - t.Min;
        float s = Mathf.Min(Size.X / ext.X, Size.Y / ext.Y) * 0.92f;
        var off = (Size - ext * s) / 2;
        Vector2 Map(Vector2 p) => off + (p - t.Min) * s;
        foreach (var c in M.Race.Cars)
            if (c.Alive) DrawCircle(Map(c.Pos), 2.5f, Ui.Teal);
        DrawCircle(Map(M.Race.Leader.Pos), 5, AiSlot.Paints[M.Slot.Paint]);
        if (M.Driving) DrawCircle(Map(M.Player.Pos), 5, Colors.White);
    }
}
