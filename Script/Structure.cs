using System.Collections.Generic;
using Godot;

public enum StructureKind { Siga, Bantayan, BahayKubo, Bukid, Bakod, Pandayan }
public enum StructureState { Blueprint, Building, Built }

// One place in the village. The feet sit on the node origin (ground line); negative y is up.
// The look is drawn in code with small world-pixel shapes (no textures):
// Siga campfire, Bantayan watchtower, Bahay Kubo nipa hut, Bukid field, Bakod bamboo fence,
// Pandayan forge and workbench.
// A blueprint shows the same shape in see-through blue; the detail marks show when it is built.
public partial class Structure : StaticBody2D
{
    [Export] public StructureKind Kind { get; set; } = StructureKind.Siga;
    [Export] public bool StartBuilt { get; set; } = true;

    public StructureState State { get; private set; } = StructureState.Built;

    public float Width => width;
    public float Height => height;

    // Text and anchor for the HUD label (Script/WorldLabels.cs). Anchor is in world px, above the body.
    public string LabelText => State == StructureState.Built ? displayName : displayName + " (blueprint)";
    public Vector2 LabelAnchor => new Vector2(0f, -height - 20f);

    private const float BarWidth = 42f;
    private const float BarHeight = 2f;
    private static readonly Color BlueprintColor = new Color(0.42f, 0.62f, 0.78f, 0.55f);

    // Palette, close to the NPC and store table art.
    private static readonly Color WoodDark = new Color(0.30f, 0.19f, 0.10f);
    private static readonly Color Wood = new Color(0.45f, 0.30f, 0.16f);
    private static readonly Color WoodLight = new Color(0.60f, 0.42f, 0.23f);
    private static readonly Color BambooDark = new Color(0.45f, 0.31f, 0.17f);
    private static readonly Color Bamboo = new Color(0.62f, 0.44f, 0.23f);
    private static readonly Color BambooLight = new Color(0.76f, 0.57f, 0.31f);
    private static readonly Color Thatch = new Color(0.78f, 0.62f, 0.33f);
    private static readonly Color ThatchDark = new Color(0.55f, 0.41f, 0.21f);
    private static readonly Color ThatchLight = new Color(0.88f, 0.74f, 0.44f);
    private static readonly Color Stone = new Color(0.55f, 0.56f, 0.58f);
    private static readonly Color FlameOuter = new Color(0.92f, 0.40f, 0.12f);
    private static readonly Color FlameMid = new Color(0.98f, 0.64f, 0.18f);
    private static readonly Color FlameCore = new Color(1.00f, 0.88f, 0.45f);
    private static readonly Color Soil = new Color(0.36f, 0.24f, 0.14f);
    private static readonly Color SoilDark = new Color(0.26f, 0.17f, 0.09f);
    private static readonly Color Crop = new Color(0.42f, 0.66f, 0.25f);
    private static readonly Color CropLight = new Color(0.66f, 0.84f, 0.34f);
    private static readonly Color CropDark = new Color(0.28f, 0.48f, 0.18f);

    private struct Part
    {
        public Vector2[] Points;
        public Color Color;
        public bool Detail; // small inner marks: drawn only when the place is built
    }

    private readonly List<Part> parts = new();

    private CollisionShape2D collision;
    private Label nameLabel;
    private ColorRect progressBg;
    private ColorRect progressFill;
    private float buildProgress = 100f;
    private float width;
    private float height;
    private string displayName = "";

