using System.Collections.Generic;

// Job list for the village: which place still needs a worker, and who takes the job.
// Plain C# rules: no nodes of its own. It calls Npc.StartJob / Npc.BecomeIdle and raises GameEvents.
// Gawa muna bago gamit: a job is open only when its place needs work, its tool is in the
// rack, and the villager knows that tool (plan 3.7).
public sealed class JobBoard
{
    private readonly List<Structure> structures;
    private readonly List<Npc> npcs;
    private readonly ToolWorkshop workshop;
    private readonly Knowledge knowledge;

    public JobBoard(List<Structure> structures, List<Npc> npcs, ToolWorkshop workshop, Knowledge knowledge)
    {
        this.structures = structures;
        this.npcs = npcs;
        this.workshop = workshop;
        this.knowledge = knowledge;
    }

    // Give the NPC the next open job; when no job is open, leave him idle (Kababayan).
    // The tool in his hand goes back to the rack first.
    public void AssignOrIdle(Npc npc)
    {
        ReleaseTool(npc);
        if (!TryAssign(npc))
        {
            npc.BecomeIdle();
        }
    }

    // Return the tool in the NPC's hand to the rack.
    public void ReleaseTool(Npc npc)
    {
        if (npc.Tool is ToolId tool)
        {
            workshop.Return(tool);
            npc.HoldTool(null);
        }
    }

    // Take the first open job: a blueprint with no builder, then a built Bukid with no farmer,
    // then a built Bantayan with no guard. If a job does not fit the NPC (wrong tool or none
    // in the rack), try the next one. Returns false when no job fits him.
    public bool TryAssign(Npc npc)
    {
        // 1. A blueprint that has no builder yet.
        foreach (Structure s in structures)
        {
            if (s.Kind == StructureKind.Siga) continue;
            if (s.State == StructureState.Built) continue;
            if (HasWorker(NpcRole.Manggagawa, s)) continue;

            if (TryStart(npc, NpcRole.Manggagawa, s)) return true;
        }

        // 2. A built Bukid that has no farmer yet.
        foreach (Structure s in structures)
        {
            if (s.Kind != StructureKind.Bukid || s.State != StructureState.Built) continue;
            if (HasWorker(NpcRole.Magsasaka, s)) continue;

            if (TryStart(npc, NpcRole.Magsasaka, s)) return true;
        }

        // 3. A built Bantayan that has no guard yet.
        foreach (Structure s in structures)
        {
            if (s.Kind != StructureKind.Bantayan || s.State != StructureState.Built) continue;
            if (HasWorker(NpcRole.Tanod, s)) continue;

            if (TryStart(npc, NpcRole.Tanod, s)) return true;
        }

        return false;
    }

    // HUD hint for the first place that needs a worker but cannot start (plan 3.7).
    // Null when no hint is needed (no place needs work, the work has no tool yet,
    // or a taught villager and a copy in the rack can take it).
    public string MissingHint()
    {
        foreach (Structure s in structures)
        {
            if (s.Kind == StructureKind.Siga) continue;
            if (s.State == StructureState.Built) continue;
            if (HasWorker(NpcRole.Manggagawa, s)) continue;
            return MissingFor(NpcRole.Manggagawa);
        }
        foreach (Structure s in structures)
        {
            if (s.Kind != StructureKind.Bukid || s.State != StructureState.Built) continue;
            if (HasWorker(NpcRole.Magsasaka, s)) continue;
            return MissingFor(NpcRole.Magsasaka);
        }
        foreach (Structure s in structures)
        {
            if (s.Kind != StructureKind.Bantayan || s.State != StructureState.Built) continue;
            if (HasWorker(NpcRole.Tanod, s)) continue;
            return MissingFor(NpcRole.Tanod);
        }
        return null;
    }

    // What the work lacks: a villager who knows its tool, or the tool in the rack.
    private string MissingFor(NpcRole role)
    {
        ToolDef def = ToolDefs.ForWork(role);
        if (def == null) return null; // this work has no tool yet (phase 1b adds them)

        bool someoneKnows = false;
        foreach (Npc n in npcs)
        {
            if (knowledge.Knows(n, def.Id)) { someoneKnows = true; break; }
        }
        if (!someoneKnows) return $"Walang marunong ng {def.Name}. Turuan ang Kababayan.";
        if (!workshop.Has(def.Id)) return $"Kailangan ng {def.Name}. Gawa sa Siga.";
        return null;
    }

    // Give the NPC this job when the tool for the work exists, he knows it and the rack has one.
    private bool TryStart(Npc npc, NpcRole role, Structure s)
    {
        ToolDef def = ToolDefs.ForWork(role);
        if (def == null) return false;
        if (!knowledge.Knows(npc, def.Id)) return false;
        if (!workshop.Take(def.Id)) return false;

        npc.HoldTool(def.Id);
        npc.StartJob(role, s);
        GameEvents.RaiseToolReserved(def.Id, npc);
        GameEvents.RaiseJobStarted(npc, s);
        return true;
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
}
