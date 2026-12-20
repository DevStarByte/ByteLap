using System;
using System.Linq;
using Godot;

// Shared look and small builders for the HUD and the menu.
public static class Ui
{
    public static readonly Color Teal = new(0.2f, 0.85f, 0.78f), Pink = new(1f, 0.37f, 0.62f), Accent = new(1f, 0.38f, 0.12f),
        Dim = new(0.62f, 0.66f, 0.72f), Ink = new(0.95f, 0.95f, 0.93f), PanelBg = new(0.06f, 0.07f, 0.09f, 0.86f),
        CardBg = new(0.12f, 0.135f, 0.16f), CardHover = new(0.17f, 0.19f, 0.23f);
    public static readonly Color[] MedalColors = { new(0.8f, 0.5f, 0.25f), new(0.78f, 0.8f, 0.85f), new(1f, 0.8f, 0.2f) };

    public static StyleBoxFlat Box(Color c, int radius, Color? border = null, int margin = 10)
    {
        var b = new StyleBoxFlat { BgColor = c };
        b.SetCornerRadiusAll(radius);
        b.SetContentMarginAll(margin);
        if (border is Color bc) { b.BorderColor = bc; b.SetBorderWidthAll(2); }
        return b;
    }

    public static Theme MakeTheme()
    {
        var th = new Theme { DefaultFontSize = 17 };
        th.SetStylebox("panel", "PanelContainer", Box(PanelBg, 10, margin: 14));
        foreach (var t in new[] { "Button", "OptionButton" })
        {
            th.SetStylebox("normal", t, Box(new Color(0.17f, 0.19f, 0.23f), 7));
            th.SetStylebox("hover", t, Box(new Color(0.25f, 0.28f, 0.33f), 7));
            th.SetStylebox("pressed", t, Box(Accent.Darkened(0.2f), 7));
            th.SetStylebox("disabled", t, Box(new Color(0.12f, 0.13f, 0.15f), 7));
            th.SetStylebox("focus", t, new StyleBoxEmpty());
        }
        th.SetStylebox("normal", "LineEdit", Box(new Color(0.12f, 0.13f, 0.16f), 7));
        th.SetStylebox("focus", "LineEdit", Box(new Color(0.12f, 0.13f, 0.16f), 7, Accent));
        th.SetColor("font_color", "Label", Ink);
        th.SetColor("font_disabled_color", "Button", new Color(Dim, 0.6f));
        return th;
    }