    public override void _Ready()
    {
        collision = GetNode<CollisionShape2D>("CollisionShape2D");
        nameLabel = GetNode<Label>("Name");
        nameLabel.Visible = false; // the HUD draws the name in sharp screen pixels (WorldLabels)
        progressBg = GetNode<ColorRect>("ProgressBg");
        progressFill = GetNode<ColorRect>("ProgressFill");

        switch (Kind)
        {
            case StructureKind.Siga:
                width = 24f; height = 14f; displayName = "Siga";
                break;
            case StructureKind.Bantayan:
                width = 22f; height = 58f; displayName = "Bantayan";
                break;
            case StructureKind.BahayKubo:
                width = 40f; height = 28f; displayName = "Bahay Kubo";
                break;
            case StructureKind.Bukid:
                width = 46f; height = 8f; displayName = "Bukid";
                break;
            case StructureKind.Bakod:
                width = 52f; height = 34f; displayName = "Bakod";
                break;
            case StructureKind.Pandayan:
                width = 40f; height = 40f; displayName = "Pandayan";
                break;
        }

        BuildLook();

        // Solid body on layer 2 only, so the walking player can pass through in this test bed.
        CollisionLayer = 2;
        CollisionMask = 0;

        collision.Shape = new RectangleShape2D { Size = new Vector2(width, height) };
        collision.Position = new Vector2(0f, -height / 2f);

        progressBg.Position = new Vector2(-22f, -height - 13f);
        progressBg.Size = new Vector2(44f, 4f);
        progressFill.Position = new Vector2(-21f, -height - 12f);
        progressFill.Size = new Vector2(BarWidth * buildProgress / 100f, BarHeight);

        if (StartBuilt)
        {
            State = StructureState.Built;
            buildProgress = 100f;
        }
        else
        {
            State = StructureState.Blueprint;
            buildProgress = 0f;
        }
        RefreshVisual();
    }

    public void AddBuildProgress(float amount)
    {
        if (State == StructureState.Built) return;

        if (State == StructureState.Blueprint)
        {
            State = StructureState.Building;
            progressBg.Visible = true;
            progressFill.Visible = true;
        }

        buildProgress = Mathf.Min(100f, buildProgress + amount);
        progressFill.Size = new Vector2(BarWidth * buildProgress / 100f, BarHeight);

        if (buildProgress >= 100f)
        {
            SetBuilt();
        }
    }

    private void SetBuilt()
    {
        buildProgress = 100f;
        State = StructureState.Built;
        RefreshVisual();
        GameEvents.RaiseStructureBuilt(this);
    }

    private void RefreshVisual()
    {
        bool built = State == StructureState.Built;

        bool showBar = !built && State == StructureState.Building;
        progressBg.Visible = showBar;
        progressFill.Visible = showBar;

        collision.SetDeferred(CollisionShape2D.PropertyName.Disabled, !built);
        QueueRedraw();
    }

    public override void _Draw()
    {
        bool built = State == StructureState.Built;
        foreach (Part p in parts)
        {
            if (!built && p.Detail) continue;
            DrawColoredPolygon(p.Points, built ? p.Color : BlueprintColor);
        }
    }

    // ---- Look parts (world px, relative to the feet) ----

    private void BuildLook()
    {
        parts.Clear();
        switch (Kind)
        {
            case StructureKind.Siga: BuildSiga(); break;
            case StructureKind.Bantayan: BuildBantayan(); break;
            case StructureKind.BahayKubo: BuildBahayKubo(); break;
            case StructureKind.Bukid: BuildBukid(); break;
            case StructureKind.Bakod: BuildBakod(); break;
            case StructureKind.Pandayan: BuildPandayan(); break;
        }
    }

    // Campfire: two stones, two stacked logs, a three-tone flame.
    private void BuildSiga()
    {
        AddRect(-11f, -2f, 3f, 2f, Stone);
        AddRect(8f, -2f, 3f, 2f, Stone);
        AddRect(-7f, -4f, 14f, 2f, Wood);
        AddRect(-8f, -2f, 16f, 2f, WoodDark);
        AddRect(-7f, -4f, 2f, 2f, WoodLight, true);
        AddRect(5f, -4f, 2f, 2f, WoodLight, true);
        AddPoly(FlameOuter, false,
            new Vector2(-4f, -4f), new Vector2(-5f, -6f), new Vector2(-4f, -8f), new Vector2(-2f, -9f),
            new Vector2(-2f, -11f), new Vector2(0f, -14f), new Vector2(1f, -11f), new Vector2(3f, -11f),
            new Vector2(3f, -8f), new Vector2(5f, -7f), new Vector2(4f, -5f), new Vector2(4f, -4f));
        AddPoly(FlameMid, true,
            new Vector2(-2f, -4f), new Vector2(-3f, -6f), new Vector2(-1f, -7f), new Vector2(-1f, -9f),
            new Vector2(0f, -11f), new Vector2(1f, -8f), new Vector2(2f, -8f), new Vector2(2f, -5f));
        AddPoly(FlameCore, true,
            new Vector2(-1f, -4f), new Vector2(-1f, -6f), new Vector2(0f, -8f), new Vector2(1f, -6f), new Vector2(1f, -4f));
    }

