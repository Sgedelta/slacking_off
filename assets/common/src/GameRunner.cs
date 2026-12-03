using Godot;
using System;
using System.IO.Compression;

namespace SlackingOff;

/// <summary>
/// Gamerunner is the primary game manager class. it controls the primary flow of the game and related values.
/// Additionally collects generic game inputs if required, such as for switching camera views.
/// </summary>
public partial class GameRunner : Node
{
	// === Signals === (PascalCaseEventHandler())

	[Signal] public delegate void BossArrivalStageChangedEventHandler(int stage);
	// === Enums === (PascalCase, members CONSTANT_CASE)
	[Flags]
	public enum GameState
	{
		NONE = 0,
		VIRUS_GAME_RUNNING = 1 << 0,
		WORK_SCREEN_UP = 1 << 1,
		BOSS_PRESENT = 1 << 2,
		ONBOARDING_COMPLETE = 1 << 3,
	}

	public enum BossArrivalStage
	{
		NONE =  0,
		MUSIC = 1,
		FOOTSTEPS = 2, // and exclamation point
		ARRIVED = 3, // boss_present
	}
	// === Constants === (CONSTANT_CASE)

	// === Exported Vars === (PascalCase)
	[Export] public float VirusEnergyGain = 1.0f;
	[Export] public float VirusEnergyDrainOnGameComplete = 25f;

	[Export] public float BossTimeMin = 60f;
	[Export] public float BossTimeMax = 90f;
	[Export] public bool BossTimerEnabled = true;
	[Export] public float BossMusicStageTime = 10f;
	[Export] public float BossFootstepsStageTime = 5f;

	// === Public Vars === (PascalCase)
	public GameState State
	{
		get
		{
			return _state;
		}
		// use methods for set - SetSingleStateFlag (preferred), OverwriteStateFlags
	}



	// === Private Vars === (_underscoredCamelCase)
	private GameState _state;
	private OS _os;
	private VirusController _virus;
	private Node3D _bossGame;
	private CameraController _cameraController;
	private MultitaskGame _mtGameController;
	private AppWindow _TEMP_MTGameWindow;

	private float _bossTimer;
	private Godot.RandomNumberGenerator _bossRng = new();
	private Node _sound;
	private BossArrivalStage _arrivalStage = BossArrivalStage.NONE;

	// === Godot Methods ===

	public GameRunner()
	{
		//runs when the object is created in memory, Parent -> Child
	}
	
	public override void _Ready()
	{
		//runs when the object and its children are ready, Child -> Parent
		_os = GetNode<OS>("%OS");
		_bossGame = GetNode<Node3D>("%BossMinigame");
		_cameraController = GetNode<CameraController>("%CameraController");
		_virus = _os.GetNode<VirusController>("%Virus");

		_os.AppOpenedOrClosed += HandleAppOpenOrClose;
		_bossGame.Connect("game_over", Callable.From<bool>(BossGameWon));

		//Callable.From(() => _os.StartApp(OS.ProcessNames.WORK)).CallDeferred();

		_bossRng.Randomize();
		ResetBossTimer();
		_sound = GetNode("SoundController");
	}
	
	// Prefer using PhysicsProcess over Process
	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;
		// check states and update things as needed.
		if(State.HasFlag(GameState.WORK_SCREEN_UP) || !State.HasFlag(GameState.VIRUS_GAME_RUNNING))
		{
			_virus.Energy += VirusEnergyGain * dt;
		}


		if(BossTimerEnabled && !State.HasFlag(GameState.BOSS_PRESENT))
		{
			_bossTimer -= dt;
			UpdateBossArrival();
			if(_bossTimer <= 0f)
			{
				SetSingleStateFlag(GameState.BOSS_PRESENT, true);
			}
		}

