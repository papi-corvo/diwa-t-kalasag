using Godot;
using System.Collections.Generic;

// HUD/Craft: the craft menu (at the stone), the teach menu (near a free Kababayan) and the
// tool minigames. Drawn in screen pixels on the right side, in the same wooden panel style as
// the purse panels. CraftGame is the shared base; each tool has one minigame:
// Pukpok -> PandayGame, Asarol -> PaghasaGame, Sibat -> PaninimbangGame.
// E / Esc are handled by Purse (the E owner); this Control handles the mouse and Space.
public partial class CraftPanel : Control
{
    private const float PanelW = 372f; // same width and place as the purse hand panel
    private const float PanelH = 400f; // smallest panel height (menus grow with more rows)
    private const float RowH = 46f;          // menu row height, screen px
    private const float SuccessDelay = 1.2f; // seconds the success line shows before the panel closes

    private enum Mode { None, CraftMenu, TeachMenu, Game }
    private enum RowKind { Craft, Teach, Order }

    private struct MenuEntry
    {
        public ToolDef Def;
        public RowKind Kind;
    }

    private TestSubjects hub;
    private PLayerMovement player;

    private Mode mode = Mode.None;
    private Npc student;       // villager in a lesson, or null at the stone
    private ToolId gameTool;
    private CraftGame game;
    private bool applied;      // the win was paid and applied
    private string successLine = "";
    private float successTimer;
    private string notice = ""; // menu line (for example not enough coins)
    private float noticeTimer;

    public bool IsOpen => mode != Mode.None;

    // Panel center x and top y in screen px (minigames use them for pointer math).
    public float CenterX => PanelRect.Position.X + PanelRect.Size.X * 0.5f;
    public float TopY => PanelRect.Position.Y;

    // Panel rect in screen px, on the right side. Menus grow taller for many rows.
    private Rect2 PanelRect
    {
        get
        {
            float h = PanelH;
            if (mode == Mode.CraftMenu || mode == Mode.TeachMenu)
            {
                int rows = MenuRows().Count;
                h = Mathf.Max(PanelH, 110f + rows * RowH + 68f);
            }
            return new Rect2(Size.X - 16f - PanelW, Size.Y * 0.5f - h * 0.5f, PanelW, h);
        }
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore; // takes the mouse only while a panel is open
        hub = GetNodeOrNull<TestSubjects>("../../YSort/TestSubjects");
        player = GetNodeOrNull<PLayerMovement>("../../YSort/TestPlayer");
    }

    // E at the craft stone: the craft menu.
    public void OpenCraftMenu()
    {
        mode = Mode.CraftMenu;
        student = null;
        ResetGame();
        Begin();
    }

    // E on a teachable joined Kababayan: the teach menu for him.
    public void OpenTeachMenu(Npc npc)
    {
        if (npc == null) return;
        mode = Mode.TeachMenu;
        student = npc;
        ResetGame();
        Begin();
    }

    private void ResetGame()
    {
        game = null;
        applied = false;
        successLine = "";
        successTimer = 0f;
        notice = "";
        noticeTimer = 0f;
    }

    private void Begin()
    {
        if (player != null) player.Frozen = true;
        MouseFilter = MouseFilterEnum.Stop; // take mouse clicks from the purse while open
        QueueRedraw();
    }

    // Pick a tool from the open menu and start its minigame. False when the row is not available.
    public bool PickTool(ToolId tool)
    {
        if (mode != Mode.CraftMenu && mode != Mode.TeachMenu) return false;
        ToolDef def = ToolDefs.Get(tool);
        if (def == null) return false;
        if (mode == Mode.TeachMenu && (student == null || !hub.CanTeach(student, tool))) return false;
        if (!hub.CanPay(def.Cost))
        {
            notice = $"Kulang ang barya. Kailangan ng {def.Cost}.";
            noticeTimer = 1.2f;
            QueueRedraw();
            return false;
        }

        gameTool = tool;
        game = CreateGame(def);
        if (game == null) return false;
        mode = Mode.Game;
        applied = false;
        successLine = "";
        successTimer = 0f;
        notice = "";
        if (student != null) hub.BeginLesson(student); // the student walks to the stone and watches
        QueueRedraw();
        return true;
    }

