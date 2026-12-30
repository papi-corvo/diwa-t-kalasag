using Godot;
using System.Collections.Generic;

// Coins dropped from the purse into the world (Script/Purse.cs).
// - River: the coin skips a few times on the water in the direction of the throw (right,
//   left, down-left, down, down-right), then sinks and is gone. A straight drop (no throw
//   speed) does not skip: the coin goes straight down and sinks where it hit the water.
// - Ground: the coin rests on the ground line. When the pouch is full, the coin bounces
//   on the ground and hops into the river (first water row under it); there it is a river
//   coin: it skips in the throw direction, or sinks straight down without one.
// - Full pouch (21 coins): a new coin added with R pops out of the player's body in a curve
//   (left, right or a bit center), lands on the ground, bounces there and hops into the river
//   (straight sink).
// Water: every hit of a river coin throws up small foam droplets, and the river shader
// (Script/Ilog.cs) draws the splash ring on the water at the coin's depth. The last hit (the
// sink) also raises a little foam spout that rises and falls back inside the ring, near the coin. This node does
// not draw rings or wave lines itself any more, so there are no double rings.
// This node draws in world pixels. The river has z_index 3, so anything below its top edge
// is hidden by the water (the sinking coin).
public partial class WorldCoins : Node2D
{
    [Export] public NodePath RiverPath { get; set; } = new NodePath("../../Ilog");

    public const float CoinRadius = 4f; // world px
    private const float GroundY = 64f; // world px, the walking line (same as structures)
    private const float GroundCenterY = GroundY - CoinRadius; // coin center when resting on the ground
    private const float PickupRange = 22f; // world px from the player's x

    private const float Gravity = 420f; // world px/s²
    private const float ThrowScale = 0.08f; // mouse speed -> small nudge, so the coin rests near where it was let go
    private const float MaxDropSpeed = 30f; // world px/s
    private const float RestBounce = 0.35f; // speed kept on a ground bounce
    private const float MinBounce = 25f; // slower than this, the coin stays on the ground
    private const float GroundFriction = 320f; // world px/s² while on the ground

    private const int SkipCount = 3; // river skips before the coin sinks
    private const float SkipTime = 0.26f; // seconds per skip hop
    private const float SkipHeight = 9f; // world px at the first skip (each next skip is lower)
    private const float SkipStep = 16f; // world px to the right per skip
    private const float SurfaceLift = 1.5f; // coin center above the waterline
    private const float SinkTime = 0.45f; // seconds to sink under the water
    private const float SinkDepth = 10f; // world px
    private const float DepthStep = 6f; // world px: a coin's depth is snapped to this step
    private const float ThrowDirMin = 12f; // raw mouse release speed (world px/s) under this = straight drop (no skips)

    private const float BounceDepth = DepthStep * 2f; // world px below the far bank where a ground bounce enters the water
    private const float BounceTime = 0.42f; // seconds the ground bounce hop to the water takes
    private const float BounceHeight = 24f; // world px of the hop arc above the straight line to the water

    private const float PopUp = 110f; // world px/s upward speed of a full-pouch coin popping out of the player
    private const float PopSide = 22f; // world px/s sideways speed of that pop (left or right)

    private const float DropGravity = 260f; // world px/s² for splash droplets
    private const float DropTime = 0.5f; // seconds a splash droplet lives
    private const float SpoutTime = 0.30f; // seconds the sink spout lives (rises, then falls back)
    private const float SpoutHeight = 8f; // world px at the top of the sink spout

    // Pixel coin sprite sheet: 4 rows (1, 5, 10, 25) x 8 spin frames, 12x12 px cells.
    private const string CoinSheetPath = "res://Assets/From_Aseprite/coins-spin.png";
    private const int SpinCell = 12; // source cell size, px (the coin art inside it is 8 x 9 px)
    private const float CoinSize = 8f; // drawn world px of a cell (scaled-down coin sprite for ground and river coins)
    private const int SpinFrames = 8;
    private const float SpinSpeed = 16f; // rad/s while the coin falls and bounces

