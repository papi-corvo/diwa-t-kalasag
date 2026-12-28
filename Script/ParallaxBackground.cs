using Godot;
using System.Collections.Generic;

// Drives the 3 Parallax2D background layers from the camera zoom and the viewport size.
// The background lives in a CanvasLayer (screen space), so the sprites are scaled by the
// camera zoom to keep the same pixel size as the world, and the layers are placed so the
// bottom of the pictures sits on the ground line on screen.
public partial class ParallaxBackground : CanvasLayer
{
    [Export] public float GroundY { get; set; } = 64f; // world y of the ground line the hills sit behind

    private const float LayerWidth = 640f;  // background_layer_*.png size
    private const float LayerHeight = 180f;

    private readonly List<Parallax2D> layers = new();
    private readonly List<Sprite2D> sprites = new();
    private readonly List<Vector2> baseScales = new();   // sprite scale/position from the scene, at zoom 1
    private readonly List<Vector2> basePositions = new();

    public override void _Ready()
    {
        foreach (Node child in GetChildren())
        {
            if (child is not Parallax2D layer) continue;
            Sprite2D sprite = layer.GetNode<Sprite2D>("Sprite2D");
            layers.Add(layer);
            sprites.Add(sprite);
            baseScales.Add(sprite.Scale);
            basePositions.Add(sprite.Position);
        }
        UpdateLayers();
    }

    public override void _Process(double delta)
    {
        UpdateLayers();
    }

    private void UpdateLayers()
    {
        Camera2D camera = GetViewport().GetCamera2D();
        if (camera == null) return;

        Vector2 zoom = camera.Zoom;
        Vector2 view = GetViewport().GetVisibleRect().Size;

        // Screen y where the world ground line is drawn right now (follows camera smoothing, limits and zoom).
        float groundScreenY = (GetViewport().GetCanvasTransform() * new Vector2(0f, GroundY)).Y;

        // Keep the pixels square and the same size as the world pixels (camera zoom).
        // If the zoomed-out picture is shorter than the space above the ground line, scale it up
        // just enough so the picture still covers from the top of the screen down to the ground.
        float pictureScale = Mathf.Max(zoom.X, zoom.Y);
        if (LayerHeight * pictureScale < groundScreenY)
        {
            pictureScale = groundScreenY / LayerHeight;
        }

        for (int i = 0; i < layers.Count; i++)
        {
            Parallax2D layer = layers[i];
            Sprite2D sprite = sprites[i];

            sprite.Scale = baseScales[i] * pictureScale;
            sprite.Position = basePositions[i] * pictureScale;

            float width = LayerWidth * pictureScale;
            layer.RepeatSize = new Vector2(width, 0f);
            layer.RepeatTimes = 2 * (Mathf.CeilToInt(view.X / width) + 1);

            // Bottom of the picture on the ground line on screen.
            layer.ScrollOffset = new Vector2(0f, groundScreenY - LayerHeight * 0.5f * pictureScale);
        }
    }
}