    // One minigame per tool (plan 3.3).
    private static CraftGame CreateGame(ToolDef def)
    {
        switch (def.Id)
        {
            case ToolId.Pukpok: return new PandayGame(def);
            case ToolId.Asarol: return new PaghasaGame(def);
            case ToolId.Sibat: return new PaninimbangGame(def);
            default: return null;
        }
    }

    // Probe hook: finish the running minigame as a win or cool the work out (plan 7.6).
    public void DebugSkip(bool ok)
    {
        if (mode != Mode.Game || game == null || applied) return;
        if (ok) game.DebugWin(this);
        else game.DebugCoolOut(this);
        QueueRedraw();
    }

    // Close the panel (E, Esc, or after the success line). A lesson that did not finish is
    // dropped free: no coins lost, the villager learns nothing and stops watching.
    public void Close()
    {
        if (!IsOpen) return;
        if (student != null)
        {
            hub.EndLesson(student);
            student = null;
        }
        mode = Mode.None;
        ResetGame();
        MouseFilter = MouseFilterEnum.Ignore;
        if (player != null) player.Frozen = false;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!IsOpen) return;
        float dt = (float)delta;
        if (noticeTimer > 0f)
        {
            noticeTimer = Mathf.Max(0f, noticeTimer - dt);
            if (noticeTimer <= 0f) notice = "";
        }
        if (mode == Mode.Game && game != null)
        {
            if (!applied)
            {
                game.Tick(dt, this);
                if (game.Finished) ApplyWin();
            }
            else
            {
                successTimer -= dt;
                if (successTimer <= 0f) Close();
            }
        }
        QueueRedraw();
    }

    // Win, once: pay and apply through the hub, then show the line for a moment.
    private void ApplyWin()
    {
        bool byHand = student == null;
        if (!hub.FinishCraft(gameTool, byHand, student))
        {
            Close(); // cannot pay: nothing changes, no coins lost
            return;
        }
        applied = true;
        successTimer = SuccessDelay;
        ToolDef def = ToolDefs.Get(gameTool);
        successLine = byHand ? $"Alam mo: {def.Name}" : $"Alam: {def.Name}";
        student = null; // the lesson ended inside FinishCraft
    }

    // Click or Space: strike.
    private void Strike()
    {
        if (mode != Mode.Game || game == null || applied) return;
        game.Strike(this);
        QueueRedraw();
    }

    // Called by the game on each good hit: the student hops when a strike lands.
    public void Landed()
    {
        if (student != null) student.Cheer();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!IsOpen) return;
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (mode == Mode.Game && game != null && !applied)
            {
                if (mb.Pressed) game.PointerDown(this, mb.Position);
                else game.PointerUp(this, mb.Position);
            }
            else if (mb.Pressed && (mode == Mode.CraftMenu || mode == Mode.TeachMenu))
            {
                PickRowAt(mb.Position);
            }
        }
        else if (@event is InputEventMouseMotion mm && mode == Mode.Game && game != null && !applied)
        {
            game.PointerMove(this, mm.Position);
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!IsOpen || mode != Mode.Game) return;
        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Space)
        {
            Strike();
        }
    }

    // Menu rows. Craft lists every tool in the table; with a built Pandayan it also lists
    // "Ipagawa" copies for each tool a free villager knows (plan 3.6). Teach lists the tools
    // the player knows and this villager does not know.
    private List<MenuEntry> MenuRows()
    {
        var rows = new List<MenuEntry>();
        if (mode == Mode.CraftMenu)
        {
            foreach (ToolDef d in ToolDefs.All)
            {
                rows.Add(new MenuEntry { Def = d, Kind = RowKind.Craft });
                if (hub != null && hub.CanRequestCopy(d.Id))
                    rows.Add(new MenuEntry { Def = d, Kind = RowKind.Order });
            }
        }
        else if (mode == Mode.TeachMenu && student != null)
        {
            foreach (ToolDef d in ToolDefs.All)
            {
                if (hub.PlayerKnows(d.Id) && !hub.Knows(student, d.Id))
                    rows.Add(new MenuEntry { Def = d, Kind = RowKind.Teach });
            }
        }
        return rows;
    }

    private static Rect2 RowRect(Rect2 panel, int index)
    {
        return new Rect2(panel.Position.X + 24f, panel.Position.Y + 110f + index * RowH, PanelW - 48f, RowH - 8f);
    }

    private void PickRowAt(Vector2 pos)
    {
        Rect2 panel = PanelRect;
        List<MenuEntry> rows = MenuRows();
        for (int i = 0; i < rows.Count; i++)
        {
            if (!RowRect(panel, i).HasPoint(pos)) continue;
            if (rows[i].Kind == RowKind.Order) RequestCopy(rows[i].Def);
            else PickTool(rows[i].Def.Id);
            return;
        }
    }

    // "Ipagawa" row: ask the Pandayan for a copy. Coins are paid when the copy is done.
    private void RequestCopy(ToolDef def)
    {
        if (hub == null) return;
        if (!hub.CanPay(def.Cost))
        {
            notice = $"Kulang ang barya. Kailangan ng {def.Cost}.";
            noticeTimer = 1.2f;
            QueueRedraw();
            return;
        }
        if (!hub.RequestCopy(def.Id))
        {
            notice = "Hindi maipagawa.";
            noticeTimer = 1.2f;
            QueueRedraw();
            return;
        }
        notice = $"Ipapagawa: {def.Name}.";
        noticeTimer = 1.4f;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!IsOpen) return;
        Rect2 panel = PanelRect;
        if (mode == Mode.Game && game != null)
        {
            string subtitle = student != null
                ? $"Turuan: {game.ToolName} ({game.Cost})"
                : $"Gawa {game.ToolName} ({game.Cost})";
            game.Draw(this, panel, subtitle, applied ? successLine : "");
            return;
        }
        DrawMenu(panel);
    }

    private void DrawMenu(Rect2 panel)
    {
        float cx = panel.Position.X + panel.Size.X * 0.5f;
        float y0 = panel.Position.Y;
        float bottom = panel.Position.Y + panel.Size.Y;
        DrawWoodFrame(panel);
        string title = mode == Mode.CraftMenu ? "Gawa ng Kagamitan" : "Turuan si Kababayan";
        Text(title, cx, y0 + 36f, 24, new Color(1f, 0.90f, 0.62f));
        string sub = mode == Mode.CraftMenu ? "Bato sa Siga" : "Pumili ng ituturo";
        Text(sub, cx, y0 + 62f, 14, new Color(0.84f, 0.80f, 0.70f));

        List<MenuEntry> rows = MenuRows();
        if (rows.Count == 0)
        {
            string empty = mode == Mode.TeachMenu ? "Wala pang alam na ituturo." : "Wala pang kagamitan.";
            Text(empty, cx, y0 + 150f, 18, new Color(0.95f, 0.92f, 0.84f));
        }
        for (int i = 0; i < rows.Count; i++)
        {
            MenuEntry e = rows[i];
            ToolDef d = e.Def;
            Rect2 r = RowRect(panel, i);
            bool allowed = hub != null && hub.CanPay(d.Cost);
            if (e.Kind == RowKind.Teach && allowed && student != null) allowed = hub.CanTeach(student, d.Id);
            Fill(r, new Color(0.18f, 0.11f, 0.06f));
            Fill(r.Grow(-2f), allowed ? new Color(0.40f, 0.27f, 0.14f) : new Color(0.26f, 0.19f, 0.12f));
            string row = e.Kind switch
            {
                RowKind.Craft => $"Gawa {d.Name} ({d.Cost})",
                RowKind.Teach => $"Turuan: {d.Name} ({d.Cost})",
                _ => $"Ipagawa {d.Name} ({d.Cost})"
            };
            Color ink = allowed ? new Color(1f, 0.92f, 0.62f) : new Color(0.55f, 0.51f, 0.45f);
            Text(row, cx, r.Position.Y + 26f, 18, ink);
        }
        if (notice != "")
            Text(notice, cx, bottom - 48f, 15, new Color(1f, 0.62f, 0.45f));
        Color hint = new Color(0.84f, 0.80f, 0.70f);
        Text("Click a row to start.      E / Esc: close", cx, bottom - 18f, 12, hint);
    }

    // ---- Draw helpers for the panel and the minigames (screen px) ----

    public void DrawWoodFrame(Rect2 panel)
    {
        DrawRect(panel.Grow(3f), new Color(0.18f, 0.11f, 0.06f));
        DrawRect(panel, new Color(0.42f, 0.28f, 0.15f));
        DrawRect(panel.Grow(-4f), new Color(0.27f, 0.18f, 0.10f));
    }

    public void Fill(Rect2 r, Color c) => DrawRect(r, c);

    public void Outline(Rect2 r, Color c, float width) => DrawRect(r, c, false, width);

    public void Text(string text, float cx, float y, int fontSize, Color color)
    {
        Font f = ThemeDB.FallbackFont;
        Vector2 size = f.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        DrawString(f, new Vector2(cx - size.X * 0.5f, y), text, HorizontalAlignment.Left, -1, fontSize, color);
    }

    public void Line(Vector2 a, Vector2 b, Color c, float width) => DrawLine(a, b, c, width);

    public void Circle(Vector2 center, float radius, Color c) => DrawCircle(center, radius, c);

    public void Poly(Vector2[] pts, Color c) => DrawColoredPolygon(pts, c);
}