    private enum CoinState { Ground, Bounce, Skip, Sink }

    // A small foam droplet thrown up by a hit on the water.
    private sealed class SplashDrop
    {
        public Vector2 Pos;
        public Vector2 Vel;
        public float Life;
        public float FloorY; // water level where the droplet falls back in
    }

    // A little water spout: a short foam column that rises from the water where the coin
    // sinks (near the coin, inside the splash ring), then falls back.
    private sealed class SplashSpout
    {
        public float X; // world x of the spout centre
        public float Y; // water level where the column starts (world y)
        public float Life; // seconds
    }

    private sealed class DroppedCoin
    {
        public int Value;
        public CoinState State;
        public Vector2 Pos; // center, world px
        public Vector2 Vel; // world px/s
        public float Flip;
        public float FlipSpeed;
        public bool Resting;

        // Ground bounce to the water (full pouch only).
        public bool ToWater; // bounces off the ground and hops into the river
        public Vector2 ThrowVel; // raw mouse release velocity, for the river skips after the hop

        // River skip and sink.
        public Vector2 SkipDir; // unit vector on the water: x = left/right, y = toward the near bank (down)
        public float SurfaceY; // water row the coin is in (world y)
        public float Timer;
        public int SkipsLeft;
        public Vector2 From;
        public float SkipHeight;
    }

    private readonly List<DroppedCoin> coins = new();
    private readonly List<SplashDrop> drops = new();
    private readonly List<SplashSpout> spouts = new();
    private Polygon2D river;
    private Ilog riverIlog;
    private float riverTop; // world y of the river's top edge (far bank)
    private float riverBottom; // world y of the river's bottom edge (near bank)
    private float riverLeft; // world x of the river's left end
    private float riverRight; // world x of the river's right end
    private Node2D riverFx;
    private Texture2D coinSheet;

    public override void _Ready()
    {
        river = GetNodeOrNull<Polygon2D>(RiverPath);
        riverIlog = river as Ilog;
        riverTop = float.MaxValue;
        riverBottom = float.MinValue;
        riverLeft = float.MaxValue;
        riverRight = float.MinValue;
        if (river != null && river.Polygon != null)
        {
            Transform2D xf = river.GlobalTransform;
            foreach (Vector2 p in river.Polygon)
            {
                Vector2 w = xf * p;
                riverTop = Mathf.Min(riverTop, w.Y);
                riverBottom = Mathf.Max(riverBottom, w.Y);
                riverLeft = Mathf.Min(riverLeft, w.X);
                riverRight = Mathf.Max(riverRight, w.X);
            }
        }
        else
        {
            riverTop = 0f;
            riverBottom = 0f;
            riverLeft = 0f;
            riverRight = 0f;
        }

        coinSheet = GD.Load<Texture2D>(CoinSheetPath);
        TextureFilter = TextureFilterEnum.Nearest;

        // River coins and foam droplets draw above the dirt, river and grass tiles (z_index 4),
        // so the skips show; the sinking coin fades out as it goes under.
        riverFx = new Node2D { Name = "RiverFx", ZIndex = 4, TextureFilter = TextureFilterEnum.Nearest };
        AddChild(riverFx);
        riverFx.Draw += DrawRiverFx;
    }

    private void Redraw()
    {
        QueueRedraw();
        riverFx?.QueueRedraw();
    }

