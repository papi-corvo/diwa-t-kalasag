using Godot;
using System.Collections.Generic;

// HUD for the store table, drawn in screen pixels (sharp text, no world scaling):
// - Near the table, a screen-pixel label with a small pointer sits right above the world box:
//   "E: Pay at the table" (crisp text, pinned to the table, never drawn in the zoomed world).
// - Press E: the table panel pops up on the right side of the screen in a top-down isometric view,
//   and the purse on the left edge. The table is now active and takes coins. The player cannot walk while open.
// - Drag a coin from the purse into the box. The mouse speed at release becomes the throw:
//   a fast throw slides, bounces off the box walls, hops and flips; a slow drop just settles.
// - Drag a box coin back to the purse to take it back.  E or Esc closes the panel.  R resets.
// - Recruit mode (hand panel): near a Kababayan, E opens the same purse and a panel with an
//   open hand instead of the table. Drag coins onto the hand (HandCoins does the palm physics).
//   Exact price pays the newcomer: the coins leave with them and TestSubjects.Recruit runs.
public partial class Purse : Control
{
    [Export] public NodePath TablePath { get; set; } = new NodePath("../../YSort/TestSubjects/StoreTable");
    [Export] public NodePath PlayerPath { get; set; } = new NodePath("../../YSort/TestPlayer");
    [Export] public NodePath SubjectsPath { get; set; } = new NodePath("../../YSort/TestSubjects");

    private const float PurseRadius = 15f; // purse coin radius, screen px
    private const float DragRadius = 16f; // held coin radius, screen px
    private const float ThrowScale = 0.55f; // mouse speed -> throw speed (floor px per screen px)
    private const float HandPanelW = 372f; // recruit hand panel, same size as the table panel
    private const float HandPanelH = 400f;
    private const float PalmY = 190f; // palm center below the hand panel top, screen px
    private const float RecruitPaidDelay = 0.5f; // seconds the paid hand shows before the panel closes
    private const int Cols = 3;
    private const int GridX = 38; // first coin, from the purse rect left edge
    private const int GridY = 62; // first coin, from the purse rect top edge
    private const int GridStep = 40;

    private sealed class PurseCoin
    {
        public int Value;
        public int Slot; // 0..8 in the 3x3 pouch grid
    }

    private enum PanelMode { None, Table, Recruit }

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
    private readonly List<PurseCoin> purseCoins = new();
    private readonly HandCoins hand = new();
    private Held held;
    private Vector2 lastHeldPos;
    private float w;
    private float h;
    private Rect2 purseRect;
    private Vector2 lastSize;
    private PanelMode mode = PanelMode.None;
    private Npc recruitTarget;
    private bool recruitPaid;
    private float paidTimer;

    public bool IsOpen { get; private set; }
    public bool IsRecruitOpen => IsOpen && mode == PanelMode.Recruit;
    public Rect2 PurseRect => purseRect;
    public int CoinsInPurse => purseCoins.Count;

    public override void _Ready()
    {
        table = GetNodeOrNull<StoreTable>(TablePath);
        if (table == null) GD.PushWarning("Purse: StoreTable not found at " + TablePath);
        player = GetNodeOrNull<PLayerMovement>(PlayerPath);
        hub = GetNodeOrNull<TestSubjects>(SubjectsPath);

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
        purseRect = new Rect2(16f, h * 0.5f - 85f, 160f, 170f);
        table?.SetScreenSize(size);
    }

    // Values in the purse: 1, 1, 1, 5, 5, 5, 10, 10, 25 (total 63).
    public void ResetGame()
    {
        held = null;
        purseCoins.Clear();
        int[] values = { 1, 1, 1, 5, 5, 5, 10, 10, 25 };
        for (int i = 0; i < values.Length; i++)
        {
            purseCoins.Add(new PurseCoin { Value = values[i], Slot = i });
        }
        hand.Clear();
        recruitPaid = false;
        table?.ResetTable();
        QueueRedraw();
    }

    // Open the table panel: the table is active and takes coins. Freeze the player.
    public void Open()
    {
        if (table == null || IsOpen) return;
        mode = PanelMode.Table;
        IsOpen = true;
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
        if (player != null) player.Frozen = false;
        QueueRedraw();
    }

    // Put every coin lying on the hand back into the purse.
    private void ReturnHandToPurse()
    {
        foreach (HandCoins.HandCoin c in hand.Coins)
        {
            purseCoins.Add(new PurseCoin { Value = c.Value, Slot = NextFreeSlot() });
        }
        hand.Clear();
    }

    // Hand panel rectangle on the right side of the screen, same place and size as the table panel.
    private Rect2 HandPanel => new Rect2(w - 16f - HandPanelW, h * 0.5f - HandPanelH * 0.5f, HandPanelW, HandPanelH);

    // Center of the open palm on screen.
    private Vector2 HandPalmCenter => new Vector2(HandPanel.Position.X + HandPanelW * 0.5f, HandPanel.Position.Y + PalmY);

