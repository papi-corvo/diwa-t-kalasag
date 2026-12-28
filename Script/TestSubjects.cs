using Godot;
using System.Collections.Generic;

public partial class TestSubjects : Node2D
{
    public const int RecruitPrice = 10; // coins a newcomer takes, paid in the hand panel (Purse)

    private const float RecruitRange = 42f;

    [Export] public Label InfoLabel { get; set; }
    [Export] public Label HintLabel { get; set; }

    // The Kababayan that E will recruit now (nearest one in range), or null.
    public Npc RecruitTarget => FindRecruitTarget();

    private CharacterBody2D player;
    private Purse purse;
    private Structure siga;
    private readonly List<Npc> npcs = new();
    private readonly List<Structure> structures = new();
    private int ani;
    private Npc hinted;

    public override void _Ready()
    {
        player = GetNode<CharacterBody2D>("../TestPlayer");
        purse = GetNodeOrNull<Purse>("../../HUD/Purse");

        foreach (Node child in GetChildren())
        {
            if (child is Structure s)
            {
                structures.Add(s);
                if (s.Kind == StructureKind.Siga)
                {
                    siga = s;
                }
            }
        }

        foreach (Node child in GetChildren())
        {
            if (child is Npc npc)
            {
                npcs.Add(npc);
                npc.Setup(this, siga, npc.Position.Y);
            }
        }

        UpdateHud(null);
    }

    public override void _PhysicsProcess(double delta)
    {
        Npc near = FindRecruitTarget();

        // Recruiting is not instant any more: E opens the hand coin panel (Purse.OpenRecruit),
        // and Purse calls Recruit(npc) when the price is paid.

        // Bounce the recruit arrow over the Kababayan that E will recruit.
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

        UpdateHud(near);
    }

    public void OnJobDone(Npc npc)
    {
        if (!TryGiveJob(npc))
        {
            npc.BecomeIdle();
        }
    }

    public void AddAni(int amount)
    {
        ani += amount;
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

    // Paid recruit: the newcomer takes the next open job (or stays a Kababayan).
    public void Recruit(Npc npc)
    {
        if (npc == null || npc.Role != NpcRole.Kababayan) return;
        if (!TryGiveJob(npc))
        {
            npc.BecomeIdle();
        }
    }

    private bool TryGiveJob(Npc npc)
    {
        // 1. A blueprint that has no builder yet.
        foreach (Structure s in structures)
        {
            if (s.Kind == StructureKind.Siga) continue;
            if (s.State == StructureState.Built) continue;
            if (HasWorker(NpcRole.Manggagawa, s)) continue;

            npc.StartJob(NpcRole.Manggagawa, s);
            return true;
        }

        // 2. A built Bukid that has no farmer yet.
        foreach (Structure s in structures)
        {
            if (s.Kind != StructureKind.Bukid || s.State != StructureState.Built) continue;
            if (HasWorker(NpcRole.Magsasaka, s)) continue;

            npc.StartJob(NpcRole.Magsasaka, s);
            return true;
        }

        // 3. A built Bantayan that has no guard yet.
        foreach (Structure s in structures)
        {
            if (s.Kind != StructureKind.Bantayan || s.State != StructureState.Built) continue;
            if (HasWorker(NpcRole.Tanod, s)) continue;

            npc.StartJob(NpcRole.Tanod, s);
            return true;
        }

        return false;
    }

    private bool HasWorker(NpcRole role, Structure s)
    {
        foreach (Npc n in npcs)
        {
            if (n.Role == role && n.Target == s)
            {
                return true;
            }
        }
        return false;
    }

    private Npc FindRecruitTarget()
    {
        if (player == null) return null;

        Npc best = null;
        float bestDx = RecruitRange;

        foreach (Npc npc in npcs)
        {
            if (npc.Role != NpcRole.Kababayan) continue;

            float dx = Mathf.Abs(npc.GlobalPosition.X - player.GlobalPosition.X);
            if (dx <= bestDx)
            {
                bestDx = dx;
                best = npc;
            }
        }
        return best;
    }

    private void UpdateHud(Npc near)
    {
        if (InfoLabel != null)
        {
            InfoLabel.Text = $"Ani: {ani}";
        }
        if (HintLabel != null)
        {
            // Same order as E in Purse: table (its own prompt), recruit, open purse.
            if (purse != null && purse.IsOpen) HintLabel.Text = "";
            else if (purse != null && purse.TableNear) HintLabel.Text = "";
            else if (near != null) HintLabel.Text = $"E: Pay {RecruitPrice} to recruit Kababayan";
            else HintLabel.Text = "E: Open purse";
        }
    }
}
