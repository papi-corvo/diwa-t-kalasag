using Godot;
using System.Collections.Generic;

// Coins on the newcomer's open palm (recruit hand panel, screen px, drawn by Purse.cs).
// Palm space: the palm is flat, so y is stretched back by 1 / Squash (the palm ellipse is
// Squash times flatter on screen). A palm point maps to screen = palmCenter + (x, y * Squash).
// The physics is the same simple set as the store box coins (StoreTable.cs): slide with
// friction, bounce, push each other apart, hop and flip, then rest. The "walls" are the rim
// of the palm ellipse instead of a box.
public sealed class HandCoins
{
    public const float CoinR = 15f; // coin radius, palm px
    public const float Squash = 0.62f; // screen y = palm y * Squash
    public const float PalmA = 96f; // palm half-width, palm px (screen x)
    public const float PalmB = 46f / Squash; // palm half-height, palm px (46 screen px)

    private const float SlideDecel = 560f; // palm px/s² sliding friction
    private const float WallRest = 0.55f; // speed kept after a palm rim bounce
    private const float CoinRest = 0.45f; // speed kept in a coin-coin hit
    private const float Grav = 900f; // screen px/s² pull on the hop
    private const float HopRest = 0.45f; // hop speed kept on each landing
    private const float HopMin = 55f; // slowest landing that still hops again
    private const float RestSpeed = 10f; // palm px/s: slower than this, the coin is calm
    private const float FlipDamp = 5f; // flip slow-down on the palm
    private const float MaxThrow = 680f; // palm px/s fastest throw

    public sealed class HandCoin
    {
        public int Value;
        public Vector2 Floor; // palm px from the palm center
        public Vector2 Vel; // palm px/s
        public float Z; // hop height above the palm, screen px
        public float VelZ; // hop speed, screen px/s
        public float Flip; // flip angle, radians (0 = flat)
        public float FlipSpeed; // radians/s
        public bool Resting;
    }

    private readonly List<HandCoin> coins = new();

    public IReadOnlyList<HandCoin> Coins => coins;
    public bool Moving { get; private set; }

    public int Total
    {
        get
        {
            int total = 0;
            foreach (HandCoin c in coins) total += c.Value;
            return total;
        }
    }

    public void Clear()
    {
        coins.Clear();
        Moving = false;
    }

    // Screen point -> palm point. True when the point is over the palm.
    public static bool ScreenToPalm(Vector2 screen, Vector2 palmCenter, out Vector2 floor)
    {
        Vector2 d = screen - palmCenter;
        floor = new Vector2(d.X, d.Y / Squash);
        float q = (d.X / PalmA) * (d.X / PalmA) + (d.Y / (PalmB * Squash)) * (d.Y / (PalmB * Squash));
        return q <= 1f;
    }

    // Screen point of a coin that rests at a palm point (the ground under the coin).
    public static Vector2 CoinScreen(Vector2 palmCenter, Vector2 floor)
    {
        return palmCenter + new Vector2(floor.X, floor.Y * Squash);
    }

    // Put a coin on the palm at a palm point with a throw velocity (palm px/s).
    public void AddCoin(int value, Vector2 floor, Vector2 floorVel)
    {
        float speed = Mathf.Min(floorVel.Length(), MaxThrow);
        if (speed > 0.01f) floorVel = floorVel.Normalized() * speed;

        HandCoin c = new HandCoin
        {
            Value = value,
            Floor = ClampInside(floor),
            Vel = floorVel * 0.85f,
            Z = 2f,
            VelZ = 60f + speed * 0.26f,
            Flip = (float)GD.RandRange(0.0, Mathf.Tau),
            FlipSpeed = (GD.Randf() < 0.5f ? -1f : 1f) * Mathf.Min(0.6f + speed * 0.024f, 16f)
        };
        coins.Add(c);
        Moving = true;
    }

    // Remove the top palm coin under a screen point and return it (null if none).
    public HandCoin TakeAt(Vector2 screen, Vector2 palmCenter)
    {
        for (int i = coins.Count - 1; i >= 0; i--)
        {
            HandCoin c = coins[i];
            Vector2 drawn = CoinScreen(palmCenter, c.Floor) - new Vector2(0f, c.Z);
            if (drawn.DistanceTo(screen) <= CoinR + 6f)
            {
                coins.RemoveAt(i);
                return c;
            }
        }
        return null;
    }

    // Keep a coin on the palm: its center stays inside the rim ellipse, one coin radius in.
    private static Vector2 ClampInside(Vector2 floor)
    {
        float ax = PalmA - CoinR;
        float by = PalmB - CoinR;
        float q = (floor.X / ax) * (floor.X / ax) + (floor.Y / by) * (floor.Y / by);
        if (q <= 1f) return floor;
        return floor / Mathf.Sqrt(q);
    }

    // One physics step for all palm coins. Returns true while anything is still moving.
    public bool Step(float dt)
    {
        if (!Moving) return false;

        float ax = PalmA - CoinR;
        float by = PalmB - CoinR;

        foreach (HandCoin c in coins)
        {
            if (c.Resting) continue;

            // Hop above the palm.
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

            // Slide on the palm with friction.
            float speed = c.Vel.Length();
            if (speed > 0f)
            {
                float next = Mathf.Max(0f, speed - SlideDecel * dt);
                c.Vel *= speed > 0.0001f ? next / speed : 0f;
                c.Floor += c.Vel * dt;
            }

            // Palm rim: bounce back inside the ellipse and lose some speed.
            float q = (c.Floor.X / ax) * (c.Floor.X / ax) + (c.Floor.Y / by) * (c.Floor.Y / by);
            if (q > 1f)
            {
                c.Floor /= Mathf.Sqrt(q);
                Vector2 n = new Vector2(c.Floor.X / (ax * ax), c.Floor.Y / (by * by)).Normalized();
                float vn = c.Vel.Dot(n);
                if (vn > 0f) c.Vel -= n * (1f + WallRest) * vn;
            }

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
        foreach (HandCoin c in coins)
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
        Moving = stillMoving;
        return Moving;
    }

    // Coin-coin hits: push overlapping coins apart and share the speed along the hit line.
    // Returns true when any pair overlapped this step.
    private bool ResolveCoins()
    {
        bool crowded = false;
        float minDist = CoinR * 2f;
        for (int i = 0; i < coins.Count; i++)
        {
            for (int j = i + 1; j < coins.Count; j++)
            {
                HandCoin a = coins[i];
                HandCoin b = coins[j];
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
}
