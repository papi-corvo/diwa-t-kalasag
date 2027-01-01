using System.Collections.Generic;

// Tool rack at the Siga: how many copies of each tool the village has.
// Plain C#: no nodes. A job takes one copy to the villager's hand; when he
// goes back to Kababayan the tool returns to the rack.
public sealed class ToolWorkshop
{
    private readonly Dictionary<ToolId, int> rack = new();
    private readonly List<ToolId> copyQueue = new();

    // Pandayan copy requests waiting in line: one villager works the Pandayan at a time (plan 3.6).
    public IReadOnlyList<ToolId> CopyQueue => copyQueue;

    public int CopyQueueCount => copyQueue.Count;

    public bool HasCopyWaiting => copyQueue.Count > 0;

    public ToolId NextCopy => copyQueue[0];

    public void EnqueueCopy(ToolId tool) => copyQueue.Add(tool);

    public void TakeCopy()
    {
        if (copyQueue.Count > 0) copyQueue.RemoveAt(0);
    }

    public int Count(ToolId tool) => rack.TryGetValue(tool, out int n) ? n : 0;

    public bool Has(ToolId tool) => Count(tool) > 0;

    public void Add(ToolId tool, int amount = 1)
    {
        rack[tool] = Count(tool) + amount;
    }

    public bool Take(ToolId tool)
    {
        if (Count(tool) <= 0) return false;
        rack[tool] = Count(tool) - 1;
        return true;
    }

    public void Return(ToolId tool)
    {
        Add(tool, 1);
    }
}