// Shared base for the craft minigames (docs/MECHANICS_EXPANSION_PLAN.md 3.3).
// It owns the panel frame, title, progress pips, hit/miss feedback and the success line.
// Each minigame only adds its own TickGame, DrawInner, pointer handling and hint.
public abstract class CraftGame
{
    public ToolId Tool { get; }
    public string ToolName { get; }
    public string Title { get; }
    public int Cost { get; }
    public int NeedHits { get; }  // good hits that finish one copy
    public int MaxMisses { get; } // misses that cool the work out and restart the same game free
    public int Hits { get; protected set; }
    public int Misses { get; protected set; }
    public bool Finished { get; protected set; }
    public string Message { get; protected set; } = ""; // short feedback line under the bar
    public float MessageTimer { get; protected set; }
    protected float StrikeLock; // seconds before the next strike counts

    protected CraftGame(ToolDef def, string title, int needHits, int maxMisses)
    {
        Tool = def.Id;
        ToolName = def.Name;
        Cost = def.Cost;
        Title = title;
        NeedHits = needHits;
        MaxMisses = maxMisses;
    }

    // Progress pips under the art. Games that draw their own bar turn them off.
    protected virtual bool ShowPips => true;

    // Pointer hooks from CraftPanel. A press strikes by default (click or Space games).
    public virtual void PointerDown(CraftPanel panel, Vector2 pos) { Strike(panel); }

