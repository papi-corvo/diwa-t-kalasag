using Godot;
using System.Collections.Generic;

// Day and night cycle test, with stars and rain.
// CanvasModulate tints the whole world canvas with one colour: tiles, river,
// player, NPCs, structures, world coins and the river splash fx. The HUD sits on
// its own CanvasLayer, so it stays readable at night. The parallax Background is
// also its own CanvasLayer, which CanvasModulate does not reach, so its
// CanvasItems get the same colour through Modulate. The river shader also gets
// the colour as `ambient_tint`, only to undo the tint its screen reflection
// already carries.
//
// Weather (also shader driven, no textures):
// - Sky layer (World/Sky/Stars, behind the world): draws the empty sky as a
//   vertical gradient (`sky_top_color` at the top of the screen to `sky_color`
//   at the horizon, from SkyKeys), plus a star field at night, a test sun and
//   a test moon that arc across the sky with `time_of_day`, and a test layer of
//   drifting clouds (`cloud_color`). `star_amount` (0 = day, 1 = night) is
//   lowered by rain clouds.
// - Rain layer (World/Weather/Rain, over the world and under the HUD): pixel
//   art rain streaks and ground splashes. It gets `rain` (0..1), the same final
//   tint as the world, the camera centre, the ground line, and `hit_count` /
//   `hit_data` with the top edges of the player, the NPCs and the store table,
//   so rain also splashes on their bodies.
// - Rain changes the whole scene through the same tint, so the world, the river
//   reflection, the sky and the rain always match: by day it darkens (overcast
//   sky); at night the darkening is eased to a slight lift of the night tint
//   (more red and green), so characters stay readable and the night mood stays.
// - River shader (World/Ilog): gets the same `rain` and `rain_time`, so rain
//   drops draw small ripple rings on the water in the water shader's style. The
//   rings are part of the water colour, so the engine's CanvasModulate tints
//   them like the waves and foam, and the ripples push the reflection a little.
public partial class DayNightCycle : CanvasModulate
{
    // Parallax background CanvasLayer to tint with the same colour (optional).
    [Export] public NodePath BackgroundPath { get; set; } = new NodePath("../Background");

    // River node whose shader gets the same colour as `ambient_tint` (optional).
    [Export] public NodePath WaterPath { get; set; } = new NodePath("../Ilog");

    // Sky layer behind the world (sky colour + stars) (optional).
    [Export] public NodePath SkyPath { get; set; } = new NodePath("../Sky/Stars");

    // Rain layer over the world and under the HUD (optional).
    [Export] public NodePath RainPath { get; set; } = new NodePath("../Weather/Rain");

    // Player, NPC parent and store table: rain splashes show on their top edges (optional).
    [Export] public NodePath PlayerPath { get; set; } = new NodePath("../YSort/TestPlayer");
    [Export] public NodePath SubjectsPath { get; set; } = new NodePath("../YSort/TestSubjects");
    [Export] public NodePath TablePath { get; set; } = new NodePath("../YSort/TestSubjects/StoreTable");

    // Default length of one full day (midnight to midnight): 240 s = 4 min, about
    // the length of a Kingdom Two Crowns day (the test value was 60 s). With the
    // keys below this gives day 0.27-0.73 = 1:50 and night 0.88-0.27 = 1:34.
    public const float DefaultDayLengthSeconds = 240f;

    // Seconds for one full day (midnight to midnight). Set 0 to hold the time.
    [Export(PropertyHint.Range, "5,600,1,suffix=s")] public float DayLengthSeconds { get; set; } = DefaultDayLengthSeconds;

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

    // Star visibility keys over one day: 1 = full star field, 0 = no stars.
    private static readonly (float Time, float Amount)[] StarKeys =
    {
        (0.00f, 1.00f), // midnight
        (0.18f, 1.00f), // late night
        (0.26f, 0.00f), // sunrise: stars gone by the end of it
        (0.72f, 0.00f), // sunset starts: still no stars
        (0.80f, 0.55f), // dusk: first stars
        (0.88f, 1.00f), // night
        (1.00f, 1.00f), // midnight
    };