    // Watchtower: four bamboo posts, cross braces, a deck, a ladder, a cabin window and a thatched roof.
    private void BuildBantayan()
    {
        AddRect(-10f, -46f, 2f, 46f, BambooDark);
        AddRect(8f, -46f, 2f, 46f, BambooDark);
        AddRect(-5f, -46f, 2f, 46f, Bamboo);
        AddRect(3f, -46f, 2f, 46f, Bamboo);
        AddPoly(BambooDark, true, Bar(new Vector2(-8f, -12f), new Vector2(8f, -34f), 0.5f));
        AddPoly(BambooDark, true, Bar(new Vector2(-8f, -34f), new Vector2(8f, -12f), 0.5f));
        AddRect(-11f, -26f, 22f, 3f, Wood);
        AddRect(-11f, -26f, 22f, 1f, WoodLight, true);
        AddRect(-3f, -44f, 6f, 12f, WoodDark, true);
        AddRect(-3f, -44f, 6f, 1f, BambooDark, true);
        for (float y = -21f; y <= -5f; y += 4f)
        {
            AddRect(-3f, y, 6f, 1f, BambooDark, true);
        }
        AddPoly(Thatch, false, new Vector2(0f, -58f), new Vector2(11f, -48f), new Vector2(-11f, -48f));
        AddRect(-11f, -48f, 22f, 2f, ThatchDark);
        AddRect(-3f, -54f, 6f, 1f, ThatchLight, true);
        AddRect(-7f, -51f, 14f, 1f, ThatchDark, true);
    }

    // Nipa hut: posts, floor beam, bamboo wall with door and window, thatched gable roof.
    private void BuildBahayKubo()
    {
        AddRect(-16f, -7f, 2f, 7f, WoodDark);
        AddRect(14f, -7f, 2f, 7f, WoodDark);
        AddRect(-8f, -7f, 1f, 7f, Wood);
        AddRect(7f, -7f, 1f, 7f, Wood);
        AddRect(-18f, -9f, 36f, 2f, Wood);
        AddRect(-18f, -9f, 36f, 1f, WoodLight, true);
        AddRect(-16f, -19f, 32f, 10f, Bamboo);
        AddRect(-13f, -19f, 1f, 10f, BambooDark, true);
        AddRect(-10f, -19f, 1f, 10f, BambooDark, true);
        AddRect(-7f, -19f, 1f, 10f, BambooDark, true);
        AddRect(12f, -19f, 1f, 10f, BambooDark, true);
        AddRect(14f, -19f, 1f, 10f, BambooDark, true);
        AddRect(-4f, -18f, 8f, 9f, WoodDark, true);
        AddRect(4f, -17f, 7f, 6f, WoodDark, true);
        AddRect(7f, -17f, 1f, 6f, Bamboo, true);
        AddRect(4f, -15f, 7f, 1f, Bamboo, true);
        AddPoly(Thatch, false, new Vector2(0f, -28f), new Vector2(19f, -21f), new Vector2(-19f, -21f));
        AddRect(-20f, -21f, 40f, 2f, ThatchDark);
        AddRect(-14f, -22f, 28f, 1f, ThatchLight, true);
        AddRect(-9f, -24f, 18f, 1f, ThatchDark, true);
        AddRect(-1f, -28f, 2f, 1f, ThatchDark, true);
    }