    public virtual void PointerUp(CraftPanel panel, Vector2 pos) { }

    public virtual void PointerMove(CraftPanel panel, Vector2 pos) { }

    // Base tick: timers and the message line, then the minigame.
    public void Tick(float dt, CraftPanel panel)
    {
        if (Finished) return;
        StrikeLock = Mathf.Max(0f, StrikeLock - dt);
        if (MessageTimer > 0f)
        {
            MessageTimer = Mathf.Max(0f, MessageTimer - dt);
            if (MessageTimer <= 0f) Message = "";
        }
        TickGame(dt, panel);
    }

    // A strike from the mouse or Space: each minigame judges it.
    public abstract void Strike(CraftPanel panel);

    protected abstract void TickGame(float dt, CraftPanel panel);

    protected abstract void DrawInner(CraftPanel p, Rect2 panel, float cx, float y0);

    protected abstract string GameHint { get; }

    // Probe hooks: win the tool, or cool the work out (same as misses).
    public void DebugWin(CraftPanel panel)
    {
        if (Finished) return;
        Hits = NeedHits - 1;
        GoodHit(panel);
    }

    public void DebugCoolOut(CraftPanel panel)
    {
        if (Finished || MaxMisses <= 0) return; // Paghasa and Paninimbang have no cool-out
        Misses = MaxMisses - 1;
        Miss(panel);
    }

    // One good strike. 3 good hits finish the copy.
    protected void GoodHit(CraftPanel panel, bool perfect = false)
    {
        Hits++;
        Message = perfect ? "Perpekto!" : "Tama!";
        MessageTimer = 0.7f;
        panel.Landed();
        if (Hits >= NeedHits) Finished = true;
    }

