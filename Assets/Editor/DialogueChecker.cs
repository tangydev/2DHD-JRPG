using UnityEditor;
using UnityEngine;

// Checks dialogue files for mistakes (like jumping to a section that doesn't exist), so you find them
// right away instead of halfway through a conversation in game.
//  - Automatically, whenever a .txt file in Assets/Dialogue is saved.
//  - All of them at once: Tools > 2D-HD > Check All Dialogue.
// Click a warning in the Console to highlight the file in the Project window.
public class DialogueChecker : AssetPostprocessor
{
    const string Folder = "Assets/Dialogue";

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        foreach (string path in imported)
            if (path.StartsWith(Folder) && path.EndsWith(".txt")) Check(path);
    }

    [MenuItem("Tools/2D-HD/Check All Dialogue")]
    static void CheckAll()
    {
        int problems = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:TextAsset", new[] { Folder }))
            problems += Check(AssetDatabase.GUIDToAssetPath(guid));
        Debug.Log(problems == 0 ? "All dialogue looks good!" : $"Found {problems} dialogue problem(s), listed above.");
    }

    static int Check(string path)
    {
        var file = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
        if (!file) return 0;
        var script = new DialogueScript(file);
        if (!script.sections.ContainsKey("start"))
            Debug.LogWarning($"{file.name}.txt has no '=== start' section. (Fine if every Talk To sets its own Start At.)", file);
        foreach (string problem in script.problems) Debug.LogWarning(problem, file);
        return script.problems.Count;
    }
}
