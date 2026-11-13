using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Puts a GameClock (the game's tick) into every new scene, however it's made:
// File > New Scene, Tools > 2D-HD > Build Sample Scene, Tools > 2D-HD > New Map...
// [InitializeOnLoad] runs the static constructor below whenever the Editor loads or recompiles scripts.
[InitializeOnLoad]
static class GameClockSetup
{
    static GameClockSetup()
    {
        EditorSceneManager.newSceneCreated += (scene, setup, mode) =>
        {
            var clock = new GameObject("Game Clock").AddComponent<GameClock>();
            // New objects go into the active scene; make sure that's the one just created.
            EditorSceneManager.MoveGameObjectToScene(clock.gameObject, scene);
        };
    }
}
