using Godot;
using System;

namespace SlackingOff;

public partial class PushyText : Node2D
{
	// === Signals === (PascalCaseEventHandler())
	[Signal] public delegate void FinishedTextDisplayEventHandler();

	// === Enums === (PascalCase, members CONSTANT_CASE)

	// === Constants === (CONSTANT_CASE)

	// === Exported Vars === (PascalCase)

	[Export] public bool DoTypingEffect = true;
	[Export] public float CenteredTimePerCharacter = .075f;
	[Export] public float TimePerCharacterVariance = .025f;

	// === Public Vars === (PascalCase)

	public Panel TextBox;
	public RichTextLabel Text;

	// === Private Vars === (_underscoredCamelCase)
	private RandomNumberGenerator _rng;
	private Tween _typewriterTween;
	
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
        Text = GetNode<RichTextLabel>("PushyTextbox/Text");

        SetText("this is a test of the [b]SetText[/b] [wave amp=25.0 freq=5.0]method![/wave] I hope it works");
		StartTypeEffect(0);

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


}
