using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Kind = DialogueScript.Kind;

// Shows a conversation at the bottom of the screen and steps through it (see DialogueScript for the file format).
//  - Click the box, or press Space or Enter, to go on. Doing that while the text is still typing out shows it all.
//  - Choices appear as buttons: click one, or press its number.
//  - It closes at the end, or as soon as the player clicks somewhere else and walks off.
// There's only ever one, built in code the first time it's needed, so there's nothing to set up in a scene.
public class DialogueBox : MonoBehaviour, IPointerClickHandler
{
    public float lettersPerSecond = 50f;

    static DialogueBox instance;
    public static bool IsOpen => instance && instance.script != null;

    DialogueScript script; // null when closed
    int index;             // the step we're on
    Action onFinished;
    PlayerController player;

    readonly List<DialogueScript.Step> choices = new(); // the choices on screen right now
    int afterChoices;                                   // the step just past the menu

    string line = "";      // the full line being typed out
    float typed;           // how many letters of it are showing

    Text nameText, bodyText, hint;
    Transform choiceList;

    // Start a conversation at a section of a dialogue file. onFinished is called when it ends, however it ends.
    public static void Open(TextAsset file, string section, PlayerController player, Action onFinished)
    {
        if (!instance) instance = Create();
        instance.Begin(new DialogueScript(file), section, player, onFinished);
    }

    public static void Close()
    {
        if (instance) instance.Finish();
    }

    void Begin(DialogueScript newScript, string section, PlayerController talker, Action finished)
    {
        Finish(); // end any conversation that's already going
        if (!newScript.sections.TryGetValue(section, out int start))
        {
            Debug.LogError($"{newScript.name}.txt has no section called '=== {section}'.");
            return;
        }
        script = newScript;
        index = start;
        player = talker;
        onFinished = finished;
        if (player) player.StartedWalking += Finish; // walking away ends the chat

        nameText.text = bodyText.text = line = "";
        gameObject.SetActive(true);
        Run();
    }

    void Finish()
    {
        if (script == null) return;
        script = null;
        if (player) player.StartedWalking -= Finish;
        ClearChoices();
        gameObject.SetActive(false);

        Action finished = onFinished;
        onFinished = null;
        finished?.Invoke();
    }

    // Carry on through the script until there's something to show (a line or a menu), or it ends.
    void Run()
    {
        for (int safety = 0; script != null; safety++)
        {
            DialogueScript.Step step = script.steps[index];
            if (safety > 1000)
            {
                Debug.LogError($"{script.name}.txt seems stuck jumping in a loop (near line {step.lineNumber}).");
                Finish();
                return;
            }

            if (step.kind == Kind.Choice)
            {
                if (ShowChoices()) return;
                continue; // none of the choices' conditions were met, so skip the menu
            }
            if (!step.ConditionsMet)
            {
                index++;
                continue;
            }

            switch (step.kind)
            {
                case Kind.End:
                    Finish();
                    return;
                case Kind.Say:
                    ShowLine(step);
                    return; // wait for the player; Continue() picks up from here
                case Kind.Set:
                case Kind.Clear:
                    foreach (string flag in step.text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                        GameFlags.Set(flag, step.kind == Kind.Set);
                    break;
            }
            MovePast(step);
        }
    }

    // Go to the step's -> target if it has one, otherwise to the next step.
    void MovePast(DialogueScript.Step step)
    {
        if (step.target == null) index++;
        else GoTo(step.target, step.lineNumber);
    }

    void GoTo(string section, int fromLine)
    {
        if (section == "end") Finish();
        else if (script.sections.TryGetValue(section, out int start)) index = start;
        else
        {
            Debug.LogError($"{script.name}.txt line {fromLine}: there's no section called '=== {section}'.");
            Finish();
        }
    }

    void ShowLine(DialogueScript.Step step)
    {
        nameText.text = step.speaker;
        nameText.gameObject.SetActive(step.speaker != "");
        line = step.text;
        typed = 0f;
        bodyText.text = "";
    }

    // Space, Enter or a click: finish typing the line, or move on.
    void Continue()
    {
        if (script == null || choices.Count > 0) return; // a menu is waiting for a choice
        if (typed < line.Length)
        {
            typed = line.Length;
            bodyText.text = line;
            return;
        }
        MovePast(script.steps[index]);
        Run();
    }

    // Show every choice (in this run of * lines) whose conditions are met. False if there are none.
    bool ShowChoices()
    {
        choices.Clear();
        int i = index;
        for (; i < script.steps.Count && script.steps[i].kind == Kind.Choice; i++)
            if (script.steps[i].ConditionsMet) choices.Add(script.steps[i]);
        afterChoices = i;
        if (choices.Count == 0)
        {
            index = afterChoices;
            return false;
        }

        for (int n = 0; n < choices.Count; n++)
        {
            int picked = n; // a copy for the button to remember (n itself keeps changing)
            MakeButton($"{n + 1}.  {choices[n].text}").onClick.AddListener(() => Pick(picked));
        }
        return true;
    }

    void Pick(int n)
    {
        DialogueScript.Step choice = choices[n];
        ClearChoices();
        index = afterChoices;
        if (choice.target != null) GoTo(choice.target, choice.lineNumber);
        Run();
    }

    void ClearChoices()
    {
        choices.Clear();
        foreach (Transform button in choiceList) Destroy(button.gameObject);
    }

    void Update()
    {
        if (script == null || PauseMenu.IsPaused) return;

        // Type the line out a few letters at a time.
        if (typed < line.Length)
        {
            typed += Time.deltaTime * lettersPerSecond;
            bodyText.text = line.Substring(0, Mathf.Min((int)typed, line.Length));
        }
        hint.enabled = typed >= line.Length && choices.Count == 0;

        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame) Continue();
        for (int n = 0; n < choices.Count && n < 9; n++)
            if (keyboard[Key.Digit1 + n].wasPressedThisFrame)
            {
                Pick(n);
                return;
            }
    }