		// update downstream values
		if(IsInstanceValid(_mtGameController))
		{
			_mtGameController.SetSpawnTimeByNormalizedDifficulty(_virus.Energy / VirusController.MAX_ENERGY);
		}
	}

	public override void _Input(InputEvent @event)
	{
		if(Godot.OS.IsDebugBuild() && @event.IsActionPressed("DEBUG_force_boss_start"))
		{
			SetSingleStateFlag(GameState.BOSS_PRESENT, !_state.HasFlag(GameState.BOSS_PRESENT));
		}
	}

	// === Further Methods === (PascalCase, local variables camelCase)

	/// <summary>
	/// Sets the game state to the provided game state, calling additional methods as appropriate. 
	/// will only change a single flag. Preferred method of setting game flags.
	/// </summary>
	/// <param name="stateChange"></param>
	/// <param name="on">if the flag should be written to true or written to false</param>
	/// <returns>true if the state is able to be changed. false otherwise.</returns>
	public bool SetSingleStateFlag(GameState stateChange, bool on) 
	{
		// TODO: Improve, this is just getting a basic version in.

		// check invalid transitions - TODO: determine what transitions are invalid, other than no-ops
		GameState oldState = _state;
		GameState newState = on ? _state | stateChange : _state & ~stateChange;
		if (oldState == newState)
		{
			return false;
		}

		// update backing
		_state = newState;

		// call methods - based on new state and oldstate
		CallStateTransitionMethods(oldState, _state);

		return true;
	}

	private void CallStateTransitionMethods(GameState prev, GameState curr)
	{
		//NOTE: be careful about ifs and elses here. because these are flags, many can change at once. be sure to else/elif correctly!!

		// boss left
		if(prev.HasFlag(GameState.BOSS_PRESENT) && !curr.HasFlag(GameState.BOSS_PRESENT))
		{
			_bossGame.Call("stop_game", false, false);
			_cameraController.GoToState(CameraController.CameraPositions.COMPUTER);
            AudioServer.SetBusVolumeDb(3, 0);
			AudioServer.SetBusVolumeDb(4, 0);
            //WorkClosed(_TEMP_MTGameWindow, false);
            ResetBossTimer();
		}
		// or boss arrived
		else if(!prev.HasFlag(GameState.BOSS_PRESENT) && curr.HasFlag(GameState.BOSS_PRESENT))
		{
			SetArrivalStage(BossArrivalStage.ARRIVED);
			_bossGame.Call("start_round", 0);
			_cameraController.GoToState(CameraController.CameraPositions.BOSS);
			if(!curr.HasFlag(GameState.WORK_SCREEN_UP))
			{
				_os.StartApp(OS.ProcessNames.WORK);
			}
		}

	}

	/// <summary>
	/// Overwrites all state flags to a new state, disregarding all old flags.
	/// </summary>
	/// <param name="newState"></param>
	public void OverwriteStateFlags(GameState newState)
	{
		_state = newState;
		// TODO: Call methods?
	}


	public void HandleAppOpenOrClose(AppWindow win, int appTypeEnum, int id, bool opened)
	{
		OS.ProcessNames appType = (OS.ProcessNames)appTypeEnum;

		switch(appType)
		{
			case OS.ProcessNames.WORK:
				if(opened)
				{
					// TODO: store the work window's / mutlitask's controller to be updated?
					win.SetupCompleted += RegisterMTGameController;

					SetSingleStateFlag(GameState.WORK_SCREEN_UP, true);
				}
				else
				{
					SetSingleStateFlag(GameState.WORK_SCREEN_UP, false);
				}
			break;
			case OS.ProcessNames.SNAKE:
				if(opened)
				{
					win.Connect(AppWindow.SignalName.CloseRequested, Callable.From<AppWindow, bool>(VirusGameOver), (uint)ConnectFlags.OneShot);

                    SetSingleStateFlag(GameState.VIRUS_GAME_RUNNING, true);
				}
				else
				{
					SetSingleStateFlag(GameState.VIRUS_GAME_RUNNING, false);
				}
			break;


			default:
				GD.PushError("App Type ", appType, " from int ", appTypeEnum, " not recognized for close or open behavior!");
				return; //do nothing if not recognized
		}

	}

	private void RegisterMTGameController(AppWindow win)
	{
		_mtGameController = (MultitaskGame)win.SubsceneController;
		_TEMP_MTGameWindow = win;
		if(!IsInstanceValid(_mtGameController))
		{
			return;
		}

		win.Connect(AppWindow.SignalName.CloseRequested, Callable.From<AppWindow, bool>(WorkClosed), (uint)ConnectFlags.OneShot);
		
	}

	private void WorkClosed(AppWindow win, bool byVirus)
	{
		_os.CloseApp(win.AppID); //will cause HandleAppOpenOrClosed to run
		//TEMP: if you lose boss game ends, this would be getting yelled at later.
		if (byVirus) 
		{
			SetSingleStateFlag(GameState.BOSS_PRESENT, false);
		}
		else
		{
			// TODO: revisit post build! this currently does not care about if WE closed it..
			_virus.Composure -= 10;

		}

	}

	private void BossGameWon(bool won)
	{
		if(won)
		{
			// TODO: make more robust!! this is very TEMP
			SetSingleStateFlag(GameState.BOSS_PRESENT, false);
			
		}
	}

	private void VirusGameOver(AppWindow win, bool won)
	{
		_os.CloseApp(win.AppID);

		if(won)
		{
			_virus.Energy -= VirusEnergyDrainOnGameComplete;

		}
	}

	private void ResetBossTimer()
	{
		_bossTimer = _bossRng.RandfRange(BossTimeMin, BossTimeMax);
		GD.Print(_bossTimer);
		SetArrivalStage(BossArrivalStage.NONE);
	}

	private void UpdateBossArrival()
	{
		if (_arrivalStage < BossArrivalStage.MUSIC && _bossTimer <= BossMusicStageTime)
		{
            _sound.Call("bus_fade", 3, -25, 2);
            _sound.Call("bus_fade", 4, -25, 2);
            SetArrivalStage(BossArrivalStage.MUSIC);
		}
		if (_arrivalStage < BossArrivalStage.FOOTSTEPS && _bossTimer <= BossFootstepsStageTime)
		{
			SetArrivalStage(BossArrivalStage.FOOTSTEPS);
		}
	}

	private void SetArrivalStage(BossArrivalStage stage)
	{
		if (_arrivalStage == stage) return;
		_arrivalStage = stage;
		EmitSignal(SignalName.BossArrivalStageChanged, (int)stage);
		_bossGame.Call("set_arrival_stage", (int)stage, Mathf.Max(_bossTimer, 0f));
	}
}
