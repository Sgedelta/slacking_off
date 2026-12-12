using Godot;
using Godot.Collections;
using System;
using System.Text;

[GlobalClass]
public partial class TextEntry : Resource
{
    [Export] public string ID;
    [Export] public string FormattedText;
    [Export] public Array<string> ButtonOptions;
    [Export] public Array<string> Gotos; 

    // must have default constructor for editor
    public TextEntry()
    {
        ButtonOptions = new Array<string>();
        Gotos = new Array<string>() {"STOP"};
    }

    /// <summary>
    /// creates and populates the data for this TextEntry with data from the CSV Line.
    /// CSV is expected to be in form of ID,FormattedText,ButtonOptions,Gotos.
    /// use special Goto key "STOP" to end text display. If no Gotos provided, STOP is default.
    /// </summary>
    /// <param name="csvLine"></param>
    public TextEntry(string csvLine, char sectionDelim = '\t', char optionDelim = '|')
    {
        // properly process line
        Array<string> data = ProcessEncodedString(csvLine, sectionDelim);

        // set fields with defaults
        ID = data[0] ?? "STOP";
        FormattedText = data[1] ?? "";
        ButtonOptions = ProcessEncodedString(data[2] ?? "", optionDelim);
        Gotos = ProcessEncodedString(data[3] ?? "", optionDelim);

        if (Gotos.Count == 0)
        {
            Gotos.Add("STOP");
        }

    }

    public static Array<string> ProcessEncodedString(string input, char delimiter)
    {
        Array<string> ret = new();
        bool quotes = false;
        StringBuilder curr = new StringBuilder();

        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];

            // quotes are escaped as double quotes 
            if (c == '"')
            {
                if (quotes && i + 1 < input.Length && input[i + 1] == '"')
                {
                    curr.Append('"');
                    i++; // Skip
                }
                else
                {
                    // any quote when quotes == false, closing quote only when quotes == true
                    quotes = !quotes;
                }
            }
            else if (!quotes && c == delimiter)
            {
                ret.Add(curr.ToString());
                curr.Clear();
            }
            else
            {
                curr.Append(c);
            }
        }
        // adds final if it exists
        if (curr.Length > 0)
        {
            ret.Add(curr.ToString()); 
        }
        

        return ret;
    }

}