    // One miss: the work cools one step. 3 misses cool it out and the same game restarts free.
    protected void Miss(CraftPanel panel)
    {
        Misses++;
        Message = "Lumamig ang bakal.";
        MessageTimer = 0.9f;
        if (Misses >= MaxMisses)
        {
            Hits = 0;
            Misses = 0;
            Message = "Lumamig ang bakal. Simula ulit.";
            MessageTimer = 1.3f;
        }
    }

    // Frame, title, subtitle, the minigame art, progress pips and hints (or the success line).
    public void Draw(CraftPanel p, Rect2 panel, string subtitle, string successLine)
    {
        float cx = panel.Position.X + panel.Size.X * 0.5f;
        float y0 = panel.Position.Y;
        p.DrawWoodFrame(panel);
        p.Text(Title, cx, y0 + 36f, 24, new Color(1f, 0.90f, 0.62f));
        p.Text(subtitle, cx, y0 + 62f, 15, new Color(1f, 0.88f, 0.45f));

        DrawInner(p, panel, cx, y0);

        // Progress pips: one per good hit needed.
        if (ShowPips)
        {
            float pipGap = 26f;
            float pipStart = cx - (NeedHits - 1) * pipGap * 0.5f;
            for (int i = 0; i < NeedHits; i++)
            {
                Vector2 c = new Vector2(pipStart + i * pipGap, y0 + 268f);
                p.Circle(c, 9f, new Color(0.15f, 0.09f, 0.05f));
                p.Circle(c, 7f, i < Hits ? new Color(1f, 0.78f, 0.32f) : new Color(0.34f, 0.26f, 0.18f));
            }
        }

        if (successLine != "")
        {
            p.Text("Nagawa!", cx, y0 + 328f, 26, new Color(0.70f, 0.95f, 0.55f));
            p.Text(successLine, cx, y0 + 356f, 18, new Color(1f, 0.92f, 0.62f));
        }
        else
        {
            if (Message != "") p.Text(Message, cx, y0 + 314f, 18, new Color(1f, 0.80f, 0.45f));
            Color hint = new Color(0.84f, 0.80f, 0.70f);
            p.Text(GameHint, cx, y0 + 352f, 12, hint);
            p.Text("E / Esc: close", cx, y0 + 372f, 12, hint);
        }
    }
}

// Panday (Pukpok): a glowing iron bar lies on an anvil. A marker sweeps across a bar with a
// soft zone and a perfect zone. Click or Space strikes. 3 good hits make the hammer; a miss
// cools the iron one step; 3 misses cool it out and the same game restarts free.
public sealed class PandayGame : CraftGame
{
    private const float BarW = 292f;       // timing bar width, screen px
    private const float SoftHalf = 42f;    // soft zone half width: a strike inside is a good hit
    private const float PerfectHalf = 11f; // perfect zone half width
    private const float MarkerSpeed = 240f; // px/s across the bar (one pass about 1.2 s)
    private const float StrikeGap = 0.3f;  // seconds before the next strike counts

    private float marker;  // marker along the bar, 0..BarW
    private float dir = 1f; // marker travel direction
    private float target;  // zone center along the bar, 0..BarW

    public PandayGame(ToolDef def) : base(def, "Panday", 3, 3)
    {
        PickTarget();
    }

    protected override string GameHint => "Click or Space: strike inside the zone.";

    // New zone for the next pass; the marker starts again from the left.
    private void PickTarget()
    {
        float margin = SoftHalf + 10f;
        target = (float)GD.RandRange(margin, BarW - margin);
        marker = 0f;
        dir = 1f;
    }

    public override void Strike(CraftPanel panel)
    {
        if (Finished || StrikeLock > 0f) return;
        StrikeLock = StrikeGap;
        float d = Mathf.Abs(marker - target);
        if (d <= SoftHalf) GoodHit(panel, d <= PerfectHalf);
        else Miss(panel);
        PickTarget();
    }

    protected override void TickGame(float dt, CraftPanel panel)
    {
        if (Finished) return;
        marker += dir * MarkerSpeed * dt;
        if (marker >= BarW) { marker = BarW; dir = -1f; }
        else if (marker <= 0f) { marker = 0f; dir = 1f; }
    }

