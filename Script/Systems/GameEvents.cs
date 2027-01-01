using System;

// Static event hub between the rules (Script/Systems), scene nodes and HUD.
// Rules raise an event; nodes subscribe in _Ready and unsubscribe in _ExitTree.
// New events arrive with the phase that first raises them (docs/MECHANICS_EXPANSION_PLAN.md 7.3).
public static class GameEvents
{
    // An NPC took a job at a place (Script/Systems/JobBoard.cs).
    public static event Action<Npc, Structure> JobStarted;

    // A place finished building (Script/Structure.cs).
    public static event Action<Structure> StructureBuilt;

    // Midnight passed; the day number is the new day (Script/DayNightCycle.cs).
    public static event Action<int> DayAdvanced;

    // The player made the first copy of a tool: the recipe is known for life.
    public static event Action<ToolId> PlayerLearned;

    // A tool was made: by the player's hand at the stone, or in a lesson (byHand false).
    public static event Action<ToolId, bool> ToolCrafted;

    // A villager learned the recipe of a tool from the player.
    public static event Action<Npc, ToolId> VillagerTaught;

    // A tool moved from the rack to a villager for a job.
    public static event Action<ToolId, Npc> ToolReserved;

    public static void RaiseJobStarted(Npc npc, Structure job) => JobStarted?.Invoke(npc, job);

    public static void RaiseStructureBuilt(Structure place) => StructureBuilt?.Invoke(place);

    public static void RaiseDayAdvanced(int day) => DayAdvanced?.Invoke(day);

    public static void RaisePlayerLearned(ToolId tool) => PlayerLearned?.Invoke(tool);

    public static void RaiseToolCrafted(ToolId tool, bool byHand) => ToolCrafted?.Invoke(tool, byHand);

    public static void RaiseVillagerTaught(Npc npc, ToolId tool) => VillagerTaught?.Invoke(npc, tool);

    public static void RaiseToolReserved(ToolId tool, Npc npc) => ToolReserved?.Invoke(tool, npc);
}
