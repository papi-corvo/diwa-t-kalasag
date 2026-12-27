using Godot;

public enum StructureKind { Siga, Bantayan, BahayKubo, Bukid, Bakod }
public enum StructureState { Blueprint, Building, Built }

public partial class Structure : StaticBody2D
{
    [Export] public StructureKind Kind { get; set; } = StructureKind.Siga;
    [Export] public bool StartBuilt { get; set; } = true;

    public StructureState State { get; private set; } = StructureState.Built;

    // Text and anchor for the HUD label (Script/WorldLabels.cs). Anchor is in world px, above the body.
    public string LabelText => State == StructureState.Built ? displayName : displayName + " (blueprint)";
    public Vector2 LabelAnchor => new Vector2(0f, -height - 20f);

    private const float BarWidth = 42f;
    private const float BarHeight = 2f;

    private Polygon2D body;
    private CollisionShape2D collision;
    private Label nameLabel;
    private ColorRect progressBg;
    private ColorRect progressFill;
    private float buildProgress = 100f;
    private float width;
    private float height;
    private string displayName = "";
    private Color builtColor;

    public override void _Ready()
    {
        body = GetNode<Polygon2D>("Body");
        collision = GetNode<CollisionShape2D>("CollisionShape2D");
        nameLabel = GetNode<Label>("Name");
        nameLabel.Visible = false; // the HUD draws the name in sharp screen pixels (WorldLabels)
        progressBg = GetNode<ColorRect>("ProgressBg");
        progressFill = GetNode<ColorRect>("ProgressFill");

        switch (Kind)
        {
            case StructureKind.Siga:
                width = 24f; height = 14f; displayName = "Siga"; builtColor = new Color(0.93f, 0.55f, 0.16f);
                break;
            case StructureKind.Bantayan:
                width = 22f; height = 58f; displayName = "Bantayan"; builtColor = new Color(0.55f, 0.36f, 0.18f);
                break;
            case StructureKind.BahayKubo:
                width = 40f; height = 28f; displayName = "Bahay Kubo"; builtColor = new Color(0.66f, 0.45f, 0.25f);
                break;
            case StructureKind.Bukid:
                width = 46f; height = 8f; displayName = "Bukid"; builtColor = new Color(0.36f, 0.56f, 0.23f);
                break;
            case StructureKind.Bakod:
                width = 52f; height = 34f; displayName = "Bakod"; builtColor = new Color(0.55f, 0.56f, 0.58f);
                break;
        }

        body.Polygon = new[]
        {
            new Vector2(-width / 2f, -height), new Vector2(width / 2f, -height),
            new Vector2(width / 2f, 0f), new Vector2(-width / 2f, 0f)
        };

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
    }

    private void RefreshVisual()
    {
        bool built = State == StructureState.Built;

        body.Color = built ? builtColor : new Color(0.42f, 0.62f, 0.78f, 0.55f);

        bool showBar = !built && State == StructureState.Building;
        progressBg.Visible = showBar;
        progressFill.Visible = showBar;

        collision.SetDeferred(CollisionShape2D.PropertyName.Disabled, !built);
    }
}
