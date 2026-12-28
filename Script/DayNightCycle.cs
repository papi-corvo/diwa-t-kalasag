using Godot;

// Day and night cycle test.
// CanvasModulate tints the whole world canvas with one colour: tiles, river,
// player, NPCs, structures, world coins and the river splash fx. The HUD sits on
// its own CanvasLayer, so it stays readable at night. The parallax Background is
// also its own CanvasLayer, which CanvasModulate does not reach, so its
// CanvasItems get the same colour through Modulate. The river shader also gets
// the colour as `ambient_tint`, only to undo the tint its screen reflection
// already carries.
public partial class DayNightCycle : CanvasModulate
{
    // Parallax background CanvasLayer to tint with the same colour (optional).
    [Export] public NodePath BackgroundPath { get; set; } = new NodePath("../Background");

    // River node whose shader gets the same colour as `ambient_tint` (optional).
    [Export] public NodePath WaterPath { get; set; } = new NodePath("../Ilog");

    // Seconds for one full day (midnight to midnight). Short on purpose for the test.
    [Export(PropertyHint.Range, "5,600,1,suffix=s")] public float DayLengthSeconds { get; set; } = 60f;

    // Time of day at start: 0 = midnight, 0.25 = sunrise, 0.5 = noon, 0.75 = sunset.
    [Export(PropertyHint.Range, "0,1,0.001")] public float StartTime { get; set; } = 0.36f;

    // Tint keys over one day. The colour multiplies the art, so white (1, 1, 1) is full day.
    private static readonly (float Time, Color Tint)[] Keys =
    {
        (0.00f, new Color(0.40f, 0.47f, 0.74f)), // midnight
        (0.20f, new Color(0.54f, 0.54f, 0.78f)), // late night
        (0.27f, new Color(1.00f, 0.76f, 0.64f)), // sunrise
        (0.36f, new Color(1.00f, 0.95f, 0.88f)), // morning
        (0.50f, new Color(1.00f, 1.00f, 1.00f)), // noon
        (0.64f, new Color(1.00f, 0.96f, 0.88f)), // afternoon
        (0.73f, new Color(1.00f, 0.68f, 0.52f)), // sunset
        (0.80f, new Color(0.70f, 0.56f, 0.70f)), // dusk
        (0.88f, new Color(0.40f, 0.47f, 0.74f)), // night
        (1.00f, new Color(0.40f, 0.47f, 0.74f)), // midnight
    };

    // Current time of day in [0, 1).
    public float TimeOfDay { get; private set; }

    private CanvasLayer background;
    private ShaderMaterial waterMaterial;
    private Color baseClearColor;

    public override void _Ready()
    {
        background = GetNodeOrNull<CanvasLayer>(BackgroundPath);
        if (GetNodeOrNull<CanvasItem>(WaterPath)?.Material is ShaderMaterial mat)
            waterMaterial = mat;
        baseClearColor = RenderingServer.GetDefaultClearColor();
        SetTimeOfDay(StartTime);
    }

    public override void _Process(double delta)
    {
        if (DayLengthSeconds > 0f)
            TimeOfDay = Mathf.PosMod(TimeOfDay + (float)delta / DayLengthSeconds, 1f);
        ApplyTint();
    }

    // Jump to a time of day (0 = midnight, 0.25 = sunrise, 0.5 = noon, 0.75 = sunset).
    public void SetTimeOfDay(float time)
    {
        TimeOfDay = Mathf.PosMod(time, 1f);
        ApplyTint();
    }

    // Tint for a time of day in [0, 1).
    public static Color TintAt(float time)
    {
        float t = Mathf.PosMod(time, 1f);
        for (int i = 0; i < Keys.Length - 1; i++)
        {
            if (t >= Keys[i].Time && t <= Keys[i + 1].Time)
            {
                float span = Keys[i + 1].Time - Keys[i].Time;
                float f = span > 0f ? Mathf.SmoothStep(0f, 1f, (t - Keys[i].Time) / span) : 1f;
                return Keys[i].Tint.Lerp(Keys[i + 1].Tint, f);
            }
        }
        return Keys[^1].Tint;
    }

    private void ApplyTint()
    {
        Color tint = TintAt(TimeOfDay);
        this.Color = tint; // world canvas
        if (waterMaterial != null)
            waterMaterial.SetShaderParameter("ambient_tint", tint); // river reflection tint undo
        if (background != null)
        {
            // Parallax layers; Modulate also reaches their sprite children.
            foreach (Node child in background.GetChildren())
                if (child is CanvasItem item)
                    item.Modulate = tint;
        }
        // Empty sky (viewport clear colour) is outside every canvas, so tint it by hand.
        RenderingServer.SetDefaultClearColor(new Color(
            baseClearColor.R * tint.R, baseClearColor.G * tint.G, baseClearColor.B * tint.B));
    }
}