    protected override void DrawInner(CraftPanel p, Rect2 panel, float cx, float y0)
    {
        // Anvil: base, waist, top block.
        Color ironDark = new Color(0.20f, 0.21f, 0.24f);
        Color iron = new Color(0.36f, 0.38f, 0.42f);
        Color ironLight = new Color(0.52f, 0.54f, 0.58f);
        float ay = y0 + 148f;
        p.Fill(new Rect2(cx - 34f, ay, 68f, 10f), ironDark);
        p.Fill(new Rect2(cx - 22f, ay - 22f, 44f, 24f), iron);
        p.Fill(new Rect2(cx - 52f, ay - 34f, 104f, 14f), iron);
        p.Fill(new Rect2(cx - 52f, ay - 34f, 104f, 4f), ironLight);
        p.Fill(new Rect2(cx - 56f, ay - 32f, 8f, 8f), iron); // horn

        // Glowing iron bar on the anvil: bright when hot, grey when the misses cool it.
        float heat = 1f - (float)Misses / MaxMisses;
        Color glow = new Color(0.42f, 0.42f, 0.44f).Lerp(new Color(1f, 0.72f, 0.24f), heat);
        Color glowCore = new Color(0.55f, 0.55f, 0.57f).Lerp(new Color(1f, 0.93f, 0.62f), heat);
        p.Fill(new Rect2(cx - 30f, ay - 44f, 60f, 10f), glow);
        p.Fill(new Rect2(cx - 26f, ay - 42f, 52f, 4f), glowCore);

        // Timing bar with the soft and perfect zones.
        float barX = cx - BarW * 0.5f;
        float barY = y0 + 202f;
        p.Fill(new Rect2(barX - 2f, barY - 2f, BarW + 4f, 26f), new Color(0.12f, 0.08f, 0.05f));
        p.Fill(new Rect2(barX, barY, BarW, 22f), new Color(0.24f, 0.18f, 0.12f));
        p.Fill(new Rect2(barX + target - SoftHalf, barY, SoftHalf * 2f, 22f), new Color(0.78f, 0.56f, 0.22f));
        p.Fill(new Rect2(barX + target - PerfectHalf, barY, PerfectHalf * 2f, 22f), new Color(1f, 0.90f, 0.50f));
        float mx = barX + marker;
        p.Fill(new Rect2(mx - 2f, barY - 6f, 4f, 34f), new Color(0.97f, 0.95f, 0.88f));
    }
}

// Paghasa (Asarol): hold the left mouse button on the blade and drag left and right across the
// whetstone. One full stroke (MinStroke px or more in one drag) adds one step; 6 strokes make
// the hoe blade. Short drags do nothing. Mouse only.
public sealed class PaghasaGame : CraftGame
{
    private const float MinStroke = 40f;      // px the blade must travel one way to count as a stroke
    private const float StoneW = 208f;        // whetstone width, screen px
    private const float StoneTopOffset = 196f; // stone top y from the panel top
    private const float BladeHalf = 42f;      // blade half width
    private const float BladeW = BladeHalf * 2f;
    private const float BladeH = 11f;
    private const float HandleW = 16f;
    private const float MinOffset = -StoneW * 0.5f + BladeHalf + 4f; // blade center offsets from panel center
    private const float MaxOffset = StoneW * 0.5f - BladeHalf - HandleW - 4f;

    private bool placed;
    private bool dragging;
    private float lastMouseX;
    private float strokeTravel;
    private int strokeDir;
    private float bladeX; // blade center offset from the panel center

    public PaghasaGame(ToolDef def) : base(def, "Paghasa", 6, 0) { }

    protected override string GameHint => "Hold the mouse on the blade and drag left and right.";

    private void EnsurePlaced(CraftPanel c)
    {
        if (placed) return;
        bladeX = Mathf.Clamp(0f, MinOffset, MaxOffset);
        placed = true;
    }

    public override void Strike(CraftPanel panel) { } // Paghasa is a mouse drag: Space does nothing

    public override void PointerDown(CraftPanel c, Vector2 pos)
    {
        if (Finished) return;
        float cx = c.CenterX;
        float y0 = c.TopY;
        EnsurePlaced(c);
        Rect2 grab = new Rect2(
            cx + bladeX - BladeHalf - 4f,
            y0 + StoneTopOffset - BladeH - 8f,
            BladeW + HandleW + 8f,
            BladeH + 12f);
        if (!grab.HasPoint(pos)) return;
        dragging = true;
        lastMouseX = pos.X;
        strokeTravel = 0f;
        strokeDir = 0;
    }

