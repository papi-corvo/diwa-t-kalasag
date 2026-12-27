using Godot;

// Keeps the river water shader lined up with the shape of this node.
// Move, scale or reshape the polygon in the editor and the water surface stays
// on the top edge of the shape (the far bank; the bottom edge is the near bank).
// The shader flows along world x (left bank to right bank). Its wave style lives
// in world space (see Shaders/ilog_water.gdshader), so nothing else needs to be updated.
[Tool]
public partial class Ilog : Polygon2D
{
	public override void _Process(double delta)
	{
		UpdateSurfaceY();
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
