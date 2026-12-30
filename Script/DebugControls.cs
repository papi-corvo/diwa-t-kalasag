using Godot;

// Debug keys for the day/night cycle and the rain test (HUD/Debug).
//   1..8  jump to a time of day and hold it (the cycle stops on that time)
//   0     run the day/night cycle again at the chosen time speed
//   - / = time speed: slower (longer day) / faster (shorter day).
//         Steps 0.25x, 0.5x, 1x (default = 240 s per day), 2x, 4x.
//   T     cycle the rain: Off -> Light -> Heavy
//   H     show or hide this help panel
// The panel is drawn in screen pixels on top of the HUD and ignores the mouse,
// so the purse and the table panels keep working while it is shown.
public partial class DebugControls : Control
{
    // Node with the day/night cycle (Script/DayNightCycle.cs).
    [Export] public NodePath DayNightPath { get; set; } = new NodePath("../../DayNight");

    // Show the help panel. H toggles it.
    [Export] public bool HelpVisible { get; set; } = true;

    // Time of day presets: key, key name, name, time (0 = midnight, 0.25 = sunrise, 0.5 = noon, 0.75 = sunset).
    private static readonly (Key Key, string KeyName, string Name, float Time)[] Presets =
    {
        (Key.Key1, "1", "Sunrise", 0.27f),
        (Key.Key2, "2", "Morning", 0.36f),
        (Key.Key3, "3", "Noon", 0.50f),
        (Key.Key4, "4", "Afternoon", 0.64f),
        (Key.Key5, "5", "Sunset", 0.73f),
        (Key.Key6, "6", "Dusk", 0.80f),
        (Key.Key7, "7", "Night", 0.90f),
        (Key.Key8, "8", "Midnight", 0.00f),
    };

    // Rain steps the T key cycles through.
    private static readonly (string Name, float Amount)[] RainSteps =
    {
        ("Off", 0f), ("Light", 0.55f), ("Heavy", 1f),
    };

    // Time speed steps as seconds for one full day, slowest to fastest.
    // The middle step is the default: 1x = DefaultDayLengthSeconds (240 s = 4 min).
    private static readonly float[] SpeedSteps =
    {
        DayNightCycle.DefaultDayLengthSeconds * 4f, // 0.25x = 960 s per day
        DayNightCycle.DefaultDayLengthSeconds * 2f, // 0.5x  = 480 s per day
        DayNightCycle.DefaultDayLengthSeconds,      // 1x    = 240 s per day (default)
        DayNightCycle.DefaultDayLengthSeconds * 0.5f, // 2x  = 120 s per day
        DayNightCycle.DefaultDayLengthSeconds * 0.25f, // 4x = 60 s per day
    };
    private const int DefaultSpeedIndex = 2; // 1x (default)