    public override void PointerMove(CraftPanel c, Vector2 pos)
    {
        if (!dragging || Finished) return;
        float dx = pos.X - lastMouseX;
        lastMouseX = pos.X;
        if (Mathf.Abs(dx) < 0.01f) return;
        float next = Mathf.Clamp(bladeX + dx, MinOffset, MaxOffset);
        float moved = next - bladeX;
        if (Mathf.Abs(moved) < 0.01f) return;
        int dir = moved > 0f ? 1 : -1;
        if (strokeDir != 0 && dir != strokeDir) EndStroke(c);
        strokeDir = dir;
        strokeTravel += Mathf.Abs(moved);
        bladeX = next;
    }

    public override void PointerUp(CraftPanel c, Vector2 pos)
    {
        if (!dragging) return;
        dragging = false;
        if (!Finished) EndStroke(c);
        strokeTravel = 0f;
        strokeDir = 0;
    }

    // A stroke ends when the drag turns around or the button is let go.
    private void EndStroke(CraftPanel c)
    {
        bool full = strokeTravel >= MinStroke;
        strokeTravel = 0f;
        strokeDir = 0;
        if (full && !Finished) GoodHit(c);
    }

    protected override void TickGame(float dt, CraftPanel c)
    {
        if (Finished) return;
        EnsurePlaced(c);
        bladeX = Mathf.Clamp(bladeX, MinOffset, MaxOffset);
    }

    protected override void DrawInner(CraftPanel p, Rect2 panel, float cx, float y0)
    {
        EnsurePlaced(p);
        float stoneTop = y0 + StoneTopOffset;
        float x0 = cx - StoneW * 0.5f;

        // Wooden stand and whetstone block.
        p.Fill(new Rect2(x0 - 6f, stoneTop + 10f, StoneW + 12f, 16f), new Color(0.24f, 0.17f, 0.10f));
        p.Fill(new Rect2(x0 - 4f, stoneTop + 10f, StoneW + 8f, 4f), new Color(0.36f, 0.27f, 0.16f));
        p.Fill(new Rect2(x0, stoneTop, StoneW, 12f), new Color(0.52f, 0.53f, 0.55f));
        p.Fill(new Rect2(x0, stoneTop, StoneW, 2f), new Color(0.68f, 0.69f, 0.72f));
        p.Fill(new Rect2(x0, stoneTop + 10f, StoneW, 2f), new Color(0.34f, 0.35f, 0.38f));

        // Blade and wooden handle, dragged across the stone.
        float bx = cx + bladeX;
        float top = stoneTop - BladeH - 2f;
        p.Fill(new Rect2(bx - BladeHalf, top, BladeW, BladeH), new Color(0.62f, 0.64f, 0.68f));
        p.Fill(new Rect2(bx - BladeHalf, top, BladeW, 2f), new Color(0.86f, 0.88f, 0.92f));
        p.Fill(new Rect2(bx - BladeHalf, top + BladeH - 2f, BladeW, 2f), new Color(0.42f, 0.44f, 0.48f));
        p.Fill(new Rect2(bx + BladeHalf, top + 2f, HandleW, 7f), new Color(0.50f, 0.34f, 0.18f));
        p.Fill(new Rect2(bx + BladeHalf, top + 2f, HandleW, 2f), new Color(0.66f, 0.47f, 0.26f));
    }
}

// Paninimbang (Sibat): the spear lies on a finger. The mouse moves the finger along the shaft;
// away from the true balance point the spear tilts more. Keep the finger near the balance
// point for 2.5 s in total (the bar fills) to make the spear.
public sealed class PaninimbangGame : CraftGame
{
    private const float ShaftHalf = 110f; // shaft half length on each side of the finger, screen px
    private const float HoldTime = 2.5f;  // seconds inside the balance band to finish
    private const float BandPx = 14f;     // finger this close to the true balance point counts as steady
    private const float MaxTilt = 0.42f;  // radians at the shaft end when the finger is fully off
    private const float SpearY = 150f;    // spear height under the panel top, screen px
    private const float BarW = 220f;      // hold bar width
    private const float BarH = 14f;
    private const float BarTop = 220f;    // hold bar y under the panel top

