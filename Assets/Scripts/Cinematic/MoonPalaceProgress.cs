using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class MoonPalaceProgress : MonoBehaviour, IArenaPickup
{
    enum Interaction { None, Decree, Announcement, Exit }

    [SerializeField] OrayaMovement oraya;
    [SerializeField] OrayaCameraManager cameras;
    [SerializeField] MoonPalaceOpening opening;
    [SerializeField] ObjectiveManager objectives;
    [SerializeField] ObjectiveData trialObjective;
    [SerializeField] DialogueData announcement;
    [FormerlySerializedAs("decreeBook")]
    [SerializeField] Transform decreeParchment;
    [SerializeField] Transform ministaer;
    [SerializeField] Transform southDoor;

    StoryStateManager story;
    ObjectiveData exitObjective;
    GameObject parchment;
    Interaction nearby;
    int openedFrame;
    bool leaving;

    public bool InRange => nearby != Interaction.None && CanInteract();
    public float DistanceSqr { get; private set; }
    public string Prompt => nearby switch
    {
        Interaction.Decree => "E - Read Decree",
        Interaction.Announcement => "E - Speak to the Ministaer",
        Interaction.Exit => "E - Enter the Trial",
        _ => null
    };

    void OnEnable()
    {
        story = StoryStateManager.Instance;
        if (story != null)
            story.FlagChanged += OnFlagChanged;
        ArenaPickups.Register(this);
    }

    void OnDisable()
    {
        ArenaPickups.Unregister(this);
        if (story != null)
            story.FlagChanged -= OnFlagChanged;
        if (parchment != null && parchment.activeSelf)
            CloseDecree(false);
    }

    void OnDestroy()
    {
        if (exitObjective != null)
            Destroy(exitObjective);
    }

    void Update()
    {
        UpdateExitObjective();
        bool pressed = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
        if (parchment != null && parchment.activeSelf)
        {
            if (pressed && Time.frameCount != openedFrame)
                CloseDecree(true);
            return;
        }

        RefreshInteraction();
        if (pressed)
            TryInteract();
    }

    void OnFlagChanged(string flag, bool value)
    {
        if (!value)
            return;

        GameSession.SaveMoonPalaceMilestone(flag);
    }

    void UpdateExitObjective()
    {
        if (objectives == null || trialObjective == null || objectives.Current != trialObjective
            || !Has(StoryStateManager.Flags.FinalAnnouncementHeard))
            return;

        if (exitObjective == null)
        {
            exitObjective = Instantiate(trialObjective);
            exitObjective.description = "Go to the south door and enter the Blood Moon Trial.";
        }
        objectives.Replace(exitObjective);
    }

    bool Has(string flag) => story != null && story.IsFlagSet(flag);

    bool ContestantsMet => Has(StoryStateManager.Flags.MoonPalaceRaihnMet)
        && Has(StoryStateManager.Flags.MoonPalaceSeranaMet)
        && Has(StoryStateManager.Flags.MoonPalaceIvanMet);

    bool CanInteract() => !leaving && oraya != null && oraya.InputEnabled
        && !oraya.CinematicMoveActive && (parchment == null || !parchment.activeSelf)
        && DialogueManager.Instance != null && !DialogueManager.Instance.IsRunning
        && Has(StoryStateManager.Flags.BloodOathCompleted)
        && Has(StoryStateManager.Flags.MoonPalaceExplorationReady) && ContestantsMet;

    void RefreshInteraction()
    {
        nearby = Interaction.None;
        DistanceSqr = float.PositiveInfinity;
        if (!CanInteract())
            return;

        Consider(decreeParchment, 2.25f, Interaction.Decree);
        if (!Has(StoryStateManager.Flags.KejariDecreeRead))
            return;

        if (Has(StoryStateManager.Flags.FinalAnnouncementHeard))
            Consider(southDoor, 2.1f, Interaction.Exit);
        else
            Consider(ministaer, 2.1f, Interaction.Announcement);
    }

    void Consider(Transform target, float radius, Interaction interaction)
    {
        if (target == null)
            return;

        Vector3 offset = target.position - oraya.transform.position;
        offset.y = 0f;
        float squared = offset.sqrMagnitude;
        if (squared <= radius * radius && squared < DistanceSqr)
        {
            nearby = interaction;
            DistanceSqr = squared;
        }
    }

    bool TryInteract()
    {
        if (!ArenaPickups.IsClosest(this))
            return false;

        switch (nearby)
        {
            case Interaction.Decree:
                OpenDecree();
                return true;
            case Interaction.Announcement:
                return opening.TryPlayAnnouncement(announcement);
            case Interaction.Exit:
                leaving = true;
                oraya.InputEnabled = false;
                cameras.BeginEntryCinematic(null);
                story.SetFlag(StoryStateManager.Flags.BloodMoonTrialEntered, true);
                GameSession.CompleteLevel1();
                return true;
            default:
                return false;
        }
    }

    void OpenDecree()
    {
        if (parchment == null)
            BuildDecree();

        openedFrame = Time.frameCount;
        oraya.InputEnabled = false;
        cameras.BeginEntryCinematic(null);
        parchment.SetActive(true);
    }

    void CloseDecree(bool read)
    {
        parchment.SetActive(false);
        cameras.EndEntryCinematic();
        oraya.InputEnabled = true;
        if (read && story != null)
            story.SetFlag(StoryStateManager.Flags.KejariDecreeRead, true);
    }

    void BuildDecree()
    {
        parchment = new GameObject("Kejari Decree", typeof(RectTransform));
        parchment.transform.SetParent(transform, false);
        var canvas = parchment.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;
        var scaler = parchment.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        var shade = new GameObject("Shade", typeof(RectTransform), typeof(Image));
        shade.transform.SetParent(parchment.transform, false);
        var shadeImage = shade.GetComponent<Image>();
        Stretch(shadeImage.rectTransform, Vector2.zero);
        shadeImage.color = new Color(0.035f, 0.018f, 0.044f, 0.88f);
        shadeImage.raycastTarget = false;

        var border = new GameObject("Decree Frame", typeof(RectTransform), typeof(Image));
        border.transform.SetParent(parchment.transform, false);
        var frame = border.GetComponent<Image>();
        frame.rectTransform.sizeDelta = new Vector2(822f, 660f);
        frame.color = new Color(0.34f, 0.19f, 0.17f);
        frame.raycastTarget = false;

        var paper = new GameObject("Parchment", typeof(RectTransform), typeof(Image));
        paper.transform.SetParent(border.transform, false);
        var paperImage = paper.GetComponent<Image>();
        Stretch(paperImage.rectTransform, new Vector2(9f, 9f));
        paperImage.color = new Color(0.82f, 0.70f, 0.51f);
        paperImage.raycastTarget = false;

        var words = new GameObject("Decree Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        words.transform.SetParent(paper.transform, false);
        var label = words.GetComponent<TextMeshProUGUI>();
        Stretch(label.rectTransform, new Vector2(58f, 48f));
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 31f;
        label.color = new Color(0.18f, 0.095f, 0.10f);
        label.raycastTarget = false;
        label.text = "<size=40><b>THE KEJARI — FIRST TRIAL</b></size>\n\n"
            + "Beneath the Blood Moon, the worthy shall be tested.\n\n"
            + "Enter the arena. Face what awaits. Survive until the trial is won.\n\n"
            + "The weak shall find no mercy.\n\n"
            + "May Nyaxia judge you worthy.\n\n<size=20>E - Close Decree</size>";
    }

    static void Stretch(RectTransform rect, Vector2 inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = inset;
        rect.offsetMax = -inset;
    }
}
