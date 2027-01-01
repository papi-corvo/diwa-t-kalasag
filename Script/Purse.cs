using Godot;
using System.Collections.Generic;

// HUD purse and store table, drawn in screen pixels (sharp text, no world scaling):
// - The purse is ALWAYS on the left edge: an abaca (sako) pouch with a banig weave band.
//   Shut, it is a tied sack that swells as the purse fills. Open, its mouth shows the inside
//   and the coins, and the coins pile up in a round container (PouchRadius around PouchCenter).
// - The pouch opens by itself near the table or a Kababayan (recruit range), and for a moment
//   after a coin hops in. Shut, click the sack (or press E with nothing else in reach) to open
//   it alone and take coins out; then E, Esc or the X on the pouch shuts it.
// - Near the table, a screen-pixel label with a small pointer sits right above the world box:
//   "E: Pay at the table" (crisp text, pinned to the table, never drawn in the zoomed world).
//   E opens the table panel on the right (top-down isometric view); the pouch stays open.
//   The player cannot walk while a panel or the loose purse is open.
// - Drag a coin from the open pouch into the box. The mouse speed at release becomes the throw:
//   a fast throw slides, bounces off the box walls, hops and flips; a slow drop just settles.
//   Drag a box coin back to the purse to take it back.  E or Esc closes the panel.  R resets.
// - Recruit mode (hand panel): near a Kababayan, E opens a panel with an open hand instead of
//   the table. Drag coins onto the hand (HandCoins does the palm physics).
//   Exact price pays the newcomer: the coins leave with them and TestSubjects.Recruit runs.
// - A coin let go over the world (not the box, hand or purse) becomes a world coin
//   (Script/WorldCoins.cs): the ground keeps it, the river takes it. Walking up to a ground
//   coin picks it up for the pouch when the pouch has room (under 21 coins).
public partial class Purse : Control
{
    [Export] public NodePath TablePath { get; set; } = new NodePath("../../YSort/TestSubjects/StoreTable");
    [Export] public NodePath PlayerPath { get; set; } = new NodePath("../../YSort/TestPlayer");
    [Export] public NodePath SubjectsPath { get; set; } = new NodePath("../../YSort/TestSubjects");
    [Export] public NodePath CoinsPath { get; set; } = new NodePath("../../YSort/WorldCoins");

    private const int PurseCapacity = 21; // most coins the pouch can hold
    private static readonly int[] AddCoinValues = { 1, 5, 10, 25 }; // values the R key coin picks from at random
    private const float PurseRadius = 11f; // coin radius inside the pouch (physics and drawing), screen px
    private const float PouchRadius = 60f; // inside of the open pouch: a circle (screen px) that holds the coins
    private const float PouchOuterR = 86f; // outer cloth of the open pouch, screen px
    private const float PouchMouthR = 62f; // drawn opening (mouth) of the open pouch, screen px
    private const float PouchCenterX = 96f; // center of the pouch on the left edge, screen px
    private const float PouchPeekTime = 1.2f; // seconds the pouch shows its inside after a picked coin
    private const float DragRadius = 16f; // held coin radius, screen px
    private const float ThrowScale = 0.55f; // mouse speed -> throw speed (floor px per screen px)
    private const float HandPanelW = 372f; // recruit hand panel, same size as the table panel
    private const float HandPanelH = 400f;
    private const float PalmY = 190f; // palm center below the hand panel top, screen px
    private const float RecruitPaidDelay = 0.5f; // seconds the paid hand shows before the panel closes
    private const float ClosedPouchW = 88f; // shut pouch on the left edge, screen px
    private const float ClosedPouchH = 104f;
    private const string PromptText = "E: Pay at the table"; // interaction label above the world box
    private const int PromptFontSize = 18;
    private const float PromptTopOffset = 20f; // prompt text top is this far above the box top point

    // Pixel coin sprite sheet (same as the world coins): 4 rows (1, 5, 10, 25) x 8 spin frames.
    private const string CoinSheetPath = "res://Assets/From_Aseprite/coins-spin.png";
    private const int SpinCell = 12; // source cell size, px
    private const int SpinFrames = 8;
    private const float CoinCellPerPx = 2.8f; // sprite cell size per px of coin radius (pouch coin: 11 px -> 30.8 px cell)

    private sealed class PurseCoin
    {
        public int Value;
        public Vector2 Pos; // coin center, screen px
        public Vector2 Vel; // screen px/s
        public float Z; // lift above the pouch floor, screen px (hop)
        public float VelZ; // hop speed, screen px/s
        public float Flip; // spin angle of the coin face
        public float FlipSpeed;
        public bool Resting;
    }

    // Purse coin physics (screen px). The inside of the pouch is a box: coins fall, collide
    // with each other and with the walls, and settle in a pile at the bottom.
    private const float PurseGrav = 900f; // screen px/s²
    private const float PurseRestitution = 0.28f; // bounce kept in a coin or wall hit
    private const float PurseFloorFriction = 260f; // slows a coin sliding on the pouch floor, px/s²
    private const float PurseZGrav = 420f; // screen px/s² for coin hops
    private const float PurseZBounce = 0.45f; // speed kept on a pouch bounce
    private const float PurseSpin = 12f; // rad/s while a coin tumbles
    private const float PurseRest = 14f; // slower than this, on support: the coin settles

    private enum PanelMode { None, Table, Recruit, Purse }

    private sealed class Held
    {
        public int Value;
        public bool FromBox; // true: taken from the table box
        public bool FromHand; // true: taken from the newcomer's hand
        public PurseCoin Coin; // purse coin while held (null when FromBox or FromHand)
        public Vector2 RestFloor; // where it rested (box floor or palm); put back here if dropped outside
        public Vector2 Pos; // screen px, follows the mouse
        public Vector2 Vel; // mouse speed, screen px/s (becomes the throw)
    }

    private StoreTable table;
    private PLayerMovement player;
    private TestSubjects hub;
    private WorldCoins worldCoins;
    private bool purseOpen; // the pouch is open: its inside and coins show, and its coins can be taken
    private float peekTimer; // seconds the pouch stays open after a picked coin (out of range)
    private readonly List<PurseCoin> purseCoins = new();
    private Texture2D coinSheet;
    private readonly HandCoins hand = new();
    private Held held;
    private Vector2 lastHeldPos;
    private float w;
    private float h;
    private Rect2 purseRect;
    private Rect2 closedPouchRect;
    private Vector2 lastSize;
    private PanelMode mode = PanelMode.None;
    private Npc recruitTarget;
    private bool recruitPaid;
    private float paidTimer;

    public bool IsOpen { get; private set; }
    public bool IsRecruitOpen => IsOpen && mode == PanelMode.Recruit;
    public bool IsPurseOpen => purseOpen;
    public Rect2 PurseRect => purseRect;
    public int CoinsInPurse => purseCoins.Count;

    // Total coin value in the purse.
    public int TotalValue
    {
        get
        {
            int total = 0;
            foreach (PurseCoin c in purseCoins) total += c.Value;
            return total;
        }
    }

    // Probe hook: put one coin of this value into the pouch (probes pay exact costs without
    // mouse drags). False when the pouch is full.
    public bool DebugAddCoin(int value) => AddPurseCoin(value);

    // True when the purse can pay this amount: exact coins first, else larger coins with change.
    public bool CanPay(int amount)
    {
        if (amount <= 0) return true;
        return FindPayment(amount, new int[PayValues.Length], out _);
    }

    // Pay from the purse (craft cost, lesson cost, Pandayan copy). Exact coins first. When the
    // purse has no exact coins, larger coins pay and the change comes back into the pouch as
    // coins, so early crafts and lessons do not run out of 5-coins. False and nothing taken when
    // the purse cannot cover the amount.
    public bool Pay(int amount)
    {
        if (amount <= 0) return true;
        int[] pick = new int[PayValues.Length];
        if (!FindPayment(amount, pick, out int change)) return false;
        for (int i = 0; i < PayValues.Length; i++)
        {
            int n = pick[i];
            for (int j = purseCoins.Count - 1; j >= 0 && n > 0; j--)
            {
                if (purseCoins[j].Value != PayValues[i]) continue;
                purseCoins.RemoveAt(j);
                n--;
            }
        }
        AddChange(change);
        QueueRedraw();
        return true;
    }

    private static readonly int[] PayValues = { 25, 10, 5, 1 };

    // Coins to take from the purse for this amount (counts in PayValues order), and the change
    // to put back. Exact coins first; else the smallest overpay whose change fits in the pouch.
    private bool FindPayment(int amount, int[] pick, out int change)
    {
        change = 0;
        int[] counts = CountByValue();
        if (FindPay(counts, PayValues, 0, amount, pick)) return true;

        int bestSum = int.MaxValue;
        int bestChangeCoins = int.MaxValue;
        int[] best = null;
        for (int a = 0; a <= counts[0]; a++)
        for (int b = 0; b <= counts[1]; b++)
        for (int c = 0; c <= counts[2]; c++)
        for (int d = 0; d <= counts[3]; d++)
        {
            int n = a + b + c + d;
            if (n == 0) continue;
            int sum = a * PayValues[0] + b * PayValues[1] + c * PayValues[2] + d * PayValues[3];
            if (sum < amount || sum > bestSum) continue;
            int back = sum - amount;
            int backCoins = ChangeCount(back);
            if (sum == bestSum && backCoins >= bestChangeCoins) continue;
            if (purseCoins.Count - n + backCoins > PurseCapacity) continue;
            bestSum = sum;
            bestChangeCoins = backCoins;
            best = new[] { a, b, c, d };
        }
        if (best == null) return false;
        for (int i = 0; i < pick.Length; i++) pick[i] = best[i];
        change = bestSum - amount;
        return true;
    }

