using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class RaihnBattleSupport : MonoBehaviour
{
    enum Cue { None, BattleBegins, Pressure, EnemyDefeated, LowHealth }

    [SerializeField] AlphaEncounterDirector encounter;
    [SerializeField] BloodMoonTrial trial;
    [SerializeField] PlayerHealth oraya;
    [SerializeField] Damageable orayaFacingDemon;
    [SerializeField, Min(0f)] float cooldown = 8f;

    TMP_Text subtitle;
    DialogueManager dialogue;
    float previousHealth;
    float nextLineTime;
    float visibleUntil;
    float pendingUntil;
    Cue pending;
    int spoken;

    void Start()
    {
        dialogue = DialogueManager.Instance;
        if (dialogue != null)
            dialogue.LineShown += OnDialogueShown;
        previousHealth = oraya.CurrentHealth;
        oraya.HealthChanged += OnHealthChanged;
        orayaFacingDemon.Defeated += OnEnemyDefeated;
        trial.Victory += Hide;
    }

    void OnDestroy()
    {
        if (dialogue != null)
            dialogue.LineShown -= OnDialogueShown;
        if (oraya != null)
            oraya.HealthChanged -= OnHealthChanged;
        if (orayaFacingDemon != null)
            orayaFacingDemon.Defeated -= OnEnemyDefeated;
        if (trial != null)
            trial.Victory -= Hide;
        if (subtitle != null)
            Destroy(subtitle.gameObject);
    }

    void Update()
    {
        if (!CanReact() || (dialogue != null && dialogue.IsRunning) || Time.time >= visibleUntil)
            Hide();
        if (!CanReact() || dialogue == null || dialogue.IsRunning)
            return;

        if (pending != Cue.None && Time.time > pendingUntil)
            pending = Cue.None;
        if (Time.time < nextLineTime)
            return;

        Cue cue = WasSpoken(Cue.BattleBegins) ? pending : Cue.BattleBegins;
        if (cue == Cue.None)
            return;

        var ui = dialogue.GetComponent<DialogueUI>();
        if (ui == null || ui.RootCanvas == null)
            return;
        if (subtitle == null)
            subtitle = BuildSubtitle(ui.RootCanvas.transform);

        subtitle.text = "<color=#DBC38E>Raihn</color>  " + LineFor(cue);
        subtitle.gameObject.SetActive(true);
        spoken |= 1 << (int)cue;
        if (pending == cue)
            pending = Cue.None;
        visibleUntil = Time.time + 2.6f;
        nextLineTime = Time.time + Mathf.Max(2.6f, cooldown);
    }

    bool CanReact() => encounter.EncounterStarted && !trial.VictoryResolved
        && !oraya.IsDead && StoryStateManager.Exists
        && StoryStateManager.Instance.IsFlagSet(StoryStateManager.Flags.AllianceAccepted);

    bool WasSpoken(Cue cue) => (spoken & (1 << (int)cue)) != 0;

    void Enqueue(Cue cue)
    {
        if (!CanReact() || WasSpoken(cue))
            return;
        if (Time.time > pendingUntil || cue >= pending)
        {
            pending = cue;
            pendingUntil = Time.time + 6f;
        }
    }

    void OnHealthChanged(float current, float maximum)
    {
        if (current < previousHealth && current > 0f)
            Enqueue(current <= maximum * 0.35f ? Cue.LowHealth : Cue.Pressure);

        previousHealth = current;
    }

    void OnEnemyDefeated() => Enqueue(Cue.EnemyDefeated);

    void OnDialogueShown(DialogueLine _) => Hide();

    void Hide()
    {
        if (subtitle != null && subtitle.gameObject.activeSelf)
            subtitle.gameObject.SetActive(false);
    }

    static string LineFor(Cue cue) => cue switch
    {
        Cue.BattleBegins => "Stay sharp, Oraya!",
        Cue.Pressure => "Don't let them corner you!",
        Cue.EnemyDefeated => "Good. Keep going!",
        Cue.LowHealth => "You're stronger than they think!",
        _ => string.Empty
    };

    static TMP_Text BuildSubtitle(Transform parent)
    {
        var root = new GameObject("Raihn Battle Subtitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        root.transform.SetParent(parent, false);
        var text = root.GetComponent<TextMeshProUGUI>();
        var rect = text.rectTransform;
        rect.anchorMin = new Vector2(0.15f, 0f);
        rect.anchorMax = new Vector2(0.85f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 118f);
        rect.sizeDelta = new Vector2(0f, 48f);
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 27f;
        text.color = new Color(0.96f, 0.93f, 0.89f);
        text.raycastTarget = false;
        return text;
    }
}
