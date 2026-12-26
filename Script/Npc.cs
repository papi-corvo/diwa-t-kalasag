using Godot;

public enum NpcRole { Kababayan, Manggagawa, Magsasaka, Tanod }

public partial class Npc : Node2D
{
    [Export] public NpcRole Role { get; set; } = NpcRole.Kababayan;

    public Structure Target => target;

    private const float WalkSpeed = 20f; // px/s for job walks
    private const float PatrolSpeed = 14f; // px/s for Kababayan pacing
    private const float NaturalSpeed = 9f; // px/s the 4-frame walk covers at SpeedScale 1 (about 8 px stride per 0.889 s cycle)
    private const float SpeedScaleMin = 0.6f; // slowest playback while the walk glides to a stop
    private const float SpeedScaleMax = 2.2f; // fastest playback at full WalkSpeed
    private const float PatrolRange = 12f; // farthest patrol point from home
    private const float PatrolStepMin = 6f; // shortest patrol leg
    private const float PatrolPauseMin = 1.2f; // seconds a Kababayan stands at each patrol end
    private const float PatrolPauseMax = 1.9f; // (one idle loop is 1.33 s, so the breath shows)
    private const float WalkDecel = 60f; // px/s²: the walk eases to a stop over the last speed² / (2 · WalkDecel) px
    private const float BuildRate = 25f; // percent per second: one blueprint takes 4 seconds
    private const float FarmWorkTime = 3f;
    private const float WorkBeatBuild = 0.24f; // seconds per hammer hit
    private const float WorkBeatFarm = 0.45f; // seconds per hoe stroke
    private const float WorkDipPart = 0.35f; // part of each beat the body dips
    private const float WorkDip = 1f; // px the body dips on each work beat
    private const float SpriteHeight = 25f;

    private TestSubjects hub;
    private Structure target;
    private Structure home;
    private float homeX;
    private float groundY;
    private float workTimer;
    private bool carrying;
    private float patrolDir = 1f;
    private float patrolGoalX;
    private float patrolWait;
    private bool walking;
    private float currentSpeed;
    private int facing = 1;
    private string currentAnim = "";
    private bool working;
    private float workClock;

    private AnimatedSprite2D sprite;
    private Polygon2D carry;
    private Node2D tool;
    private Polygon2D toolShaft;
    private Polygon2D toolHead;
    private Label nameLabel;

    public void Setup(TestSubjects owner, Structure homeStructure, float startGroundY)
    {
        hub = owner;
        home = homeStructure;
        groundY = startGroundY;
        homeX = Position.X;

        sprite = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
        carry = GetNode<Polygon2D>("Carry");
        nameLabel = GetNode<Label>("Name");

        // Role tool (hammer, hoe, spear), shaped in code like the carry box.
        tool = new Node2D { Name = "Tool" };
        toolShaft = new Polygon2D { Name = "Shaft" };
        toolHead = new Polygon2D { Name = "Head" };
        tool.AddChild(toolShaft);
        tool.AddChild(toolHead);
        AddChild(tool);

        // Crop box held in the right hand of the sprite.
        carry.Polygon = new[]
        {
            new Vector2(4f, -12f), new Vector2(9f, -12f), new Vector2(9f, -7f), new Vector2(4f, -7f)
        };
        carry.Color = new Color(0.96f, 0.85f, 0.30f);
        SetCarry(false);
        ApplyRoleVisual();
        UpdateSprite(0f);

        // Start each NPC on its own beat, so the group does not move in sync.
        patrolDir = GD.Randf() < 0.5f ? -1f : 1f;
        patrolGoalX = homeX + patrolDir * (float)GD.RandRange(PatrolStepMin, PatrolRange);
        patrolWait = (float)GD.RandRange(0.2f, 1.4f);
        sprite.SetFrameAndProgress(GD.RandRange(0, 3), 0f);
    }

    public void StartJob(NpcRole role, Structure jobTarget)
    {
        Role = role;
        target = jobTarget;
        workTimer = 0f;
        patrolWait = 0f;
        working = false;
        workClock = 0f;
        carrying = false;
        SetCarry(false);
        ApplyRoleVisual();
    }

    public void BecomeIdle()
    {
        Role = NpcRole.Kababayan;
        target = null;
        patrolWait = 0f;
        working = false;
        workClock = 0f;
        carrying = false;
        SetCarry(false);
        homeX = home != null ? home.Position.X + 30f : Position.X;
        patrolDir = Position.X >= homeX ? -1f : 1f;
        patrolGoalX = homeX + patrolDir * (float)GD.RandRange(PatrolStepMin, PatrolRange);
        patrolWait = (float)GD.RandRange(0.2f, 0.8f);
        ApplyRoleVisual();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (hub == null) return;

        float dt = (float)delta;
        Position = new Vector2(Position.X, groundY);
        walking = false;
        currentSpeed = 0f;
        working = false;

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

        UpdateSprite(dt);
    }