    // Sky gradient keys over one day: top of the screen and horizon colour,
    // with the time of day (and the rain darkening) already in them.
    private static readonly (float Time, Color Top, Color Horizon)[] SkyKeys =
    {
        (0.00f, new Color(0.05f, 0.07f, 0.16f), new Color(0.12f, 0.16f, 0.30f)), // midnight
        (0.20f, new Color(0.07f, 0.10f, 0.20f), new Color(0.16f, 0.20f, 0.34f)), // late night
        (0.27f, new Color(0.30f, 0.32f, 0.54f), new Color(0.96f, 0.56f, 0.42f)), // sunrise
        (0.34f, new Color(0.29f, 0.52f, 0.80f), new Color(0.76f, 0.78f, 0.80f)), // morning
        (0.50f, new Color(0.27f, 0.53f, 0.84f), new Color(0.64f, 0.80f, 0.92f)), // noon
        (0.64f, new Color(0.30f, 0.54f, 0.82f), new Color(0.72f, 0.80f, 0.88f)), // afternoon
        (0.73f, new Color(0.28f, 0.30f, 0.54f), new Color(0.97f, 0.57f, 0.37f)), // sunset
        (0.80f, new Color(0.10f, 0.12f, 0.27f), new Color(0.42f, 0.31f, 0.44f)), // dusk
        (0.88f, new Color(0.05f, 0.07f, 0.16f), new Color(0.12f, 0.16f, 0.30f)), // night
        (1.00f, new Color(0.05f, 0.07f, 0.16f), new Color(0.12f, 0.16f, 0.30f)), // midnight
    };

    // Cloud base colour before the scene tint (white by day; tinted warm at
    // sunrise and sunset, blue-grey at night, grey in rain).
    private static readonly Color CloudBase = new Color(0.96f, 0.97f, 0.99f);

    // Rain darkens and cools the whole scene through the same tint (overcast sky) by day.
    private static readonly Color RainDarken = new Color(0.80f, 0.84f, 0.90f);

    // Rain factor at night: instead of darkening the already dark night tint (which turned
    // the player and NPCs into near-silhouettes), it lifts red and green a little and keeps
    // blue, so heavy rain at night is only slightly brighter than a clear night and stays blue.
    private static readonly Color RainNight = new Color(1.15f, 1.10f, 0.97f);

    // How much the rain factor follows RainNight instead of RainDarken, over one day:
    // 1 = full night factor, 0 = day factor.
    private static readonly (float Time, float Amount)[] NightRainKeys =
    {
        (0.00f, 1.00f), // midnight
        (0.20f, 0.80f), // late night
        (0.26f, 0.00f), // sunrise
        (0.72f, 0.00f), // sunset
        (0.80f, 0.35f), // dusk: only a small lift
        (0.88f, 1.00f), // night
        (1.00f, 1.00f), // midnight
    };

    // Rain hit surfaces (shader hit_data[16]): x0, x1, top world y, seed.
    private const int MaxRainHits = 16;
    private const float PlayerHalfWidth = 5f; // player head half width, world px
    private const float PlayerHeadTop = -8f; // sprite head top above the player origin, world px
    private const float NpcHalfWidth = 4f; // NPC head half width, world px
    private const float NpcTop = -25f; // NPC sprite top above the feet, world px (Npc sprite height)
    // Store table top surfaces, relative to the table feet (StoreTable.cs): the
    // box standing on the table, and the two table-top edges beside it.
    private static readonly (float X0, float X1, float Y)[] TableTops =
    {
        (-2f, 14f, -26f),
        (-16f, -2f, -13f),
        (14f, 16f, -13f),
    };

    // Rain clouds hide most of the stars.
    private const float RainHidesStars = 0.85f;

    // Seconds for the rain to ease from off to heavy (and back).
    private const float RainFadeSeconds = 1.2f;

    // Current time of day in [0, 1).
    public float TimeOfDay { get; private set; }

    // Current rain strength: 0 = off, 1 = heavy. Eases toward RainTarget.
    public float RainAmount { get; private set; }

    // Rain strength the cycle eases to: 0 = off, 1 = heavy. Set it directly or call SetRain.
    public float RainTarget { get; set; }

    private CanvasLayer background;
    private ShaderMaterial waterMaterial;
    private ShaderMaterial skyMaterial;
    private ShaderMaterial rainMaterial;
    private Node2D player;
    private Node2D table;
    private readonly List<Npc> npcs = new();
    private readonly Vector4[] rainHits = new Vector4[MaxRainHits];
    private double weatherClock;
    private Vector2 camCenter;
    private int day = 1; // day number raised with GameEvents.DayAdvanced on each midnight wrap

