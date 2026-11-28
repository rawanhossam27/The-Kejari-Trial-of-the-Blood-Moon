using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(DialogueManager), typeof(DialogueUI))]
public sealed class MoonPalaceOpening : MonoBehaviour
{
    [SerializeField] OrayaMovement oraya;
    [SerializeField] OrayaCameraManager cameras;
    [SerializeField] CinemachineBrain brain;
    [SerializeField] Camera chamberView;
    [SerializeField] Transform ministaer;
    [SerializeField] DialogueData welcome;
    [SerializeField] DialogueData oath;

    DialogueManager dialogue;
    StoryStateManager story;
    SceneTransitionController transition;
    Camera view;
    bool ownsControl;
    bool conversationFinished;
    bool previousInput;
    bool previousBrain;
    float gameplayFov;
    DialogueData currentConversation;

    IEnumerator Start()
    {
        story = StoryStateManager.Instance;
        dialogue = GetComponent<DialogueManager>();
        view = brain != null ? brain.GetComponent<Camera>() : null;
        if (story == null || oraya == null || cameras == null || view == null ||
            chamberView == null || ministaer == null || welcome == null || oath == null)
        {
            Debug.LogError("Moon Palace opening is missing a scene reference.", this);
            yield break;
        }

        if (GameSession.HasBloodOathCheckpoint || story.IsFlagSet(StoryStateManager.Flags.BloodOathCompleted))
        {
            story.SetFlag(StoryStateManager.Flags.OrayaIntroduced, true);
            story.SetFlag(StoryStateManager.Flags.KejariExplained, true);
            story.SetFlag(StoryStateManager.Flags.BloodOathAccepted, true);
            story.SetFlag(StoryStateManager.Flags.BloodOathCompleted, true);
            GameSession.RestoreMoonPalaceMilestones(story);
            story.SetFlag(StoryStateManager.Flags.MoonPalaceExplorationReady, true);
            yield break;
        }

        TakeControl();

        Vector3 arrival = oraya.transform.position;
        Vector3 entrance = arrival - Vector3.forward * 2.7f;
        var body = oraya.GetComponent<CharacterController>();
        body.enabled = false;
        oraya.transform.position = entrance;
        body.enabled = true;

        view.transform.SetPositionAndRotation(chamberView.transform.position, chamberView.transform.rotation);
        view.fieldOfView = chamberView.fieldOfView;
        yield return Fade(1f, 0f, 0.7f);
        yield return new WaitForSeconds(0.65f);

        Vector3 walkView = arrival + new Vector3(2.2f, 1.7f, -2.5f);
        yield return MoveView(walkView, arrival + new Vector3(0f, 1.35f, -1.4f), 56f, 0.65f);
        oraya.BeginCinematicMove();
        oraya.SetCinematicDirection(Vector3.forward * 0.55f);
        float deadline = Time.time + 1.5f;
        while (oraya.transform.position.z < arrival.z && Time.time < deadline)
            yield return null;
        oraya.EndCinematicMove();
        story.SetFlag(StoryStateManager.Flags.OrayaIntroduced, true);

        Vector3 conversationMark = arrival + new Vector3(-2.5f, 0f, 3.7f);
        yield return Approach(conversationMark);

        Vector3 towardsMinistaer = ministaer.position - oraya.transform.position;
        towardsMinistaer.y = 0f;
        oraya.transform.rotation = Quaternion.LookRotation(towardsMinistaer);

        DialogueShot(false, false, out Vector3 welcomePosition, out Vector3 welcomeTarget);
        yield return MoveView(welcomePosition, welcomeTarget, 46f, 1.1f);
        yield return Speak(welcome);
        if (!conversationFinished || !story.IsFlagSet(StoryStateManager.Flags.BloodOathAccepted))
        {
            RestoreControl();
            yield break;
        }

        yield return Fade(0f, 1f, 0.35f);
        FrameSpeaker(false, true);
        yield return Fade(1f, 0f, 0.6f);
        yield return new WaitForSeconds(0.45f);
        yield return Speak(oath);
        if (conversationFinished)
            GameSession.SaveBloodOathCheckpoint();

        yield return Fade(0f, 1f, 0.35f);
        RestoreCamera();
        yield return null;
        yield return Fade(1f, 0f, 0.55f);
        RestoreControl();
        if (conversationFinished)
            story.SetFlag(StoryStateManager.Flags.MoonPalaceExplorationReady, true);
    }