    // Drop a coin from the purse at a world point with a world velocity.
    // fullPouch: the pouch is full (at least its starting 9 coins; a held coin from the pouch
    // still counts as inside): a coin dropped on the ground then bounces there and hops into the river.
    public void Drop(int value, Vector2 worldPos, Vector2 worldVel, bool fullPouch = false)
    {
        Vector2 rawVel = worldVel; // mouse release velocity, before the ground nudge scale
        float speed = Mathf.Min(worldVel.Length() * ThrowScale, MaxDropSpeed);
        worldVel = speed > 0.01f ? worldVel.Normalized() * speed : Vector2.Zero;

        if (InRiver(worldPos, out float surfaceY))
        {
            // The river takes the coin at its own depth (surfaceY is the water row under
            // the mouse). A throw makes it skip on the water in the throw direction, then
            // sink out of sight. Without a throw direction the coin does not skip: it goes
            // straight down and sinks where it hit the water (ring and spout at that spot).
            Vector2 start = new Vector2(worldPos.X, surfaceY - SurfaceLift);
            if (TrySkipDirection(rawVel, out Vector2 skipDir))
            {
                coins.Add(new DroppedCoin
                {
                    Value = value,
                    State = CoinState.Skip,
                    Pos = start,
                    From = start,
                    SkipDir = skipDir,
                    SurfaceY = surfaceY,
                    SkipsLeft = SkipCount,
                    SkipHeight = SkipHeight,
                    Flip = (float)GD.RandRange(0.0, Mathf.Tau),
                    FlipSpeed = (GD.Randf() < 0.5f ? -1f : 1f) * SpinSpeed * 0.75f
                });
                Splash(worldPos.X, surfaceY, 45f);
            }
            else
            {
                coins.Add(new DroppedCoin
                {
                    Value = value,
                    State = CoinState.Sink,
                    Pos = start,
                    SurfaceY = surfaceY,
                    Flip = (float)GD.RandRange(0.0, Mathf.Tau),
                    FlipSpeed = (GD.Randf() < 0.5f ? -1f : 1f) * SpinSpeed * 0.75f
                });
                Splash(worldPos.X, surfaceY, 90f, true);
            }
            Redraw();
            return;
        }

        // Ground: the coin appears under the mouse (never starting below the ground) and falls.
        float spawnY = Mathf.Min(worldPos.Y, GroundCenterY - 2f);
        bool moving = worldVel.Length() > 20f || spawnY < GroundCenterY - 2f;
        coins.Add(new DroppedCoin
        {
            Value = value,
            State = CoinState.Ground,
            Pos = new Vector2(worldPos.X, spawnY),
            Vel = worldVel,
            ToWater = fullPouch,
            ThrowVel = rawVel,
            Flip = moving ? (float)GD.RandRange(0.0, Mathf.Tau) : 0f,
            FlipSpeed = moving ? (GD.Randf() < 0.5f ? -1f : 1f) * SpinSpeed : 0f
        });
        Redraw();
    }

    // A new coin added while the pouch is full: it pops out of the player's body (bodyWorld) in
    // a curve (up, then down), to the left, to the right, or a bit toward the center, at random.
    // It lands on the ground line, bounces there and hops into the river (straight sink: ring
    // and spout at the entry).
    public void PopFromPlayer(int value, Vector2 bodyWorld)
    {
        int side = GD.RandRange(-1, 1); // -1 left, 0 center, 1 right
        float dx = side == 0 ? (float)GD.RandRange(-0.25, 0.25) : side;
        coins.Add(new DroppedCoin
        {
            Value = value,
            State = CoinState.Ground,
            Pos = bodyWorld,
            Vel = new Vector2(dx * PopSide, -PopUp),
            ToWater = true,
            ThrowVel = Vector2.Zero,
            Flip = (float)GD.RandRange(0.0, Mathf.Tau),
            FlipSpeed = (GD.Randf() < 0.5f ? -1f : 1f) * SpinSpeed
        });
        Redraw();
    }

    public bool HasPickupNear(float playerX)
    {
        return NearestGroundCoin(playerX) != null;
    }

