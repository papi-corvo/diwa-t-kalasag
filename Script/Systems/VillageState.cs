// Village rule state: what the village owns and how far the days have gone.
// Plain C#: no nodes. Scene nodes call it and draw the result.
// Tools, coins summary, known places and the save view join with their phases.
public sealed class VillageState
{
    // Ani in the store: one unit per harvested crop (Npc.Farm delivers it).
    public int Ani { get; private set; }

    public Calendar Calendar { get; } = new Calendar();

    public void AddAni(int amount)
    {
        Ani += amount;
    }
}