    public override void _Ready()
    {
        background = GetNodeOrNull<CanvasLayer>(BackgroundPath);
        if (GetNodeOrNull<CanvasItem>(WaterPath)?.Material is ShaderMaterial mat)
            waterMaterial = mat;
        if (GetNodeOrNull<CanvasItem>(SkyPath)?.Material is ShaderMaterial skyMat)
            skyMaterial = skyMat;
        if (GetNodeOrNull<CanvasItem>(RainPath)?.Material is ShaderMaterial rainMat)
            rainMaterial = rainMat;

        // Rain splash targets: the player, every NPC under TestSubjects, and the store table.
        player = GetNodeOrNull<Node2D>(PlayerPath);
        table = GetNodeOrNull<Node2D>(TablePath);
        if (GetNodeOrNull<Node2D>(SubjectsPath) is Node2D subjects)
        {
            foreach (Node child in subjects.GetChildren())
            {
                if (child is Npc npc) npcs.Add(npc);
            }
        }

        RainAmount = Mathf.Clamp(RainTarget, 0f, 1f);
        SetTimeOfDay(StartTime);
    }

    public override void _Process(double delta)
    {
        if (DayLengthSeconds > 0f)
        {
            float next = TimeOfDay + (float)delta / DayLengthSeconds;
            int wraps = Mathf.FloorToInt(next);
            if (wraps > 0)
            {
                day += wraps;
                GameEvents.RaiseDayAdvanced(day);
            }
            TimeOfDay = Mathf.PosMod(next, 1f);
        }
        if (!Mathf.IsEqualApprox(RainAmount, RainTarget))
            RainAmount = Mathf.MoveToward(RainAmount, RainTarget, (float)delta / RainFadeSeconds);
        weatherClock += delta;
        ApplyTint();
    }

    // Jump to a time of day (0 = midnight, 0.25 = sunrise, 0.5 = noon, 0.75 = sunset).
    public void SetTimeOfDay(float time)
    {
        TimeOfDay = Mathf.PosMod(time, 1f);
        ApplyTint();
    }

    // Set the rain strength: 0 = off, 1 = heavy. Rain eases in or out over RainFadeSeconds.
    public void SetRain(float amount)
    {
        RainTarget = Mathf.Clamp(amount, 0f, 1f);
    }

    // Base day/night tint for a time of day in [0, 1).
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

    // Sky gradient colours (top of the screen, horizon) for a time of day in [0, 1).
    public static void SkyAt(float time, out Color top, out Color horizon)
    {
        float t = Mathf.PosMod(time, 1f);
        for (int i = 0; i < SkyKeys.Length - 1; i++)
        {
            if (t >= SkyKeys[i].Time && t <= SkyKeys[i + 1].Time)
            {
                float span = SkyKeys[i + 1].Time - SkyKeys[i].Time;
                float f = span > 0f ? Mathf.SmoothStep(0f, 1f, (t - SkyKeys[i].Time) / span) : 1f;
                top = SkyKeys[i].Top.Lerp(SkyKeys[i + 1].Top, f);
                horizon = SkyKeys[i].Horizon.Lerp(SkyKeys[i + 1].Horizon, f);
                return;
            }
        }
        top = SkyKeys[^1].Top;
        horizon = SkyKeys[^1].Horizon;
    }

    // Star visibility for a time of day in [0, 1): 0 = no stars (day), 1 = full night sky.
    public static float StarsAt(float time)
    {
        float t = Mathf.PosMod(time, 1f);
        for (int i = 0; i < StarKeys.Length - 1; i++)
        {
            if (t >= StarKeys[i].Time && t <= StarKeys[i + 1].Time)
            {
                float span = StarKeys[i + 1].Time - StarKeys[i].Time;
                float f = span > 0f ? Mathf.SmoothStep(0f, 1f, (t - StarKeys[i].Time) / span) : 1f;
                return Mathf.Lerp(StarKeys[i].Amount, StarKeys[i + 1].Amount, f);
            }
        }
        return StarKeys[^1].Amount;
    }

    // Nightness of the rain factor for a time of day in [0, 1): 0 = day, 1 = full night.
    public static float NightnessAt(float time)
    {
        float t = Mathf.PosMod(time, 1f);
        for (int i = 0; i < NightRainKeys.Length - 1; i++)
        {
            if (t >= NightRainKeys[i].Time && t <= NightRainKeys[i + 1].Time)
            {
                float span = NightRainKeys[i + 1].Time - NightRainKeys[i].Time;
                float f = span > 0f ? Mathf.SmoothStep(0f, 1f, (t - NightRainKeys[i].Time) / span) : 1f;
                return Mathf.Lerp(NightRainKeys[i].Amount, NightRainKeys[i + 1].Amount, f);
            }
        }
        return NightRainKeys[^1].Amount;
    }