    // Walk-by pickup: the nearest ground coin in front of the player, within reach. playerDir is
    // the walking direction (positive = right, negative = left). A coin at the feet stays.
    public bool TryWalkOver(float playerX, float playerDir, out int value)
    {
        value = 0;
        if (Mathf.Abs(playerDir) < 0.01f) return false;
        float dir = Mathf.Sign(playerDir);

        DroppedCoin best = null;
        float bestAhead = PickupRange;
        foreach (DroppedCoin c in coins)
        {
            if (c.State != CoinState.Ground) continue;
            float ahead = (c.Pos.X - playerX) * dir;
            if (ahead <= 0.5f || ahead > bestAhead) continue;
            bestAhead = ahead;
            best = c;
        }
        if (best == null) return false;

        value = best.Value;
        coins.Remove(best);
        Redraw();
        return true;
    }

    // Remove all dropped coins and clear the foam droplets (purse reset).
    public void ClearAll()
    {
        coins.Clear();
        drops.Clear();
        spouts.Clear();
        Redraw();
    }

    private DroppedCoin NearestGroundCoin(float playerX)
    {
        DroppedCoin best = null;
        float bestDx = PickupRange;
        foreach (DroppedCoin c in coins)
        {
            if (c.State != CoinState.Ground) continue;
            float dx = Mathf.Abs(c.Pos.X - playerX);
            if (dx <= bestDx)
            {
                bestDx = dx;
                best = c;
            }
        }
        return best;
    }

    // True when the world point is over the drawn river.
    // surfaceY is the water row under the point (snapped to the depth steps).
    private bool InRiver(Vector2 worldPoint, out float surfaceY)
    {
        surfaceY = 0f;
        if (river == null || river.Polygon == null || river.Polygon.Length < 3) return false;

        Transform2D xf = river.GlobalTransform;
        Vector2[] points = new Vector2[river.Polygon.Length];
        float top = float.MaxValue;
        float bottom = float.MinValue;
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = xf * river.Polygon[i];
            if (points[i].Y < top) top = points[i].Y;
            if (points[i].Y > bottom) bottom = points[i].Y;
        }

