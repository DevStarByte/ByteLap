using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

// One AI you train: its settings, its best brain so far and its lap records.
public class AiSlot
{
    public static readonly string[] Names = { "Nova", "Pixel", "Spark", "Echo" };
    public static readonly Color[] Paints = { new(1f, 0.38f, 0.12f), new(0.25f, 0.55f, 1f), new(0.95f, 0.8f, 0.15f), new(0.75f, 0.3f, 0.95f), new(0.2f, 0.85f, 0.4f), new(0.95f, 0.95f, 0.97f) };

    public string Name { get; set; } = "Nova";
    public int Paint { get; set; }
    public AiConfig Config { get; set; } = new();
    public float[][][] Brain { get; set; }
    public int Gen { get; set; } = 1;
    public Dictionary<string, float> Best { get; set; } = new(); // AI best lap per track

    public float BestOn(Track t) => Best.GetValueOrDefault(t.D.Name, -1);
    public int MedalCount() => Track.All.Select((d, i) => Track.Get(i).Medal(BestOn(Track.Get(i)))).Sum();
}

// Everything that survives a restart.
public class SaveData
{
    public const int MaxSlots = 4;
    const string Path = "user://bytelap.json";
    public List<AiSlot> Slots { get; set; } = new();
    public int Active { get; set; }
    public int Track { get; set; }
    public Dictionary<string, float> YourBest { get; set; } = new();

    // Version 1 kept one brain at the top level; read once and moved into the first slot.
    public float[][][] Brain { get; set; }
    public int? Gen { get; set; }
    public Dictionary<string, float> AiBest { get; set; }

    static readonly JsonSerializerOptions opts = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public static SaveData Load()
    {
        var d = new SaveData();
        if (FileAccess.FileExists(Path))
        {
            try
            {
                using var f = FileAccess.Open(Path, FileAccess.ModeFlags.Read);
                d = JsonSerializer.Deserialize<SaveData>(f.GetAsText(), opts) ?? d;
            }
            catch (JsonException e) { GD.PushWarning($"Save file unreadable, starting fresh: {e.Message}"); }
        }
        if (d.Slots.Count == 0)
            d.Slots.Add(new AiSlot { Brain = d.Brain, Gen = d.Gen ?? 1, Best = d.AiBest ?? new() });
        d.Brain = null; d.Gen = null; d.AiBest = null;
        d.Active = System.Math.Clamp(d.Active, 0, d.Slots.Count - 1);
        d.Track = System.Math.Clamp(d.Track, 0, global::Track.All.Length - 1);
        return d;
    }

    public void Store()
    {
        using var f = FileAccess.Open(Path, FileAccess.ModeFlags.Write);
        if (f == null) GD.PushWarning($"Could not save: {FileAccess.GetOpenError()}");
        else f.StoreString(JsonSerializer.Serialize(this, opts));
    }

    // A track opens once any of your AIs has bronze on the one before it.
    public bool Unlocked(int i) => i == 0 || Slots.Any(s => global::Track.Get(i - 1).Medal(s.BestOn(global::Track.Get(i - 1))) > 0);
}
