using Godot;
using System.Collections.Generic;

// Store table in the world (town view) with a payment box on top.
// This node does three things:
// 1. Draws the small side-view table in the town (world pixels, no text).
// 2. Shows the world label "E: Pay at the table" above the table when the player is near.
// 3. Owns the box coins and the HUD panel layout. The panel is a top-down isometric view
//    of the table (drawn by Purse.cs), and the coins in the box move with simple physics:
//    they slide with friction, bounce off the box walls, hop, and flip until they rest.
public partial class StoreTable : Node2D
{
    [Signal] public delegate void PaidEventHandler(bool ok);

    [Export] public int Price { get; set; } = 12;
    [Export] public float InteractRange { get; set; } = 28f; // world px from the table feet

    // HUD panel (screen px).
    private const float PanelW = 372f;
    private const float PanelH = 400f;

    // Top-down isometric mapping for the panel: a point (fx, fy) on the table floor maps to
    // screen = TableOrigin + (fx - fy * SkewX, fx * SkewY + fy * Depth).
    public const float SkewX = 0.42f; // floor y leans left on screen
    public const float SkewY = 0.16f; // floor x dips down on screen
    public const float Depth = 0.62f; // floor y depth on screen
    public const float TableW = 290f; // table floor size, floor px
    public const float TableH = 140f;
    public const float BoxX = 70f; // box floor corner on the table floor
    public const float BoxY = 18f;
    public const float BoxW = 150f; // box floor size, floor px
    public const float BoxH = 104f;
    public const float CoinR = 13f; // box coin radius, floor px
    public const float IsoFlat = 0.62f; // how flat a coin looks in this view (minor / major axis)
    public const float WallH = 12f; // screen px the box walls rise
    public const float TableThick = 12f; // screen px table top thickness
    public const float LegH = 30f; // screen px table legs
    public static readonly float IsoAngle = Mathf.Atan(SkewY); // screen tilt of the floor x axis

    // Coin physics. Floor px for sliding, screen px for the hop.
    private const float SlideDecel = 560f; // floor px/s² sliding friction
    private const float WallRest = 0.55f; // speed kept after a box wall bounce
    private const float CoinRest = 0.45f; // speed kept in a coin-coin hit
    private const float Grav = 900f; // screen px/s² pull on the hop
    private const float HopRest = 0.45f; // hop speed kept on each landing
    private const float HopMin = 55f; // slowest landing that still hops again
    private const float RestSpeed = 10f; // floor px/s: slower than this, the coin is calm
    private const float FlipDamp = 5f; // flip slow-down on the floor
    private const float MaxThrow = 680f; // floor px/s fastest throw

    // World shapes in world px, relative to the table feet (0, 0). Negative y is up.
    private static readonly Rect2 TableTop = new Rect2(-16f, -13f, 32f, 3f);
    private static readonly Rect2 LegLeft = new Rect2(-14f, -10f, 2f, 10f);
    private static readonly Rect2 LegRight = new Rect2(12f, -10f, 2f, 10f);
    private static readonly Rect2 BoxWorld = new Rect2(-2f, -26f, 16f, 13f);
    private static readonly Vector2 BoxTopCenterWorld = new Vector2(6f, -26f); // top middle of the world box

    public sealed class BoxCoin
    {
        public int Value;
        public Vector2 Floor; // position on the box floor, floor px (0, 0 = box back corner)
        public Vector2 Vel; // floor px/s
        public float Z; // hop height above the floor, screen px
        public float VelZ; // hop speed, screen px/s
        public float Flip; // flip angle, radians (0 = flat)
        public float FlipSpeed; // radians/s
        public bool Resting;
    }

    private static readonly float Det = Depth + SkewX * SkewY;

    private readonly List<BoxCoin> boxCoins = new();
    private bool paid;
    private Vector2 screenSize;
    private CharacterBody2D player;

    public IReadOnlyList<BoxCoin> BoxCoins => boxCoins;
    public bool BoxMoving { get; private set; }
    public bool PlayerNear { get; private set; }
    public bool IsPaid => paid;

    // Screen rectangles of the HUD panel and the world corner (0, 0) of the table floor.
    public Rect2 PanelRect { get; private set; }
    public Vector2 TableOrigin { get; private set; }

    public int InBoxTotal
    {
        get
        {
            int total = 0;
            foreach (BoxCoin c in boxCoins) total += c.Value;
            return total;
        }
    }

    // Area where a coin center may be: inside the box walls, one coin radius from each wall.
    public static Rect2 CoinBounds => new Rect2(CoinR + 1f, CoinR + 1f, BoxW - 2f * CoinR - 2f, BoxH - 2f * CoinR - 2f);

    public override void _Ready()
    {
        player = GetNodeOrNull<CharacterBody2D>("../../TestPlayer");
        QueueRedraw();
    }