    IEnumerator Approach(Vector3 mark)
    {
        oraya.BeginCinematicMove();
        float deadline = Time.time + 2.3f;
        while (Time.time < deadline)
        {
            Vector3 offset = mark - oraya.transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude < 0.04f)
                break;

            oraya.SetCinematicDirection(Vector3.ClampMagnitude(offset, 0.55f));
            yield return null;
        }
        oraya.EndCinematicMove();
    }

    public bool TryPlayAnnouncement(DialogueData announcement)
    {
        if (ownsControl || !oraya.InputEnabled || dialogue.IsRunning || announcement == null)
            return false;

        TakeControl();
        StartCoroutine(PlayAnnouncement(announcement));
        return true;
    }

    IEnumerator PlayAnnouncement(DialogueData announcement)
    {
        Vector3 facing = ministaer.position - oraya.transform.position;
        facing.y = 0f;
        if (facing.sqrMagnitude > 0.01f)
            oraya.transform.rotation = Quaternion.LookRotation(facing);
        DialogueShot(false, false, out Vector3 position, out Vector3 target);
        yield return MoveView(position, target, 46f, 0.4f);
        yield return Speak(announcement);
        RestoreControl();
    }

    void TakeControl()
    {
        previousInput = oraya.InputEnabled;
        previousBrain = brain.enabled;
        gameplayFov = view.fieldOfView;
        transition = SceneTransitionController.Ensure();
        ownsControl = true;
        oraya.InputEnabled = false;
        cameras.BeginEntryCinematic(null);
        brain.enabled = false;
    }

    IEnumerator Speak(DialogueData conversation)
    {
        currentConversation = conversation;
        conversationFinished = false;
        dialogue.ConversationFinished += OnConversationFinished;
        dialogue.LineShown += OnLineShown;
        if (dialogue.StartDialogue(conversation, false, 0f, false))
        {
            while (dialogue.IsRunning && !conversationFinished)
                yield return null;
        }
        else
        {
            Debug.LogError("Moon Palace opening could not start " + conversation.name, this);
        }

        dialogue.ConversationFinished -= OnConversationFinished;
        dialogue.LineShown -= OnLineShown;
        currentConversation = null;
    }

    void OnLineShown(DialogueLine line)
    {
        FrameSpeaker(line.speakerName == "Oraya", currentConversation == oath);
    }

    void FrameSpeaker(bool orayaSpeaking, bool ceremony)
    {
        DialogueShot(orayaSpeaking, ceremony, out Vector3 position, out Vector3 target);
        view.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
        view.fieldOfView = ceremony ? 39f : 46f;
    }

    void DialogueShot(bool orayaSpeaking, bool ceremony, out Vector3 position, out Vector3 target)
    {
        Vector3 axis = ministaer.position - oraya.transform.position;
        axis.y = 0f;
        axis.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, axis);
        Transform speaker = orayaSpeaking ? oraya.transform : ministaer;
        Vector3 towardListener = orayaSpeaking ? axis : -axis;
        target = speaker.position + Vector3.up * (orayaSpeaking ? 1.75f : 1.85f);
        position = target + towardListener * (ceremony ? 2.05f : 2.65f)
            + side * 1.15f + Vector3.up * 0.08f;
    }

    void OnConversationFinished(DialogueData conversation)
    {
        if (conversation == currentConversation)
            conversationFinished = true;
    }

    IEnumerator Fade(float from, float to, float seconds)
    {
        transition.SetReveal(1f, from);
        for (float elapsed = 0f; elapsed < seconds; elapsed += Time.deltaTime)
        {
            transition.SetReveal(1f, Mathf.SmoothStep(from, to, elapsed / seconds));
            yield return null;
        }

        transition.SetReveal(1f, to);
    }

    IEnumerator MoveView(Vector3 position, Vector3 target, float fov, float seconds)
    {
        Vector3 from = view.transform.position;
        Quaternion fromRotation = view.transform.rotation;
        Quaternion rotation = Quaternion.LookRotation(target - position);
        float fromFov = view.fieldOfView;
        for (float elapsed = 0f; elapsed < seconds; elapsed += Time.deltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / seconds);
            view.transform.SetPositionAndRotation(Vector3.Lerp(from, position, t),
                Quaternion.Slerp(fromRotation, rotation, t));
            view.fieldOfView = Mathf.Lerp(fromFov, fov, t);
            yield return null;
        }

        view.transform.SetPositionAndRotation(position, rotation);
        view.fieldOfView = fov;
    }

    void RestoreCamera()
    {
        cameras.EndEntryCinematic();
        view.fieldOfView = gameplayFov;
        brain.enabled = previousBrain;
    }

    void RestoreControl()
    {
        if (!ownsControl)
            return;

        ownsControl = false;
        if (transition != null)
            transition.SetReveal(1f, 0f);
        if (cameras != null && view != null && brain != null && cameras.IsEntryCinematicPlaying)
            RestoreCamera();
        if (oraya != null)
        {
            oraya.EndCinematicMove();
            oraya.InputEnabled = previousInput;
        }
    }

    void OnDisable()
    {
        StopAllCoroutines();
        if (dialogue != null)
        {
            dialogue.ConversationFinished -= OnConversationFinished;
            dialogue.LineShown -= OnLineShown;
            if (currentConversation != null && !conversationFinished)
                dialogue.EndDialogue();
        }

        RestoreControl();
    }
}
