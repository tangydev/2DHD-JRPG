using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Escape (or gamepad Start) toggles the pause menu. Pausing sets Time.timeScale to 0,
// which freezes anything that uses Time.deltaTime. UI keeps working because it uses unscaled time.
public class PauseMenu : MonoBehaviour
{
    // Other scripts check this to ignore gameplay input while paused.
    public static bool IsPaused { get; private set; }

    [Tooltip("The object shown while paused.")]
    public GameObject menu;
    [Tooltip("Selected when the menu opens, so keyboard/gamepad navigation works.")]
    public Button firstButton;

    void Start() => SetPaused(false);

    void OnDestroy()
    {
        IsPaused = false;
        Time.timeScale = 1f;
    }

    void Update()
    {
        bool pressed = Keyboard.current?.escapeKey.wasPressedThisFrame == true
                       || Gamepad.current?.startButton.wasPressedThisFrame == true;
        if (pressed) SetPaused(!IsPaused);
    }

    // Hooked up to the buttons' OnClick in the Inspector.
    public void Resume() => SetPaused(false);

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void SetPaused(bool paused)
    {
        IsPaused = paused;
        Time.timeScale = paused ? 0f : 1f;
        menu.SetActive(paused);
        if (paused && firstButton && EventSystem.current)
            EventSystem.current.SetSelectedGameObject(firstButton.gameObject);
    }
}
