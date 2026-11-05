using UnityEditor;
using UnityEngine;

// Menu: GameObject > 2D-HD > NPC (also in the Hierarchy's right-click menu).
// Makes a wandering NPC in the middle of the Scene view, snapped to a tile.
// Select a sprite sheet in the Project window first (like chef_sheet.png) and the NPC uses it and is
// named after it: chef_sheet makes "Chef". Otherwise, drag a sheet into its Sheet field afterwards.
// If there's a matching dialogue file (Assets/Dialogue/chef.txt), clicking the NPC talks to them.
public static class NpcCreator
{
    const string SpriteMaterialPath = "Assets/Materials/SpriteLit.mat"; // made by the sample scene builder
    const string DialogueFolder = "Assets/Dialogue";

    [MenuItem("GameObject/2D-HD/NPC", false, 10)]
    static void CreateFromMenu()
    {
        var sheet = Selection.activeObject as Texture2D;
        var view = SceneView.lastActiveSceneView;
        Vector3 spot = view ? view.pivot : Vector3.zero;
        var material = AssetDatabase.LoadAssetAtPath<Material>(SpriteMaterialPath);

        GameObject npc = Create(sheet, spot, material);
        Undo.RegisterCreatedObjectUndo(npc, "Create NPC"); // so Cmd+Z removes it
        Selection.activeGameObject = npc;
    }

    // Builds one NPC: a sprite sheet character plus NpcWander. SampleSceneBuilder uses this too.
    internal static GameObject Create(Texture2D sheet, Vector3 position, Material spriteMaterial)
    {
        string name = sheet ? ObjectNames.NicifyVariableName(sheet.name.Replace("_sheet", "")) : "NPC";
        var npc = new GameObject(name);
        npc.transform.position = PlayerController.TileCenter(PlayerController.WorldToTile(position));

        var sprite = npc.AddComponent<SpriteSheetCharacter>();
        sprite.sheet = sheet;
        sprite.footPadding = 1; // the sheets have one empty pixel row under the feet
        sprite.quad = SampleSceneBuilder.CreateQuad(npc.transform, spriteMaterial);
        sprite.Refresh();

        npc.AddComponent<NpcWander>().sprite = sprite;

        // Something to say: Assets/Dialogue/chef.txt for chef_sheet, if there is one. Otherwise fill it in later.
        string dialoguePath = sheet ? $"{DialogueFolder}/{sheet.name.Replace("_sheet", "")}.txt" : "";
        npc.AddComponent<TalkTo>().dialogue = AssetDatabase.LoadAssetAtPath<TextAsset>(dialoguePath);
        return npc;
    }
}