    // Screen point at the top middle of the world box: the HUD draws the interaction label here.
    // CanvasLayer.GetCanvasTransform() is applied by hand: with an identity parent canvas transform,
    // global-with-canvas ignores the camera, so the label would stay on screen while the camera pans.
    public Vector2 PromptScreenPos()
    {
        Vector2 world = GetGlobalTransform() * BoxTopCenterWorld;
        return GetViewport().CanvasTransform * world;
    }

    // The HUD purse tells the table how big the screen is, so the panel layout fits it.
    public void SetScreenSize(Vector2 size)
    {
        if (size == screenSize) return;
        screenSize = size;
        PanelRect = new Rect2(size.X - 16f - PanelW, size.Y * 0.5f - PanelH * 0.5f, PanelW, PanelH);
        TableOrigin = new Vector2(PanelRect.Position.X + 12f + TableH * SkewX, PanelRect.Position.Y + 92f);
        QueueRedraw();
    }

    // Table floor point -> panel screen point.
    public Vector2 PlaneToScreen(float fx, float fy)
    {
        return TableOrigin + new Vector2(fx - fy * SkewX, fx * SkewY + fy * Depth);
    }

    // Box floor point -> panel screen point.
    public Vector2 BoxToScreen(Vector2 floor)
    {
        return PlaneToScreen(BoxX + floor.X, BoxY + floor.Y);
    }

    // Panel screen point -> box floor point. False when the point is outside the box opening.
    public bool ScreenToBoxFloor(Vector2 screen, out Vector2 floor)
    {
        Vector2 d = screen - TableOrigin;
        float fx = (d.X * Depth + d.Y * SkewX) / Det;
        float fy = (d.Y - d.X * SkewY) / Det;
        floor = new Vector2(fx - BoxX, fy - BoxY);
        return floor.X >= 0f && floor.X <= BoxW && floor.Y >= 0f && floor.Y <= BoxH;
    }

    // Screen direction -> box floor direction (for throw velocity).
    public Vector2 ScreenDeltaToBoxDelta(Vector2 delta)
    {
        return new Vector2((delta.X * Depth + delta.Y * SkewX) / Det, (delta.Y - delta.X * SkewY) / Det);
    }

    public override void _PhysicsProcess(double delta)
    {
        PlayerNear = player != null && Mathf.Abs(player.GlobalPosition.X - GlobalPosition.X) <= InteractRange;

        if (BoxMoving) StepCoins((float)delta);
    }

    public void ResetTable()
    {
        boxCoins.Clear();
        paid = false;
        BoxMoving = false;
        QueueRedraw();
    }

    // Put a coin into the box at a floor point with a throw velocity (floor px/s).
    // Slow drop: it lands with a tiny hop. Fast throw: it slides, bounces off the walls and flips.
    public void AddCoin(int value, Vector2 floor, Vector2 floorVel)
    {
        float speed = Mathf.Min(floorVel.Length(), MaxThrow);
        if (speed > 0.01f) floorVel = floorVel.Normalized() * speed;

        BoxCoin c = new BoxCoin
        {
            Value = value,
            Floor = ClampInside(floor),
            Vel = floorVel * 0.85f,
            Z = 2f,
            VelZ = 60f + speed * 0.26f,
            Flip = (float)GD.RandRange(0.0, Mathf.Tau),
            FlipSpeed = (GD.Randf() < 0.5f ? -1f : 1f) * Mathf.Min(0.6f + speed * 0.024f, 16f)
        };
        boxCoins.Add(c);
        BoxMoving = true;

        if (!paid && InBoxTotal == Price)
        {
            paid = true;
            EmitSignal(SignalName.Paid, true);
        }
        QueueRedraw();
    }

    // Remove the top box coin under a screen point and return it (null if none or if paid).
    public BoxCoin TakeCoinAtScreen(Vector2 screenPos)
    {
        if (paid) return null;
        for (int i = boxCoins.Count - 1; i >= 0; i--)
        {
            BoxCoin c = boxCoins[i];
            Vector2 drawn = BoxToScreen(c.Floor) - new Vector2(0f, c.Z);
            if (drawn.DistanceTo(screenPos) <= CoinR + 10f)
            {
                boxCoins.RemoveAt(i);
                QueueRedraw();
                return c;
            }
        }
        return null;
    }

    private static Vector2 ClampInside(Vector2 floor)
    {
        Rect2 b = CoinBounds;
        return new Vector2(Mathf.Clamp(floor.X, b.Position.X, b.End.X), Mathf.Clamp(floor.Y, b.Position.Y, b.End.Y));
    }

