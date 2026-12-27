using Godot;
using System.Collections.Generic;

// Screen-pixel labels for world things: place names, NPC role names and the "!" mark.
// A Label in the world is drawn at a small font size and then enlarged by the camera zoom (4x),
// so it turns blocky. This HUD Control draws the same text at 1:1 screen pixels with a dark
// outline, at the screen point that matches each thing's world position.
public partial class WorldLabels : Control
{
    [Export] public NodePath SubjectsPath { get; set; } = new NodePath("../../YSort/TestSubjects");
    [Export] public int PlaceFontSize { get; set; } = 15;
    [Export] public int NpcFontSize { get; set; } = 12;
    [Export] public int MarkFontSize { get; set; } = 20;

    private static readonly Color Ink = new Color(0.96f, 0.94f, 0.86f);
    private static readonly Color BlueprintInk = new Color(0.72f, 0.86f, 0.98f);
    private static readonly Color Gold = new Color(1f, 0.86f, 0.3f);
    private static readonly Color Outline = new Color(0.12f, 0.08f, 0.05f);

    private readonly List<Structure> structures = new();
    private readonly List<Npc> npcs = new();

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;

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
        foreach (Structure s in structures)
        {
            if (!s.IsInsideTree()) continue;
            Vector2 p = s.GetGlobalTransformWithCanvas() * s.LabelAnchor;
            DrawLabel(s.LabelText, p, PlaceFontSize, s.State == StructureState.Built ? Ink : BlueprintInk);
        }

        foreach (Npc n in npcs)
        {
            if (!n.IsInsideTree()) continue;
            Transform2D xf = n.GetGlobalTransformWithCanvas();
            DrawLabel(n.RoleName, xf * n.LabelAnchor, NpcFontSize, Ink);
            if (n.MarkVisible) DrawLabel("!", xf * n.MarkAnchor, MarkFontSize, Gold);
        }
    }
}
