using Godot;
using Godot.Collections;
using System;
using System.Linq;

namespace SlackingOff;

public partial class OS : Control
{
	// === Signals === (PascalCaseEventHandler())
	[Signal] public delegate void AppOpenedOrClosedEventHandler(AppWindow win, int app, int appID, bool opened);

	// === Enums === (PascalCase, members CONSTANT_CASE)
	public enum ProcessNames
	{
		NONE,
		WORK,
		SNAKE,

		PROCESS_MAX
	}

	// === Constants === (CONSTANT_CASE)
	private readonly Theme _OS_THEME = ResourceLoader.Load<Theme>("res://assets/os/themes/os_main.tres");
	private const int _BUTTON_MAX_WIDTH = 350;
	private const int _BUTTON_MIN_WIDTH = 150;
	private readonly ProcessNames[] _GAME_PROCESSES = { ProcessNames.SNAKE };


	// === Exported Vars === (PascalCase)
	[Export] public PackedScene AppWindowScene { get; set; }
	[Export] public Dictionary<ProcessNames, PackedScene> ProcessPackedScenes = new();
	
	// === Public Vars === (PascalCase)

	public Dictionary<int, AppWindow> RunningApps = new();
	public Dictionary<int, Button> AppButtons = new();

	// === Private Vars === (_underscoredCamelCase)
	Control _windowParent;
	Control _taskBarContainer;

	VirusController _virus;

	
	// === Godot Methods ===
	
	public OS()
	{
		//runs when the object is created in memory, Parent -> Child
	}
	
	public override void _Ready()
	{
		//runs when the object and its children are ready, Child -> Parent
		_windowParent = GetNode<Control>("%WindowParent");
		_taskBarContainer = GetNode<Control>("%TaskBarAlign");

		_virus = GetNode<VirusController>("%Virus");
		_virus.RequestGame += OnVirusRequestGame;
		_virus.RequestSeekToGameFolder += () => { TellVirusWhereNearestGameFolderIs(_virus); };

		AppOpenedOrClosed += (win, app, id, opened) => { UpdateVirusVisibility(); };
    }

    // Prefer using PhysicsProcess over Process
    public override void _PhysicsProcess(double delta)
	{
		
	}


	// === Further Methods === (PascalCase, local variables camelCase)

	public void OnVirusRequestGame()
	{
		// currently just opens a game if there are no apps running
		if(RunningApps.Count == 0)
		{
			OpenRandomGame();
		}
	}

	public void OnMouseLeavesOS()
	{
		_virus.Drop();
	}

	public void StartApp(ProcessNames appType)
	{
		// create
		AppWindow appWin = (AppWindow)AppWindowScene.Instantiate();

		int id = GetFirstAvailAppID();
        GD.Print("adding app with id ", id);
		GD.Print("num running apps: ", RunningApps.Count);
        RunningApps.Add(id, appWin);

		appWin.Setup(id, appType, ProcessPackedScenes[appType]);

		appWin.Position = Size / 2 - appWin.Size / 2 + new Vector2(0, -40); //moves 40 up after to adjust for taskbar

        appWin.AppName = appType switch
        {
            ProcessNames.WORK => "Very Important Work",
			ProcessNames.SNAKE => "Snake.exe",
            _ => "WIN_ERR"
        };

        // hook up closing effects
        appWin.Connect(AppWindow.SignalName.TreeExited, Callable.From(() => { CleanupApp(id); }), (uint)ConnectFlags.OneShot);
		appWin.Connect(Control.SignalName.FocusEntered, Callable.From(() => { Callable.From(SetOnlyTopAppUnpaused).CallDeferred(); }));

		// do specific setup here
		switch (appType)
		{
			case ProcessNames.WORK:
				appWin.Connect(AppWindow.SignalName.SetupCompleted, Callable.From<AppWindow>((_) => { appWin.SetFullscreen(true, Size.X, Size.Y); }), (uint)ConnectFlags.OneShot);
				break;
			case ProcessNames.SNAKE:
				break;


			case ProcessNames.NONE:
			default:
				GD.PushWarning("Attempted to start app with no valid process type! created node was ", appWin.Name);
				break;
		}

		// create button for task
		Button taskButton = new Button();
		taskButton.Theme = _OS_THEME;
		taskButton.ThemeTypeVariation = "TaskbarButton";

		taskButton.Text = appWin.AppName;

		taskButton.CustomMaximumSize = new Vector2(_BUTTON_MAX_WIDTH, -1);
		taskButton.CustomMinimumSize = new Vector2(_BUTTON_MIN_WIDTH, 0);
		taskButton.SizeFlagsHorizontal = SizeFlags.Fill;

		taskButton.Pressed += () => { appWin.GrabFocus(); };

		AppButtons.Add(id, taskButton);

        // put in scene
        _windowParent.AddChild(appWin);
        appWin.GrabFocus();

        _taskBarContainer.AddChild(taskButton);

		SetOnlyTopAppUnpaused();


        EmitSignal(SignalName.AppOpenedOrClosed, appWin, (int)appType, id, true);

    }

