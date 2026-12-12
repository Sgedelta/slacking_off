using Godot;
using System;

namespace SlackingOff;

public partial class A2DClickChecker : Area2D
{
	// === Signals === (PascalCaseEventHandler())
	[Signal] public delegate void AreaClickedEventHandler(Viewport vp, InputEventMouseButton mouseButtonEvent, CollisionShape2D shape);
    [Signal] public delegate void AreaClickReleasedEventHandler(Viewport vp, InputEventMouseButton mouseButtonEvent, CollisionShape2D shape);


    // === Enums === (PascalCase, members CONSTANT_CASE)

    // === Constants === (CONSTANT_CASE)

    // === Exported Vars === (PascalCase)

    // === Public Vars === (PascalCase)

    // === Private Vars === (_underscoredCamelCase)

    // === Godot Methods ===

    public A2DClickChecker()
	{
		//runs when the object is created in memory, Parent -> Child
	}

    public override void _InputEvent(Viewport viewport, InputEvent @event, int shapeIdx)
    {
        if (@event is InputEventMouseButton mbe)
		{
			if (mbe.Pressed)
			{
				EmitSignal(SignalName.AreaClicked, viewport, mbe, ShapeFindOwner(shapeIdx));
			}
            else
            {
                EmitSignal(SignalName.AreaClickReleased, viewport, mbe, ShapeFindOwner(shapeIdx));

            }
        }
    }
	
	// === Further Methods === (PascalCase, local variables camelCase)
}
