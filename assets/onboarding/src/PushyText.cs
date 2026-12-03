using Godot;
using System;

namespace SlackingOff;

public partial class PushyText : Node2D
{
	// === Signals === (PascalCaseEventHandler())

	// === Enums === (PascalCase, members CONSTANT_CASE)

	// === Constants === (CONSTANT_CASE)

	// === Exported Vars === (PascalCase)

	[Export] public bool DoTypingEffect = true;
	[Export] public float CenteredTimePerCharacter = .075f;
	[Export] public Vector2 TimePerCharacterVariance = new Vector2(-.025f, 0.25f);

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

		TextBox = GetNode<Panel>("PushyTextbox");
		Text = GetNode<RichTextLabel>("PushyTextbox/Text");
	}
	
	public override void _Ready()
	{
		//runs when the object and its children are ready, Child -> Parent
	}
	
	// === Further Methods === (PascalCase, local variables camelCase)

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

		_typewriterTween = CreateTween();
		//foreach(int i in Text.R)
    }

	public void SetTextNoAnim(string newText)
	{
		Text.Text = newText;
	}

}
