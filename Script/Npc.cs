using Godot;

public enum NpcRole { Kababayan, Manggagawa, Magsasaka, Tanod }

public partial class Npc : Node2D
{
    [Export] public NpcRole Role { get; set; } = NpcRole.Kababayan;

    public Structure Target => target;

    private const float WalkSpeed = 40f;
    private const float PatrolSpeed = 16f;
    private const float PatrolRange = 12f;
    private const float BuildRate = 25f; // percent per second: one blueprint takes 4 seconds
    private const float FarmWorkTime = 3f;

    private TestSubjects hub;
    private Structure target;
    private Structure home;
    private float homeX;
    private float groundY;
    private float workTimer;
    private bool carrying;
    private float patrolDir = 1f;

    private Polygon2D body;
    private Polygon2D carry;
    private Label nameLabel;
    private float bodyHeight = 12f;

    public void Setup(TestSubjects owner, Structure homeStructure, float startGroundY)
    {
        hub = owner;
        home = homeStructure;
        groundY = startGroundY;
        homeX = Position.X;

        body = GetNode<Polygon2D>("Body");
        carry = GetNode<Polygon2D>("Carry");
        nameLabel = GetNode<Label>("Name");

        carry.Polygon = new[]
        {
            new Vector2(8f, -13f), new Vector2(14f, -13f), new Vector2(14f, -7f), new Vector2(8f, -7f)
        };
        carry.Color = new Color(0.96f, 0.85f, 0.30f);
        SetCarry(false);
        ApplyRoleVisual();
    }

    public void StartJob(NpcRole role, Structure jobTarget)
    {
        Role = role;
        target = jobTarget;
        workTimer = 0f;
        carrying = false;
        SetCarry(false);
        ApplyRoleVisual();
    }

    public void BecomeIdle()
    {
        Role = NpcRole.Kababayan;
        target = null;
        carrying = false;
        SetCarry(false);
        homeX = home != null ? home.Position.X + 30f : Position.X;
        ApplyRoleVisual();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (hub == null) return;

        float dt = (float)delta;
        Position = new Vector2(Position.X, groundY);

        switch (Role)
        {
            case NpcRole.Kababayan:
                Patrol(dt);
                break;
            case NpcRole.Manggagawa:
                Build(dt);
                break;
            case NpcRole.Magsasaka:
                Farm(dt);
                break;
            case NpcRole.Tanod:
                Guard(dt);
                break;
        }
    }

    private void Patrol(float dt)
    {
        float goalX = homeX + patrolDir * PatrolRange;
        if (MoveX(goalX, PatrolSpeed, dt))
        {
            patrolDir = -patrolDir;
        }
    }

    private void Build(float dt)
    {
        if (target == null)
        {
            hub.OnJobDone(this);
            return;
        }

        float standX = target.Position.X - 30f;
        if (Mathf.Abs(Position.X - standX) > 0.5f)
        {
            MoveX(standX, WalkSpeed, dt);
            return;
        }

        target.AddBuildProgress(BuildRate * dt);
        if (target.State == StructureState.Built)
        {
            hub.OnJobDone(this);
        }
    }

    private void Farm(float dt)
    {
        if (target == null || home == null)
        {
            hub.OnJobDone(this);
            return;
        }

        float farmX = target.Position.X - 36f;
        float dropX = home.Position.X + 26f;

        if (carrying)
        {
            if (MoveX(dropX, WalkSpeed, dt))
            {
                carrying = false;
                SetCarry(false);
                hub.AddAni(1);
            }
            return;
        }

        if (workTimer > 0f)
        {
            workTimer -= dt;
            if (workTimer <= 0f)
            {
                carrying = true;
                SetCarry(true);
            }
            return;
        }

        if (Mathf.Abs(Position.X - farmX) > 0.5f)
        {
            MoveX(farmX, WalkSpeed, dt);
            return;
        }

        workTimer = FarmWorkTime;
    }

    private void Guard(float dt)
    {
        if (target == null)
        {
            hub.OnJobDone(this);
            return;
        }

        float postX = target.Position.X - 26f;
        if (Mathf.Abs(Position.X - postX) > 0.5f)
        {
            MoveX(postX, WalkSpeed, dt);
        }
    }

    private bool MoveX(float targetX, float speed, float dt)
    {
        float x = Mathf.MoveToward(Position.X, targetX, speed * dt);
        Position = new Vector2(x, groundY);
        return Mathf.Abs(x - targetX) <= 0.5f;
    }

    private void SetCarry(bool on)
    {
        carry.Visible = on;
    }

    private void ApplyRoleVisual()
    {
        Color color;
        switch (Role)
        {
            case NpcRole.Manggagawa:
                bodyHeight = 16f;
                color = new Color(0.29f, 0.50f, 0.65f);
                body.Polygon = RectPolygon(12f, 16f);
                break;
            case NpcRole.Magsasaka:
                bodyHeight = 12f;
                color = new Color(0.31f, 0.60f, 0.31f);
                body.Polygon = CirclePolygon(6f);
                break;
            case NpcRole.Tanod:
                bodyHeight = 13f;
                color = new Color(0.69f, 0.26f, 0.23f);
                body.Polygon = CirclePolygon(6.5f);
                break;
            default:
                bodyHeight = 12f;
                color = new Color(0.85f, 0.70f, 0.55f);
                body.Polygon = CirclePolygon(6f);
                break;
        }

        body.Color = color;
        nameLabel.Text = Role.ToString();
        nameLabel.Position = new Vector2(-60f, -bodyHeight - 16f);
        nameLabel.Size = new Vector2(120f, 14f);
    }

    private static Vector2[] RectPolygon(float width, float height)
    {
        float hw = width / 2f;
        return new[]
        {
            new Vector2(-hw, -height), new Vector2(hw, -height),
            new Vector2(hw, 0f), new Vector2(-hw, 0f)
        };
    }

    private static Vector2[] CirclePolygon(float radius, int points = 12)
    {
        var pts = new Vector2[points];
        for (int i = 0; i < points; i++)
        {
            float a = Mathf.Tau * i / points;
            pts[i] = new Vector2(Mathf.Cos(a) * radius, -radius + Mathf.Sin(a) * radius);
        }
        return pts;
    }
}
