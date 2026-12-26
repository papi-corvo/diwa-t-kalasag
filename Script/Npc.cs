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

    private AnimatedSprite2D sprite;
    private Polygon2D carry;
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

        // Crop box held in the right hand of the sprite.
        carry.Polygon = new[]
        {
            new Vector2(4f, -12f), new Vector2(9f, -12f), new Vector2(9f, -7f), new Vector2(4f, -7f)
        };
        carry.Color = new Color(0.96f, 0.85f, 0.30f);
        SetCarry(false);
        ApplyRoleVisual();
        UpdateSprite();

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
        carrying = false;
        SetCarry(false);
        ApplyRoleVisual();
    }

    public void BecomeIdle()
    {
        Role = NpcRole.Kababayan;
        target = null;
        patrolWait = 0f;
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

        UpdateSprite();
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
    }

    private void UpdateSprite()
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
        carry.Scale = new Vector2(facing < 0 ? -1f : 1f, 1f);
    }

    private void ApplyRoleVisual()
    {
        nameLabel.Text = Role.ToString();
        nameLabel.Position = new Vector2(-60f, -SpriteHeight - 15f);
        nameLabel.Size = new Vector2(120f, 14f);
    }
}
