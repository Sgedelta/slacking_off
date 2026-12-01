using Godot;
using Godot.Collections;

namespace SlackingOff;

[GlobalClass]
public partial class VirusController : Node2D
{
	// === Signals === (PascalCaseEventHandler())
	[Signal] public delegate void RequestGameEventHandler();
	[Signal] public delegate void RequestSeekToGameFolderEventHandler();

	// === Enums === (PascalCase, members CONSTANT_CASE)

	public enum VirusState
	{
		WANDER,
		THROWN,
		SEEK_GAME,
		ASLEEP
	}


	// === Constants === (CONSTANT_CASE)
	const float GRABBED_DAMP = .75f;
	const float MAX_IMPULSE = 10; // max scale of desired impulse vector. desired impulse is multiplied by a factor, so actual max force is that result
	public const float MAX_ENERGY = 100;
	public const float MAX_COMPOSURE = 100;
	public const float MAX_2D_SPEED = 1250;
	public const float STAND_SPEED = 2; // can stand up when moving slower than this speed

	public readonly Vector4 WANDER_BOUNDS = new Vector4(100, 100, 1820, 1340);
	public const float WANDER_ARRIVED_DIST = 150;

	// === Exported Vars === (PascalCase)
	/// <summary>
	/// the chance (per second) that the virus will request starting a new game. Divide 1 by this to estimate the amount of time it will take for the virus to request a game when it is able to.
	/// </summary>
	[Export] Curve ChanceLeaveWanderByTime;
	[Export] Vector2 GrabbedVisualOffset = new Vector2(0, -75);
	[Export] float MinWanderTimeBeforeOpenRequest = 1.0f; //Min time between games
	[Export] CollisionShape2D WanderRegion;
	[Export(PropertyHint.Flags, "GRAB_TARGET:4, DEBUG_RIGIDBODY:8")] int InteractionType = 4;

	// === Public Vars === (PascalCase)
	public RigidBody2D RB;
	public Area2D GrabTarget;
	public Vector2 Bounds = new Vector2(1920, 1440);
	public bool Grabbable = true;
	public bool MouseInGrabTarget = false;
	public bool MouseInRB = false;

	public bool MouseOver { get { return MouseInGrabTarget || MouseInRB; } }

	public float Energy
	{
		get { return _energy; }
		set {UpdateEnergy(value);}
	}
	public float Composure 
	{ 
		get { return _composure; } 
		set {UpdateComposure(value);}
	}

	public VirusState State
	{
		get;
		private set;
	} = VirusState.WANDER;

	public Vector2 DisplayGlobalPos
	{
		get { return _display.GlobalPosition; } 
	}

	// === Private Vars === (_underscoredCamelCase)
	private Node2D _display;
	private Node2D _displayOffsetParent;
	private RandomNumberGenerator _rng;
	private float _energy = MAX_ENERGY / 4.0f;
	private float _composure = MAX_COMPOSURE;

	private KinematicCollision2D _collision;
	private Control _statDisplay;
	private IsometricRemoteTransform _isoRemote;
	private bool _grabbed = false;
	private float _ungrabbedDamp;
	private float _ungrabbedGrav;
	private StaticBody2D _pinBody;
	private PinJoint2D _pinJoint;
	private Vector2 _pinBodyPos;
	private TextureProgressBar _energyDisplay;
	private TextureProgressBar _composureDisplay;
	private bool _clickedOnRB = false;
	private Vector2 _targetLocation = Vector2.Zero;

	private Array<Area2D> _enteredGameFolders;
	private Timer _gameStartTimer;
	private Timer _retargetTimer;
    private Vector2 _wanderSpeed = new Vector2(200.0f, 400.0f);

	private float _timeInState;
	private bool _startedGameRecently = false;
	
	// === Godot Methods ===
	
	public VirusController()
	{
		//runs when the object is created in memory, Parent -> Child
		_rng = new RandomNumberGenerator();
	}
	
