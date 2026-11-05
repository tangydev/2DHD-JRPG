using UnityEngine;

// Talk-to: click this character, walk up to them and have a conversation.
// The conversation is a .txt file (see the guide at the top of DialogueScript.cs, or Assets/Dialogue/chef.txt).
// While talking, both characters turn to face each other and an NpcWander on this character holds still.
public class TalkTo : Interactable
{
    [Tooltip("The conversation: a .txt file, usually in Assets/Dialogue.")]
    public TextAsset dialogue;
    [Tooltip("Which === section of the file to start at.")]
    public string startAt = "start";

    PixelSprite sprite;
    NpcWander wander;
    PlayerController listener;

    protected override void Awake()
    {
        base.Awake();
        sprite = GetComponent<PixelSprite>();
        wander = GetComponent<NpcWander>();
    }

    public override void Interact(PlayerController player)
    {
        if (!dialogue)
        {
            Debug.LogWarning($"{name} has nothing to say. Give its Talk To a dialogue file.", this);
            return;
        }
        listener = player;
        if (sprite) sprite.FaceToward(player.transform);
        if (player.sprite) player.sprite.FaceToward(transform);
        if (wander) wander.Paused = true;
        DialogueBox.Open(dialogue, startAt, player, OnFinished);
    }

    // Called when the conversation ends, or the player walks off.
    void OnFinished()
    {
        if (sprite) sprite.FaceToward(null);
        if (listener && listener.sprite) listener.sprite.FaceToward(null);
        if (wander) wander.Paused = false;
    }
}
