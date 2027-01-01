using Godot;
using System.Collections.Generic;

// Scene hub for the village: places the base, draws the craft stone, finds the recruit,
// teach and craft-stone targets, sets the HUD hint and gives the player actions to the rules
// (Script/Systems: VillageState, JobBoard, ToolWorkshop, Knowledge, Calendar).
// The E action in reach that is nearest to the player (plan 3.5: one E key, prompts must not fight).
public enum NearAction { None, Recruit, Teach, Craft }

public partial class TestSubjects : Node2D
{
    public const int RecruitPrice = 10; // coins a newcomer takes, paid in the hand panel (Purse)

    private const float RecruitRange = 42f;       // px: player to Kababayan for recruit and teach
    private const float CraftStoneOffset = -16f;  // craft stone x from the Siga x (left of the Siga)
    private const float CraftStoneRange = 18f;    // px: player to the craft stone
    private const float WatchStandOffset = -12f;  // student stands this far left of the stone in a lesson

    // Placement around the base. The base is the Siga (the camp / recruitment point). The other
    // places stand in a row to the right of the base fence art, which ends 192 px right of Siga,
    // on the base ground line. Move the Siga and the whole row follows it.
    private const float BaseRightReach = 192f; // right end of the base fence art, from Siga x
    private const float PlaceGap = 12f; // free space between the places and the fence
    private const float GuardReachLeft = 96f; // Guardia turns back this far left of the base
    private const float GuardReachRight = 20f; // Guardia turns back this far right of the last place
    private static readonly StructureKind[] PlaceOrder =
    {
        StructureKind.Bantayan, StructureKind.BahayKubo, StructureKind.Bukid, StructureKind.Bakod, StructureKind.Pandayan
    };

    [Export] public Label InfoLabel { get; set; }
    [Export] public Label HintLabel { get; set; }

    // The unjoined Kababayan that E will recruit now (nearest one in range), or null.
    public Npc RecruitTarget => FindRecruitTarget();

    // Rule state and rules for this village (plain C# systems, Script/Systems).
    public VillageState Village { get; private set; }
    public ToolWorkshop Workshop { get; private set; }
    public Knowledge Knowledge { get; private set; }

    // Joined free Kababayan near the player who can learn a tool the player knows, or null.
    public Npc TeachTarget => FindTeachTarget();

    // The nearest E action in reach: recruit, teach or the craft stone. The stone wins when the
    // player stands on it, even if a Kababayan patrols close by.
    public NearAction ActionNear => nearAction;
    // The Kababayan for ActionNear (recruit or teach), or null.
    public Npc ActionNpc => nearNpc;

    // Craft stone x in the world (left of the Siga), and where a student stands in a lesson.
    public float StoneX => siga != null ? siga.Position.X + CraftStoneOffset : 64f;
    public float WatchStandX => StoneX + WatchStandOffset;

    // True while the player is in reach of the craft stone.
    public bool StoneNear => player != null && Mathf.Abs(player.GlobalPosition.X - StoneX) <= CraftStoneRange;

    // True while the craft panel (menu or minigame) is open.
    public bool CraftOpen => craft != null && craft.IsOpen;

    private JobBoard jobs;
    private CraftPanel craft;
    private CharacterBody2D player;
    private Purse purse;
    private Structure siga;
    private Structure pandayan;
    private readonly List<Npc> npcs = new();
    private readonly List<Structure> structures = new();
    private Npc hinted;
    private NearAction nearAction = NearAction.None;
    private Npc nearNpc;
    // Pandayan copy in work: one villager at a time (plan 3.6).
    private Npc copyWorker;
    private ToolId? copyTool;
    private float copyClock;