    private Vector2 PurseSlotPos(int slot)
    {
        int col = slot % Cols;
        int row = slot / Cols;
        return new Vector2(purseRect.Position.X + GridX + col * GridStep, purseRect.Position.Y + GridY + row * GridStep);
    }

    private int NextFreeSlot()
    {
        for (int s = 0; s < 9; s++)
        {
            bool used = false;
            foreach (PurseCoin c in purseCoins)
            {
                if (c.Slot == s) { used = true; break; }
            }
            if (!used) return s;
        }
        return 0;
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.R && IsOpen)
        {
            if (mode == PanelMode.Table) ResetGame();
            else if (!recruitPaid)
            {
                held = null;
                ReturnHandToPurse();
                QueueRedraw();
            }
        }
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
    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        ApplySize(Size);
        if (table == null) return;

        // Mouse speed while dragging a coin: smoothed over the last frames.
        if (held != null && dt > 0f)
        {
            Vector2 instant = (held.Pos - lastHeldPos) / dt;
            held.Vel = held.Vel.Lerp(instant, 0.45f);
            lastHeldPos = held.Pos;
        }

        bool interact = Input.IsActionJustPressed("Interact");
        bool cancel = Input.IsActionJustPressed("ui_cancel");
        if (IsOpen)
        {
            if (mode == PanelMode.Table)
            {
                if (interact || cancel) Close();
                if (table.BoxMoving) QueueRedraw(); // box coins are sliding, hopping or flipping
            }
            else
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
            return;
        }

