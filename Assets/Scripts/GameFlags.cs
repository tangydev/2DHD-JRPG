using System.Collections.Generic;
using UnityEngine;

// Facts about the game so far, like "met_chef" or "got_stew". A flag is either set or not.
// Dialogue checks and sets them (see DialogueScript), and later quests, doors and bosses can too.
public static class GameFlags
{
    static readonly HashSet<string> flags = new();

    public static bool Has(string flag) => flags.Contains(flag);

    public static void Set(string flag, bool on = true)
    {
        if (on) flags.Add(flag);
        else flags.Remove(flag);
    }

    // A condition like the ones in dialogue files: "met_chef" is true if that flag is set, "!met_chef" if it isn't.
    public static bool Check(string condition) =>
        condition.StartsWith("!") ? !Has(condition.Substring(1)) : Has(condition);

    // Every press of Play starts a fresh game. (Statics can survive between plays otherwise.)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearOnPlay() => flags.Clear();
}