    public override void _Ready()
    {
        player = GetNode<CharacterBody2D>("../TestPlayer");
        purse = GetNodeOrNull<Purse>("../../HUD/Purse");
        craft = GetNodeOrNull<CraftPanel>("../../HUD/Craft");

        foreach (Node child in GetChildren())
        {
            if (child is Structure s)
            {
                structures.Add(s);
                if (s.Kind == StructureKind.Siga)
                {
                    siga = s;
                }
                if (s.Kind == StructureKind.Pandayan)
                {
                    pandayan = s;
                }
            }
        }

        PlaceAroundBase();

        foreach (Node child in GetChildren())
        {
            if (child is Npc npc)
            {
                npcs.Add(npc);
                npc.Setup(this, siga, npc.Position.Y);
            }
        }

        Village = new VillageState();
        Workshop = new ToolWorkshop();
        Knowledge = new Knowledge();
        GameEvents.DayAdvanced += OnDayAdvanced;
        jobs = new JobBoard(structures, npcs, Workshop, Knowledge);

        QueueRedraw(); // craft stone look (drawn in _Draw)
        UpdateHud();
    }

    public override void _ExitTree()
    {
        GameEvents.DayAdvanced -= OnDayAdvanced;
    }

    private void OnDayAdvanced(int day)
    {
        Village.Calendar.OnDayAdvanced(day);
    }

    public override void _PhysicsProcess(double delta)
    {
        UpdatePandayan((float)delta);
        FindNearAction();

        // Recruiting is not instant any more: E opens the hand coin panel (Purse.OpenRecruit),
        // and Purse calls Recruit(npc) when the price is paid.

        // Bounce the recruit arrow over the Kababayan that E will recruit.
        Npc near = nearAction == NearAction.Recruit ? nearNpc : null;
        if (hinted != near)
        {
            if (hinted != null)
            {
                hinted.SetHinted(false);
            }
            hinted = near;
            if (hinted != null)
            {
                hinted.SetHinted(true);
            }
        }

        UpdateHud();
    }

    // Pick the E action nearest to the player: recruit, teach or the craft stone. The stone
    // wins only when the player is closer to it than to any Kababayan in reach.
    private void FindNearAction()
    {
        nearAction = NearAction.None;
        nearNpc = null;
        if (player == null) return;

        float best = float.MaxValue;
        Npc recruit = FindRecruitTarget();
        if (recruit != null)
        {
            best = Mathf.Abs(recruit.GlobalPosition.X - player.GlobalPosition.X);
            nearAction = NearAction.Recruit;
            nearNpc = recruit;
        }
        Npc teach = FindTeachTarget();
        if (teach != null)
        {
            float d = Mathf.Abs(teach.GlobalPosition.X - player.GlobalPosition.X);
            if (d < best)
            {
                best = d;
                nearAction = NearAction.Teach;
                nearNpc = teach;
            }
        }
        if (StoneNear)
        {
            float d = Mathf.Abs(player.GlobalPosition.X - StoneX);
            if (d < best)
            {
                nearAction = NearAction.Craft;
                nearNpc = null;
            }
        }
    }

    // Craft stone at the left of the Siga: a flat grey stone with an iron bar on top.
    public override void _Draw()
    {
        if (siga == null) return;
        float x = StoneX;
        float y = siga.Position.Y;
        Color shadow = new Color(0.24f, 0.24f, 0.26f);
        Color dark = new Color(0.44f, 0.45f, 0.47f);
        Color light = new Color(0.64f, 0.65f, 0.68f);
        Color iron = new Color(0.86f, 0.78f, 0.52f);
        Color ironDark = new Color(0.52f, 0.46f, 0.30f);
        DrawColoredPolygon(Quad(x - 8f, y - 7f, 13f, 7f), dark);       // body (stays left of the Siga art)
        DrawColoredPolygon(Quad(x - 8f, y - 3f, 13f, 3f), shadow);     // base shade
        DrawColoredPolygon(Quad(x - 7f, y - 10f, 12f, 3f), light);     // top face
        DrawColoredPolygon(Quad(x - 4f, y - 12f, 8f, 2f), iron);       // iron bar
        DrawColoredPolygon(Quad(x + 2f, y - 12f, 2f, 2f), ironDark);
    }

