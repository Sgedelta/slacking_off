using Godot;
using Godot.Collections;
using System;

namespace SlackingOff;

public partial class PushyText : Node2D
{
	// === Signals === (PascalCaseEventHandler())
	[Signal] public delegate void FinishedTextDisplayEventHandler();
	[Signal] public delegate void NextRequestedEventHandler(string id);

	// === Enums === (PascalCase, members CONSTANT_CASE)

	// === Constants === (CONSTANT_CASE)

	// === Exported Vars === (PascalCase)

	[Export] public bool DoTypingEffect = true;
	[Export] public float CenteredTimePerCharacter = .075f;
	[Export] public float TimePerCharacterVariance = .025f;

    // === Public Vars === (PascalCase)

    public Panel TextBox;
	public RichTextLabel Text;
	public HFlowContainer ButtonContainer;


	public bool IsTypewriterRunning
	{
		get
		{
			return IsInstanceValid(_typewriterTween) && _typewriterTween.IsRunning();
		}
	}

	// === Private Vars === (_underscoredCamelCase)
	private RandomNumberGenerator _rng;
	private Tween _typewriterTween;

	private bool _buttonAdjusted = false;
	private bool _allTextShown = false;
	private string? _simpleNextID = null;
	
	// === Godot Methods ===
	
	public PushyText()
	{
		//runs when the object is created in memory, Parent -> Child
		_rng = new RandomNumberGenerator();	
	}
	
	public override void _Ready()
	{
        //runs when the object and its children are ready, Child -> Parent

        TextBox = GetNode<Panel>("PushyTextbox");
        Text = TextBox.GetNode<RichTextLabel>("Text");
		ButtonContainer = TextBox.GetNode<HFlowContainer>("ButtonContainer");


    }

    // === Further Methods === (PascalCase, local variables camelCase)

	public void SetFromEntry(TextEntry e)
	{
		SetText(e.FormattedText);
		SetButtons(e.ButtonOptions, e.Gotos);
        // gotos garunteed to have at least 1 entry, which will be the next option or "STOP". don't set simple next if there are multiple options
        if (e.Gotos.Count == 1)
		{
            _simpleNextID = e.Gotos[0];
        }
		else
		{
			// set back to null to make sure previous one doesn't run again
			_simpleNextID = null;
		}
    }

	public void SetText(string formattedText)
	{
        Text.Text = formattedText;
		StartTypeEffect();
    }

	public void SetText(string formattedText, bool anim)
	{
		if(anim)
		{
			SetText(formattedText);
		}
		else
		{
			SetTextNoAnim(formattedText);
		}
	}


    public void SetTextNoAnim(string formattedText)
    {
        Text.Text = formattedText;
		Text.VisibleCharacters = -1;
        _allTextShown = true;
    }

    public void SetAllCharactersHidden()
	{
		if (IsTypewriterRunning)
		{
			_typewriterTween.Kill();
		}
		Text.VisibleCharacters = 0;
	}

	public void StartTypeEffect(int fromAmount = 0)
	{
        if (IsTypewriterRunning)
        {
            _typewriterTween.Kill();
        }
		Text.VisibleCharacters = fromAmount;
        _allTextShown = false;

        string parsed = Text.GetParsedText();

		_typewriterTween = CreateTween();
		for(int i = 0; i < parsed.Length; i++) 
		{
				_typewriterTween.TweenCallback(Callable.From(() => { Text.VisibleCharacters += 1; }));
				_typewriterTween.TweenInterval(
					_rng.RandfRange( 
						Mathf.Max(0, CenteredTimePerCharacter - TimePerCharacterVariance), 
						CenteredTimePerCharacter + TimePerCharacterVariance
						)
					);
		}
		_typewriterTween.TweenCallback(Callable.From(() => { 
			EmitSignal(SignalName.FinishedTextDisplay);
            Text.VisibleCharacters = -1;
            _allTextShown = true;
        }));
    }

	public void FastForwardTypewriter()
	{
		if (IsTypewriterRunning)
        {
            _typewriterTween.Kill();

            Text.VisibleCharacters = -1;
            _allTextShown = true;
            EmitSignal(SignalName.FinishedTextDisplay);
        }
    }

	// requests to move to the next item if there is only one. if there are multiple, will not do anything. must have called set by entry or passed a next
	public void MoveToNext(string? next = null)
	{
		if ((next ?? _simpleNextID) != null)
		{
			EmitSignal(SignalName.NextRequested, (next ?? _simpleNextID));
		}
	}


	public void SetButtonAdjusted(bool value)
	{
		float newTextBottom = -10;

		if (value)
		{
			newTextBottom = ButtonContainer.OffsetTop - 10f;
		}

		Text.SetAnchorAndOffset(Side.Bottom, 1.0f, newTextBottom, false);
		ButtonContainer.Visible = value;
		_buttonAdjusted = value;
	}

	private void ClearButtonContainer()
	{
        foreach (Node c in ButtonContainer.GetChildren())
        {
            c.QueueFree();
        }
    }

	public void SetButtons(Array<string> options, Array<string> gotos, int buttonsPerRow = 2)
	{
		foreach(string o in options)
		{
			GD.Print("Option: ", o);
		}

		ClearButtonContainer();

        if (options == null || options.Count == 0)
		{
			SetButtonAdjusted(false);
            return;
		}

		float buttonMinWidth = ((ButtonContainer.Size.X - ButtonContainer.GetThemeConstant("h_separation")) / buttonsPerRow) - 2.0f; //-2 here for a bit of forgiveness

		for (int i = 0; i < options.Count; i++)
		{
			string opt = options[i];
			string next = gotos[i] ?? "STOP";

            Button b = new Button();
			b.Text = opt;
			b.Theme = ButtonContainer.Theme;
			b.Pressed += () =>
			{
				EmitSignal(SignalName.NextRequested, next);
			};
			b.Name = $"DialogButton_{next}";
			b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
			b.CustomMinimumSize = new Vector2(buttonMinWidth, 0.0f);
			b.Visible = _allTextShown;
			Connect(SignalName.FinishedTextDisplay, Callable.From(() => { b.Visible = true; }), (uint)ConnectFlags.OneShot);

			ButtonContainer.AddChild(b);
		}

        SetButtonAdjusted(true);


    }

}
