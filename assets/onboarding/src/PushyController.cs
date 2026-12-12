using Godot;
using Godot.Collections;
using System;
using SCG = System.Collections.Generic;
using System.Linq;

namespace SlackingOff;

// record for reserved IDs, which are special behaviors that cannot be overriden, such as stop
public readonly record struct ReservedID(string Value)
{
    public static readonly ReservedID STOP = new("STOP");
	public static readonly ReservedID END_CONV = new("END_CONV");

    public override string ToString() => Value;

	// store as hash to avoid reflection in lookup
    public static readonly SCG.HashSet<string> AllValues = new(StringComparer.OrdinalIgnoreCase)
    {
        STOP.Value,
		END_CONV.Value
    };

	public static bool Exists(string? value) => 
		value is not null && AllValues.Contains(value);
}



public partial class PushyController : Node2D
{
	// === Signals === (PascalCaseEventHandler())

	// === Enums === (PascalCase, members CONSTANT_CASE)

	// === Constants === (CONSTANT_CASE)
	const bool ALLOW_ADVANCE_ON_INTERACT = true;
	const bool ALLOW_FF_ON_INTERACT = true;


    // === Exported Vars === (PascalCase)
    [Export(PropertyHint.File, "*.txt")] public string OnboardingFilePath { get; set; }
	[Export] public char SectionDelim = '|';
	[Export] public char OptionDelim = '|';

	// === Public Vars === (PascalCase)
	public string OnboardingID;
	public Dictionary<string, TextEntry> EntriesByID;

	// === Private Vars === (_underscoredCamelCase)
	private PushyText _display;
	private A2DClickChecker _interactArea;

    // === Godot Methods ===

    public PushyController()
	{
		//runs when the object is created in memory, Parent -> Child
	}
	
	public override void _Ready()
	{
		//runs when the object and its children are ready, Child -> Parent
		EntriesByID = new();

		LoadTextFilesIntoTextEntryDict(OnboardingFilePath);

		_display = GetNode<PushyText>("PushyText");

		_display.NextRequested += LoadTextByID;

		_interactArea = GetNode<A2DClickChecker>("InteractArea");
		_interactArea.AreaClicked += (_vp, _event, _shape) => { FastForwardOrAdvance(); };

		// testing:
		LoadTextByID("example_dialog_1");

	}
	
	// Prefer using PhysicsProcess over Process
	public override void _PhysicsProcess(double delta)
	{
		
	}
	
	// === Further Methods === (PascalCase, local variables camelCase)

	public void LoadTextFilesIntoTextEntryDict(string path)
	{
		if (!FileAccess.FileExists(path))
		{
			GD.PushError("Attempted Text File ", path, " does not exist!");
			return;
		}

		using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);

		// loop over file and create the text entries
		while (file.GetPosition() < file.GetLength())
		{
			string nextLine = file.GetLine();
			TextEntry newEntry = new TextEntry(nextLine, SectionDelim, OptionDelim);

			// check for reserved ids, do not store reserved ids
			if (ReservedID.Exists(newEntry.ID))
			{
				GD.PushError("Pushy Controller attempted to load data into reserved ID ", newEntry.ID, ". Please edit file to have a different ID.");
				continue;
			}

			// overwrite old entry with new entry, but warn about it, or store
			if (EntriesByID.ContainsKey(newEntry.ID))
			{
				EntriesByID[newEntry.ID] = newEntry;
				GD.PushWarning("Pushy Controller is overwriting entry \"", newEntry.ID, "\" with new content from file ", path);
			}
			else
			{
				EntriesByID.Add(newEntry.ID, newEntry);
			}

		}

	}


	public void LoadTextByID(string nextID)
	{
		// currently does not support multiple text boxes

		// for now, if-then chain for specific cases are best
		if(ReservedID.Exists(nextID))
		{
            if (nextID == ReservedID.STOP.Value)
            {
				_display.Visible = false;
            }
			else if (nextID == ReservedID.END_CONV.Value)
			{
				Visible = false;
			}
        }
		else
		{
			_display.Visible = true;

			_display.SetFromEntry(EntriesByID[nextID]);
		}

	}

	public void FastForwardOrAdvance()
	{
		if(ALLOW_ADVANCE_ON_INTERACT && !_display.IsTypewriterRunning)
		{
			_display.MoveToNext();
		}
		else if (ALLOW_FF_ON_INTERACT && _display.IsTypewriterRunning)
		{
			_display.FastForwardTypewriter();
		}
	}


}
