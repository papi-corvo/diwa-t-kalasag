using Godot;

// Keeps the river water shader lined up with the shape of this node, and drives
// the water's own clock.
// Move, scale or reshape the polygon in the editor and the water surface stays
// on the top edge of the shape (the far bank; the bottom edge is the near bank).
// The shader flows along world x (left bank to right bank). Its wave style lives
// in world space (see Shaders/ilog_water.gdshader), so nothing else needs to be updated.
[Tool]
public partial class Ilog : Polygon2D
{
	// Own water clock in seconds. It counts up and is sent to the shader as
	// `flow_time`, so the water never jumps like the engine TIME uniform can at
	// the hourly rollover.
	private double _time;

	public override void _Process(double delta)
	{
		UpdateSurfaceY();

		// The editor keeps the start value, so editing does not move the water
		// or mark the scene as changed.
		if (Engine.IsEditorHint())
			return;

		_time += delta;
		if (Material is ShaderMaterial mat)
			mat.SetShaderParameter("flow_time", (float)_time);
	}

	private void UpdateSurfaceY()
	{
		if (Material is not ShaderMaterial mat || Polygon == null || Polygon.Length == 0)
			return;

		// Top edge of the drawn shape in world space (smallest world y): the far bank.
		float top = float.MaxValue;
		Transform2D xform = GlobalTransform;
		foreach (Vector2 point in Polygon)
		{
			float y = (xform * point).Y;
			if (y < top)
				top = y;
		}

		float current = mat.GetShaderParameter("surface_y").AsSingle();
		if (!Mathf.IsEqualApprox(top, current))
			mat.SetShaderParameter("surface_y", top);
	}
}
