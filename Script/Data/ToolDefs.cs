using System.Collections.Generic;

public enum ToolId { Pukpok, Asarol, Sibat }

// One material a tool recipe needs. Empty for now: decision 1 (coins only first,
// recipe ready for materials later).
public readonly struct Ingredient
{
    public readonly string Item;
    public readonly int Count;

    public Ingredient(string item, int count)
    {
        Item = item;
        Count = count;
    }
}

// One row of the tool table (docs/MECHANICS_EXPANSION_PLAN.md 3.9).
public sealed class ToolDef
{
    public ToolId Id { get; init; }
    public string Name { get; init; }       // name shown in the HUD ("Pukpok")
    public int Cost { get; init; }          // coins paid on success
    public NpcRole Work { get; init; }      // work the tool gives
    public Ingredient[] Ingredients { get; init; } = System.Array.Empty<Ingredient>();
    public float CopySeconds { get; init; } // one copy at the Pandayan (phase 1b)
}

// The tool table (docs/MECHANICS_EXPANSION_PLAN.md 3.1). All three tools are in from phase 1b:
// Pukpok (Panday), Asarol (Paghasa) and Sibat (Paninimbang).
public static class ToolDefs
{
    public const int MaxPerVillager = 3; // most tools one villager can learn

    private static readonly ToolDef[] Table =
    {
        new ToolDef { Id = ToolId.Pukpok, Name = "Pukpok", Cost = 5, Work = NpcRole.Manggagawa, CopySeconds = 20f },
        new ToolDef { Id = ToolId.Asarol, Name = "Asarol", Cost = 5, Work = NpcRole.Magsasaka, CopySeconds = 20f },
        new ToolDef { Id = ToolId.Sibat, Name = "Sibat", Cost = 8, Work = NpcRole.Tanod, CopySeconds = 20f },
    };

    public static IReadOnlyList<ToolDef> All => Table;

    public static ToolDef Get(ToolId id)
    {
        foreach (ToolDef d in Table)
        {
            if (d.Id == id) return d;
        }
        return null;
    }

    // The tool a work role needs, or null while that tool does not exist yet.
    public static ToolDef ForWork(NpcRole role)
    {
        foreach (ToolDef d in Table)
        {
            if (d.Work == role) return d;
        }
        return null;
    }
}
