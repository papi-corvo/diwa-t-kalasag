using Godot;

// A fire or torch that shows in the river at night.
// Script/Ilog.cs collects every node in the group "water_lights" and sends its
// position, colour and size to the river water shader, which draws a broken,
// wavering light column in the water under the flame. The strength follows how
// dark the night is (the day/night tint), so it is off by day.
// Put this node as a child of the fire or torch, at the flame.
public partial class WaterLight : Node2D
{
    // Flame colour.
    [Export] public Color Color { get; set; } = new Color(1f, 0.60f, 0.24f);

    // Column strength (scaled by how dark the night is).
    [Export] public float Energy { get; set; } = 1f;

    // Half width of the light column in the water, world px.
    [Export] public float HalfWidth { get; set; } = 5f;

    public override void _Ready()
    {
        AddToGroup("water_lights");
    }
}
