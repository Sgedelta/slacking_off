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

	// === Private Vars === (_underscoredCamelCase)
	private RandomNumberGenerator _rng;
	private Tween _typewriterTween;

	private bool _buttonAdjusted = false;
	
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

        SetText("this is a test of the [b]SetText[/b] [wave amp=25.0 freq=5.0]method![/wave] I hope it works");
		StartTypeEffect(0);

		var opts = new Array<string>() { "YES", "NO" };
        var gotos = new Array<string>() { "NEXT", "STOP" };

		SetButtons(opts, gotos);

    }

    // === Further Methods === (PascalCase, local variables camelCase)

	public void SetText(string formattedText)
	{
        Text.Text = formattedText;
		StartTypeEffect();
		FastForwardTypewriter();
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
    }

    public void SetAllCharactersHidden()
	{
		if (IsInstanceValid(_typewriterTween) && _typewriterTween.IsRunning())
		{
			_typewriterTween.Kill();
		}
		Text.VisibleCharacters = 0;
	}

	public void StartTypeEffect(int fromAmount = 0)
	{
        if (IsInstanceValid(_typewriterTween) && _typewriterTween.IsRunning())
        {
            _typewriterTween.Kill();
        }
		Text.VisibleCharacters = fromAmount;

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
		_typewriterTween.TweenCallback(Callable.From(() => { EmitSignal(SignalName.FinishedTextDisplay); }));
    }

	public void FastForwardTypewriter()
	{
		if (IsInstanceValid(_typewriterTween) && _typewriterTween.IsRunning())
        {
            _typewriterTween.Kill();
        }

		Text.VisibleCharacters = -1;
        EmitSignal(SignalName.FinishedTextDisplay);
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

	public void SetButtons(Array<string> options, Array<string> gotos, int buttonsPerRow = 2)
	{
		if(options == null || options.Count == 0)
		{
			SetButtonAdjusted(false);
			foreach (Node c in ButtonContainer.GetChildren())
			{
				c.QueueFree();
			}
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

			ButtonContainer.AddChild(b);
		}

	}

}