    // Number of coins needed to give this much change in the usual values (25, 10, 5, 1).
    private static int ChangeCount(int value)
    {
        return value / 25 + (value % 25) / 10 + (value % 10) / 5 + value % 5;
    }

    // Put the change back in the pouch as coins.
    private void AddChange(int value)
    {
        if (value <= 0) return;
        foreach (int v in PayValues)
        {
            int n = value / v;
            for (int i = 0; i < n; i++) AddPurseCoin(v);
            value %= v;
        }
    }

    private int[] CountByValue()
    {
        int[] counts = new int[PayValues.Length];
        foreach (PurseCoin c in purseCoins)
        {
            for (int i = 0; i < PayValues.Length; i++)
            {
                if (c.Value == PayValues[i]) { counts[i]++; break; }
            }
        }
        return counts;
    }

    // Pick coins that add up exactly to amount (big values first).
    private static bool FindPay(int[] counts, int[] values, int index, int amount, int[] pick)
    {
        if (amount == 0) return true;
        if (index >= values.Length) return false;
        int v = values[index];
        int max = Mathf.Min(counts[index], amount / v);
        for (int k = max; k >= 0; k--)
        {
            pick[index] = k;
            if (FindPay(counts, values, index + 1, amount - k * v, pick)) return true;
        }
        pick[index] = 0;
        return false;
    }

    // True while the pouch has room for one more coin (PurseCapacity 21 is the most).
    private bool HasPurseRoom => purseCoins.Count < PurseCapacity;

    public bool TableNear => table != null && table.PlayerNear;

    // Screen rect of the "E: Pay at the table" label while it is shown (empty when hidden).
    // Script/WorldLabels.cs reads it so an NPC label steps up above the prompt.
    public Rect2 PromptRect
    {
        get
        {
            if (IsOpen || table == null || !table.PlayerNear) return new Rect2();
            Vector2 p = table.PromptScreenPos();
            Vector2 size = ThemeDB.FallbackFont.GetStringSize(PromptText, HorizontalAlignment.Left, -1, PromptFontSize);
            return new Rect2(p.X - size.X * 0.5f, p.Y - PromptTopOffset, size.X, size.Y);
        }
    }

    public override void _Ready()
    {
        table = GetNodeOrNull<StoreTable>(TablePath);
        if (table == null) GD.PushWarning("Purse: StoreTable not found at " + TablePath);
        player = GetNodeOrNull<PLayerMovement>(PlayerPath);
        hub = GetNodeOrNull<TestSubjects>(SubjectsPath);
        worldCoins = GetNodeOrNull<WorldCoins>(CoinsPath);
        if (worldCoins == null) GD.PushWarning("Purse: WorldCoins not found at " + CoinsPath);
        coinSheet = GD.Load<Texture2D>(CoinSheetPath);
        TextureFilter = TextureFilterEnum.Nearest; // sharp pixels for the coin sprite

        Vector2 view = Size.X > 0f ? Size : GetViewportRect().Size;
        ApplySize(view);
        ResetGame();
    }

    private void ApplySize(Vector2 size)
    {
        if (size == lastSize || size.X <= 0f || size.Y <= 0f) return;
        lastSize = size;
        w = size.X;
        h = size.Y;
        purseRect = new Rect2(PouchCenterX - PouchOuterR, h * 0.5f - PouchOuterR, PouchOuterR * 2f, PouchOuterR * 2f);
        closedPouchRect = new Rect2(PouchCenterX - ClosedPouchW * 0.5f, h * 0.5f - ClosedPouchH * 0.5f, ClosedPouchW, ClosedPouchH);
        table?.SetScreenSize(size);
    }

    // Starting coins in the purse: 1, 1, 1, 5, 5, 5, 10, 10, 25 (9 coins, total 63). The pouch
    // holds up to PurseCapacity (21) coins; R adds random-value coins one at a time.
    public void ResetGame()
    {
        held = null;
        purseCoins.Clear();
        peekTimer = 0f;
        int[] values = { 1, 1, 1, 5, 5, 5, 10, 10, 25 };
        // Settled pile in the round pouch: the 25 coin in the middle, 8 coins in a ring around it.
        Vector2 center = PouchCenter;
        float ring = PouchRadius - PurseRadius - 5f;
        purseCoins.Add(new PurseCoin { Value = 25, Pos = center, Resting = true });
        for (int i = 0; i < 8; i++)
        {
            float a = 0.39f + i * Mathf.Tau / 8f;
            Vector2 pos = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ring
                + new Vector2((float)GD.RandRange(-1.5, 1.5), (float)GD.RandRange(-1.5, 1.5));
            purseCoins.Add(new PurseCoin { Value = values[i], Pos = pos, Resting = true });
        }
        hand.Clear();
        recruitPaid = false;
        table?.ResetTable();
        worldCoins?.ClearAll();
        QueueRedraw();
    }

    // Open the pouch: its inside and coins show; the coins jostle and settle in the round pouch.
    private void OpenPouch(bool jostle = true)
    {
        if (purseOpen) return;
        purseOpen = true;
        if (jostle) JostlePurse();
        QueueRedraw();
    }

    // Open the table panel: the table is active and takes coins. Freeze the player.
    public void Open()
    {
        if (table == null || IsOpen) return;
        mode = PanelMode.Table;
        IsOpen = true;
        OpenPouch(); // the pouch stays open next to the panel
        if (player != null) player.Frozen = true;
        QueueRedraw();
    }

    // Open the hand panel for a Kababayan: pay coins into their open palm to recruit them.
    public void OpenRecruit(Npc npc)
    {
        if (hub == null || npc == null || IsOpen) return;
        hand.Clear();
        recruitTarget = npc;
        recruitPaid = false;
        paidTimer = 0f;
        mode = PanelMode.Recruit;
        IsOpen = true;
        OpenPouch(); // the pouch stays open next to the panel
        if (player != null) player.Frozen = true;
        QueueRedraw();
    }

    // Open the purse alone (no table or hand panel): drag a coin out to the ground or river.
    public void OpenLoose()
    {
        if (IsOpen) return;
        mode = PanelMode.Purse;
        IsOpen = true;
        OpenPouch();
        if (player != null) player.Frozen = true;
        QueueRedraw();
    }

    // Close the panel. A coin still held goes back where it came from.
    // Recruit mode: coins on the hand go back to the purse, unless the price was paid
    // (then the coins leave with the newcomer).
    public void Close()
    {
        if (!IsOpen) return;
        ReturnHeld();
        if (mode == PanelMode.Recruit)
        {
            if (recruitPaid) hand.Clear();
            else ReturnHandToPurse();
            recruitTarget = null;
        }
        recruitPaid = false;
        mode = PanelMode.None;
        IsOpen = false;
        purseOpen = false;
        peekTimer = 0f;
        if (player != null) player.Frozen = false;
        QueueRedraw();
    }

    // Put the coins lying on the hand back into the purse. A coin that does not fit (pouch full,
    // 21 coins) falls on the ground at the player's feet and bounces into the river.
    private void ReturnHandToPurse()
    {
        foreach (HandCoins.HandCoin c in hand.Coins)
        {
            if (AddPurseCoin(c.Value, null, new Vector2((float)GD.RandRange(-40.0, 40.0), -60f))) continue;
            if (worldCoins != null && player != null) worldCoins.Drop(c.Value, player.GlobalPosition, Vector2.Zero, true);
        }
        hand.Clear();
    }

    // Hand panel rectangle on the right side of the screen, same place and size as the table panel.
    private Rect2 HandPanel => new Rect2(w - 16f - HandPanelW, h * 0.5f - HandPanelH * 0.5f, HandPanelW, HandPanelH);

    // Center of the open palm on screen.
    private Vector2 HandPalmCenter => new Vector2(HandPanel.Position.X + HandPanelW * 0.5f, HandPanel.Position.Y + PalmY);

    // Center of the pouch on the left edge of the screen (screen px).
    private Vector2 PouchCenter => new Vector2(PouchCenterX, h * 0.5f);

    // Keep a coin center inside the round pouch wall (the wall sits PouchRadius - radius from the center).
    private Vector2 ClampToPouch(Vector2 pos, float radius)
    {
        return PouchCenter + (pos - PouchCenter).LimitLength(PouchRadius - radius);
    }

