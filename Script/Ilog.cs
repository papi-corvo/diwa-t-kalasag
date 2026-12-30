using Godot;
using System.Collections.Generic;

// Keeps the river water shader lined up with the shape of this node, drives the
// water's own clock, and sends the river its two kinds of events:
// - Splash(worldX, depth): a splash ring that spreads and fades on the water.
//   Only coins dropped in the river call it (Script/WorldCoins.cs).
// - Light columns: every WaterLight (group "water_lights": fires, torches) at
//   night gets a broken, wavering glow column in the water under the flame.
// Move, scale or reshape the polygon in the editor and the water surface stays
// on the top edge of the shape (the far bank; the bottom edge is the near bank).
// `river_depth` (top edge to bottom edge, world px) lets the shader make the
// near rows bigger and faster than the far rows (river perspective).
// The shader flows along world x (left bank to right bank). Its look lives in
// world space (see Shaders/ilog_water.gdshader), so nothing else needs to be updated.
[Tool]
public partial class Ilog : Polygon2D
{
	// Size of the shader arrays (splash_data[8], light_data[16], light_tint[16]).
	private const int MaxSplashes = 8;
	private const int MaxLights = 16;
	// Seconds a splash ring lives in the water shader.
	private const float SplashLife = 1.4f;
	// World px outside the river shape that still gets a light column.
	private const float LightMargin = 32f;

	// Own water clock in seconds. It counts up and is sent to the shader as
	// `flow_time`, so the water never jumps like the engine TIME uniform can at
	// the hourly rollover.
	private double _time;

	private struct SplashRing
	{
		public float X;
		public float Depth;
		public float Age;
	}

	private readonly List<SplashRing> _splashes = new();
	private readonly Vector3[] _splashData = new Vector3[MaxSplashes];
	private readonly Vector4[] _lightData = new Vector4[MaxLights];
	private readonly Vector3[] _lightTint = new Vector3[MaxLights];

	public override void _Process(double delta)
	{
		UpdateSurfaceY();

		// The editor keeps the start value, so editing does not move the water
		// or mark the scene as changed.
		if (Engine.IsEditorHint())
			return;

		_time += delta;
		if (Material is ShaderMaterial mat)
		{
			mat.SetShaderParameter("flow_time", (float)_time);
			UpdateSplashes(mat, (float)delta);
			UpdateLights(mat);
		}
	}

	// Start a splash ring on the water at world x and depth (world px below the
	// far bank). Coins dropped in the river call this (Script/WorldCoins.cs).
	public void Splash(float worldX, float depth = 6f)
	{
		if (_splashes.Count >= MaxSplashes)
			_splashes.RemoveAt(0);
		_splashes.Add(new SplashRing { X = worldX, Depth = Mathf.Max(depth, 0f), Age = 0f });
	}

	// Age the rings and send them to the shader (x, depth, age).
	private void UpdateSplashes(ShaderMaterial mat, float dt)
	{
		for (int i = _splashes.Count - 1; i >= 0; i--)
		{
			SplashRing r = _splashes[i];
			r.Age += dt;
			if (r.Age >= SplashLife)
			{
				_splashes.RemoveAt(i);
				continue;
			}
			_splashes[i] = r;
		}

		int count = _splashes.Count;
		for (int i = 0; i < count; i++)
			_splashData[i] = new Vector3(_splashes[i].X, _splashes[i].Depth, _splashes[i].Age);
		mat.SetShaderParameter("splash_count", count);
		if (count > 0)
			mat.SetShaderParameter("splash_data", _splashData);
	}

	// Send every WaterLight (fires, torches) to the shader. Its strength follows
	// the darkness of the day/night tint (`ambient_tint`, set by
	// Script/DayNightCycle.cs), so the columns only show at night.
	private void UpdateLights(ShaderMaterial mat)
	{
		Color tint = mat.GetShaderParameter("ambient_tint").AsColor();
		float darkness = Mathf.Clamp(1f - tint.Luminance, 0f, 1f);
		GetRiverXRange(out float minX, out float maxX);
		float surfaceY = mat.GetShaderParameter("surface_y").AsSingle();

		int count = 0;
		if (darkness > 0.001f)
		{
			foreach (Node node in GetTree().GetNodesInGroup("water_lights"))
			{
				if (node is not WaterLight light || !light.IsVisibleInTree())
					continue;
				Vector2 p = light.GlobalPosition;
				float height = surfaceY - p.Y; // px above the far bank (waterline)
				if (height < 0f || p.X < minX - LightMargin || p.X > maxX + LightMargin)
					continue;
				float energy = light.Energy * darkness;
				if (energy <= 0.001f)
					continue;
				_lightData[count] = new Vector4(p.X, height, energy, light.HalfWidth);
				Color c = light.Color;
				_lightTint[count] = new Vector3(c.R, c.G, c.B);
				count++;
				if (count == MaxLights)
					break;
			}
		}
		mat.SetShaderParameter("light_count", count);
		if (count > 0)
		{
			mat.SetShaderParameter("light_data", _lightData);
			mat.SetShaderParameter("light_tint", _lightTint);
		}
	}

	// World x range of the drawn river shape.
	private void GetRiverXRange(out float minX, out float maxX)
	{
		minX = float.MaxValue;
		maxX = float.MinValue;
		if (Polygon == null)
			return;
		Transform2D xform = GlobalTransform;
		foreach (Vector2 point in Polygon)
		{
			float x = (xform * point).X;
			if (x < minX) minX = x;
			if (x > maxX) maxX = x;
		}
	}

	private void UpdateSurfaceY()
	{
		if (Material is not ShaderMaterial mat || Polygon == null || Polygon.Length == 0)
			return;

		// Top edge (far bank, smallest world y) and bottom edge (near bank) of the
		// drawn shape in world space.
		float top = float.MaxValue;
		float bottom = float.MinValue;
		Transform2D xform = GlobalTransform;
		foreach (Vector2 point in Polygon)
		{
			float y = (xform * point).Y;
			if (y < top)
				top = y;
			if (y > bottom)
				bottom = y;
		}

		float current = mat.GetShaderParameter("surface_y").AsSingle();
		if (!Mathf.IsEqualApprox(top, current))
			mat.SetShaderParameter("surface_y", top);

		// Far bank to near bank, world px: the shader scales flow speed and
		// feature size from the top rows to the bottom rows with it.
		float depth = Mathf.Max(bottom - top, 1f);
		float currentDepth = mat.GetShaderParameter("river_depth").AsSingle();
		if (!Mathf.IsEqualApprox(depth, currentDepth))
			mat.SetShaderParameter("river_depth", depth);
	}
}