    private void ApplyTint()
    {
        // Day/night colour x rain factor: the one tint everything uses.
        // Nightness comes from NightRainKeys: 1 at night, 0.8 in late night, 0.35 at dusk,
        // 0 from sunrise to sunset.
        float nightness = NightnessAt(TimeOfDay);
        Color rainDark = Colors.White.Lerp(RainDarken.Lerp(RainNight, nightness), RainAmount);
        Color tint = TintAt(TimeOfDay) * rainDark;
        tint.A = 1f;
        this.Color = tint; // world canvas
        if (waterMaterial != null)
        {
            waterMaterial.SetShaderParameter("ambient_tint", tint); // river reflection tint undo
            waterMaterial.SetShaderParameter("rain", RainAmount);   // rain ripples on the river
            waterMaterial.SetShaderParameter("rain_time", (float)weatherClock);
        }
        if (background != null)
        {
            // Parallax layers; Modulate also reaches their sprite children.
            foreach (Node child in background.GetChildren())
                if (child is CanvasItem item)
                    item.Modulate = tint;
        }
        // Sky gradient: colours already carry the time of day; rain darkens them.
        SkyAt(TimeOfDay, out Color skyTop, out Color skyHorizon);
        skyTop = new Color(skyTop.R * rainDark.R, skyTop.G * rainDark.G, skyTop.B * rainDark.B, 1f);
        skyHorizon = new Color(skyHorizon.R * rainDark.R, skyHorizon.G * rainDark.G, skyHorizon.B * rainDark.B, 1f);
        // The viewport clear colour (outside every canvas) takes the horizon colour.
        RenderingServer.SetDefaultClearColor(skyHorizon);

        Camera2D camera = GetViewport().GetCamera2D();
        if (camera != null) camCenter = camera.GetScreenCenterPosition();

        // Sky layer: gradient, stars (fade in at night, hide under rain), sun, moon, test clouds.
        if (skyMaterial != null)
        {
            float day = Mathf.Clamp((tint.Luminance - 0.4f) / 0.6f, 0f, 1f);
            Color cloud = CloudBase * tint * Mathf.Lerp(0.5f, 1f, day);
            cloud.A = 1f;
            skyMaterial.SetShaderParameter("sky_color", skyHorizon);
            skyMaterial.SetShaderParameter("sky_top_color", skyTop);
            skyMaterial.SetShaderParameter("cloud_color", cloud);
            skyMaterial.SetShaderParameter("time_of_day", TimeOfDay);
            skyMaterial.SetShaderParameter("star_amount", StarsAt(TimeOfDay) * (1f - RainAmount * RainHidesStars));
            skyMaterial.SetShaderParameter("star_time", (float)weatherClock);
            skyMaterial.SetShaderParameter("cam_center", camCenter);
        }
        // Rain layer: strength, own clock, scene tint, camera, ground and body splash targets.
        if (rainMaterial != null)
        {
            int hits = BuildRainHits();
            rainMaterial.SetShaderParameter("rain", RainAmount);
            rainMaterial.SetShaderParameter("rain_time", (float)weatherClock);
            rainMaterial.SetShaderParameter("tint", tint);
            rainMaterial.SetShaderParameter("cam_center", camCenter);
            rainMaterial.SetShaderParameter("hit_count", hits);
            if (hits > 0) rainMaterial.SetShaderParameter("hit_data", rainHits);
        }
    }

    // Collect the top edges of the player, the NPCs and the store table for the rain shader.
    private int BuildRainHits()
    {
        int n = 0;
        if (player != null && player.IsVisibleInTree())
        {
            Vector2 p = player.GlobalPosition;
            n = AddRainHit(n, p.X - PlayerHalfWidth, p.X + PlayerHalfWidth, p.Y + PlayerHeadTop);
        }
        foreach (Npc npc in npcs)
        {
            if (!npc.IsVisibleInTree()) continue;
            Vector2 p = npc.GlobalPosition;
            n = AddRainHit(n, p.X - NpcHalfWidth, p.X + NpcHalfWidth, p.Y + NpcTop);
        }
        if (table != null && table.IsVisibleInTree())
        {
            Vector2 t = table.GlobalPosition;
            foreach ((float x0, float x1, float y) in TableTops)
                n = AddRainHit(n, t.X + x0, t.X + x1, t.Y + y);
        }
        return n;
    }

    private int AddRainHit(int n, float x0, float x1, float topY)
    {
        if (n >= MaxRainHits) return n;
        rainHits[n] = new Vector4(x0, x1, topY, n);
        return n + 1;
    }
}
