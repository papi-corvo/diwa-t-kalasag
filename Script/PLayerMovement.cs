using Godot;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Net.Security;

public partial class PLayerMovement : CharacterBody2D
{
    [Export] private float Speed = 50f;
    [Export] private float Sprint = 85f;
    [Export] private float Accel = 600f; // px/s²: 0 to 50 px/s in about 0.08 s
    [Export] private float Decel = 140f; // px/s²: let go at 50 px/s: stop in 0.36 s after about 9 px
    [Export] private AnimatedSprite2D playerAnimations;

    private const float WalkAnimMinSpeed = 6f; // px/s: the walk pose stays on while the player slides to a stop

    // True while the HUD purse/table panel is open: the player stands still and Esc does not quit.
    public bool Frozen { get; set; }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        // Get the current velocity and apply gravity if not on the floor
        Vector2 velocity = Velocity;

        if (!IsOnFloor())
        {
            velocity.Y += GetGravity().Y * dt;
        }
        else
        {
            if (velocity.Y > 0)
            {
                velocity.Y = 0;
            }
        }

        // Get the input direction and determine the current speed based on whether the sprint action is pressed
        float inputDir = Frozen ? 0f : Input.GetAxis("Left", "Right");
        float currentSpeed = Speed;
        if (!Frozen && Input.IsActionPressed("Sprint"))
        {
            currentSpeed = Sprint;
        }

        // Ease the horizontal speed toward the key speed (glide to a stop, like Kingdom Two Crowns).
        // Braking uses Decel. Starting from rest or speeding up the same way uses Accel.
        float targetVelocityX = inputDir * currentSpeed;
        float rate = Decel;
        if (inputDir != 0f && (Mathf.IsZeroApprox(velocity.X) || Mathf.Sign(inputDir) == Mathf.Sign(velocity.X)))
        {
            rate = Accel;
        }
        velocity.X = Mathf.MoveToward(velocity.X, targetVelocityX, rate * dt);

        // Face the way the player moves. Keep the walk pose while sliding to a stop.
        bool walking = Mathf.Abs(velocity.X) > WalkAnimMinSpeed;
        if (velocity.X > WalkAnimMinSpeed)
        {
            playerAnimations.FlipH = false;
        }
        else if (velocity.X < -WalkAnimMinSpeed)
        {
            playerAnimations.FlipH = true;
        }

        // Play the appropriate animation based on the current speed
        if (walking)
        {
            playerAnimations.Play("walk");
        }
        else
        {
            playerAnimations.Play("idle");
        }

        // Quick exit the game when the "QuickExit" action is just pressed.
        // Esc closes the table panel first when it is open (Frozen).
        if (Input.IsActionJustPressed("QuickExit") && !(Frozen && Input.IsActionJustPressed("ui_cancel")))
        {
            GetTree().Quit();
        }

        // Move the character using the calculated velocity
        Velocity = velocity;
        MoveAndSlide();
    }

}
