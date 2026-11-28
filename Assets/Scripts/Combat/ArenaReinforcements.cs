using UnityEngine;

[DisallowMultipleComponent]
public sealed class ArenaReinforcements : MonoBehaviour
{
    [SerializeField] EntrySequenceController entry;
    [SerializeField] AlphaEncounterDirector encounter;
    [SerializeField] EnemyCombatant alpha;
    [SerializeField] EnemyCombatant[] enemies;

    void Update()
    {
        if (entry == null || !entry.IsComplete || encounter == null || !encounter.EncounterStarted
            || alpha == null || alpha.IsDormant)
            return;

        foreach (var enemy in enemies)
        {
            if (enemy == null)
                continue;

            enemy.Awaken();
            if (alpha.IsDead && enemy.TryGetComponent(out TrialDemon member))
                member.DefeatFromTrial();
        }

        enabled = false;
    }
}
