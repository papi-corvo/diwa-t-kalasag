using Godot;
using System.Collections.Generic;

// Coins dropped from the purse into the world (Script/Purse.cs).
// - Ground: the coin falls, bounces and rests where it lands; the walking player picks it up.
// - River: the coin skips a few times on the water, then sinks and is gone.
// Water: rows of springs across the river (like the prime31 2D water model). Each row is one depth,
// so a coin dropped low in the river ripples low in the river. A hit pushes the springs down and
// the push spreads out as waves. Each hit also throws up small foam droplets and a flat ripple
// ring that spreads out on the water surface (drawn on RiverFx above the water tiles).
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

    private const float WaveStep = 4f; // world px between springs in one row
    private const float WaveRowGap = 6f; // world px between depth rows
    private const float WaveStiffness = 260f; // pulls each spring back to flat
    private const float WaveDamping = 1.8f; // slows the springs down
    private const float WaveSpread = 500f; // passes the motion to the next spring
    private const float WaveMaxHeight = 4f; // world px
    private const float WaveSubStep = 1f / 120f; // seconds per spring step (stable)

    private const float DropGravity = 260f; // world px/s² for splash droplets
    private const float DropTime = 0.5f; // seconds a splash droplet lives
    private const float RingTime = 0.7f; // seconds a splash ring takes to spread out and fade

    // Pixel coin sprite sheet: 4 rows (1, 5, 10, 25) x 8 spin frames, 12x12 px cells.
    private const string CoinSheetPath = "res://Assets/From_Aseprite/coins-spin.png";
    private const int SpinCell = 12;
    private const int SpinFrames = 8;
    private const float SpinSpeed = 16f; // rad/s while the coin falls and bounces

    private enum CoinState { Ground, Skip, Sink }

    // A small foam droplet thrown up by a hit on the water.
    private sealed class SplashDrop
    {
        public Vector2 Pos;
        public Vector2 Vel;
        public float Life;
        public float FloorY; // water level where the droplet falls back in
    }

    // A flat ripple ring that spreads out on the water surface from a hit.
    private sealed class SplashRing
    {
        public float X;
        public float Y;
        public float Life;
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

        // River skip and sink.
        public float SurfaceY; // water row the coin is in (world y)
        public float Timer;
        public int SkipsLeft;
        public Vector2 From;
        public float SkipHeight;
    }

    private readonly List<DroppedCoin> coins = new();
    private readonly List<SplashDrop> drops = new();
    private readonly List<SplashRing> rings = new();
    private Polygon2D river;
    private Node2D riverFx;
    private Texture2D coinSheet;

    private float[][] waveH = System.Array.Empty<float[]>(); // [row][spring] height, world px (down is +)
    private float[][] waveV = System.Array.Empty<float[]>(); // [row][spring] speed, world px/s
    private float waveX0; // world x of spring 0
    private float waveTop; // world y of row 0 (river top)
    private float waveTimer;

    public override void _Ready()
    {
        river = GetNodeOrNull<Polygon2D>(RiverPath);
        coinSheet = GD.Load<Texture2D>(CoinSheetPath);
        TextureFilter = TextureFilterEnum.Nearest;

        // River coins and water waves draw above the dirt, river and grass tiles (z_index 4),
        // so the skips show; the sinking coin fades out as it goes under.
        riverFx = new Node2D { Name = "RiverFx", ZIndex = 4, TextureFilter = TextureFilterEnum.Nearest };
        AddChild(riverFx);
        riverFx.Draw += DrawRiverFx;

        InitWaves();
    }

    private void Redraw()
    {
        QueueRedraw();
        riverFx?.QueueRedraw();
    }

    // Drop a coin from the purse at a world point with a world velocity.
    public void Drop(int value, Vector2 worldPos, Vector2 worldVel)
    {
        float speed = Mathf.Min(worldVel.Length() * ThrowScale, MaxDropSpeed);
        worldVel = speed > 0.01f ? worldVel.Normalized() * speed : Vector2.Zero;

        if (InRiver(worldPos, out float surfaceY))
        {
            // The river takes the coin: it skips on the water, then sinks out of sight.
            // It skips at its own depth (surfaceY is the water row under the mouse).
            Vector2 start = new Vector2(worldPos.X, surfaceY - SurfaceLift);
            coins.Add(new DroppedCoin
            {
                Value = value,
                State = CoinState.Skip,
                Pos = start,
                From = start,
                SurfaceY = surfaceY,
                SkipsLeft = SkipCount,
                SkipHeight = SkipHeight,
                Flip = (float)GD.RandRange(0.0, Mathf.Tau),
                FlipSpeed = (GD.Randf() < 0.5f ? -1f : 1f) * SpinSpeed * 0.75f
            });
            Splash(worldPos.X, surfaceY, 45f);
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
            Flip = moving ? (float)GD.RandRange(0.0, Mathf.Tau) : 0f,
            FlipSpeed = moving ? (GD.Randf() < 0.5f ? -1f : 1f) * SpinSpeed : 0f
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

    // Remove all dropped coins, flatten the water and clear the splash effects (purse reset).
    public void ClearAll()
    {
        coins.Clear();
        drops.Clear();
        rings.Clear();
        for (int r = 0; r < waveH.Length; r++)
        {
            System.Array.Clear(waveH[r], 0, waveH[r].Length);
            System.Array.Clear(waveV[r], 0, waveV[r].Length);
        }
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
    // surfaceY is the water row under the point (snapped to the depth rows).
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
        float row = Mathf.Round((worldPoint.Y - top) / WaveRowGap) * WaveRowGap + top;
        surfaceY = Mathf.Clamp(row, top, bottom);
        return true;
    }

    // Make the water rows across the river, from its left to right edge and top to bottom.
    private void InitWaves()
    {
        if (river == null || river.Polygon == null || river.Polygon.Length < 3) return;

        Transform2D xf = river.GlobalTransform;
        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float top = float.MaxValue;
        float bottom = float.MinValue;
        foreach (Vector2 p in river.Polygon)
        {
            Vector2 g = xf * p;
            minX = Mathf.Min(minX, g.X);
            maxX = Mathf.Max(maxX, g.X);
            top = Mathf.Min(top, g.Y);
            bottom = Mathf.Max(bottom, g.Y);
        }

        int n = Mathf.CeilToInt((maxX - minX) / WaveStep) + 1;
        int rows = Mathf.CeilToInt((bottom - top) / WaveRowGap) + 1;
        waveX0 = minX;
        waveTop = top;
        waveH = new float[rows][];
        waveV = new float[rows][];
        for (int r = 0; r < rows; r++)
        {
            waveH[r] = new float[n];
            waveV[r] = new float[n];
        }
    }

    // Push the water down at a world x and depth. speed: how hard the coin hits (world px/s).
    // The rows above and below get half the push, so the splash has some depth. The hit also
    // throws up foam droplets and starts a flat ripple ring on the surface.
    private void Splash(float worldX, float waterY, float speed)
    {
        if (waveH.Length == 0) return;
        int row = Mathf.Clamp(Mathf.RoundToInt((waterY - waveTop) / WaveRowGap), 0, waveH.Length - 1);
        for (int r = row - 1; r <= row + 1; r++)
        {
            if (r < 0 || r >= waveH.Length) continue;
            float rowScale = r == row ? 1f : 0.5f;
            int center = Mathf.RoundToInt((worldX - waveX0) / WaveStep);
            for (int i = center - 3; i <= center + 3; i++)
            {
                if (i < 0 || i >= waveH[r].Length) continue;
                float falloff = 1f - Mathf.Abs(i - center) / 4f;
                waveV[r][i] += speed * falloff * rowScale;
            }
        }

        float level = waterY - SurfaceLift;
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
        rings.Add(new SplashRing { X = worldX, Y = level });
    }

    // Move the springs. True while the water is still moving.
    private bool StepWaves(float dt)
    {
        if (waveH.Length == 0) return false;

        waveTimer += dt;
        while (waveTimer >= WaveSubStep)
        {
            waveTimer -= WaveSubStep;
            for (int r = 0; r < waveH.Length; r++) StepRow(waveH[r], waveV[r]);
        }

        for (int r = 0; r < waveH.Length; r++)
        {
            for (int i = 0; i < waveH[r].Length; i++)
            {
                if (Mathf.Abs(waveH[r][i]) > 0.01f || Mathf.Abs(waveV[r][i]) > 0.01f) return true;
            }
        }
        return false;
    }

    // One physics step for one row of springs.
    private static void StepRow(float[] h, float[] v)
    {
        int n = h.Length;
        for (int i = 0; i < n; i++)
        {
            float left = i > 0 ? h[i - 1] : h[i];
            float right = i < n - 1 ? h[i + 1] : h[i];
            float accel = -WaveStiffness * h[i] - WaveDamping * v[i]
                + WaveSpread * (left + right - 2f * h[i]);
            v[i] += accel * WaveSubStep;
        }
        for (int i = 0; i < n; i++)
        {
            h[i] = Mathf.Clamp(h[i] + v[i] * WaveSubStep, -WaveMaxHeight, WaveMaxHeight);
        }
    }

    // Draw the water lines where they are moving, one line per depth row.
    private void DrawWaves(CanvasItem target)
    {
        for (int r = 0; r < waveH.Length; r++)
        {
            float rowY = waveTop + r * WaveRowGap;
            float[] h = waveH[r];
            for (int i = 0; i < h.Length - 1; i++)
            {
                float a = Mathf.Max(Mathf.Abs(h[i]), Mathf.Abs(h[i + 1]));
                if (a < 0.05f) continue;

                Vector2 p0 = new Vector2(waveX0 + i * WaveStep, rowY + h[i]);
                Vector2 p1 = new Vector2(waveX0 + (i + 1) * WaveStep, rowY + h[i + 1]);
                float alpha = Mathf.Clamp(a / 1.5f, 0f, 1f) * 0.85f;
                target.DrawLine(p0, p1, new Color(0.80f, 0.95f, 0.96f, alpha), 0.8f);
            }
        }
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

        for (int i = rings.Count - 1; i >= 0; i--)
        {
            rings[i].Life += dt;
            if (rings[i].Life >= RingTime) rings.RemoveAt(i);
            changed = true;
        }

        if (StepWaves(dt)) changed = true;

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

    // River coin: short hops on the water to the right, each one lower, then it sinks.
    private void StepSkip(DroppedCoin c, float dt)
    {
        c.Timer += dt;
        float p = Mathf.Clamp(c.Timer / SkipTime, 0f, 1f);
        float x = c.From.X + SkipStep * p;
        float y = c.SurfaceY - SurfaceLift - c.SkipHeight * Mathf.Sin(Mathf.Pi * p);
        c.Pos = new Vector2(x, y);
        c.Flip += c.FlipSpeed * dt;

        if (p < 1f) return;

        Vector2 landing = new Vector2(x, c.SurfaceY - SurfaceLift);
        // A hit on the last skip is the sink: it pushes the water harder.
        Splash(x, c.SurfaceY, c.SkipsLeft > 1 ? 45f : 90f);
        c.SkipsLeft--;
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
        // Ground coins draw in this layer, sorted with the world.
        foreach (DroppedCoin c in coins)
        {
            if (c.State == CoinState.Ground) DrawGroundCoin(c);
        }
    }

    // River coins, splash effects and water waves, drawn on riverFx above the water tiles.
    private void DrawRiverFx()
    {
        // Splash rings: flat pixel rings that spread out on the surface and fade.
        foreach (SplashRing ring in rings)
        {
            float p = Mathf.Clamp(ring.Life / RingTime, 0f, 1f);
            float rx = Mathf.Lerp(2.5f, 15f, p);
            float ry = rx * 0.28f;
            Color col = new Color(0.80f, 0.95f, 0.96f, (1f - p) * 0.85f);
            const int Seg = 14;
            Vector2 prev = Vector2.Zero;
            for (int s = 0; s <= Seg; s++)
            {
                float a = Mathf.Tau * s / Seg;
                Vector2 pt = new Vector2(Mathf.Floor(ring.X + Mathf.Cos(a) * rx) + 0.5f, Mathf.Floor(ring.Y + Mathf.Sin(a) * ry) + 0.5f);
                if (s > 0) riverFx.DrawLine(prev, pt, col, 0.9f);
                prev = pt;
            }
        }

        DrawWaves(riverFx);

        // Splash droplets: small foam pixels that pop up, fall back and fade.
        foreach (SplashDrop dp in drops)
        {
            float p = Mathf.Clamp(dp.Life / DropTime, 0f, 1f);
            Color col = new Color(0.88f, 0.98f, 0.99f, 1f - p * p);
            riverFx.DrawRect(new Rect2(Mathf.Floor(dp.Pos.X), Mathf.Floor(dp.Pos.Y), 1f, 1f), col);
        }

        foreach (DroppedCoin c in coins)
        {
            if (c.State == CoinState.Ground) continue;
            float alpha = c.State == CoinState.Sink ? 1f - Mathf.Clamp(c.Timer / SinkTime, 0f, 1f) : 1f;
            DrawCoinSprite(riverFx, c.Pos, c.Value, c.Flip, alpha);
        }
    }

    private void DrawGroundCoin(DroppedCoin c)
    {
        // Shadow on the ground, smaller and fainter while the coin is in the air.
        float lift = Mathf.Clamp((GroundCenterY - c.Pos.Y) / 20f, 0f, 1f);
        float rx = CoinRadius * (1f - 0.35f * lift);
        DrawFlatEllipse(this, new Vector2(c.Pos.X, GroundY), rx, rx * 0.30f, new Color(0f, 0f, 0f, 0.30f * (1f - 0.6f * lift)));

        DrawCoinSprite(this, c.Pos, c.Value, c.Resting ? 0f : c.Flip, 1f);
    }

    // A coin in the world: a pixel-art 3D coin frame from the spin sheet.
    private void DrawCoinSprite(CanvasItem target, Vector2 center, int value, float angle, float alpha)
    {
        if (coinSheet == null) return;
        int row = value switch { 1 => 0, 5 => 1, 10 => 2, _ => 3 };
        int frame = Mathf.Wrap(Mathf.FloorToInt(angle / Mathf.Tau * SpinFrames + 0.5f), 0, SpinFrames);
        Rect2 src = new Rect2(frame * SpinCell, row * SpinCell, SpinCell, SpinCell);
        Rect2 dst = new Rect2(center - new Vector2(SpinCell * 0.5f, SpinCell * 0.5f), SpinCell, SpinCell);
        target.DrawTextureRectRegion(coinSheet, dst, src, new Color(1f, 1f, 1f, alpha));
    }

    private static void DrawFlatEllipse(CanvasItem target, Vector2 center, float rx, float ry, Color color)
    {
        target.DrawSetTransform(center, 0f, new Vector2(1f, ry / rx));
        target.DrawCircle(Vector2.Zero, rx, color);
        target.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