        if (interact && table.PlayerNear)
        {
            Open();
        }
        else if (interact && hub != null)
        {
            Npc target = hub.RecruitTarget;
            if (target != null) OpenRecruit(target);
        }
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
        if (c.FromBox) table?.AddCoin(c.Value, c.RestFloor, Vector2.Zero);
        else if (c.FromHand) hand.AddCoin(c.Value, c.RestFloor, Vector2.Zero);
        else if (c.Coin != null) purseCoins.Add(c.Coin);
    }

    // Mouse (only while the table is open): press picks a box coin or a purse coin,
    // motion drags it, release puts it in the box if the mouse is over the box on screen.
    public override void _GuiInput(InputEvent @event)
    {
        if (!IsOpen) return;
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed) Pick(mb.Position);
            else Drop(mb.Position);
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
        if (table == null || (mode == PanelMode.Table && table.IsPaid)) return;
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

        // 2. A coin in the purse (top of the pouch first: last drawn is picked first).
        for (int i = purseCoins.Count - 1; i >= 0; i--)
        {
            PurseCoin c = purseCoins[i];
            if (PurseSlotPos(c.Slot).DistanceTo(pos) <= PurseRadius + 3f)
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
            else if (c.FromHand)
            {
                // A hand coin let go outside the hand: back to the purse if dropped on it,
                // otherwise it goes back where it rested on the palm.
                if (purseRect.HasPoint(pos)) purseCoins.Add(new PurseCoin { Value = c.Value, Slot = NextFreeSlot() });
                else hand.AddCoin(c.Value, c.RestFloor, Vector2.Zero);
            }
            else
            {
                // A purse coin let go outside the hand stays in the purse.
                if (c.Coin != null) purseCoins.Add(c.Coin);
            }
            QueueRedraw();
            return;
        }

        if (table != null && table.ScreenToBoxFloor(pos, out Vector2 floor))
        {
            // Landed in the box on the table: the drag speed becomes the throw.
            Vector2 floorVel = table.ScreenDeltaToBoxDelta(c.Vel) * ThrowScale;
            table.AddCoin(c.Value, floor, floorVel);
        }
        else if (purseRect.HasPoint(pos) || !c.FromBox)
        {
            // Back in the purse: dropped on the purse, or a purse coin let go somewhere else.
            if (c.FromBox) purseCoins.Add(new PurseCoin { Value = c.Value, Slot = NextFreeSlot() });
            else if (c.Coin != null) purseCoins.Add(c.Coin);
        }
        else
        {
            // A box coin let go outside the box and outside the purse goes back where it rested.
            table.AddCoin(c.Value, c.RestFloor, Vector2.Zero);
        }
        QueueRedraw();
    }

    private static Color CoinColor(int value, out Color rim)
    {
        switch (value)
        {
            case 1: rim = new Color(0.56f, 0.34f, 0.18f); return new Color(0.78f, 0.50f, 0.30f); // copper
            case 5: rim = new Color(0.55f, 0.58f, 0.63f); return new Color(0.80f, 0.82f, 0.86f); // silver
            case 10: rim = new Color(0.64f, 0.48f, 0.22f); return new Color(0.88f, 0.72f, 0.38f); // brass
            default: rim = new Color(0.70f, 0.54f, 0.18f); return new Color(0.96f, 0.82f, 0.35f); // gold
        }
    }

    // Round coin in the purse or in the hand (screen px).
    private void DrawCoin(Vector2 pos, int value, float r)
    {
        Color face = CoinColor(value, out Color rim);
        DrawCircle(pos, r, rim);
        DrawCircle(pos, r - (r > 15f ? 3f : 2f), face);

        string text = value.ToString();
        int font = value >= 10 ? 12 : 14;
        Font f = ThemeDB.FallbackFont;
        Vector2 size = f.GetStringSize(text, HorizontalAlignment.Left, -1, font);
        DrawString(f, new Vector2(pos.X - size.X * 0.5f, pos.Y + font * 0.36f), text,
            HorizontalAlignment.Left, -1, font, new Color(0.16f, 0.11f, 0.06f));
    }

    // Flat ellipse lying on the table plane: a circle squashed by minor and tilted to the floor x axis.
    private void DrawIsoEllipse(Vector2 center, float radius, float minor, Color color)
    {
        DrawSetTransform(center, StoreTable.IsoAngle, new Vector2(1f, minor));
        DrawCircle(Vector2.Zero, radius, color);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    // A box coin on the table floor: shadow, coin (squashed while it flips), value number.
    // Z lifts it above the floor during a hop; |cos(Flip)| is 1 flat and 0 edge-on.
    private void DrawBoxCoin(StoreTable.BoxCoin c)
    {
        Vector2 ground = table.BoxToScreen(c.Floor);
        Vector2 p = ground - new Vector2(0f, c.Z);
        float k = Mathf.Abs(Mathf.Cos(c.Flip));

        // Shadow on the box floor: smaller and fainter while the coin is in the air.
        float lift = Mathf.Min(c.Z / 50f, 0.6f);
        DrawIsoEllipse(ground, StoreTable.CoinR * (1f - 0.3f * lift), StoreTable.IsoFlat,
            new Color(0f, 0f, 0f, 0.35f * (1f - lift)));

        Color face = CoinColor(c.Value, out Color rim);
        float minor = StoreTable.IsoFlat * Mathf.Max(k, 0.10f);
        DrawIsoEllipse(p, StoreTable.CoinR, minor, rim);
        DrawIsoEllipse(p, StoreTable.CoinR - 2.2f, minor, face);

        if (k > 0.35f)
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

        DrawTextCenteredOutlined("E: Pay at the table", p.X, p.Y - 20f, 18, gold, 5);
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

    // Small leather purse on the left edge of the screen.
    private void DrawPurse()
    {
        Color ink = new Color(0.95f, 0.92f, 0.84f);
        DrawRect(purseRect.Grow(3f), new Color(0.18f, 0.11f, 0.06f));
        DrawRect(purseRect, new Color(0.50f, 0.31f, 0.17f));
        DrawRect(new Rect2(purseRect.Position.X, purseRect.Position.Y, purseRect.Size.X, 24f), new Color(0.40f, 0.24f, 0.12f));
        DrawCircle(new Vector2(purseRect.Position.X + purseRect.Size.X * 0.5f, purseRect.Position.Y + 24f), 7f, new Color(0.95f, 0.80f, 0.35f));
        DrawTextCentered("Purse", purseRect.Position.X + purseRect.Size.X * 0.5f, purseRect.Position.Y - 9f, 18, ink);

        foreach (PurseCoin c in purseCoins) DrawCoin(PurseSlotPos(c.Slot), c.Value, PurseRadius);
    }

    private void DrawMessages()
    {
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

    // A coin lying on the palm: shadow, coin (squashed while it flips), value number.
    // Z lifts it above the palm during a hop; |cos(Flip)| is 1 flat and 0 edge-on.
    private void DrawHandCoin(HandCoins.HandCoin c)
    {
        Vector2 ground = HandCoins.CoinScreen(HandPalmCenter, c.Floor);
        Vector2 p = ground - new Vector2(0f, c.Z);
        float k = Mathf.Abs(Mathf.Cos(c.Flip));
        float lift = Mathf.Min(c.Z / 50f, 0.6f);
        float r = HandCoins.CoinR;

        // Shadow on the palm: smaller and fainter while the coin is in the air.
        DrawEllipse(ground, r * (1f - 0.3f * lift), r * HandCoins.Squash * (1f - 0.3f * lift),
            new Color(0.20f, 0.12f, 0.06f, 0.35f * (1f - lift)));

        Color face = CoinColor(c.Value, out Color rim);
        float minor = HandCoins.Squash * Mathf.Max(k, 0.10f);
        DrawEllipse(p, r, r * minor, rim);
        DrawEllipse(p, r - 2.5f, (r - 2.5f) * minor, face);

        if (k > 0.35f)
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
        if (table == null) return;

        if (IsOpen)
        {
            if (mode == PanelMode.Table) DrawPanel();
            else DrawHandPanel();
            DrawPurse();
            DrawMessages();
        }
        else if (table.PlayerNear)
        {
            DrawPrompt();
        }

        // Held coin on top of everything, in screen pixels.
        if (held != null) DrawCoin(held.Pos, held.Value, DragRadius);
    }
}