    private readonly float balanceX; // true balance point, offset from panel center
    private float fingerX;           // finger along the shaft, offset from panel center
    private float hold;              // seconds held steady

    public PaninimbangGame(ToolDef def) : base(def, "Paninimbang", 1, 0)
    {
        balanceX = (float)GD.RandRange(-60.0, 60.0);
    }

    protected override bool ShowPips => false;

    protected override string GameHint => "Move the mouse to balance the spear on the finger.";

    public override void Strike(CraftPanel panel) { } // balanced by the mouse, not by clicking

    protected override void TickGame(float dt, CraftPanel c)
    {
        if (Finished) return;
        Vector2 m = c.GetLocalMousePosition();
        fingerX = Mathf.Clamp(m.X - c.CenterX, -ShaftHalf, ShaftHalf);
        float off = fingerX - balanceX;
        if (Mathf.Abs(off) <= BandPx)
        {
            hold += dt;
            if (hold >= HoldTime) GoodHit(c);
        }
    }

    protected override void DrawInner(CraftPanel p, Rect2 panel, float cx, float y0)
    {
        float off = fingerX - balanceX;
        float angle = -Mathf.Clamp(off / ShaftHalf, -1f, 1f) * MaxTilt;
        Vector2 pivot = new Vector2(cx + fingerX, y0 + SpearY);
        float cos = Mathf.Cos(angle);
        float sin = Mathf.Sin(angle);

        Vector2 Rot(float lx, float ly) => pivot + new Vector2(lx * cos - ly * sin, lx * sin + ly * cos);
        Vector2[] Quad(float x, float y, float w, float h) => new[]
        {
            Rot(x, y), Rot(x + w, y), Rot(x + w, y + h), Rot(x, y + h)
        };

        // Spear: wooden shaft, dark butt, steel leaf tip on the right end.
        Color wood = new Color(0.55f, 0.38f, 0.20f);
        Color woodLight = new Color(0.70f, 0.52f, 0.30f);
        Color woodDark = new Color(0.38f, 0.25f, 0.13f);
        Color steel = new Color(0.68f, 0.70f, 0.74f);
        Color steelLight = new Color(0.88f, 0.90f, 0.94f);
        p.Poly(Quad(-ShaftHalf, -2.5f, ShaftHalf * 2f, 5f), wood);
        p.Poly(Quad(-ShaftHalf, -2.5f, ShaftHalf * 2f, 1.5f), woodLight);
        p.Poly(Quad(-ShaftHalf - 6f, -3f, 6f, 6f), woodDark);
        p.Poly(new[] { Rot(ShaftHalf, -4f), Rot(ShaftHalf + 16f, 0f), Rot(ShaftHalf, 4f) }, steel);
        p.Poly(Quad(ShaftHalf - 2f, -2f, 8f, 1.5f), steelLight);

        // Finger under the shaft at the pivot point, with the fist and cuff below it.
        float fx = cx + fingerX;
        p.Fill(new Rect2(fx - 4f, y0 + SpearY + 3f, 8f, 22f), new Color(0.90f, 0.72f, 0.56f));
        p.Fill(new Rect2(fx - 10f, y0 + SpearY + 25f, 20f, 16f), new Color(0.82f, 0.63f, 0.47f));
        p.Fill(new Rect2(fx - 10f, y0 + SpearY + 41f, 20f, 8f), new Color(0.36f, 0.24f, 0.14f));

        // Hold bar: fills while the finger stays inside the balance band.
        float barX = cx - BarW * 0.5f;
        float barY = y0 + BarTop;
        p.Fill(new Rect2(barX - 2f, barY - 2f, BarW + 4f, BarH + 4f), new Color(0.12f, 0.08f, 0.05f));
        p.Fill(new Rect2(barX, barY, BarW, BarH), new Color(0.24f, 0.18f, 0.12f));
        float k = Mathf.Clamp(hold / HoldTime, 0f, 1f);
        if (k > 0f) p.Fill(new Rect2(barX, barY, BarW * k, BarH), new Color(0.86f, 0.66f, 0.28f));
    }
}