    // Opening the pouch tips the coins: each gets a small random nudge, so they jostle and settle.
    private void JostlePurse()
    {
        foreach (PurseCoin c in purseCoins)
        {
            c.Resting = false;
            c.Vel += new Vector2((float)GD.RandRange(-70.0, 70.0), (float)GD.RandRange(-120.0, -20.0));
            c.FlipSpeed = (GD.Randf() < 0.5f ? -1f : 1f) * PurseSpin * (float)GD.RandRange(0.5, 1.0);
            c.Z = Mathf.Max(c.Z, (float)GD.RandRange(4.0, 12.0));
            c.VelZ = (float)GD.RandRange(-40.0, 0.0);
        }
    }

    // Add a coin to the purse. It starts from fromPos (or the top of the pouch) and falls in.
    // False when the pouch is full (PurseCapacity 21 coins): the coin is not added.
    private bool AddPurseCoin(int value, Vector2? fromPos = null, Vector2? fromVel = null, bool quiet = false)
    {
        if (!HasPurseRoom) return false;
        Vector2 c = PouchCenter;
        // No set start point: the coin falls in from the top of the pouch.
        Vector2 pos = fromPos ?? new Vector2(c.X + (float)GD.RandRange(-22.0, 22.0), c.Y - PouchRadius * 0.55f);
        // Keep the drop point inside the round pouch.
        pos = ClampToPouch(pos, PurseRadius);
        Vector2 vel = fromVel ?? Vector2.Zero;
        purseCoins.Add(new PurseCoin
        {
            Value = value,
            Pos = pos,
            Vel = vel,
            Z = quiet ? 0f : 18f,
            VelZ = quiet ? 0f : -50f,
            Flip = quiet ? 0f : (float)GD.RandRange(0.0, Mathf.Tau),
            FlipSpeed = quiet ? 0f : (GD.Randf() < 0.5f ? -1f : 1f) * PurseSpin,
            Resting = quiet
        });
        return true;
    }