	public bool CloseApp(int id)
	{
		if(!RunningApps.ContainsKey(id))
		{
			return false;
		}

		RunningApps[id].QueueFree();
		CleanupApp(id);

        return true;
	}

	public int GetFirstAvailAppID()
	{
		// base cases
		if (RunningApps.Count == 0)
		{
			return 0;
		}
		else if (RunningApps.Count == 1)
		{
			// we want 1 if the only thing is zero, otherwise we take the 0 slot
			return RunningApps.Keys.First() == 0 ? 1 : 0;
		}

		// keys as an ascending sorted list
		var ids = RunningApps.Keys.OrderBy(n => n).ToList();

		// if the earliest element is larger than 0, take 0 slot
		if(ids[0] > 0)
		{
			return 0;
		}

		// otherwise we do some linq stuff to grab the lowest pair
		var lowest_pair = ids.Zip(ids.Skip(1), (curr, next) => new { curr, next }) // zip every element with the element after, (drops last element)
			.Where(pair => pair.next - pair.curr > 1) // only gaps we can fit in
			.FirstOrDefault();

		if (lowest_pair != null)
		{
			return lowest_pair.curr + 1;
		}
		else
		{
			// no gaps, return the next number
			return ids.Last() + 1;
		}

	}

	private void CleanupApp(int appID)
	{
		if(!RunningApps.ContainsKey(appID))
		{
			return;
		}
		AppWindow window = RunningApps[appID];
        RunningApps.Remove(appID);

		// clear the button
		if(AppButtons.ContainsKey(appID))
        {
            Button b = AppButtons[appID];
            AppButtons.Remove(appID);

            b.QueueFree();
        }

		int appType = (int)window.AppType;
		EmitSignal(SignalName.AppOpenedOrClosed, window, appType, appID, false);
    }

	public void SetOnlyTopAppUnpaused()
	{
		foreach(var window in RunningApps.Values)
		{
			window.SetPauseState(window.GetIndex() != _windowParent.GetChildCount() - 1);
		}
	}

	public void OpenRandomGame() 
	{
		// TODO: update with _GAME_PROCESSES when we have more than 1 game
		StartApp(ProcessNames.SNAKE);

    }

    public void UpdateVirusVisibility()
	{
		if(RunningApps.Count > 0)
		{
			_virus.Visible = false;
			_virus.RB.Freeze = true;
		}
		else
		{
            _virus.Visible = true;
			_virus.RB.Freeze = false;

        }
	}

    private void TellVirusWhereNearestGameFolderIs(VirusController v)
    {
		var GameLocationNodes = GetTree().GetNodesInGroup("GameLocation");

		if (GameLocationNodes.Count == 0)
		{
			GD.PushWarning("Not setting virus ", v.Name, "'s target position because could not find a node in GameLocation group");
			return;
		}

        v.SetTargetLocation(
			(GameLocationNodes
            .Where(n => n is Node2D).OrderBy(n => (n as Node2D).GlobalPosition.DistanceSquaredTo(v.DisplayGlobalPos))
			.First() as Node2D).GlobalPosition
			, false);
    }

}
