using System.Collections.Generic;

// What the player and each villager know, one lesson at a time.
// Plain C#: no nodes. The player learns a recipe for life by making the first copy.
// The player then teaches it to a villager in a lesson (the tool minigame again).
public sealed class Knowledge
{
    private readonly HashSet<ToolId> player = new();
    private readonly Dictionary<Npc, HashSet<ToolId>> known = new();

    // The villager in a lesson right now, or null. One lesson at a time.
    public Npc LessonNpc { get; private set; }

    public bool PlayerKnows(ToolId tool) => player.Contains(tool);

    // True when the recipe is new to the player.
    public bool PlayerLearn(ToolId tool) => player.Add(tool);

    public bool Knows(Npc npc, ToolId tool)
    {
        return npc != null && known.TryGetValue(npc, out HashSet<ToolId> set) && set.Contains(tool);
    }

    public int Count(Npc npc)
    {
        return npc != null && known.TryGetValue(npc, out HashSet<ToolId> set) ? set.Count : 0;
    }

    // True when the player has a tool this villager does not know, and he has room for it.
    public bool HasSomethingToTeach(Npc npc)
    {
        if (npc == null || Count(npc) >= ToolDefs.MaxPerVillager) return false;
        foreach (ToolDef d in ToolDefs.All)
        {
            if (PlayerKnows(d.Id) && !Knows(npc, d.Id)) return true;
        }
        return false;
    }

    // True when the player can teach this tool to this villager now:
    // the player knows it, the villager does not, he has room, and no lesson is running.
    public bool CanTeach(Npc npc, ToolId tool)
    {
        if (npc == null || LessonNpc != null) return false;
        if (!PlayerKnows(tool)) return false;
        if (Knows(npc, tool)) return false;
        if (Count(npc) >= ToolDefs.MaxPerVillager) return false;
        return true;
    }

    public void BeginLesson(Npc npc)
    {
        LessonNpc = npc;
    }

    public void EndLesson()
    {
        LessonNpc = null;
    }

    public void Teach(Npc npc, ToolId tool)
    {
        if (npc == null) return;
        if (!known.TryGetValue(npc, out HashSet<ToolId> set))
        {
            set = new HashSet<ToolId>();
            known[npc] = set;
        }
        set.Add(tool);
    }
}