    // One physics step for all box coins.
    private void StepCoins(float dt)
    {
        Rect2 inner = CoinBounds;

        foreach (BoxCoin c in boxCoins)
        {
            if (c.Resting) continue;

            // Hop above the floor.
            if (c.Z > 0f || c.VelZ > 0f)
            {
                c.VelZ -= Grav * dt;
                c.Z += c.VelZ * dt;
                if (c.Z <= 0f)
                {
                    c.Z = 0f;
                    if (c.VelZ < -HopMin)
                    {
                        c.VelZ = -c.VelZ * HopRest;
                        c.FlipSpeed *= 0.75f;
                    }
                    else
                    {
                        c.VelZ = 0f;
                    }
                }
            }

            // Slide on the box floor with friction.
            float speed = c.Vel.Length();
            if (speed > 0f)
            {
                float next = Mathf.Max(0f, speed - SlideDecel * dt);
                c.Vel *= speed > 0.0001f ? next / speed : 0f;
                c.Floor += c.Vel * dt;
            }

            // Box walls: bounce back and lose some speed.
            if (c.Floor.X < inner.Position.X) { c.Floor.X = inner.Position.X; c.Vel.X = -c.Vel.X * WallRest; }
            else if (c.Floor.X > inner.End.X) { c.Floor.X = inner.End.X; c.Vel.X = -c.Vel.X * WallRest; }
            if (c.Floor.Y < inner.Position.Y) { c.Floor.Y = inner.Position.Y; c.Vel.Y = -c.Vel.Y * WallRest; }
            else if (c.Floor.Y > inner.End.Y) { c.Floor.Y = inner.End.Y; c.Vel.Y = -c.Vel.Y * WallRest; }

            // Flip in the air and while sliding fast; slow the flip down when nearly still.
            if (c.FlipSpeed != 0f)
            {
                c.Flip += c.FlipSpeed * dt;
                if (c.Z <= 0f && c.Vel.Length() < 60f)
                {
                    c.FlipSpeed *= Mathf.Exp(-FlipDamp * dt);
                }
            }
        }

        bool crowded = ResolveCoins();

        // Coins that stopped: ease the flip flat and go to rest.
        bool stillMoving = crowded;
        foreach (BoxCoin c in boxCoins)
        {
            if (c.Resting) continue;
            bool calm = c.Z <= 0f && c.VelZ == 0f && c.Vel.Length() < RestSpeed;
            if (calm)
            {
                float target = Mathf.Round(c.Flip / Mathf.Tau) * Mathf.Tau;
                c.Flip = Mathf.Lerp(c.Flip, target, 1f - Mathf.Exp(-16f * dt));
                c.Vel = Vector2.Zero;
                c.FlipSpeed *= Mathf.Exp(-16f * dt);
                if (Mathf.Abs(c.Flip - target) < 0.04f)
                {
                    c.Flip = 0f;
                    c.FlipSpeed = 0f;
                    c.Resting = true;
                    continue;
                }
            }
            stillMoving = true;
        }
        BoxMoving = stillMoving;
    }

    // Coin-coin hits: push overlapping coins apart and share the speed along the hit line.
    // Returns true when any pair overlapped this step.
    private bool ResolveCoins()
    {
        bool crowded = false;
        float minDist = CoinR * 2f;
        for (int i = 0; i < boxCoins.Count; i++)
        {
            for (int j = i + 1; j < boxCoins.Count; j++)
            {
                BoxCoin a = boxCoins[i];
                BoxCoin b = boxCoins[j];
                Vector2 d = b.Floor - a.Floor;
                float dist = d.Length();
                if (dist >= minDist) continue;

                crowded = true;
                Vector2 n = dist > 0.001f ? d / dist : new Vector2(1f, 0f);
                float overlap = minDist - dist;
                a.Floor = ClampInside(a.Floor - n * (overlap * 0.5f));
                b.Floor = ClampInside(b.Floor + n * (overlap * 0.5f));

                float rel = (b.Vel - a.Vel).Dot(n);
                if (rel < 0f)
                {
                    float imp = -(1f + CoinRest) * rel * 0.5f;
                    a.Vel -= n * imp;
                    b.Vel += n * imp;
                }
                a.Resting = false;
                b.Resting = false;
            }
        }
        return crowded;
    }

    public override void _Draw()
    {
        Color woodDark = new Color(0.30f, 0.19f, 0.10f);
        Color wood = new Color(0.45f, 0.30f, 0.16f);
        Color woodTop = new Color(0.58f, 0.40f, 0.22f);

        // Small table in the town: two legs, dark board, light top edge.
        DrawRect(LegLeft, woodDark);
        DrawRect(LegRight, woodDark);
        DrawRect(TableTop, wood);
        DrawRect(new Rect2(TableTop.Position.X, TableTop.Position.Y, TableTop.Size.X, 1f), woodTop);

        // Box standing on the table: frame, darker inside. Green frame when paid.
        if (paid) DrawRect(BoxWorld, new Color(0.32f, 0.42f, 0.20f));
        else DrawRect(BoxWorld, new Color(0.33f, 0.21f, 0.11f));
        DrawRect(BoxWorld.Grow(-0.6f), new Color(0.22f, 0.14f, 0.07f));
    }
}