	public override void _Ready()
	{
        //runs when the object and its children are ready, Child -> Parent
        RB = GetNode<RigidBody2D>("VirusPhysics");
		GrabTarget = GetNode<Area2D>("%GrabTarget");
		_isoRemote = GetNode<IsometricRemoteTransform>("%VisualsIsoConverter");
		_display = GetNode<Node2D>("%VirusDisplay");
		_displayOffsetParent = GetNode<Node2D>("%DisplayRotateSkewParent");

        RB.MouseEntered += () =>
        {
            MouseInRB = (true && ((InteractionType & 8) != 0));
        };

        RB.MouseExited += () =>
        {
			MouseInRB = false;
        };

        GrabTarget.MouseEntered += () =>
		{
			MouseInGrabTarget = (true && ((InteractionType & 4) != 0));
        };

        GrabTarget.MouseExited += () =>
        {
            MouseInGrabTarget = false;
        };


        VisibilityChanged += OnVirusVisChange;

		_pinBody = GetNode<StaticBody2D>("%StaticPin");
		_pinBodyPos = _pinBody.Position;
		_pinJoint = _pinBody.GetNode<PinJoint2D>("%GrabPin");
		_ungrabbedDamp = RB.AngularDamp;

		_statDisplay = GetNode<Control>("%VirusStatDisplay");

        _targetLocation = GetGlobalWanderLoc();

        _energyDisplay = GetNode<TextureProgressBar>("%EnergyBar");
		_energyDisplay.Value = _energy;
		_composureDisplay = GetNode<TextureProgressBar>("%ComposureBar");
		_composureDisplay.Value = _composure;

		_enteredGameFolders = new();
		_gameStartTimer = GetNode<Timer>("%GameStartTimer");
		_gameStartTimer.Timeout += () =>
		{
			EmitSignal(SignalName.RequestGame);
			_startedGameRecently = true;
		};

		_retargetTimer = GetNode<Timer>("%RetargetTimer");

    }
	
	// Prefer using PhysicsProcess over Process
	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;

		if(_grabbed)
		{
			_pinBody.Position = _clickedOnRB ?
				RB.GetLocalMousePosition() :
				GrabTarget.GetLocalMousePosition().Rotated(Mathf.DegToRad(-45.0f) - _pinBody.GlobalRotation);
		}
		else if (!RB.Freeze)
		{
			(bool, VirusState) stateChange; //not checking here, as we don't want to roll every frame in some states (wander)
			_timeInState += dt;	
			switch (State)
			{
				case VirusState.WANDER:
					if(RB.GlobalPosition.DistanceSquaredTo(_targetLocation) <= WANDER_ARRIVED_DIST * WANDER_ARRIVED_DIST)
					{
						stateChange = CheckStateChange(State);
						if (stateChange.Item1)
						{
							State = stateChange.Item2;
						}
						else
						{
                            SetTargetLocation(GetGlobalWanderLoc(), true);
                        }

                    }
					else
					{
						RB.ApplyCentralImpulse(GetImpulseToAchieveVel((_targetLocation - RB.GlobalPosition).Normalized() * Mathf.Lerp(_wanderSpeed.X, _wanderSpeed.Y, _energy/MAX_ENERGY)));

                    }


					break;

				case VirusState.THROWN:

                    stateChange = CheckStateChange(State);

                    if (stateChange.Item1)
                    {
                        State = stateChange.Item2;
                    }

                    break;

				case VirusState.SEEK_GAME:

					if (IsInstanceValid(_retargetTimer) && _retargetTimer.IsStopped())
					{
						_retargetTimer.Start();
						// find the nearest folder and seek it
						EmitSignal(SignalName.RequestSeekToGameFolder);
					}

					// opens games from timer of entering folder
					stateChange = CheckStateChange(State);

					if (stateChange.Item1)
					{
						State = stateChange.Item2;
					}
					else
					{
                        RB.ApplyCentralImpulse(GetImpulseToAchieveVel((_targetLocation - RB.GlobalPosition).Normalized() * _wanderSpeed));
                    }


                    break;

				case VirusState.ASLEEP:

					// try to not move
                    RB.ApplyCentralImpulse(GetImpulseToAchieveVel(Vector2.Zero));

                    stateChange = CheckStateChange(State);

					if (stateChange.Item1)
					{
						State = stateChange.Item2;
					}
					// TODO: the actual stuff for "sleeping" animations, etc.

                    break;
			}


		}

