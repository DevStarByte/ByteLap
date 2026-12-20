using System.Collections.Generic;
using Godot;

// Per-track sky, sun, fog and grass. Watches which track is loaded and restyles the world when it changes.
public partial class Mood : Node
{
    record Look(Color Top, Color Horizon, Color Sun, float Energy, float Pitch, float Yaw, Color Grass);

    static readonly Look Default = new(new(0.18f, 0.42f, 0.85f), new(0.7f, 0.82f, 0.95f), Colors.White, 1.15f, -50, -35, new(0.42f, 0.62f, 0.3f));

    static readonly Dictionary<string, Look> Looks = new()
    {
        ["Sunset Loop"] = new(new(0.3f, 0.42f, 0.75f), new(0.95f, 0.84f, 0.74f), new(1f, 0.88f, 0.74f), 1.2f, -28, -60, new(0.45f, 0.6f, 0.3f)),
        ["Kettle Bay"] = new(new(0.1f, 0.45f, 0.9f), new(0.72f, 0.88f, 0.98f), new(1f, 0.98f, 0.94f), 1.25f, -62, -20, new(0.5f, 0.66f, 0.32f)),
        ["Hairpin Pass"] = new(new(0.14f, 0.32f, 0.72f), new(0.78f, 0.84f, 0.92f), new(0.92f, 0.95f, 1f), 1.2f, -40, 30, new(0.36f, 0.5f, 0.34f)),
        ["Crown Ridge"] = new(new(0.2f, 0.4f, 0.78f), new(0.9f, 0.86f, 0.78f), new(1f, 0.9f, 0.75f), 1.2f, -30, -110, new(0.5f, 0.58f, 0.26f)),
        ["Switchback"] = new(new(0.42f, 0.48f, 0.56f), new(0.74f, 0.77f, 0.8f), new(0.85f, 0.88f, 0.92f), 0.75f, -55, 10, new(0.34f, 0.5f, 0.32f)),
        ["Serpent"] = new(new(0.24f, 0.28f, 0.55f), new(0.84f, 0.76f, 0.82f), new(1f, 0.84f, 0.78f), 1.1f, -24, 150, new(0.34f, 0.5f, 0.32f)),
    };

    public Main M;
    public Environment Env;
    public DirectionalLight3D Sun;
    public StandardMaterial3D Ground;
    string shown;

    public override void _Process(double delta)
    {
        string name = M.Race?.T.D.Name;
        if (name == null || name == shown) return;
        shown = name;
        var l = Looks.GetValueOrDefault(name, Default);
        var sky = (ProceduralSkyMaterial)Env.Sky.SkyMaterial;
        sky.SkyTopColor = l.Top;
        sky.SkyHorizonColor = sky.GroundHorizonColor = l.Horizon;
        Env.FogLightColor = l.Horizon; // haze blends into the horizon instead of a grey band
        Sun.LightColor = l.Sun;
        Sun.LightEnergy = l.Energy;
        Sun.RotationDegrees = new Vector3(l.Pitch, l.Yaw, 0);
        Ground.AlbedoColor = l.Grass;
    }
}