    // Field: tilled soil bed with rows of rice shoots.
    private void BuildBukid()
    {
        AddRect(-23f, -3f, 46f, 3f, Soil);
        AddRect(-23f, -2f, 46f, 1f, SoilDark, true);
        for (int i = 0; i < 7; i++)
        {
            float x = -18f + i * 6f;
            AddRect(x, -7f, 1f, 4f, Crop);
            AddRect(x - 1f, -6f, 1f, 2f, CropLight, true);
            AddRect(x + 1f, -6f, 1f, 2f, CropDark, true);
            AddRect(x, -8f, 1f, 1f, CropLight, true);
        }
    }

    // Bamboo fence: two rails and six posts with light caps.
    private void BuildBakod()
    {
        float[] posts = { -26f, -16f, -7f, 3f, 12f, 22f };
        AddRect(-26f, -24f, 52f, 2f, WoodDark);
        AddRect(-26f, -11f, 52f, 2f, WoodDark);
        foreach (float x in posts)
        {
            AddRect(x, -32f, 4f, 32f, Bamboo);
            AddRect(x, -34f, 4f, 2f, BambooLight);
            AddRect(x + 3f, -32f, 1f, 32f, BambooDark, true);
            AddRect(x, -21f, 4f, 1f, BambooDark, true);
            AddRect(x, -8f, 4f, 1f, BambooDark, true);
        }
    }

    // Forge and workbench: four posts, open shed roof, a stone forge with embers, an anvil and
    // tools hanging under the roof beam.
    private void BuildPandayan()
    {
        Color iron = new Color(0.34f, 0.36f, 0.40f);
        Color ironLight = new Color(0.56f, 0.58f, 0.62f);
        Color ironDark = new Color(0.22f, 0.23f, 0.26f);

        // Four posts (front pair light, back pair dark) and the roof beam.
        AddRect(-19f, -30f, 2f, 30f, WoodDark);
        AddRect(17f, -30f, 2f, 30f, WoodDark);
        AddRect(-10f, -30f, 2f, 30f, Wood);
        AddRect(8f, -30f, 2f, 30f, Wood);
        AddRect(-21f, -32f, 42f, 2f, Wood);

        // Open shed roof: thatch slope with a dark eave.
        AddPoly(Thatch, false,
            new Vector2(-22f, -32f), new Vector2(22f, -32f), new Vector2(18f, -40f), new Vector2(-18f, -40f));
        AddRect(-22f, -32f, 44f, 2f, ThatchDark);
        AddRect(-14f, -39f, 28f, 1f, ThatchLight, true);

        // Stone forge with glowing embers (left).
        AddRect(-17f, -20f, 12f, 20f, Stone);
        AddRect(-17f, -20f, 12f, 2f, iron);
        AddRect(-15f, -17f, 8f, 6f, ironDark, true);
        AddRect(-14f, -16f, 6f, 2f, FlameMid, true);
        AddRect(-12f, -17f, 3f, 2f, FlameCore, true);

        // Anvil on a wooden stump (right).
        AddRect(5f, -4f, 8f, 4f, WoodDark);
        AddRect(3f, -8f, 12f, 4f, iron);
        AddRect(5f, -10f, 8f, 2f, ironLight);
        AddRect(14f, -8f, 3f, 1f, iron); // horn

        // Tools hanging under the roof beam.
        AddRect(-5f, -30f, 1f, 6f, iron, true);
        AddRect(-6f, -24f, 3f, 1f, iron, true);
        AddRect(1f, -30f, 1f, 9f, Wood, true);
        AddRect(0f, -21f, 3f, 2f, ironLight, true);
    }

    private void AddRect(float x, float y, float w, float h, Color color, bool detail = false)
    {
        parts.Add(new Part
        {
            Points = new[] { new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h) },
            Color = color,
            Detail = detail
        });
    }

    private void AddPoly(Color color, bool detail, params Vector2[] points)
    {
        parts.Add(new Part { Points = points, Color = color, Detail = detail });
    }

    // Thin quad around the segment a-b (for diagonal braces).
    private static Vector2[] Bar(Vector2 a, Vector2 b, float halfWidth)
    {
        Vector2 d = (b - a).Normalized();
        Vector2 n = new Vector2(-d.Y, d.X) * halfWidth;
        return new[] { a + n, b + n, b - n, a - n };
    }
}
