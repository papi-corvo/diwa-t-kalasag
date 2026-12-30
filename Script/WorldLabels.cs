using Godot;
using System.Collections.Generic;

// Screen-pixel labels for world things: place names, NPC role names and the "!" mark.
// A Label in the world is drawn at a small font size and then enlarged by the camera zoom (3x),
// so it turns blocky. This HUD Control draws the same text at 1:1 screen pixels with a dark
// outline, at the screen point that matches each thing's world position.
// Labels never stack on each other: place labels keep their anchors, and an NPC label that would
// touch a place label, the table prompt ("E: Pay at the table", drawn above the labels by
// Script/Purse.cs) or an already placed NPC label moves up one row until it is free.
public partial class WorldLabels : Control
{
    [Export] public NodePath SubjectsPath { get; set; } = new NodePath("../../YSort/TestSubjects");
    [Export] public NodePath PursePath { get; set; } = new NodePath("../Purse");
    [Export] public int PlaceFontSize { get; set; } = 15;
    [Export] public int NpcFontSize { get; set; } = 12;
    [Export] public int MarkFontSize { get; set; } = 20;

    private const float LabelPad = 3f; // screen px kept free around a label box (room for the outline)
    private const float RowGap = 7f;   // screen px between an NPC label and the label it is lifted over
    private const int MaxRows = 6;     // most rows an NPC label tries upward

    private static readonly Color Ink = new Color(0.96f, 0.94f, 0.86f);
    private static readonly Color BlueprintInk = new Color(0.72f, 0.86f, 0.98f);
    private static readonly Color Gold = new Color(1f, 0.86f, 0.3f);
    private static readonly Color Outline = new Color(0.12f, 0.08f, 0.05f);

    private sealed class NpcLabel
    {
        public string Text;
        public Vector2 Anchor; // screen px: label center x, and top y at the anchor row
        public Vector2 Size;
        public float Top;      // screen px: top y of the row the label was placed on
    }

    private readonly List<Structure> structures = new();
    private readonly List<Npc> npcs = new();
    private readonly List<Rect2> taken = new(); // boxes already used (grown by LabelPad)
    private readonly List<NpcLabel> items = new();
    private Purse purse;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        purse = GetNodeOrNull<Purse>(PursePath);

        Node subjects = GetNodeOrNull(SubjectsPath);
        if (subjects == null)
        {
            GD.PushWarning("WorldLabels: subjects not found at " + SubjectsPath);
            return;
        }
        foreach (Node child in subjects.GetChildren())
        {
            if (child is Structure s) structures.Add(s);
            else if (child is Npc n) npcs.Add(n);
        }
    }

    public override void _Process(double delta)
    {
        QueueRedraw(); // the camera follows the player, so world points move on screen every frame
    }

    private static Vector2 Measure(Font f, string text, int fontSize)
    {
        return f.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
    }

    // Label box in screen px: centered on anchorX, top at top.
    private static Rect2 BoxAt(float anchorX, float top, Vector2 size)
    {
        return new Rect2(anchorX - size.X * 0.5f, top, size.X, size.Y);
    }

    private static bool HitsAny(Rect2 box, List<Rect2> rects)
    {
        foreach (Rect2 r in rects)
        {
            if (box.Intersects(r)) return true;
        }
        return false;
    }

    private void DrawLabel(string text, Vector2 screenPos, int fontSize, Color color)
    {
        Font f = ThemeDB.FallbackFont;
        Vector2 size = f.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        Vector2 p = new Vector2(screenPos.X - size.X * 0.5f, screenPos.Y);
        DrawStringOutline(f, p, text, HorizontalAlignment.Left, -1, fontSize, Mathf.Max(2, fontSize / 4), Outline);
        DrawString(f, p, text, HorizontalAlignment.Left, -1, fontSize, color);
    }

    public override void _Draw()
    {
        Font f = ThemeDB.FallbackFont;

        // 1. Place labels keep their anchors.
        foreach (Structure s in structures)
        {
            if (!s.IsInsideTree()) continue;
            Vector2 p = s.GetGlobalTransformWithCanvas() * s.LabelAnchor;
            DrawLabel(s.LabelText, p, PlaceFontSize, s.State == StructureState.Built ? Ink : BlueprintInk);
            taken.Add(BoxAt(p.X, p.Y, Measure(f, s.LabelText, PlaceFontSize)).Grow(LabelPad));
        }

        // 2. The table prompt is drawn over the labels by the HUD purse, so NPC labels step up out of its way.
        Rect2 prompt = purse != null ? purse.PromptRect : new Rect2();
        if (prompt.Size.X > 0f && prompt.Size.Y > 0f)
        {
            taken.Add(prompt.Grow(LabelPad + 2f));
        }

        // 3. NPC role labels: each stays centered over its own NPC, on the lowest row that is free
        //    (row 0 is the normal anchor row, every other row is one line higher). Left to right,
        //    so names of NPCs standing close together alternate rows instead of stacking.
        items.Clear();
        foreach (Npc n in npcs)
        {
            if (!n.IsInsideTree()) continue;
            Vector2 anchor = n.GetGlobalTransformWithCanvas() * n.LabelAnchor;
            string text = n.RoleName;
            items.Add(new NpcLabel
            {
                Text = text, Anchor = anchor, Size = Measure(f, text, NpcFontSize), Top = anchor.Y
            });
        }
        items.Sort((a, b) => a.Anchor.X.CompareTo(b.Anchor.X));

        foreach (NpcLabel item in items)
        {
            float top = item.Anchor.Y;
            float step = item.Size.Y + RowGap;
            Rect2 box = BoxAt(item.Anchor.X, top, item.Size);
            for (int row = 0; row < MaxRows && HitsAny(box.Grow(LabelPad), taken); row++)
            {
                top -= step;
                box = BoxAt(item.Anchor.X, top, item.Size);
            }
            item.Top = top;
            taken.Add(box.Grow(LabelPad));
            DrawLabel(item.Text, new Vector2(item.Anchor.X, top), NpcFontSize, Ink);
        }

        // 4. "!" marks, over everything.
        foreach (Npc n in npcs)
        {
            if (!n.IsInsideTree() || !n.MarkVisible) continue;
            Transform2D xf = n.GetGlobalTransformWithCanvas();
            DrawLabel("!", xf * n.MarkAnchor, MarkFontSize, Gold);
        }

        taken.Clear();
    }
}