    private void Patrol(float dt)
    {
        if (patrolWait > 0f)
        {
            patrolWait -= dt;
            return;
        }

        if (MoveX(patrolGoalX, PatrolSpeed, dt))
        {
            // Reached the patrol end. Turn back and pick a new spot on the other side of home.
            patrolDir = -patrolDir;
            patrolGoalX = homeX + patrolDir * (float)GD.RandRange(PatrolStepMin, PatrolRange);
            patrolWait = (float)GD.RandRange(PatrolPauseMin, PatrolPauseMax);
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
        if (!MoveX(standX, WalkSpeed, dt))
        {
            return;
        }

        working = true;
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
            working = true;
            workTimer -= dt;
            if (workTimer <= 0f)
            {
                carrying = true;
                SetCarry(true);
            }
            return;
        }

        if (!MoveX(farmX, WalkSpeed, dt))
        {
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
        MoveX(postX, WalkSpeed, dt);
    }

    // Walks toward targetX and returns true when it has settled on it.
    // Near the goal the speed falls to zero (glide to a stop), so the NPC does not cut off at full speed.
    private bool MoveX(float targetX, float speed, float dt)
    {
        float from = Position.X;
        float dist = targetX - from;
        float remaining = Mathf.Abs(dist);

        if (remaining < 0.001f)
        {
            Position = new Vector2(targetX, groundY);
            return true;
        }

        float glideSpeed = Mathf.Min(speed, Mathf.Sqrt(2f * WalkDecel * remaining));
        float step = glideSpeed * dt;
        walking = true;
        currentSpeed = glideSpeed;
        facing = dist > 0f ? 1 : -1;

        if (step >= remaining)
        {
            Position = new Vector2(targetX, groundY);
            return true;
        }

        Position = new Vector2(from + Mathf.Sign(dist) * step, groundY);
        return false;
    }

    private void SetCarry(bool on)
    {
        carry.Visible = on;
        UpdateToolVisibility();
    }

    private void UpdateSprite(float dt)
    {
        string anim = walking ? "walk" : "idle";
        if (currentAnim != anim || !sprite.IsPlaying())
        {
            currentAnim = anim;
            sprite.Play(anim);
        }
        sprite.FlipH = facing < 0;
        // Match the walk playback to the real ground speed, so the feet do not slide.
        sprite.SpeedScale = walking ? Mathf.Clamp(currentSpeed / NaturalSpeed, SpeedScaleMin, SpeedScaleMax) : 1f;

        // Work beat: the body dips 1 px on each hammer hit or hoe stroke.
        float bob = 0f;
        if (working)
        {
            workClock += dt;
            float beat = Role == NpcRole.Magsasaka ? WorkBeatFarm : WorkBeatBuild;
            if (workClock % beat < beat * WorkDipPart)
            {
                bob = WorkDip;
            }
        }
        else
        {
            workClock = 0f;
        }
        sprite.Position = new Vector2(0f, bob);

        // Old frames 2 and 4 (index 1 and 3) of both animations dip the body, so the
        // carried crop and the tool ride 1 px lower there and stay in the hand.
        float ride = bob + (sprite.Frame % 2 == 1 ? 1f : 0f);
        float flip = facing < 0 ? -1f : 1f;
        carry.Position = new Vector2(0f, ride);
        carry.Scale = new Vector2(flip, 1f);
        tool.Position = new Vector2(0f, ride);
        tool.Scale = new Vector2(flip, 1f);
    }

    private void ApplyRoleVisual()
    {
        nameLabel.Text = Role.ToString();
        nameLabel.Position = new Vector2(-60f, -SpriteHeight - 15f);
        nameLabel.Size = new Vector2(120f, 14f);
        SetTool(Role);
        UpdateToolVisibility();
    }

    private static Vector2[] Rect(float x, float y, float w, float h)
    {
        return new[]
        {
            new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h)
        };
    }

    // Role tool in the right hand (x 5..6 px from the feet, y negative is up).
    private void SetTool(NpcRole role)
    {
        Color wood = new Color(0.45f, 0.30f, 0.16f);
        Color steel = new Color(0.62f, 0.64f, 0.68f);
        switch (role)
        {
            case NpcRole.Manggagawa: // hammer
                toolShaft.Polygon = Rect(5f, -16f, 1f, 9f);
                toolShaft.Color = wood;
                toolHead.Polygon = Rect(2f, -19f, 7f, 3f);
                toolHead.Color = steel;
                break;
            case NpcRole.Magsasaka: // hoe
                toolShaft.Polygon = Rect(5f, -19f, 1f, 16f);
                toolShaft.Color = wood;
                toolHead.Polygon = Rect(6f, -6f, 4f, 3f);
                toolHead.Color = steel;
                break;
            case NpcRole.Tanod: // spear
                toolShaft.Polygon = Rect(5f, -26f, 1f, 23f);
                toolShaft.Color = wood;
                toolHead.Polygon = new[]
                {
                    new Vector2(4f, -26f), new Vector2(7f, -26f), new Vector2(7f, -30f),
                    new Vector2(5.5f, -33f), new Vector2(4f, -30f)
                };
                toolHead.Color = steel;
                break;
            default:
                toolShaft.Polygon = new Vector2[0];
                toolHead.Polygon = new Vector2[0];
                break;
        }
    }

    private void UpdateToolVisibility()
    {
        bool hasTool = Role == NpcRole.Manggagawa || Role == NpcRole.Magsasaka || Role == NpcRole.Tanod;
        bool busyHands = Role == NpcRole.Magsasaka && carrying; // the hoe is put away while the crop is carried
        tool.Visible = hasTool && !busyHands;
    }
}
