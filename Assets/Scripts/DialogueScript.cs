using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// A conversation, written as a plain .txt file so it's quick to write lots of them. Example:
//
//   === start
//   [met_chef] -> welcome_back
//   Chef: Welcome to my kitchen!
//   set met_chef
//   Chef: Hungry?
//   * Starving! -> stew
//   * [!got_stew] What's cooking?
//   * No thanks. -> end
//   Chef: Stew, of course.
//
// Every line is one of these:
//   === name            Starts a section. Conversations begin at "start" (or the Talk To's Start At).
//                       Reaching the next === ends the conversation; sections never run into each other.
//   Chef: Hello!        Someone says a line. The name is everything before the first colon.
//   Hello!              A line with no colon is narration (no name shown).
//   * Option text       A choice. Lines of * in a row make one menu. Picking one goes to its "-> section",
//                       or, if it has none, carries on after the menu.
//   -> name             Jump to a section. "-> end" ends the conversation.
//   set flag            Remember something for the rest of the game (see GameFlags). "set a b" sets both.
//   clear flag          Forget it again.
//   # comment           Ignored. So are blank lines.
// Extras that work on any line:
//   [flag] ...          Only happens if the flag is set. [!flag] = only if it isn't. [a !b] = a set and b not.
//                       On a choice, it goes after the star: "* [met_chef] Remember me?"
//   ... -> name         Jump after the line: "Chef: Off you go! -> end"
//
// Mistakes (like jumping to a section that doesn't exist) are reported in the Console every time
// you save a file in Assets/Dialogue (see Assets/Editor/DialogueChecker.cs).
public class DialogueScript
{
    public enum Kind { Say, Choice, Jump, Set, Clear, End }

    public class Step
    {
        public Kind kind;
        public string[] conditions = { }; // e.g. "met_chef", "!got_stew". All must be true.
        public string speaker = "";      // Say: who's talking ("" = narration)
        public string text = "";         // Say and Choice: the words. Set and Clear: the flags.
        public string target;            // the section to jump to afterwards, or null to carry on
        public int lineNumber;           // in the file, for error messages

        public bool ConditionsMet => conditions.All(GameFlags.Check);
    }

    public readonly string name;
    public readonly List<Step> steps = new();
    public readonly Dictionary<string, int> sections = new(); // section name -> index of its first step
    public readonly List<string> problems = new();            // mistakes found while reading the file

    public DialogueScript(TextAsset file) : this(file.name, file.text) { }

    public DialogueScript(string name, string text)
    {
        this.name = name;
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++) ReadLine(lines[i].Trim(), i + 1);
        steps.Add(new Step { kind = Kind.End, lineNumber = lines.Length });

        // Check every jump goes somewhere real.
        foreach (Step step in steps)
            if (step.target != null && step.target != "end" && !sections.ContainsKey(step.target))
                Problem(step.lineNumber, $"there's no section called '=== {step.target}'");
    }

    void ReadLine(string line, int lineNumber)
    {
        if (line == "" || line.StartsWith("#")) return;

        if (line.StartsWith("==="))
        {
            steps.Add(new Step { kind = Kind.End, lineNumber = lineNumber }); // the section before this one ends here
            string section = line.Trim('=', ' ');
            if (sections.ContainsKey(section)) Problem(lineNumber, $"there are two sections called '{section}'");
            sections[section] = steps.Count;
            return;
        }

        var step = new Step { lineNumber = lineNumber };

        if (line.StartsWith("*"))
        {
            step.kind = Kind.Choice;
            line = line.Substring(1).Trim();
        }

        // [conditions] at the start
        if (line.StartsWith("["))
        {
            int close = line.IndexOf(']');
            if (close < 0)
            {
                Problem(lineNumber, "a [ with no ]");
                return;
            }
            step.conditions = line.Substring(1, close - 1).Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
            line = line.Substring(close + 1).Trim();
        }

        // -> target at the end
        int arrow = line.IndexOf("->");
        if (arrow >= 0)
        {
            step.target = line.Substring(arrow + 2).Trim();
            line = line.Substring(0, arrow).Trim();
            if (step.target == "") Problem(lineNumber, "a -> with no section after it");
        }

        if (step.kind == Kind.Choice)
        {
            step.text = line;
            if (line == "") Problem(lineNumber, "a choice with no text");
        }
        else if (line == "") step.kind = Kind.Jump;
        else if (line.StartsWith("set ")) { step.kind = Kind.Set; step.text = line.Substring(4).Trim(); }
        else if (line.StartsWith("clear ")) { step.kind = Kind.Clear; step.text = line.Substring(6).Trim(); }
        else
        {
            step.kind = Kind.Say;
            int colon = line.IndexOf(':');
            if (colon >= 0)
            {
                step.speaker = line.Substring(0, colon).Trim();
                line = line.Substring(colon + 1).Trim();
            }
            step.text = line;
        }
        steps.Add(step);
    }

    void Problem(int lineNumber, string message) => problems.Add($"{name}.txt line {lineNumber}: {message}");
}