    public static Label Text(Node parent, string s, int size = 17, Color? col = null, bool wrap = false)
    {
        var l = new Label { Text = s };
        l.AddThemeFontSizeOverride("font_size", size);
        if (col is Color c) l.AddThemeColorOverride("font_color", c);
        if (wrap) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; }
        parent.AddChild(l);
        return l;
    }

    public static Button Btn(Node parent, string text, Action onPress, bool hot = false)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 44) };
        if (hot)
        {
            var s = Box(Accent, 7);
            b.AddThemeStyleboxOverride("normal", s);
            b.AddThemeStyleboxOverride("hover", Box(Accent.Lightened(0.12f), 7));
        }
        b.Pressed += onPress;
        parent.AddChild(b);
        return b;
    }

    // A tab: accent fill when selected.
    public static Button Tab(Node parent, string text, bool selected, Action onPress)
    {
        var b = Btn(parent, text, onPress);
        b.CustomMinimumSize = new Vector2(130, 44);
        if (selected) b.AddThemeStyleboxOverride("normal", Box(Accent, 7));
        return b;
    }

    public static VBoxContainer Panel(Node parent, bool expand = true)
    {
        var p = new PanelContainer();
        if (expand) p.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 12);
        p.AddChild(v);
        parent.AddChild(p);
        return v;
    }

    public static HBoxContainer Row(Node parent, int sep = 10)
    {
        var r = new HBoxContainer();
        r.AddThemeConstantOverride("separation", sep);
        parent.AddChild(r);
        return r;
    }

    public static Control Spacer(Node parent)
    {
        var c = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(c);
        return c;
    }

    // Title, value on the right, one line of explanation, then the slider.
    public static HSlider Slider(Node parent, string title, string desc, double min, double max, double step, double value, Func<double, string> fmt, Action<double> set)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 2);
        var head = Row(box);
        Text(head, title, 18);
        Spacer(head);
        var val = Text(head, fmt(value), 18, Accent);
        Text(box, desc, 14, Dim, wrap: true);
        var s = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value, CustomMinimumSize = new Vector2(0, 32), FocusMode = Control.FocusModeEnum.None };
        s.ValueChanged += v => { val.Text = fmt(v); set(v); };
        box.AddChild(s);
        parent.AddChild(box);
        return s;
    }

    // A clickable card: small kicker, title, description. Selected cards get an accent border.
    public static Button Card(Node parent, string kicker, string title, string desc, bool selected, Action onPress, float minH = 110, Color? kickerCol = null)
    {
        var b = new Button { FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(200, minH), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        b.AddThemeStyleboxOverride("normal", Box(CardBg, 8, selected ? Accent : null));
        b.AddThemeStyleboxOverride("hover", Box(CardHover, 8, selected ? Accent : null));
        b.AddThemeStyleboxOverride("pressed", Box(CardHover, 8, Accent));
        var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        v.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, Control.LayoutPresetMode.KeepSize, 14);
        v.AddThemeConstantOverride("separation", 4);
        b.AddChild(v);
        Text(v, (selected ? "Selected  ·  " : "") + kicker, 13, kickerCol ?? (selected ? Accent : Dim));
        Text(v, title, 21);
        if (desc != "") Text(v, desc, 14, Dim, wrap: true);
        foreach (var c in v.GetChildren().OfType<Control>()) c.MouseFilter = Control.MouseFilterEnum.Ignore;
        b.Pressed += onPress;
        parent.AddChild(b);
        return b;
    }

    public static GridContainer Grid(Node parent, int columns, int sep = 10)
    {
        var g = new GridContainer { Columns = columns, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        g.AddThemeConstantOverride("h_separation", sep);
        g.AddThemeConstantOverride("v_separation", sep);
        parent.AddChild(g);
        return g;
    }

    public static Control Dot(Node parent, Color c, int size = 16)
    {
        var p = new Panel { CustomMinimumSize = new Vector2(size, size), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        p.AddThemeStyleboxOverride("panel", Box(c, size / 2, margin: 0));
        parent.AddChild(p);
        return p;
    }

    // One row per medal: colour, target time, and done / how far off / open.
    public static void MedalRows(Node parent, Track t, float lap)
    {
        for (int m = 0; m < 3; m++)
        {
            var r = Row(parent, 10);
            float target = t.D.Medals[m];
            bool won = lap > 0 && lap <= target;
            Dot(r, won ? MedalColors[m] : new Color(MedalColors[m], 0.25f));
            Text(r, Main.Fmt(target), 17, won ? Ink : Dim);
            Spacer(r);
            Text(r, won ? "won" : lap > 0 ? $"+{lap - target:0.00}" : "open", 15, won ? Teal : Dim);
        }
    }

    public static void Clear(Node n)
    {
        foreach (var c in n.GetChildren()) { n.RemoveChild(c); c.QueueFree(); }
    }

    // Centerline fitted into a rectangle, closed.
    public static Vector2[] Fit(Track t, Rect2 r)
    {
        var ext = t.Max - t.Min;
        float s = Mathf.Min(r.Size.X / ext.X, r.Size.Y / ext.Y) * 0.92f;
        var off = r.Position + (r.Size - ext * s) / 2;
        return t.P.Append(t.P[0]).Select(p => off + (p - t.Min) * s).ToArray();
    }
}

// Static drawing of a track's shape with its start line.
public partial class TrackPreview : Control
{
    public Track T;
    public Color Col = Ui.Ink;

    public override void _Draw()
    {
        var pts = Ui.Fit(T, new Rect2(Vector2.Zero, Size));
        DrawPolyline(pts, Col, 5, true);
        var n = (pts[1] - pts[0]).Normalized().Orthogonal() * 9;
        DrawLine(pts[0] - n, pts[0] + n, Ui.Accent, 4);
    }
}

// The fan of distance rays for a sensor setup, seen from above.
public partial class RayFan : Control
{
    public AiConfig Cfg;

    public override void _Draw()
    {
        var o = new Vector2(Size.X / 2, Size.Y * 0.62f);
        float len = Mathf.Min(Size.X / 2, Size.Y * 0.6f) * (0.45f + 0.55f * Cfg.Range / 80);
        for (int i = 0; i < Cfg.Rays; i++)
        {
            float a = Mathf.DegToRad(Cfg.RayAngle(i)) - Mathf.Pi / 2;
            DrawLine(o, o + Vector2.FromAngle(a) * len, new Color(Ui.Teal, 0.8f), 3, true);
        }
        DrawRect(new Rect2(o - new Vector2(7, 4), new Vector2(14, 24)), Ui.Accent);
    }
}