    private static Vector2[] Quad(float x, float y, float w, float h)
    {
        return new[] { new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h) };
    }

    // Left end of the Guardia patrol: 96 px left of the base. Falls back to the old value without a base.
    public float GuardPatrolLeftX => siga != null ? siga.Position.X - GuardReachLeft : 64f;

    // Right end of the Guardia patrol: 20 px right of the last place in the row. Falls back to the old value without places.
    public float GuardPatrolRightX
    {
        get
        {
            float right = float.NegativeInfinity;
            foreach (Structure s in structures)
            {
                if (s.Kind == StructureKind.Siga) continue;
                right = Mathf.Max(right, s.Position.X + s.Width / 2f);
            }
            return float.IsNegativeInfinity(right) ? 564f : right + GuardReachRight;
        }
    }

    // Put the other places in a row from the base: right of the base fence art, 12 px apart.
    private void PlaceAroundBase()
    {
        if (siga == null) return;

        float x = siga.Position.X + BaseRightReach + PlaceGap;
        foreach (StructureKind kind in PlaceOrder)
        {
            Structure place = null;
            foreach (Structure s in structures)
            {
                if (s.Kind == kind) { place = s; break; }
            }
            if (place == null) continue;

            place.Position = new Vector2(x + place.Width / 2f, siga.Position.Y);
            x += place.Width + PlaceGap;
        }
    }

    public void OnJobDone(Npc npc)
    {
        jobs.AssignOrIdle(npc);
    }

    // How far the player is from a world x (positive = player is to the right).
    public float PlayerOffsetFrom(float globalX)
    {
        return player != null ? player.GlobalPosition.X - globalX : 9999f;
    }

    // Distance to the nearest NPC ahead of self along dir (-1 left, +1 right); float.PositiveInfinity when none.
    public float NpcGapAhead(Npc self, float dir)
    {
        float selfX = self.GlobalPosition.X;
        float gap = float.PositiveInfinity;
        foreach (Npc n in npcs)
        {
            if (n == self) continue;
            float d = (n.GlobalPosition.X - selfX) * dir;
            if (d > 0f && d < gap)
            {
                gap = d;
            }
        }
        return gap;
    }

    // Paid recruit: the newcomer joins the village and takes the next open job (or waits as Kababayan).
    public void Recruit(Npc npc)
    {
        if (npc == null || npc.Role != NpcRole.Kababayan || npc.Joined) return;
        npc.Join();
        jobs.AssignOrIdle(npc);
    }

    // E at the craft stone: open the craft menu.
    public void OpenCraft()
    {
        if (craft == null || craft.IsOpen) return;
        craft.OpenCraftMenu();
    }

    // E on a teachable joined Kababayan: open the teach menu for him.
    public void OpenTeach(Npc npc)
    {
        if (craft == null || craft.IsOpen || npc == null) return;
        if (npc.Role != NpcRole.Kababayan || !npc.Joined || npc.Watching || npc.Copying) return;
        if (!Knowledge.HasSomethingToTeach(npc)) return;
        craft.OpenTeachMenu(npc);
    }

    // True when the player can ask the Pandayan for a copy of this tool: the Pandayan is built
    // and at least one free villager knows the tool (plan 3.6).
    public bool CanRequestCopy(ToolId tool)
    {
        if (pandayan == null || pandayan.State != StructureState.Built) return false;
        foreach (Npc npc in npcs)
        {
            if (npc.IsFree && Knowledge.Knows(npc, tool)) return true;
        }
        return false;
    }

    // Ask the Pandayan for one copy: the request waits in line for a free villager who knows the tool.
    public bool RequestCopy(ToolId tool)
    {
        if (ToolDefs.Get(tool) == null) return false;
        if (pandayan == null || pandayan.State != StructureState.Built) return false;
        Workshop.EnqueueCopy(tool);
        return true;
    }

    // Pandayan work: one villager at a time. A free villager who knows the next queued tool walks
    // to the forge, works for ToolDef.CopySeconds, then the copy is paid (when the purse can pay),
    // goes to the rack and the villager is free again.
    private void UpdatePandayan(float dt)
    {
        if (copyWorker != null)
        {
            if (!copyWorker.Copying || copyTool == null)
            {
                copyWorker = null;
                copyTool = null;
                copyClock = 0f;
                return;
            }
            ToolDef def = ToolDefs.Get(copyTool.Value);
            if (def == null) return;
            if (!copyWorker.CopyAtStand) return;
            copyClock += dt;
            if (copyClock < def.CopySeconds) return;
            if (purse == null || !purse.CanPay(def.Cost)) return; // the copy waits at the forge until the purse can pay

            purse.Pay(def.Cost);
            Workshop.Add(def.Id, 1);
            GameEvents.RaiseToolCrafted(def.Id, false);
            Npc worker = copyWorker;
            copyWorker = null;
            copyTool = null;
            copyClock = 0f;
            worker.StopCopy();
            jobs.AssignOrIdle(worker); // free again: he may take the new copy for a job
            return;
        }

        if (!Workshop.HasCopyWaiting) return;
        ToolId next = Workshop.NextCopy;
        foreach (Npc npc in npcs)
        {
            if (!npc.IsFree || !Knowledge.Knows(npc, next)) continue;
            Workshop.TakeCopy();
            copyWorker = npc;
            copyTool = next;
            copyClock = 0f;
            npc.StartCopy(next, pandayan.Position.X - 30f);
            return;
        }
    }

    // E / Esc while the craft panel is open.
    public void CloseCraft()
    {
        if (craft != null && craft.IsOpen) craft.Close();
    }

    public bool PlayerKnows(ToolId tool) => Knowledge.PlayerKnows(tool);

    public bool Knows(Npc npc, ToolId tool) => Knowledge.Knows(npc, tool);

    public bool CanTeach(Npc npc, ToolId tool) => Knowledge.CanTeach(npc, tool);

    public bool CanPay(int coins) => purse != null && purse.CanPay(coins);

    public int Coins => purse != null ? purse.TotalValue : 0;

    // Minigame start for a lesson: the one lesson slot is taken and the student walks to the stone.
    public void BeginLesson(Npc npc)
    {
        Knowledge.BeginLesson(npc);
        npc?.StartWatch(WatchStandX);
    }

    // Lesson over (success or close): stop watching and free the one lesson slot.
    public void EndLesson(Npc npc)
    {
        Knowledge.EndLesson();
        npc?.StopWatch();
    }

    // Minigame won (CraftPanel): pay the cost, add the copy to the rack and learn or teach it.
    // byHand: the player at the stone (first copy or an extra copy); else a lesson with student.
    public bool FinishCraft(ToolId tool, bool byHand, Npc student)
    {
        ToolDef def = ToolDefs.Get(tool);
        if (def == null) return false;
        if (!byHand && (student == null || !Knowledge.HasSomethingToTeach(student) || Knowledge.Knows(student, tool)))
            return false;
        if (purse == null || !purse.Pay(def.Cost)) return false;

        if (byHand)
        {
            Workshop.Add(tool, 1);
            bool learned = Knowledge.PlayerLearn(tool);
            GameEvents.RaiseToolCrafted(tool, true);
            if (learned) GameEvents.RaisePlayerLearned(tool);
            TryAssignFree(); // a taught villager with nothing to do takes the new tool
            return true;
        }

        EndLesson(student);
        Workshop.Add(tool, 1);
        Knowledge.Teach(student, tool);
        GameEvents.RaiseToolCrafted(tool, false);
        GameEvents.RaiseVillagerTaught(student, tool);
        jobs.AssignOrIdle(student); // the new student takes the copy from the rack at once
        return true;
    }

    // Give the first open job to any free, joined villager who knows its tool.
    private void TryAssignFree()
    {
        foreach (Npc npc in npcs)
        {
            if (!npc.IsFree) continue;
            jobs.TryAssign(npc);
        }
    }

    // Probe hooks: drive the craft panel without mouse input, for headless checks (plan 7.6).
    public void DebugOpenCraft() => OpenCraft();

    public void DebugOpenTeach(Npc npc) => OpenTeach(npc);

    public bool DebugPickTool(int index)
    {
        if (craft == null || !craft.IsOpen) return false;
        if (index < 0 || index >= ToolDefs.All.Count) return false;
        return craft.PickTool(ToolDefs.All[index].Id);
    }

    public void DebugSkipMinigame(bool ok)
    {
        if (craft != null && craft.IsOpen) craft.DebugSkip(ok);
    }

    // Probe hook: put a coin of this value into the purse, for headless exact costs.
    public bool DebugAddCoin(int value) => purse != null && purse.DebugAddCoin(value);

    // Probe hook: ask the Pandayan for a copy by tool table index.
    public bool DebugRequestCopy(int index)
    {
        if (index < 0 || index >= ToolDefs.All.Count) return false;
        return RequestCopy(ToolDefs.All[index].Id);
    }

    // Probe hook: one line with the rule state, for headless checks without mouse input.
    public string DebugState()
    {
        var text = new System.Text.StringBuilder();
        text.Append($"ani={Village.Ani} day={Village.Calendar.Day} coins={Coins} craftOpen={CraftOpen}");
        text.Append(" | playerKnows=");
        bool any = false;
        foreach (ToolDef d in ToolDefs.All)
        {
            if (!Knowledge.PlayerKnows(d.Id)) continue;
            if (any) text.Append(",");
            text.Append(d.Name);
            any = true;
        }
        if (!any) text.Append("-");
        text.Append(" | rack=");
        foreach (ToolDef d in ToolDefs.All)
            text.Append($"{d.Name}:{Workshop.Count(d.Id)}");
        text.Append(" | copyQueue=");
        if (Workshop.CopyQueueCount == 0) text.Append("-");
        else
        {
            bool first = true;
            foreach (ToolId t in Workshop.CopyQueue)
            {
                if (!first) text.Append(",");
                text.Append(ToolDefs.Get(t).Name);
                first = false;
            }
        }
        text.Append(" | copy=");
        if (copyWorker != null && copyTool is ToolId activeCopy)
            text.Append($"{ToolDefs.Get(activeCopy).Name}:{copyClock:0.0}s by {copyWorker.Name}");
        else text.Append("-");
        foreach (Structure s in structures)
            text.Append($" | {s.Name}={s.State}");
        foreach (Npc n in npcs)
        {
            bool knowsAny = false;
            var knows = new System.Text.StringBuilder();
            foreach (ToolDef d in ToolDefs.All)
            {
                if (!Knowledge.Knows(n, d.Id)) continue;
                if (knowsAny) knows.Append(",");
                knows.Append(d.Name);
                knowsAny = true;
            }
            string knowsText = knowsAny ? knows.ToString() : "-";
            text.Append($" | {n.Name}={n.Role}:{(n.Target != null ? n.Target.Name : "-")} joined={n.Joined} knows={knowsText}");
        }
        return text.ToString();
    }

    private Npc FindRecruitTarget()
    {
        if (player == null) return null;

        Npc best = null;
        float bestDx = RecruitRange;

        foreach (Npc npc in npcs)
        {
            if (npc.Role != NpcRole.Kababayan || npc.Joined) continue;

            float dx = Mathf.Abs(npc.GlobalPosition.X - player.GlobalPosition.X);
            if (dx <= bestDx)
            {
                bestDx = dx;
                best = npc;
            }
        }
        return best;
    }

    private Npc FindTeachTarget()
    {
        if (player == null) return null;

        Npc best = null;
        float bestDx = RecruitRange;

        foreach (Npc npc in npcs)
        {
            if (npc.Role != NpcRole.Kababayan || !npc.Joined || npc.Watching || npc.Copying) continue;
            if (!Knowledge.HasSomethingToTeach(npc)) continue;

            float dx = Mathf.Abs(npc.GlobalPosition.X - player.GlobalPosition.X);
            if (dx <= bestDx)
            {
                bestDx = dx;
                best = npc;
            }
        }
        return best;
    }

    private void UpdateHud()
    {
        if (InfoLabel != null)
        {
            InfoLabel.Text = $"Ani: {Village.Ani}";
        }
        if (HintLabel != null)
        {
            // Same as E in Purse: table, then the nearest of recruit, teach and craft stone, then the purse.
            if (purse != null && purse.IsOpen) HintLabel.Text = "";
            else if (CraftOpen) HintLabel.Text = "";
            else if (purse != null && purse.TableNear) HintLabel.Text = "";
            else if (nearAction == NearAction.Recruit) HintLabel.Text = $"E: Pay {RecruitPrice} to recruit Kababayan";
            else if (nearAction == NearAction.Teach) HintLabel.Text = "E: Turuan ang Kababayan";
            else if (nearAction == NearAction.Craft) HintLabel.Text = "E: Gawa ng kagamitan";
            else HintLabel.Text = jobs.MissingHint() ?? "E: Open purse";
        }
    }
}