    // One physics step for the coins inside the round pouch. True while any coin moves.
    private bool StepPurseCoins(float dt)
    {
        if (purseCoins.Count == 0 || dt <= 0f) return false;

        // Sub-steps keep the collisions stable when the frame rate is low.
        int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 8);
        float step = dt / steps;
        bool moved = false;
        for (int s = 0; s < steps; s++)
        {
            if (StepPurseOnce(step)) moved = true;
        }
        return moved;
    }

    private bool StepPurseOnce(float dt)
    {
        Vector2 center = PouchCenter;
        const float r = PurseRadius;
        float limit = PouchRadius - r; // how far a coin center may sit from the pouch center
        bool moved = false;

        // 1. Gravity, small hop and spin.
        foreach (PurseCoin c in purseCoins)
        {
            if (c.Z > 0f || c.VelZ > 0f)
            {
                c.VelZ -= PurseZGrav * dt;
                c.Z += c.VelZ * dt;
                if (c.Z <= 0f)
                {
                    c.Z = 0f;
                    c.VelZ = c.VelZ < -PurseZBounce * PurseZGrav * 0.05f ? -c.VelZ * PurseZBounce : 0f;
                }
                moved = true;
            }

            if (!c.Resting)
            {
                c.Vel.Y += PurseGrav * dt;
                c.Pos += c.Vel * dt;
                c.Flip += c.FlipSpeed * dt;
                moved = true;
            }
        }

        // 2. Coins collide with each other as equal circles. Three passes settle a pile.
        for (int pass = 0; pass < 3; pass++)
        {
            for (int i = 0; i < purseCoins.Count; i++)
            {
                for (int j = i + 1; j < purseCoins.Count; j++)
                {
                    PurseCoin a = purseCoins[i], b = purseCoins[j];
                    Vector2 d = b.Pos - a.Pos;
                    float dist = d.Length();
                    float min = r * 2f;
                    if (dist >= min - 0.01f) continue;

                    Vector2 n = dist > 0.001f ? d / dist : new Vector2(1f, 0f);
                    float overlap = min - dist;
                    // Push the coins apart, each one moves half of the overlap.
                    a.Pos -= n * (overlap * 0.5f);
                    b.Pos += n * (overlap * 0.5f);

                    // Soft bounce: exchange speed along the contact line (two sleeping coins skip it).
                    float rel = (b.Vel - a.Vel).Dot(n);
                    if (rel < 0f && !(a.Resting && b.Resting))
                    {
                        float impulse = -(1f + PurseRestitution) * rel * 0.5f;
                        if (!a.Resting) a.Vel -= n * impulse;
                        if (!b.Resting) b.Vel += n * impulse;
                        if (Mathf.Abs(rel) > 30f)
                        {
                            if (Mathf.Abs(a.FlipSpeed) < 2f) a.FlipSpeed = -Mathf.Sign(n.X == 0f ? 1f : n.X) * PurseSpin;
                            if (Mathf.Abs(b.FlipSpeed) < 2f) b.FlipSpeed = Mathf.Sign(n.X == 0f ? 1f : n.X) * PurseSpin;
                        }
                    }
                    if (overlap > 0.5f)
                    {
                        a.Resting = false;
                        b.Resting = false;
                    }
                    moved = true;
                }
            }
        }

        // 3. The round cloth wall: bounce, friction on the lower cloth, then let a supported coin settle.
        foreach (PurseCoin c in purseCoins)
        {
            Vector2 d = c.Pos - center;
            float dist = d.Length();
            Vector2 n = dist > 0.001f ? d / dist : new Vector2(0f, 1f);
            bool atWall = dist >= limit - 0.01f;
            if (dist > limit)
            {
                c.Pos = center + n * limit;
                float vn = c.Vel.Dot(n);
                if (vn > 0f) c.Vel -= n * (vn * (1f + PurseRestitution));
                if (n.Y > 0.05f)
                {
                    // The cloth under the coin slows its slide along the wall.
                    Vector2 t = new Vector2(-n.Y, n.X);
                    float vt = Mathf.MoveToward(c.Vel.Dot(t), 0f, PurseFloorFriction * n.Y * dt);
                    c.Vel += t * (vt - c.Vel.Dot(t));
                }
                moved = true;
            }

            // Supported by the cloth below the widest part of the pouch, or by another coin under it.
            bool supported = atWall && d.Y > 2f;
            if (!supported)
            {
                foreach (PurseCoin o in purseCoins)
                {
                    if (o != c && o.Pos.Y > c.Pos.Y && o.Pos.DistanceTo(c.Pos) <= r * 2f + 0.8f) { supported = true; break; }
                }
            }

            if (c.Resting)
            {
                // The pile moved away under it: the coin falls again.
                if (!supported) { c.Resting = false; moved = true; }
                continue;
            }

            bool slow = c.Vel.LengthSquared() < PurseRest * PurseRest && c.Z == 0f && c.VelZ == 0f;
            if (slow)
            {
                // Turn the coin to face the player (nearest full turn). It rests only on support.
                c.FlipSpeed = 0f;
                float home = Mathf.Round(c.Flip / Mathf.Tau) * Mathf.Tau;
                c.Flip = Mathf.MoveToward(c.Flip, home, 10f * dt);
                if (supported)
                {
                    c.Vel = Vector2.Zero;
                    c.Resting = Mathf.Abs(c.Flip - home) <= 0.002f;
                }
            }
            else if (c.Vel.LengthSquared() < 900f)
            {
                c.FlipSpeed = Mathf.MoveToward(c.FlipSpeed, 0f, 30f * dt);
            }
            moved = true;
        }
        return moved;
    }

    // Close badge on the open pouch (loose purse mode): a small gold X on the top-right corner.
    private Vector2 PouchCloseButton => PouchCenter + new Vector2(84f, -82f);

    // Where a dragged coin goes back to the purse: on the open pouch or on the shut sack.
    private bool OnPurse(Vector2 pos)
    {
        if (purseOpen) return pos.DistanceTo(PouchCenter) <= PouchOuterR;
        return closedPouchRect.HasPoint(pos);
    }

    // Left mouse press: open or shut the purse, or pick up a coin.
    private void OnPress(Vector2 pos)
    {
        if (!IsOpen)
        {
            if (!purseOpen && closedPouchRect.HasPoint(pos)) OpenLoose();
            return;
        }

        if (mode == PanelMode.Purse && pos.DistanceTo(PouchCloseButton) <= 13f)
        {
            Close(); // the X on the open pouch shuts the loose purse
            return;
        }
        Pick(pos);
    }

    // R: add one coin to the pouch; its value is random (1, 5, 10 or 25). When the pouch is
    // full (21 coins) the new coin pops out of the player's body instead, bounces on the ground
    // and hops into the river. Works in the loose purse and the world view. Table panel: reset.
    // Recruit hand: coins go back.
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!(@event is InputEventKey key) || !key.Pressed || key.Echo || key.Keycode != Key.R) return;
        if (hub != null && hub.CraftOpen) return;
        if (!IsOpen)
        {
            // World view: the coin falls in from the top of the pouch and the pouch shows a moment.
            if (AddRandomCoin()) peekTimer = PouchPeekTime;
            QueueRedraw();
            return;
        }
        if (mode == PanelMode.Table)
        {
            ResetGame();
        }
        else if (mode == PanelMode.Recruit && !recruitPaid)
        {
            ReturnHeld();
            ReturnHandToPurse();
            QueueRedraw();
        }
        else if (mode == PanelMode.Purse)
        {
            AddRandomCoin();
            QueueRedraw();
        }
    }

    // R key: one coin with a random value. It goes into the pouch when the pouch has room; when
    // the pouch is full (21 coins) the coin pops out of the player's body, bounces on the ground
    // and hops into the river. True when the coin went into the pouch.
    private bool AddRandomCoin()
    {
        int value = AddCoinValues[GD.RandRange(0, AddCoinValues.Length - 1)];
        if (AddPurseCoin(value)) return true;
        PopCoinFromPlayer(value);
        return false;
    }

    // Full pouch: the new coin pops out of the player's body in a curve; WorldCoins does the
    // rest (ground bounce, river).
    private void PopCoinFromPlayer(int value)
    {
        if (worldCoins == null || player == null) return;
        worldCoins.PopFromPlayer(value, player.GlobalPosition);
    }

    // The interaction label is pinned to the world box: redraw every frame while it is shown,
    // so it tracks the camera (which has smoothing). When the player leaves the table range
    // the closed HUD redraws once more with no prompt, so the label clears fully.
    private bool promptShown;

    public override void _Process(double delta)
    {
        if (table == null || IsOpen) return;
        bool near = table.PlayerNear;
        if (near || promptShown)
        {
            promptShown = near;
            QueueRedraw();
        }
    }

    // E opens the table when the player is near it, and closes it when open.
    // Esc also closes it. (The player code ignores QuickExit on Esc while frozen.)
    // While walking, the pouch opens by itself in range, and ground coins hop in as the
    // player walks up to them.
    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        ApplySize(Size);

        bool interact = Input.IsActionJustPressed("Interact");
        bool cancel = Input.IsActionJustPressed("ui_cancel");

        // The craft panel (HUD/Craft) takes E / Esc while it is open: here only close it.
        if (hub != null && hub.CraftOpen)
        {
            if (interact || cancel) hub.CloseCraft();
            return;
        }

        // Mouse speed while dragging a coin: smoothed over the last frames.
        if (held != null && dt > 0f)
        {
            Vector2 instant = (held.Pos - lastHeldPos) / dt;
            held.Vel = held.Vel.Lerp(instant, 0.45f);
            lastHeldPos = held.Pos;
        }

        if (StepPurseCoins(dt)) QueueRedraw(); // purse coins spring to slots and hop

        if (IsOpen)
        {
            if (mode == PanelMode.Table)
            {
                if (interact || cancel) Close();
                if (table != null && table.BoxMoving) QueueRedraw(); // box coins are sliding, hopping or flipping
            }
            else if (mode == PanelMode.Recruit)
            {
                if (hand.Step(dt)) QueueRedraw(); // palm coins are sliding, hopping or flipping
                if (recruitPaid)
                {
                    // The price is paid: show it for a moment, then hire the newcomer.
                    paidTimer -= dt;
                    if (paidTimer <= 0f) FinishRecruit();
                }
                else if (interact || cancel)
                {
                    Close();
                }
            }
            else if (interact || cancel)
            {
                Close(); // the loose purse shuts
            }
            return;
        }

        // Walk-by pickup: a ground coin in front of the walking player hops into the pouch.
        if (worldCoins != null && player != null && HasPurseRoom
            && worldCoins.TryWalkOver(player.GlobalPosition.X, player.Velocity.X, out int picked))
        {
            AddPurseCoin(picked, null, new Vector2((float)GD.RandRange(-150.0, 150.0), -60f));
            peekTimer = PouchPeekTime; // show the inside while the coin drops in
            QueueRedraw();
        }

        // The pouch opens by itself near the table, a Kababayan or the craft stone, and after a pickup.
        bool inRange = (table != null && table.PlayerNear) || (hub != null && hub.ActionNear != NearAction.None);
        if (peekTimer > 0f) peekTimer = Mathf.Max(0f, peekTimer - dt);
        if (inRange) OpenPouch();
        else if (peekTimer > 0f) OpenPouch(false);
        else if (purseOpen)
        {
            purseOpen = false; // out of range: the pouch shuts
            QueueRedraw();
        }

        if (!interact) return;

        // E opens the table, or the nearest of the recruit hand, the teach menu and the craft
        // menu (hub.ActionNear), or the purse alone.
        if (table != null && table.PlayerNear) Open();
        else if (hub != null && hub.ActionNear == NearAction.Recruit) OpenRecruit(hub.ActionNpc);
        else if (hub != null && hub.ActionNear == NearAction.Teach) hub.OpenTeach(hub.ActionNpc);
        else if (hub != null && hub.ActionNear == NearAction.Craft) hub.OpenCraft();
        else OpenLoose();
    }

    // Paid recruit: close the hand panel (paid coins are spent), then the newcomer takes a job.
    private void FinishRecruit()
    {
        Npc target = recruitTarget;
        Close();
        if (target != null && hub != null) hub.Recruit(target);
        QueueRedraw();
    }

    // Exact price on the hand: the newcomer is paid. No more coins can be moved after this.
    private void CheckHandPaid()
    {
        if (recruitPaid || hub == null) return;
        if (hand.Total == TestSubjects.RecruitPrice)
        {
            recruitPaid = true;
            paidTimer = RecruitPaidDelay;
        }
    }

    // Put the held coin back where it came from (missed release, close, or a new press comes first).
    private void ReturnHeld()
    {
        if (held == null) return;
        Held c = held;
        held = null;
        ReturnToSource(c);
    }

    // Put a held coin back where it came from.
    private void ReturnToSource(Held c)
    {
        if (c.FromBox) table?.AddCoin(c.Value, c.RestFloor, Vector2.Zero);
        else if (c.FromHand) hand.AddCoin(c.Value, c.RestFloor, Vector2.Zero);
        else if (c.Coin != null)
        {
            // Back in the purse: the coin falls back into the pile with the drag speed.
            PurseCoin pc = c.Coin;
            pc.Vel = c.Vel * 0.35f;
            pc.Pos = ClampToPouch(pc.Pos, PurseRadius);
            pc.Resting = false;
            pc.FlipSpeed = (GD.Randf() < 0.5f ? -1f : 1f) * PurseSpin;
            pc.Z = Mathf.Max(pc.Z, 8f);
            pc.VelZ = -30f;
            purseCoins.Add(pc);
        }
    }

    // Mouse: click the purse to open or shut it, drag coins. A held coin follows the pointer,
    // and the release point decides where the coin goes.
    public override void _GuiInput(InputEvent @event)
    {
        if (hub != null && hub.CraftOpen) return;
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed) OnPress(mb.Position);
            else if (IsOpen) Drop(mb.Position);
        }
        else if (@event is InputEventMouseMotion mm && held != null)
        {
            held.Pos = mm.Position;
            QueueRedraw();
        }
    }

    private void Pick(Vector2 pos)
    {
        if (mode == PanelMode.Recruit && recruitPaid) return; // closed after paying
        if (mode == PanelMode.Table && (table == null || table.IsPaid)) return;
        if (held != null) ReturnHeld(); // a release was missed: never strand the held coin

        // 1a. A coin on the newcomer's hand (recruit mode)?
        if (mode == PanelMode.Recruit)
        {
            HandCoins.HandCoin onHand = hand.TakeAt(pos, HandPalmCenter);
            if (onHand != null)
            {
                StartHeld(onHand.Value, pos);
                held.FromHand = true;
                held.RestFloor = onHand.Floor;
                QueueRedraw();
                return;
            }
        }

        // 1b. A coin in the table box?
        if (mode == PanelMode.Table)
        {
            StoreTable.BoxCoin taken = table.TakeCoinAtScreen(pos);
            if (taken != null)
            {
                StartHeld(taken.Value, pos);
                held.FromBox = true;
                held.RestFloor = taken.Floor;
                QueueRedraw();
                return;
            }
        }

        // 2. A coin in the open purse (top of the pouch first: last drawn is picked first).
        if (!purseOpen) return;
        for (int i = purseCoins.Count - 1; i >= 0; i--)
        {
            PurseCoin c = purseCoins[i];
            if (c.Pos.DistanceTo(pos) <= PurseRadius + 3f)
            {
                purseCoins.RemoveAt(i);
                StartHeld(c.Value, pos);
                held.Coin = c;
                QueueRedraw();
                return;
            }
        }
    }

    private void StartHeld(int value, Vector2 pos)
    {
        held = new Held { Value = value, Pos = pos, Vel = Vector2.Zero };
        lastHeldPos = pos;
    }

    private void Drop(Vector2 pos)
    {
        if (held == null) return;
        Held c = held;
        held = null;

        if (mode == PanelMode.Recruit)
        {
            if (HandCoins.ScreenToPalm(pos, HandPalmCenter, out Vector2 palmFloor))
            {
                // Landed on the open hand: the drag speed becomes the throw.
                Vector2 palmVel = new Vector2(c.Vel.X, c.Vel.Y / HandCoins.Squash) * ThrowScale;
                hand.AddCoin(c.Value, palmFloor, palmVel);
                CheckHandPaid();
            }
            else if (OnPurse(pos))
            {
                // Dropped on the purse: the coin goes into the purse. If the pouch is full,
                // the coin goes back where it came from.
                if (!AddPurseCoin(c.Value, pos, c.Vel * 0.5f)) ReturnToSource(c);
            }
            else if (HandPanel.HasPoint(pos))
            {
                // Let go on the panel but not on the palm: back where it came from.
                ReturnToSource(c);
            }
            else
            {
                // Let go over the world: the coin drops on the ground or in the river.
                DropToWorldOrReturn(c, pos);
            }
            QueueRedraw();
            return;
        }

        if (mode == PanelMode.Table)
        {
            if (table != null && table.ScreenToBoxFloor(pos, out Vector2 floor))
            {
                // Landed in the box on the table: the drag speed becomes the throw.
                Vector2 floorVel = table.ScreenDeltaToBoxDelta(c.Vel) * ThrowScale;
                table.AddCoin(c.Value, floor, floorVel);
            }
            else if (OnPurse(pos))
            {
                // Dropped on the purse: the coin goes into the purse. If the pouch is full,
                // the coin goes back where it came from.
                if (!AddPurseCoin(c.Value, pos, c.Vel * 0.5f)) ReturnToSource(c);
            }
            else if (table != null && table.PanelRect.HasPoint(pos))
            {
                // Let go on the table panel but not in the box: back where it came from.
                ReturnToSource(c);
            }
            else
            {
                // Let go over the world: the coin drops on the ground or in the river.
                DropToWorldOrReturn(c, pos);
            }
            QueueRedraw();
            return;
        }

        // Loose purse: dropped back in the purse, or out in the world.
        if (OnPurse(pos)) ReturnToSource(c);
        else DropToWorldOrReturn(c, pos);
        QueueRedraw();
    }

    // A coin let go over the world screen point becomes a world coin (ground or river).
    // When the pouch is full (PurseCapacity 21 coins; a coin held from the pouch still counts as
    // inside), a coin dropped on the ground bounces there and hops into the river; with fewer
    // coins it stays on the ground.
    private void DropToWorldOrReturn(Held c, Vector2 screenPos)
    {
        if (worldCoins == null)
        {
            ReturnToSource(c);
            return;
        }

        // Screen point and mouse speed -> world point and world speed.
        Transform2D toWorld = GetViewport().GetCanvasTransform().AffineInverse();
        Vector2 worldPos = toWorld * screenPos;
        Vector2 worldVel = toWorld.BasisXform(c.Vel);
        // Full pouch = PurseCapacity (21) coins (a coin held from the pouch still counts as inside).
        bool pouchFull = purseCoins.Count + (c.Coin != null ? 1 : 0) >= PurseCapacity;
        worldCoins.Drop(c.Value, worldPos, worldVel, pouchFull);
    }

    // A coin in the open purse: the same pixel-art 3D coin sprite as in the world.
    private void DrawPurseCoin(PurseCoin c)
    {
        DrawCoinSprite(c.Pos, c.Value, PurseRadius, c.Flip, c.Z);
    }

    // Pixel coin sprite (same sheet as the world coins) with its floor shadow. Z lifts it
    // while it hops; the spin frames turn the coin. The value shows on the face when it is front-on.
    private void DrawCoinSprite(Vector2 pos, int value, float r, float flip, float z)
    {
        float lift = Mathf.Min(z / 26f, 1f);
        Vector2 p = pos - new Vector2(0f, z);

        // Shadow on the pouch floor: smaller and fainter while the coin is up.
        DrawIsoCircle(pos, r * (1f - 0.28f * lift), new Color(0f, 0f, 0f, 0.32f * (1f - 0.6f * lift)));

        if (coinSheet != null)
        {
            int row = value switch { 1 => 0, 5 => 1, 10 => 2, _ => 3 };
            int frame = Mathf.Wrap(Mathf.FloorToInt(flip / Mathf.Tau * SpinFrames + 0.5f), 0, SpinFrames);
            Rect2 src = new Rect2(frame * SpinCell, row * SpinCell, SpinCell, SpinCell);
            float cell = CoinCellPerPx * r;
            Rect2 dst = new Rect2(p - new Vector2(cell * 0.5f, cell * 0.5f), cell, cell);
            DrawTextureRectRegion(coinSheet, dst, src);
        }

        if (Mathf.Abs(Mathf.Cos(flip)) > 0.55f)
        {
            string text = value.ToString();
            int font = r > 18f ? 22 : (value >= 10 ? 12 : 14);
            Font f = ThemeDB.FallbackFont;
            Vector2 size = f.GetStringSize(text, HorizontalAlignment.Left, -1, font);
            DrawString(f, new Vector2(p.X - size.X * 0.5f, p.Y + font * 0.36f), text,
                HorizontalAlignment.Left, -1, font, new Color(0.16f, 0.11f, 0.06f));
        }
    }

    // Flat shadow circle on the pouch floor.
    private void DrawIsoCircle(Vector2 center, float radius, Color color)
    {
        DrawSetTransform(center, 0f, new Vector2(1f, 0.62f));
        DrawCircle(Vector2.Zero, radius, color);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    // Flat ellipse lying on the table plane: a circle squashed by minor and tilted to the floor x axis.
    private void DrawIsoEllipse(Vector2 center, float radius, float minor, Color color)
    {
        DrawSetTransform(center, StoreTable.IsoAngle, new Vector2(1f, minor));
        DrawCircle(Vector2.Zero, radius, color);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    // A box coin on the table floor: the same pixel coin sprite as the world coins, lying flat
    // on the table plane (squashed and tilted like the box floor), with a shadow and the value
    // number. Z lifts it above the floor during a hop; the spin frames turn the coin.
    private void DrawBoxCoin(StoreTable.BoxCoin c)
    {
        Vector2 ground = table.BoxToScreen(c.Floor);
        Vector2 p = ground - new Vector2(0f, c.Z);

        // Shadow on the box floor: smaller and fainter while the coin is in the air.
        float lift = Mathf.Min(c.Z / 50f, 0.6f);
        DrawIsoEllipse(ground, StoreTable.CoinR * (1f - 0.3f * lift), StoreTable.IsoFlat,
            new Color(0f, 0f, 0f, 0.35f * (1f - lift)));

        if (coinSheet != null)
        {
            int row = c.Value switch { 1 => 0, 5 => 1, 10 => 2, _ => 3 };
            int frame = Mathf.Wrap(Mathf.FloorToInt(c.Flip / Mathf.Tau * SpinFrames + 0.5f), 0, SpinFrames);
            Rect2 src = new Rect2(frame * SpinCell, row * SpinCell, SpinCell, SpinCell);
            float cell = CoinCellPerPx * StoreTable.CoinR;
            // Same plane transform as the floor: tilt by the floor x axis, then squash by IsoFlat.
            DrawSetTransform(p, StoreTable.IsoAngle, new Vector2(1f, StoreTable.IsoFlat));
            DrawTextureRectRegion(coinSheet, new Rect2(-cell * 0.5f, -cell * 0.5f, cell, cell), src);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        if (Mathf.Abs(Mathf.Cos(c.Flip)) > 0.55f)
        {
            string text = c.Value.ToString();
            int font = c.Value >= 10 ? 10 : 12;
            Font f = ThemeDB.FallbackFont;
            Vector2 size = f.GetStringSize(text, HorizontalAlignment.Left, -1, font);
            DrawString(f, new Vector2(p.X - size.X * 0.5f, p.Y + font * 0.36f), text,
                HorizontalAlignment.Left, -1, font, new Color(0.16f, 0.11f, 0.06f));
        }
    }

    private void DrawTextCentered(string text, float cx, float y, int fontSize, Color color)
    {
        Font f = ThemeDB.FallbackFont;
        Vector2 size = f.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        DrawString(f, new Vector2(cx - size.X * 0.5f, y), text, HorizontalAlignment.Left, -1, fontSize, color);
    }

    private void DrawTextCenteredOutlined(string text, float cx, float y, int fontSize, Color color, int outlineSize)
    {
        Font f = ThemeDB.FallbackFont;
        Vector2 size = f.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        Vector2 p = new Vector2(cx - size.X * 0.5f, y);
        DrawStringOutline(f, p, text, HorizontalAlignment.Left, -1, fontSize, outlineSize, new Color(0.12f, 0.08f, 0.05f));
        DrawString(f, p, text, HorizontalAlignment.Left, -1, fontSize, color);
    }

    // Interaction label in screen pixels, centered over the world box with a small pointer
    // that touches the box top, so it reads as part of the table.
    private void DrawPrompt()
    {
        Vector2 p = table.PromptScreenPos();
        Color gold = new Color(1f, 0.92f, 0.62f);
        Color dark = new Color(0.12f, 0.08f, 0.05f);

        Vector2[] pointer = { new Vector2(p.X - 7f, p.Y - 13f), new Vector2(p.X + 7f, p.Y - 13f), new Vector2(p.X, p.Y - 2f) };
        DrawColoredPolygon(pointer, dark);
        Vector2[] inner = { new Vector2(p.X - 4f, p.Y - 11f), new Vector2(p.X + 4f, p.Y - 11f), new Vector2(p.X, p.Y - 5f) };
        DrawColoredPolygon(inner, gold);

        DrawTextCenteredOutlined(PromptText, p.X, p.Y - PromptTopOffset, PromptFontSize, gold, 5);
    }

    private void DrawPoly(Vector2[] pts, Color color)
    {
        DrawColoredPolygon(pts, color);
    }

    // Top-down isometric table on the panel: legs, thick top, and the box standing on it.
    private void DrawTableIso()
    {
        float tw = StoreTable.TableW;
        float th = StoreTable.TableH;
        Color legCol = new Color(0.34f, 0.22f, 0.11f);
        Color sideCol = new Color(0.34f, 0.22f, 0.11f);
        Color topCol = new Color(0.52f, 0.36f, 0.19f);
        Color grain = new Color(0.45f, 0.30f, 0.15f);
        Color outline = new Color(0.20f, 0.12f, 0.06f);
        Vector2 dn = new Vector2(0f, StoreTable.TableThick);

        // Legs under the three near corners.
        Vector2[] legs = { new Vector2(tw - 8f, 8f), new Vector2(tw - 8f, th - 8f), new Vector2(8f, th - 8f) };
        foreach (Vector2 lf in legs)
        {
            Vector2 p = table.PlaneToScreen(lf.X, lf.Y) + dn;
            DrawRect(new Rect2(p.X - 6f, p.Y, 12f, StoreTable.LegH), legCol);
        }

        // Side faces (table top thickness) on the two near edges.
        Vector2 a = table.PlaneToScreen(tw, 0f);
        Vector2 b = table.PlaneToScreen(tw, th);
        Vector2 c = table.PlaneToScreen(0f, th);
        DrawPoly(new[] { a, b, b + dn, a + dn }, sideCol);
        DrawPoly(new[] { b, c, c + dn, b + dn }, sideCol);

        // Table top with wood grain and a dark edge.
        Vector2 p00 = table.PlaneToScreen(0f, 0f);
        Vector2 p10 = table.PlaneToScreen(tw, 0f);
        Vector2 p11 = table.PlaneToScreen(tw, th);
        Vector2 p01 = table.PlaneToScreen(0f, th);
        DrawPoly(new[] { p00, p10, p11, p01 }, topCol);
        for (int i = 1; i <= 3; i++)
        {
            float fy = th * i / 4f;
            DrawLine(table.PlaneToScreen(14f, fy), table.PlaneToScreen(tw - 14f, fy), grain, 1.5f);
        }
        DrawPolyline(new[] { p00, p10, p11, p01, p00 }, outline, 2f);

        DrawBoxIso();
    }

    // Box on the table, seen from above: floor, far inner walls, coins, then the near outer walls
    // (so the near walls hide the lowest edge of coins that rest next to them).
    private void DrawBoxIso()
    {
        float bw = StoreTable.BoxW;
        float bh = StoreTable.BoxH;
        Vector2 up = new Vector2(0f, -StoreTable.WallH);
        Vector2 q00 = table.BoxToScreen(new Vector2(0f, 0f));
        Vector2 q10 = table.BoxToScreen(new Vector2(bw, 0f));
        Vector2 q11 = table.BoxToScreen(new Vector2(bw, bh));
        Vector2 q01 = table.BoxToScreen(new Vector2(0f, bh));

        bool paid = table.IsPaid;
        Color innerWall = paid ? new Color(0.24f, 0.32f, 0.15f) : new Color(0.34f, 0.22f, 0.12f);
        Color outerWall = paid ? new Color(0.36f, 0.48f, 0.22f) : new Color(0.50f, 0.33f, 0.17f);
        Color floorCol = new Color(0.17f, 0.11f, 0.06f);
        Color outline = new Color(0.15f, 0.09f, 0.05f);

        // Box floor (inside).
        DrawPoly(new[] { q00, q10, q11, q01 }, floorCol);

        // Inside faces of the two far walls.
        DrawPoly(new[] { q00, q10, q10 + up, q00 + up }, innerWall);
        DrawPoly(new[] { q00, q01, q01 + up, q00 + up }, innerWall);

        // Coins.
        foreach (StoreTable.BoxCoin c in table.BoxCoins) DrawBoxCoin(c);

        // Outside faces of the two near walls.
        DrawPoly(new[] { q10, q11, q11 + up, q10 + up }, outerWall);
        DrawPoly(new[] { q01, q11, q11 + up, q01 + up }, outerWall);

        // Rim and corners.
        DrawPolyline(new[] { q00 + up, q10 + up, q11 + up, q01 + up, q00 + up }, outline, 2f);
        DrawLine(q00, q00 + up, outline, 2f);
        DrawLine(q10, q10 + up, outline, 2f);
        DrawLine(q11, q11 + up, outline, 2f);
        DrawLine(q01, q01 + up, outline, 2f);
    }

    // Big table panel on the right side of the screen.
    private void DrawPanel()
    {
        Rect2 panel = table.PanelRect;
        float cx = panel.Position.X + panel.Size.X * 0.5f;
        float y0 = panel.Position.Y;

        // Wooden panel frame.
        DrawRect(panel.Grow(3f), new Color(0.18f, 0.11f, 0.06f));
        DrawRect(panel, new Color(0.42f, 0.28f, 0.15f));
        DrawRect(panel.Grow(-4f), new Color(0.27f, 0.18f, 0.10f));

        DrawTextCentered("Store Table", cx, y0 + 36f, 24, new Color(1f, 0.90f, 0.62f));
        DrawTextCentered("Price: " + table.Price, cx, y0 + 62f, 17, new Color(1f, 0.88f, 0.45f));

        DrawTableIso();

        // Status under the table.
        Color ink = new Color(0.95f, 0.92f, 0.84f);
        if (table.IsPaid) DrawTextCentered("Paid!", cx, y0 + 320f, 24, new Color(0.70f, 0.95f, 0.55f));
        else DrawTextCentered("In box: " + table.InBoxTotal + " / " + table.Price, cx, y0 + 320f, 22, ink);

        Color hint = new Color(0.84f, 0.80f, 0.70f);
        DrawTextCentered("Drag a coin into the box. Throw hard: it slides and bounces.", cx, y0 + 348f, 12, hint);
        DrawTextCentered("R: reset      E / Esc: close", cx, y0 + 370f, 12, hint);
    }

    // Pouch cloth palette: abaca (sako) tan, a banig woven band, and a braided abaca cord.
    private static readonly Color AbacaLine = new Color(0.20f, 0.12f, 0.06f);
    private static readonly Color AbacaBase = new Color(0.74f, 0.61f, 0.40f);
    private static readonly Color AbacaLight = new Color(0.86f, 0.74f, 0.52f);
    private static readonly Color BanigRust = new Color(0.60f, 0.30f, 0.17f);
    private static readonly Color BanigCream = new Color(0.92f, 0.84f, 0.64f);
    private static readonly Color CordBase = new Color(0.88f, 0.76f, 0.48f);
    private static readonly Color CordDark = new Color(0.60f, 0.46f, 0.25f);
    private static readonly Color PouchInside = new Color(0.17f, 0.11f, 0.07f);
    private static readonly Color PouchInsideWall = new Color(0.34f, 0.24f, 0.15f);

    // Abaca weave: rows of short dashes across the cloth (every other row shifted).
    private void DrawWeave(float x0, float x1, float y, bool shift)
    {
        Color weave = new Color(0.56f, 0.44f, 0.27f, 0.55f);
        for (float x = x0 + (shift ? 0f : 5f); x < x1 - 2f; x += 11f)
        {
            DrawLine(new Vector2(x, y), new Vector2(Mathf.Min(x + 6f, x1), y), weave, 2f);
        }
    }

    // Close badge of the open pouch in the loose purse mode: a small gold X at the top right.
    private void DrawPouchCloseBadge()
    {
        Vector2 b = PouchCloseButton;
        DrawCircle(b, 13f, AbacaLine);
        DrawCircle(b, 11f, new Color(0.95f, 0.80f, 0.35f));
        DrawLine(b + new Vector2(-4f, -4f), b + new Vector2(4f, 4f), new Color(0.20f, 0.12f, 0.06f), 2.5f);
        DrawLine(b + new Vector2(4f, -4f), b + new Vector2(-4f, 4f), new Color(0.20f, 0.12f, 0.06f), 2.5f);
    }

    // Open pouch on the left edge: a round abaca sack with its mouth open, so the inside shows
    // and the coins pile up in it. The coin container is the circle of radius PouchRadius
    // around PouchCenter; the mouth is drawn around it with the gathered cloth and drawstring.
    private void DrawOpenPouch()
    {
        Vector2 c = PouchCenter;
        float outer = PouchOuterR;
        float mouth = PouchMouthR;

        // 1. Cloth body (the outside of the sack).
        DrawEllipse(c + new Vector2(0f, 3f), outer, outer - 2f, AbacaLine);
        DrawEllipse(c + new Vector2(0f, 3f), outer - 3f, outer - 5f, AbacaBase);

        // 2. Abaca weave across the cloth.
        for (float y = c.Y - outer + 10f; y < c.Y + outer + 2f; y += 8f)
        {
            float dy = (y - (c.Y + 3f)) / (outer - 6f);
            if (dy <= -0.97f || dy >= 0.97f) continue;
            float half = (outer - 4f) * Mathf.Sqrt(1f - dy * dy);
            DrawWeave(c.X - half, c.X + half, y, ((int)(y / 8f) & 1) == 0);
        }

        // 3. Banig weave band around the lower cloth: rust band with cream stitches.
        float bandR = outer - 12f;
        DrawArc(c, bandR, 0.32f, Mathf.Pi - 0.32f, 36, AbacaLine, 10f);
        DrawArc(c, bandR, 0.32f, Mathf.Pi - 0.32f, 36, BanigRust, 6f);
        for (float a = 0.42f; a < Mathf.Pi - 0.45f; a += 0.075f)
        {
            DrawArc(c, bandR, a, a + 0.035f, 4, BanigCream, 6f);
        }

        // 4. Gathered cloth around the mouth: soft folds pulled in toward the drawstring.
        for (int i = 0; i < 13; i++)
        {
            float a = Mathf.Pi * (0.86f + 1.28f * i / 12f); // lower left, over the top, to lower right
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 side = new Vector2(-dir.Y, dir.X);
            DrawLine(c + dir * (mouth + 5f), c + dir * (outer - (i % 2 == 0 ? 7f : 12f)),
                new Color(0.42f, 0.31f, 0.17f, 0.85f), 3f);
            DrawLine(c + dir * (mouth + 7f) + side * 2f, c + dir * (outer - 10f) + side * 2f,
                new Color(0.86f, 0.74f, 0.52f, 0.55f), 2f);
        }

        // 5. Rolled hem around the mouth, then the inside of the pouch (the far wall shows at the top).
        DrawArc(c, mouth + 3f, 0f, Mathf.Tau, 48, AbacaLine, 12f);
        DrawArc(c, mouth + 3f, 0f, Mathf.Tau, 48, AbacaLight, 7f);
        DrawCircle(c, mouth, AbacaLine);
        DrawCircle(c, mouth - 2f, PouchInside);
        DrawArc(c, mouth - 11f, Mathf.Pi * 1.06f, Mathf.Pi * 1.94f, 24, PouchInsideWall, 13f);

        // 6. The coins in the round pile.
        foreach (PurseCoin coin in purseCoins) DrawPurseCoin(coin);

        // 7. Front of the hem drawn over the coins' lower edge.
        DrawArc(c, mouth + 3f, -0.06f, Mathf.Pi + 0.06f, 30, AbacaLine, 12f);
        DrawArc(c, mouth + 3f, -0.02f, Mathf.Pi + 0.02f, 30, AbacaLight, 7f);
        DrawArc(c, mouth - 1f, 0.08f, Mathf.Pi - 0.08f, 30, AbacaLine, 2f);

        // 8. Braided abaca drawstring over the gathered cloth, with a knot and two tassels.
        float cordR = mouth + 16f;
        DrawArc(c, cordR, Mathf.Pi + 0.26f, Mathf.Tau - 0.22f, 30, AbacaLine, 9f);
        DrawArc(c, cordR, Mathf.Pi + 0.26f, Mathf.Tau - 0.22f, 30, CordBase, 5f);
        Vector2 knot = c + new Vector2(Mathf.Cos(Mathf.Tau - 0.22f), Mathf.Sin(Mathf.Tau - 0.22f)) * cordR;
        Vector2 tasselA = knot + new Vector2(13f, 26f);
        Vector2 tasselB = knot + new Vector2(22f, 16f);
        DrawCapsule(knot, tasselA, 6f, CordDark);
        DrawCapsule(knot, tasselB, 6f, CordDark);
        DrawCapsule(knot, tasselA, 3.5f, CordBase);
        DrawCapsule(knot, tasselB, 3.5f, CordBase);
        DrawEllipse(tasselA + new Vector2(1f, 3f), 5f, 7f, CordDark);
        DrawEllipse(tasselA + new Vector2(1f, 3f), 3.5f, 5.5f, CordBase);
        DrawEllipse(tasselB + new Vector2(1f, 3f), 5f, 7f, CordDark);
        DrawEllipse(tasselB + new Vector2(1f, 3f), 3.5f, 5.5f, CordBase);
        DrawCircle(knot, 8f, AbacaLine);
        DrawCircle(knot, 6f, new Color(0.95f, 0.80f, 0.35f));

        DrawTextCentered("Purse", c.X, c.Y - outer - 8f, 18, new Color(0.95f, 0.92f, 0.84f));
    }

    // Shut pouch: a tied abaca sack (sako) with a banig band. It swells as the purse fills up.
    private void DrawClosedPurse(Rect2 r)
    {
        float cx = r.Position.X + r.Size.X * 0.5f;
        float top = r.Position.Y;
        Color ink = new Color(0.95f, 0.92f, 0.84f);
        Color hint = new Color(0.84f, 0.80f, 0.70f);
        float fill = Mathf.Clamp(purseCoins.Count / (float)PurseCapacity, 0f, 1f);

        DrawTextCentered("Purse", cx, top - 10f, 18, ink);

        // Body: a round sack that grows with the coins in it.
        float rx = 31f + 8f * fill;
        float ry = 25f + 9f * fill;
        Vector2 body = new Vector2(cx, top + 34f + ry);
        DrawEllipse(body, rx + 3f, ry + 3f, AbacaLine);
        DrawEllipse(body, rx, ry, AbacaBase);

        // Abaca weave rows.
        for (float y = body.Y - ry + 8f; y < body.Y + ry - 2f; y += 7f)
        {
            float dy = (y - body.Y) / ry;
            if (dy <= -0.9f || dy >= 0.9f) continue;
            float half = rx * Mathf.Sqrt(1f - dy * dy);
            DrawWeave(body.X - half + 2f, body.X + half - 2f, y, ((int)(y / 7f) & 1) == 0);
        }

        // Banig band across the belly.
        float bandDy = ry * 0.32f;
        float bandHalf = rx * Mathf.Sqrt(1f - (bandDy / ry) * (bandDy / ry)) - 2f;
        DrawEllipse(body + new Vector2(0f, bandDy), bandHalf, 6f, BanigRust);
        DrawEllipse(body + new Vector2(0f, bandDy), bandHalf - 2f, 2.5f, BanigCream);
        for (float x = -bandHalf + 8f; x < bandHalf - 8f; x += 8f)
        {
            DrawLine(body + new Vector2(x, bandDy - 3f), body + new Vector2(x + 3f, bandDy + 3f), BanigRust, 2f);
        }

        // Gathered top (three lobes) and the tied drawstring.
        Vector2 neck = new Vector2(cx, top + 22f);
        DrawEllipse(neck + new Vector2(-15f, 0f), 16f, 11f, AbacaLine);
        DrawEllipse(neck + new Vector2(15f, 0f), 16f, 11f, AbacaLine);
        DrawEllipse(neck, 18f, 12f, AbacaLine);
        DrawEllipse(neck + new Vector2(-15f, 1f), 14f, 9f, AbacaLight);
        DrawEllipse(neck + new Vector2(15f, 1f), 14f, 9f, AbacaLight);
        DrawEllipse(neck + new Vector2(0f, 1f), 16f, 10f, AbacaLight);

        float tieY = top + 32f;
        DrawCapsule(new Vector2(cx - 26f, tieY), new Vector2(cx + 26f, tieY), 9f, AbacaLine);
        DrawCapsule(new Vector2(cx - 25f, tieY), new Vector2(cx + 25f, tieY), 5f, CordBase);

        // Knot with two hanging tassels.
        DrawCircle(new Vector2(cx, tieY), 7f, AbacaLine);
        DrawCircle(new Vector2(cx, tieY), 5f, new Color(0.95f, 0.80f, 0.35f));
        Vector2 tasselA = new Vector2(cx - 11f, tieY + 16f);
        Vector2 tasselB = new Vector2(cx + 12f, tieY + 15f);
        DrawCapsule(new Vector2(cx - 2f, tieY + 4f), tasselA, 5f, CordDark);
        DrawCapsule(new Vector2(cx + 2f, tieY + 4f), tasselB, 5f, CordDark);
        DrawEllipse(tasselA + new Vector2(0f, 2f), 4f, 6f, CordDark);
        DrawEllipse(tasselB + new Vector2(0f, 2f), 4f, 6f, CordDark);

        DrawTextCentered("Click to open", cx, r.End.Y + 14f, 12, hint);
    }

    private void DrawMessages()
    {
        if (mode == PanelMode.Purse)
        {
            Color ink = new Color(0.95f, 0.92f, 0.84f);
            Color hint = new Color(0.84f, 0.80f, 0.70f);
            DrawTextCenteredOutlined("Drag a coin out: the ground keeps it, the river takes it.", w * 0.5f, 38f, 18, ink, 4);
            DrawTextCenteredOutlined("R: add 1 coin      E / Esc: close", w * 0.5f, 62f, 14, hint, 3);
            return;
        }

        if (mode == PanelMode.Table)
        {
            if (table.IsPaid) DrawTextCentered("Paid!  Press R to play again.", w * 0.5f, h - 18f, 22, new Color(0.70f, 0.95f, 0.55f));
            else if (table.InBoxTotal > table.Price) DrawTextCentered("Too much. Drag a coin back to the purse.", w * 0.5f, h - 18f, 22, new Color(1f, 0.62f, 0.45f));
            return;
        }

        int price = hub != null ? TestSubjects.RecruitPrice : 0;
        if (recruitPaid) DrawTextCentered("Paid!  The newcomer joins your town.", w * 0.5f, h - 18f, 22, new Color(0.70f, 0.95f, 0.55f));
        else if (hand.Total > price) DrawTextCentered("Too much. Drag a coin back to the purse.", w * 0.5f, h - 18f, 22, new Color(1f, 0.62f, 0.45f));
    }

    // Flat ellipse on screen (scale the canvas to a circle).
    private void DrawEllipse(Vector2 center, float rx, float ry, Color color)
    {
        DrawSetTransform(center, 0f, new Vector2(1f, ry / rx));
        DrawCircle(Vector2.Zero, rx, color);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    // Rounded bar between two points (a finger, a thumb, a sleeve): line plus round ends.
    private void DrawCapsule(Vector2 a, Vector2 b, float width, Color color)
    {
        DrawLine(a, b, color, width);
        DrawCircle(a, width * 0.5f, color);
        DrawCircle(b, width * 0.5f, color);
    }

    // Open hand held out for coins, palm up: grey sleeve (like the Kababayan shirt), wrist,
    // four fingers and a thumb behind the palm, then the palm ellipse on top.
    private void DrawHand(Vector2 pc)
    {
        Color skin = new Color(0.87f, 0.67f, 0.52f);
        Color crease = new Color(0.75f, 0.54f, 0.40f);
        Color line = new Color(0.30f, 0.19f, 0.12f);
        Color sleeve = new Color(0.50f, 0.52f, 0.55f);
        Color cuff = new Color(0.38f, 0.40f, 0.43f);

        // Sleeve going down to the panel edge, then the wrist.
        DrawRect(new Rect2(pc.X - 36f, pc.Y + 82f, 72f, 26f), line);
        DrawRect(new Rect2(pc.X - 34f, pc.Y + 84f, 68f, 22f), sleeve);
        DrawRect(new Rect2(pc.X - 32f, pc.Y + 87f, 64f, 5f), cuff);
        DrawRect(new Rect2(pc.X - 26f, pc.Y + 44f, 52f, 46f), line);
        DrawRect(new Rect2(pc.X - 24f, pc.Y + 46f, 48f, 44f), skin);

        // Fingers behind the palm: index, middle, ring, pinky.
        float[] fx = { -62f, -22f, 18f, 55f };
        float[] fy = { -88f, -102f, -96f, -78f };
        for (int i = 0; i < 4; i++)
        {
            Vector2 top = new Vector2(pc.X + fx[i], pc.Y + fy[i]);
            Vector2 bottom = new Vector2(pc.X + fx[i], pc.Y - 12f);
            DrawCapsule(top, bottom, 38f, line);
            DrawCapsule(top, bottom, 33f, skin);
        }

        // Thumb on the left side.
        Vector2 thumbA = new Vector2(pc.X - 70f, pc.Y + 10f);
        Vector2 thumbB = new Vector2(pc.X - 108f, pc.Y - 10f);
        DrawCapsule(thumbA, thumbB, 36f, line);
        DrawCapsule(thumbA, thumbB, 31f, skin);

        // Palm: flat ellipse, wider than tall, with a dark rim.
        DrawEllipse(pc, HandCoins.PalmA + 2.5f, HandCoins.PalmB * HandCoins.Squash + 2.5f, line);
        DrawEllipse(pc, HandCoins.PalmA, HandCoins.PalmB * HandCoins.Squash, skin);

        // Two palm creases.
        DrawLine(new Vector2(pc.X - 44f, pc.Y - 18f), new Vector2(pc.X + 20f, pc.Y - 6f), crease, 2f);
        DrawLine(new Vector2(pc.X - 10f, pc.Y + 14f), new Vector2(pc.X + 46f, pc.Y + 4f), crease, 2f);
    }

    // A coin lying on the palm: the same pixel coin sprite as the world coins, lying flat on the
    // palm plane (squashed like the palm), with a shadow and the value number. Z lifts it above
    // the palm during a hop; the spin frames turn the coin.
    private void DrawHandCoin(HandCoins.HandCoin c)
    {
        Vector2 ground = HandCoins.CoinScreen(HandPalmCenter, c.Floor);
        Vector2 p = ground - new Vector2(0f, c.Z);
        float lift = Mathf.Min(c.Z / 50f, 0.6f);
        float r = HandCoins.CoinR;

        // Shadow on the palm: smaller and fainter while the coin is in the air.
        DrawEllipse(ground, r * (1f - 0.3f * lift), r * HandCoins.Squash * (1f - 0.3f * lift),
            new Color(0.20f, 0.12f, 0.06f, 0.35f * (1f - lift)));

        if (coinSheet != null)
        {
            int row = c.Value switch { 1 => 0, 5 => 1, 10 => 2, _ => 3 };
            int frame = Mathf.Wrap(Mathf.FloorToInt(c.Flip / Mathf.Tau * SpinFrames + 0.5f), 0, SpinFrames);
            Rect2 src = new Rect2(frame * SpinCell, row * SpinCell, SpinCell, SpinCell);
            float cell = CoinCellPerPx * r;
            // Same plane transform as the palm: squash y by Squash.
            DrawSetTransform(p, 0f, new Vector2(1f, HandCoins.Squash));
            DrawTextureRectRegion(coinSheet, new Rect2(-cell * 0.5f, -cell * 0.5f, cell, cell), src);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        if (Mathf.Abs(Mathf.Cos(c.Flip)) > 0.55f)
        {
            string text = c.Value.ToString();
            int font = c.Value >= 10 ? 12 : 14;
            Font f = ThemeDB.FallbackFont;
            Vector2 size = f.GetStringSize(text, HorizontalAlignment.Left, -1, font);
            DrawString(f, new Vector2(p.X - size.X * 0.5f, p.Y + font * 0.36f), text,
                HorizontalAlignment.Left, -1, font, new Color(0.16f, 0.11f, 0.06f));
        }
    }

    // Recruit hand panel on the right side of the screen: title, price, hand, status, hints.
    private void DrawHandPanel()
    {
        Rect2 panel = HandPanel;
        float cx = panel.Position.X + panel.Size.X * 0.5f;
        float y0 = panel.Position.Y;

        // Wooden panel frame, same as the table panel.
        DrawRect(panel.Grow(3f), new Color(0.18f, 0.11f, 0.06f));
        DrawRect(panel, new Color(0.42f, 0.28f, 0.15f));
        DrawRect(panel.Grow(-4f), new Color(0.27f, 0.18f, 0.10f));

        DrawTextCentered("Recruit Kababayan", cx, y0 + 36f, 24, new Color(1f, 0.90f, 0.62f));
        int price = hub != null ? TestSubjects.RecruitPrice : 0;
        DrawTextCentered("Price: " + price, cx, y0 + 62f, 17, new Color(1f, 0.88f, 0.45f));

        Vector2 pc = HandPalmCenter;
        DrawHand(pc);
        foreach (HandCoins.HandCoin c in hand.Coins) DrawHandCoin(c);

        Color ink = new Color(0.95f, 0.92f, 0.84f);
        if (recruitPaid) DrawTextCentered("Paid!", cx, y0 + 330f, 24, new Color(0.70f, 0.95f, 0.55f));
        else DrawTextCentered("In hand: " + hand.Total + " / " + price, cx, y0 + 330f, 22, ink);

        Color hint = new Color(0.84f, 0.80f, 0.70f);
        DrawTextCentered("Drag a coin onto the hand. Throw hard to bounce it.", cx, y0 + 354f, 12, hint);
        DrawTextCentered("R: reset      E / Esc: close", cx, y0 + 374f, 12, hint);
    }

    public override void _Draw()
    {
        if (IsOpen)
        {
            if (mode == PanelMode.Table) DrawPanel();
            else if (mode == PanelMode.Recruit) DrawHandPanel();
            if (purseOpen) DrawOpenPouch();
            else DrawClosedPurse(closedPouchRect);
            if (mode == PanelMode.Purse) DrawPouchCloseBadge();
            DrawMessages();
        }
        else
        {
            if (purseOpen) DrawOpenPouch();
            else DrawClosedPurse(closedPouchRect);
            if (table != null && table.PlayerNear) DrawPrompt();
        }

        // Held coin on top of everything, in screen pixels.
        if (held != null) DrawCoinSprite(held.Pos, held.Value, DragRadius, 0f, 0f);
    }
}