    private DayNightCycle dayNight;
    private int heldPreset = -1;   // index into Presets while a preset is held, -1 while the cycle runs
    private int rainStep;          // index into RainSteps for the T key
    private int speedIndex = DefaultSpeedIndex; // index into SpeedSteps (chosen time speed)

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        dayNight = GetNodeOrNull<DayNightCycle>(DayNightPath);
        if (dayNight == null) return;
        if (dayNight.DayLengthSeconds > 0f)
            speedIndex = NearestSpeedIndex(dayNight.DayLengthSeconds);
        rainStep = RainStepFor(dayNight.RainTarget);
    }

    public override void _Process(double delta)
    {
        if (HelpVisible) QueueRedraw(); // the time line changes while the cycle runs
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (dayNight == null || !(@event is InputEventKey key) || !key.Pressed || key.Echo) return;

        for (int i = 0; i < Presets.Length; i++)
        {
            if (key.Keycode == Presets[i].Key)
            {
                HoldTime(i);
                return;
            }
        }

        if (key.Keycode == Key.Key0)
        {
            RunCycle();
        }
        else if (key.Keycode == Key.Minus || key.Keycode == Key.KpSubtract)
        {
            ChangeSpeed(-1);
        }
        else if (key.Keycode == Key.Equal || key.Keycode == Key.Plus || key.Keycode == Key.KpAdd)
        {
            ChangeSpeed(1);
        }
        else if (key.Keycode == Key.T)
        {
            rainStep = (RainStepFor(dayNight.RainTarget) + 1) % RainSteps.Length;
            dayNight.SetRain(RainSteps[rainStep].Amount);
        }
        else if (key.Keycode == Key.H)
        {
            HelpVisible = !HelpVisible;
            QueueRedraw();
        }
    }

    // Jump to a preset time and hold it (the cycle stops until 0 is pressed).
    private void HoldTime(int preset)
    {
        dayNight.DayLengthSeconds = 0f;
        dayNight.SetTimeOfDay(Presets[preset].Time);
        heldPreset = preset;
        QueueRedraw();
    }

    // Let time run again at the chosen time speed.
    private void RunCycle()
    {
        dayNight.DayLengthSeconds = SpeedSteps[speedIndex];
        heldPreset = -1;
        QueueRedraw();
    }

    // Slower (delta -1) or faster (delta +1) time. While a preset is held the clock
    // stays stopped; the new speed is used when 0 resumes the cycle.
    private void ChangeSpeed(int delta)
    {
        int next = Mathf.Clamp(speedIndex + delta, 0, SpeedSteps.Length - 1);
        if (next == speedIndex)
        {
            QueueRedraw();
            return;
        }
        speedIndex = next;
        if (dayNight.DayLengthSeconds > 0f)
            dayNight.DayLengthSeconds = SpeedSteps[speedIndex];
        QueueRedraw();
    }

    // Speed step nearest to a day length in seconds.
    private static int NearestSpeedIndex(float dayLength)
    {
        int best = DefaultSpeedIndex;
        float bestGap = float.MaxValue;
        for (int i = 0; i < SpeedSteps.Length; i++)
        {
            float gap = Mathf.Abs(SpeedSteps[i] - dayLength);
            if (gap < bestGap)
            {
                bestGap = gap;
                best = i;
            }
        }
        return best;
    }

    // Time speed line: multiplier (1x = default 240 s day), seconds for one full
    // day (m:ss) and game hours per real second.
    private string TimeSpeedName()
    {
        float len = SpeedSteps[speedIndex];
        float mult = DayNightCycle.DefaultDayLengthSeconds / len;
        int sec = Mathf.RoundToInt(len);
        if (dayNight.DayLengthSeconds <= 0f)
            return $"{mult:0.##}x  (clock held; {sec} s per full day when resumed)";
        float hoursPerSec = 24f / len;
        return $"{mult:0.##}x  ({sec} s per full day, {sec / 60}:{sec % 60:00} = {hoursPerSec:0.0##} game h per real s)";
    }

    // Rain step that matches a rain amount (the nearest step).
    private static int RainStepFor(float amount)
    {
        int best = 0;
        float bestGap = float.MaxValue;
        for (int i = 0; i < RainSteps.Length; i++)
        {
            float gap = Mathf.Abs(RainSteps[i].Amount - amount);
            if (gap < bestGap)
            {
                bestGap = gap;
                best = i;
            }
        }
        return best;
    }

    // Name of the current part of the day: the held preset, or the part that fits the running time.
    private string TimeName(out bool held)
    {
        held = heldPreset >= 0 || dayNight.DayLengthSeconds <= 0f;
        if (heldPreset >= 0) return Presets[heldPreset].Name;
        float t = dayNight.TimeOfDay;
        if (t < 0.20f) return "Midnight";
        if (t < 0.27f) return "Late night";
        if (t < 0.32f) return "Sunrise";
        if (t < 0.43f) return "Morning";
        if (t < 0.57f) return "Noon";
        if (t < 0.68f) return "Afternoon";
        if (t < 0.765f) return "Sunset";
        if (t < 0.84f) return "Dusk";
        if (t < 0.92f) return "Night";
        return "Midnight";
    }

    private string RainName()
    {
        float target = dayNight.RainTarget;
        if (target <= 0.001f) return "Off";
        return target < 0.8f ? "Light" : "Heavy";
    }

    public override void _Draw()
    {
        if (!HelpVisible || dayNight == null) return;

        Font f = ThemeDB.FallbackFont;
        const int fs = 14;
        const float lineH = 21f;
        const float pad = 12f;
        Color ink = new Color(0.96f, 0.94f, 0.86f);
        Color dim = new Color(0.74f, 0.77f, 0.84f);
        Color gold = new Color(1.00f, 0.82f, 0.38f);
        Color outline = new Color(0.07f, 0.08f, 0.11f);

        bool held;
        string timeName = TimeName(out held);
        string[] lines =
        {
            "Day/Night + Rain test  (H: hide)",
            $"Time: {timeName} {dayNight.TimeOfDay:0.00}  ({(held ? "held" : "running")})",
            $"Time speed: {TimeSpeedName()}",
            $"Rain: {RainName()}",
            "",
            "1 Sunrise   2 Morning   3 Noon   4 Afternoon",
            "5 Sunset   6 Dusk   7 Night   8 Midnight",
            "0 Run cycle   - / = Time speed   T Rain   H Hide panel",
        };

        Vector2 view = GetViewportRect().Size;
        float w = 0f;
        foreach (string s in lines)
            if (s.Length > 0) w = Mathf.Max(w, f.GetStringSize(s, HorizontalAlignment.Left, -1, fs).X);
        w += pad * 2f;
        float h = pad * 2f + lineH * lines.Length - 5f;
        Rect2 box = new Rect2(view.X - w - 16f, 16f, w, h);
        DrawRect(box, new Color(0.09f, 0.10f, 0.14f, 0.86f));
        DrawRect(new Rect2(box.Position, new Vector2(box.Size.X, 2f)), new Color(0.55f, 0.62f, 0.76f, 0.9f));

        float y = box.Position.Y + pad + fs;
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) { y += lineH; continue; }
            Color c = i == 0 ? gold : i >= 5 ? dim : ink;
            Vector2 p = new Vector2(box.Position.X + pad, y);
            DrawStringOutline(f, p, lines[i], HorizontalAlignment.Left, -1, fs, 3, outline);
            DrawString(f, p, lines[i], HorizontalAlignment.Left, -1, fs, c);
            y += lineH;
        }
    }
}