		IntegrateRBForces(PhysicsServer2D.BodyGetDirectState(RB.GetRid()));
	}

    public override void _Input(InputEvent @event)
    {
        //inspect_desktop_virus
        if (@event.IsAction("grab_desktop_virus"))
		{
			if(@event.IsPressed() && Grabbable && MouseOver)
			{
				if(!_grabbed)
				{
                    _grabbed = true;
                    _pinJoint.NodeA = _pinJoint.GetPathTo(RB);
                    RB.AngularDamp = GRABBED_DAMP;
                    _clickedOnRB = MouseInRB;
                    _displayOffsetParent.Position += GrabbedVisualOffset;
                }

            }
			else if (@event.IsReleased())
			{
				Drop();
            }
			
		}
		if (@event.IsAction("inspect_desktop_virus"))
		{
			GD.Print(GetLocalMousePosition());
			if(@event is InputEventMouseButton mb && mb.IsPressed() && MouseOver)
			{
				_statDisplay.Visible = !_statDisplay.Visible;
			}
		}

    }

    // === Further Methods === (PascalCase, local variables camelCase)

	public (bool, VirusState) CheckStateChange(VirusState oldState)
	{
		VirusState newState = oldState;
		switch(State)
		{
			case VirusState.WANDER:
				float leaveWanderTimeRoll = _rng.Randf();
				if(!_grabbed && leaveWanderTimeRoll <= ChanceLeaveWanderByTime.Sample(_timeInState))
				{
					if(_rng.RandfRange(0, Energy) > _rng.RandfRange(0, MAX_ENERGY - Energy))
					{
						newState = VirusState.SEEK_GAME;
					}
					else
					{
						newState = VirusState.ASLEEP;
					}
				}
				break;

			case VirusState.ASLEEP:
				// TODO: Make more developed! for now just sleeps for 10 seconds..
				if(_timeInState > 4.0f)
				{
					newState = VirusState.WANDER;
				}

				break;

			case VirusState.SEEK_GAME:
				if (_startedGameRecently)
				{
					_startedGameRecently = false;
					newState = VirusState.WANDER;
				}
				break;

			case VirusState.THROWN:

                if (RB.LinearVelocity.LengthSquared() < STAND_SPEED * STAND_SPEED)
                {
					newState = VirusState.WANDER;
                }

				break;

        }

		// reset time in state
        if (newState != oldState)
		{
			_timeInState = 0; // TODO: update here or where State is actually set? 
			return (true, newState);
		}

		return (false, newState);
	}

    public void IntegrateRBForces(PhysicsDirectBodyState2D state)
    {

		state.LinearVelocity = state.LinearVelocity.LimitLength(MAX_2D_SPEED);

    }

	public void OnVirusVisChange()
	{
		if(Visible)
		{
			// reset related vars for internal behavior
			State = VirusState.THROWN;
			_timeInState = 0;
		}
	}

	public void Drop()
	{
		if(_grabbed == false)
		{
			return;
		}

        _grabbed = false;
        _pinJoint.NodeA = null;
        _pinBody.Position = _pinBodyPos;
        RB.AngularDamp = _ungrabbedDamp;
		_displayOffsetParent.Position -= GrabbedVisualOffset;
		State = VirusState.THROWN;
		_timeInState = 0;
    }

	public void SetTargetLocation(Vector2 globalLoc, bool isCartesian)
	{
		if (isCartesian)
		{
			_targetLocation = globalLoc;
		}
		else
		{
			_targetLocation = CartIsoConverter.IsometricPosToCartesian(globalLoc, _isoRemote.AspectRatio);
		}
	}

	private Vector2 GetImpulseToAchieveVel(Vector2 targetVelocity)
	{
		Vector2 dir = targetVelocity - RB.LinearVelocity;

		float mag = dir.Length(); 
		dir = dir.Normalized();

		mag *= RB.Mass;
		mag = Mathf.Clamp(mag, 0, MAX_IMPULSE);

		return dir * mag;
	}

	private void UpdateEnergy(float value)
	{
		value = Mathf.Clamp(value, 0, MAX_ENERGY);

		_energyDisplay.Value = value;

		_energy = value;
	}

	private void UpdateComposure(float value)
	{
        value = Mathf.Clamp(value, 0, MAX_COMPOSURE);

		_composureDisplay.Value = value;

        _composure = value;
	}

	private Vector2 GetGlobalWanderLoc()
	{
		if(!IsInstanceValid(WanderRegion))
		{
			GD.PushWarning("Virus does not have wander region, and so is wandering to (1000, 0)");
			return new Vector2(1000, 0);
		}

        var shape = WanderRegion.Shape as RectangleShape2D;

        var localPoint = new Vector2(
            _rng.RandfRange(-shape.Size.X / 2.0f, shape.Size.X / 2.0f),
            _rng.RandfRange(-shape.Size.Y / 2.0f, shape.Size.Y / 2.0f)
            );

        return WanderRegion.ToGlobal(localPoint);
    }


	private void RegisterEnteredGamesFolder(Area2D other)
	{
		if(other is GameFolderArea folder)
		{
			if (!_enteredGameFolders.Contains(folder))
			{
				// check before adding 
				if (_enteredGameFolders.Count == 0)
				{
					_gameStartTimer.Start();
				}
				_enteredGameFolders.Add(folder);
			}
		}
	}

	private void RegisterExitedGamesFolder(Area2D other)
	{
		if (other is GameFolderArea folder)
		{
			if (_enteredGameFolders.Contains(folder))
			{
				_enteredGameFolders.Remove(folder);
				// check after adding
                if (_enteredGameFolders.Count == 0)
                {
                    _gameStartTimer.Stop();
                }
            }
		}
	}

}
