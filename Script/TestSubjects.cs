using Godot;
using System.Collections.Generic;

public partial class TestSubjects : Node2D
{
    private const float RecruitRange = 42f;

    [Export] public Label InfoLabel { get; set; }
    [Export] public Label HintLabel { get; set; }

    private CharacterBody2D player;
    private Structure siga;
    private readonly List<Npc> npcs = new();
    private readonly List<Structure> structures = new();
    private int ani;
    private Npc hinted;

    public override void _Ready()
    {
        player = GetNode<CharacterBody2D>("../TestPlayer");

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

        if (near != null && Input.IsActionJustPressed("Interact"))
        {
            Recruit(near);
            near = FindRecruitTarget();
        }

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

    private void Recruit(Npc npc)
    {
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
            HintLabel.Text = near != null ? "E: recruit Kababayan" : "";
        }
    }
}