    // Clicking anywhere on the box. (Choice buttons catch their own clicks first.)
    public void OnPointerClick(PointerEventData eventData) => Continue();

    // ---------- Building the UI ----------

    static DialogueBox Create()
    {
        if (!EventSystem.current) new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        var canvasObject = new GameObject("Dialogue", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -1; // under the pause menu
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // The box: pinned to the bottom middle, and as tall as what's inside it.
        var box = NewUI("Box", canvasObject.transform);
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0f);
        box.anchoredPosition = new Vector2(0f, 40f);
        box.sizeDelta = new Vector2(1100f, 0f);
        box.gameObject.AddComponent<Image>().color = new Color(0.1f, 0.12f, 0.22f, 0.95f);
        var layout = box.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(40, 40, 28, 24);
        layout.spacing = 10f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandHeight = false;
        box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var dialogueBox = box.gameObject.AddComponent<DialogueBox>();
        dialogueBox.nameText = NewText("Name", box, 32, new Color(1f, 0.8f, 0.4f));
        dialogueBox.nameText.fontStyle = FontStyle.Bold;
        dialogueBox.bodyText = NewText("Text", box, 36, Color.white);
        dialogueBox.bodyText.supportRichText = false; // typing out half a <b> tag would show it as text
        dialogueBox.bodyText.gameObject.AddComponent<LayoutElement>().minHeight = 90f; // so the box doesn't jump around

        var choiceList = NewUI("Choices", box);
        var choiceLayout = choiceList.gameObject.AddComponent<VerticalLayoutGroup>();
        choiceLayout.spacing = 8f;
        choiceLayout.childControlWidth = choiceLayout.childControlHeight = true;
        choiceLayout.childForceExpandHeight = false;
        dialogueBox.choiceList = choiceList;

        dialogueBox.hint = NewText("Hint", box, 22, new Color(1f, 1f, 1f, 0.5f));
        dialogueBox.hint.text = "click or space";
        dialogueBox.hint.alignment = TextAnchor.MiddleRight;

        box.gameObject.SetActive(false);
        return dialogueBox;
    }

    Button MakeButton(string label)
    {
        var rect = NewUI("Choice", choiceList);
        rect.gameObject.AddComponent<Image>(); // white; the Button tints it with the colors below
        rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 54f;
        var button = rect.gameObject.AddComponent<Button>();
        var colors = button.colors;
        colors.normalColor = new Color(0.2f, 0.24f, 0.4f);
        colors.highlightedColor = new Color(0.4f, 0.5f, 0.85f);
        colors.pressedColor = new Color(0.15f, 0.18f, 0.32f);
        colors.selectedColor = colors.normalColor;
        button.colors = colors;

        var text = NewText("Label", rect, 30, Color.white);
        text.text = label;
        text.alignment = TextAnchor.MiddleLeft;
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(20f, 0f); // padding on the left
        text.rectTransform.offsetMax = Vector2.zero;
        return button;
    }

    static RectTransform NewUI(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    static Text NewText(string name, Transform parent, int fontSize, Color color)
    {
        var text = NewUI(name, parent).gameObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.color = color;
        return text;
    }
}