        if (!Geometry2D.IsPointInPolygon(worldPoint, points)) return false;
        float row = Mathf.Round((worldPoint.Y - top) / DepthStep) * DepthStep + top;
        surfaceY = Mathf.Clamp(row, top, bottom);
        return true;
    }

    // A coin hits the water at a world x and depth. speed: how hard the coin hits (world px/s).
    // The hit throws up foam droplets and starts a splash ring in the river shader at the
    // coin's depth below the far bank (Script/Ilog.cs). spout: also raise the little water
    // spout (the hit where the coin sinks).
    private void Splash(float worldX, float waterY, float speed, bool spout = false)
    {
        float level = waterY - SurfaceLift;
        if (spout)
            spouts.Add(new SplashSpout { X = worldX, Y = level });
        int count = Mathf.Clamp(Mathf.RoundToInt(speed / 9f), 4, 10);
        for (int i = 0; i < count; i++)
        {
            float angle = (float)GD.RandRange(-Mathf.Pi * 0.82f, -Mathf.Pi * 0.18f); // up, left and right
            float sp = (float)GD.RandRange(22f, 52f) * (0.55f + speed / 130f);
            drops.Add(new SplashDrop
            {
                Pos = new Vector2(worldX, level),
                Vel = new Vector2(Mathf.Cos(angle) * sp, Mathf.Sin(angle) * sp),
                FloorY = level
            });
        }

        // The river's own shader draws the splash ring at the coin's depth below the far bank.
        if (riverIlog != null)
            riverIlog.Splash(worldX, waterY - riverTop);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool changed = false;

        for (int i = coins.Count - 1; i >= 0; i--)
        {
            DroppedCoin c = coins[i];
            switch (c.State)
            {
                case CoinState.Ground:
                    if (StepGround(c, dt)) changed = true;
                    break;
                case CoinState.Bounce:
                    StepBounce(c, dt);
                    changed = true;
                    break;
                case CoinState.Skip:
                    StepSkip(c, dt);
                    changed = true;
                    break;
                case CoinState.Sink:
                    c.Timer += dt;
                    float p = Mathf.Clamp(c.Timer / SinkTime, 0f, 1f);
                    c.Pos = new Vector2(c.Pos.X, c.SurfaceY - SurfaceLift + SinkDepth * p);
                    c.Flip += c.FlipSpeed * dt;
                    changed = true;
                    if (p >= 1f) coins.RemoveAt(i);
                    break;
            }
        }

        for (int i = drops.Count - 1; i >= 0; i--)
        {
            SplashDrop dp = drops[i];
            dp.Life += dt;
            dp.Vel.Y += DropGravity * dt;
            dp.Pos += dp.Vel * dt;
            if (dp.Life >= DropTime || dp.Pos.Y > dp.FloorY + 1f) drops.RemoveAt(i);
            changed = true;
        }

        for (int i = spouts.Count - 1; i >= 0; i--)
        {
            spouts[i].Life += dt;
            if (spouts[i].Life >= SpoutTime) spouts.RemoveAt(i);
            changed = true;
        }

        if (changed) Redraw();
    }

    // Ground coin: falls, bounces, slides and stops. Returns false when it already rests.
    private static bool StepGround(DroppedCoin c, float dt)
    {
        if (c.Resting) return false;

        c.Vel.Y += Gravity * dt;
        c.Pos += c.Vel * dt;
        c.Flip += c.FlipSpeed * dt;

        if (c.Pos.Y >= GroundCenterY)
        {
            c.Pos.Y = GroundCenterY;
            if (c.ToWater)
            {
                // Pouch full: bounce off the ground and hop over the bank into the river.
                c.ToWater = false;
                c.State = CoinState.Bounce;
                c.From = c.Pos;
                c.Timer = 0f;
                c.FlipSpeed = (GD.Randf() < 0.5f ? -1f : 1f) * SpinSpeed * 0.75f;
                return true;
            }
            if (c.Vel.Y > MinBounce)
            {
                c.Vel.Y = -c.Vel.Y * RestBounce;
            }
            else
            {
                c.Vel.Y = 0f;
                c.Vel.X = Mathf.MoveToward(c.Vel.X, 0f, GroundFriction * dt);
                c.FlipSpeed = Mathf.MoveToward(c.FlipSpeed, 0f, 30f * dt); // slow spin before it rests
            }
        }

        if (c.Pos.Y >= GroundCenterY && c.Vel.Y == 0f && c.Vel.X == 0f)
        {
            c.Flip = 0f;
            c.FlipSpeed = 0f;
            c.Resting = true;
        }
        return true;
    }

    // Ground bounce (full pouch only): the coin bounces off the ground, hops over the bank
    // and drops into the river at the first full water rows under it. Then it is a river
    // coin: it skips in the throw direction, or sinks straight down without one.
    private void StepBounce(DroppedCoin c, float dt)
    {
        c.Timer += dt;
        float p = Mathf.Clamp(c.Timer / BounceTime, 0f, 1f);
        float minX = riverLeft + CoinRadius;
        float maxX = Mathf.Max(minX, riverRight - CoinRadius);
        float tx = Mathf.Clamp(c.From.X, minX, maxX);
        float waterY = riverTop + BounceDepth;
        float ty = waterY - SurfaceLift;
        c.Pos = new Vector2(tx, Mathf.Lerp(c.From.Y, ty, p) - BounceHeight * Mathf.Sin(Mathf.Pi * p));
        c.Flip += c.FlipSpeed * dt;

        if (p < 1f) return;

        Vector2 landing = new Vector2(tx, ty);
        if (TrySkipDirection(c.ThrowVel, out Vector2 skipDir))
        {
            c.State = CoinState.Skip;
            c.Pos = landing;
            c.From = landing;
            c.SkipDir = skipDir;
            c.SurfaceY = waterY;
            c.SkipsLeft = SkipCount;
            c.SkipHeight = SkipHeight;
            c.Timer = 0f;
            Splash(tx, waterY, 45f);
        }
        else
        {
            c.State = CoinState.Sink;
            c.Pos = landing;
            c.SurfaceY = waterY;
            c.Timer = 0f;
            Splash(tx, waterY, 90f, true);
        }
    }

    // Skip direction on the water from the mouse speed at release (raw world px/s, see
    // Purse). Right (+x) skips right. A throw to the left skips left, and the downward part
    // sends the skips toward the near bank (down the screen): down-left, down, down-right.
    // An upward part never pulls the coin back toward the far bank. A straight drop
    // (release speed under ThrowDirMin, or no horizontal / downward part) has no skip
    // direction: returns false and the coin sinks straight down.
    private static bool TrySkipDirection(Vector2 throwVel, out Vector2 dir)
    {
        Vector2 d = new Vector2(throwVel.X, Mathf.Max(throwVel.Y, 0f));
        dir = Vector2.Zero;
        if (d.Length() < ThrowDirMin) return false;
        dir = d.Normalized();
        return true;
    }

    // Keep a skip point on the water inside the river shape (between the banks and inside
    // the left and right ends). The point is the coin centre at the water row.
    private Vector2 ClampToRiver(Vector2 waterPoint)
    {
        float minY = riverTop - SurfaceLift;
        float maxY = Mathf.Max(minY, riverBottom - SurfaceLift);
        float minX = riverLeft + CoinRadius;
        float maxX = Mathf.Max(minX, riverRight - CoinRadius);
        return new Vector2(Mathf.Clamp(waterPoint.X, minX, maxX), Mathf.Clamp(waterPoint.Y, minY, maxY));
    }

    // River coin: short hops on the water in its skip direction, each one lower, then it
    // sinks. A downward throw moves the coin to a deeper water row.
    private void StepSkip(DroppedCoin c, float dt)
    {
        c.Timer += dt;
        float p = Mathf.Clamp(c.Timer / SkipTime, 0f, 1f);
        Vector2 flat = ClampToRiver(c.From + c.SkipDir * (SkipStep * p));
        float lift = c.SkipHeight * Mathf.Sin(Mathf.Pi * p);
        c.Pos = new Vector2(flat.X, flat.Y - lift);
        c.Flip += c.FlipSpeed * dt;

        if (p < 1f) return;

        Vector2 landing = flat;
        float waterY = landing.Y + SurfaceLift; // water row of this landing
        // A hit on the last skip is the sink: it pushes the water harder and raises the spout.
        Splash(landing.X, waterY, c.SkipsLeft > 1 ? 45f : 90f, c.SkipsLeft <= 1);
        c.SkipsLeft--;
        c.SurfaceY = waterY;
        if (c.SkipsLeft > 0)
        {
            c.From = landing;
            c.Timer = 0f;
            c.SkipHeight *= 0.55f;
        }
        else
        {
            c.State = CoinState.Sink;
            c.Timer = 0f;
            c.Pos = landing;
        }
    }

    public override void _Draw()
    {
        // Ground coins draw in this layer, sorted with the world. A ground coin heading for the
        // water (full pouch drop or the coin that pops out of the player) draws its sprite on
        // riverFx instead, above the player, so it stays in sight while it falls to the ground.
        foreach (DroppedCoin c in coins)
        {
            if (c.State == CoinState.Ground) DrawGroundCoin(c);
        }
    }

    // River coins and foam droplets, drawn on riverFx above the water tiles.
    // The splash rings are drawn by the river shader (Shaders/ilog_water.gdshader).
    private void DrawRiverFx()
    {
        // Splash droplets: small foam pixels that pop up, fall back and fade.
        foreach (SplashDrop dp in drops)
        {
            float p = Mathf.Clamp(dp.Life / DropTime, 0f, 1f);
            Color col = new Color(0.88f, 0.98f, 0.99f, 1f - p * p);
            riverFx.DrawRect(new Rect2(Mathf.Floor(dp.Pos.X), Mathf.Floor(dp.Pos.Y), 1f, 1f), col);
        }

        // Sink spout: a small foam column that rises where the coin sinks, then falls back.
        foreach (SplashSpout sp in spouts)
        {
            float p = Mathf.Clamp(sp.Life / SpoutTime, 0f, 1f);
            float h = SpoutHeight * Mathf.Sin(Mathf.Pi * p); // up, then back down
            if (h < 1f) continue;
            float bx = Mathf.Floor(sp.X) - 1f;
            float a = 1f - p * p;
            Color foam = new Color(0.90f, 0.98f, 0.99f, a);
            Color foamSide = new Color(0.74f, 0.92f, 0.97f, a);
            // Middle column: 2 px wide at the base, 1 px wide at the top.
            float mid = h * 0.5f;
            riverFx.DrawRect(new Rect2(bx, sp.Y - mid, 2f, mid), foam);
            riverFx.DrawRect(new Rect2(bx, sp.Y - h, 1f, mid), foam);
            // Short side stubs, a little lower, so the splash reads as a small fan.
            float side = h * 0.5f;
            if (side >= 1f)
            {
                riverFx.DrawRect(new Rect2(bx - 2f, sp.Y - side, 1f, side), foamSide);
                riverFx.DrawRect(new Rect2(bx + 2f, sp.Y - side, 1f, side), foamSide);
            }
        }

        foreach (DroppedCoin c in coins)
        {
            if (c.State == CoinState.Ground && !c.ToWater) continue;
            float alpha = c.State == CoinState.Sink ? 1f - Mathf.Clamp(c.Timer / SinkTime, 0f, 1f) : 1f;
            DrawCoinSprite(riverFx, c.Pos, c.Value, c.Resting ? 0f : c.Flip, alpha);
        }
    }

    private void DrawGroundCoin(DroppedCoin c)
    {
        // Shadow on the ground, smaller and fainter while the coin is in the air.
        float lift = Mathf.Clamp((GroundCenterY - c.Pos.Y) / 20f, 0f, 1f);
        float rx = CoinRadius * (1f - 0.35f * lift);
        DrawFlatEllipse(this, new Vector2(c.Pos.X, GroundY), rx, rx * 0.30f, new Color(0f, 0f, 0f, 0.30f * (1f - 0.6f * lift)));

        // Coins heading for the water draw their sprite on riverFx (DrawRiverFx).
        if (!c.ToWater) DrawCoinSprite(this, c.Pos, c.Value, c.Resting ? 0f : c.Flip, 1f);
    }

    // A coin in the world: a pixel-art 3D coin frame from the spin sheet.
    private void DrawCoinSprite(CanvasItem target, Vector2 center, int value, float angle, float alpha)
    {
        if (coinSheet == null) return;
        int row = value switch { 1 => 0, 5 => 1, 10 => 2, _ => 3 };
        int frame = Mathf.Wrap(Mathf.FloorToInt(angle / Mathf.Tau * SpinFrames + 0.5f), 0, SpinFrames);
        Rect2 src = new Rect2(frame * SpinCell, row * SpinCell, SpinCell, SpinCell);
        Rect2 dst = new Rect2(center - new Vector2(CoinSize * 0.5f, CoinSize * 0.5f), CoinSize, CoinSize);
        target.DrawTextureRectRegion(coinSheet, dst, src, new Color(1f, 1f, 1f, alpha));
    }

    private static void DrawFlatEllipse(CanvasItem target, Vector2 center, float rx, float ry, Color color)
    {
        target.DrawSetTransform(center, 0f, new Vector2(1f, ry / rx));
        target.DrawCircle(Vector2.Zero, rx, color);
        target.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
