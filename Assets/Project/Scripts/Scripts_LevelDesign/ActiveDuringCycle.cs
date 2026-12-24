using UnityEngine;

/// <summary>
/// Allume des objets pendant certaines phases du cycle sentinelle, les eteint dans les autres (par defaut : allumes en RedLight seulement).
/// A poser sur un objet toujours actif (parent, manager), PAS sur les cibles : un objet eteint ne recoit plus l'evenement.
/// </summary>
public class ActiveDuringCycle : MonoBehaviour
{
    [Tooltip("Objets allumes / eteints selon la phase")]
    [SerializeField] private GameObject[] targets;

    [Header("Phases ou les cibles sont allumees")]
    [SerializeField] private bool greenLight = false;
    [SerializeField] private bool alert = false;
    [SerializeField] private bool redLight = true;
    [SerializeField] private bool release = false;

    private void OnEnable()
    {
        SentinelCycleManager.OnCycleChanged += Apply;
    }

    private void OnDisable()
    {
        SentinelCycleManager.OnCycleChanged -= Apply;
    }

    private void Start()
    {
        SentinelCycleManager cycle = FindFirstObjectByType<SentinelCycleManager>();
        Apply(cycle != null ? cycle.GetCurrentState() : SentinelCycleManager.GameState.GreenLight);
    }

    private void Apply(SentinelCycleManager.GameState state)
    {
        bool on = state switch
        {
            SentinelCycleManager.GameState.GreenLight => greenLight,
            SentinelCycleManager.GameState.Alert => alert,
            SentinelCycleManager.GameState.RedLight => redLight,
            SentinelCycleManager.GameState.Release => release,
            _ => false
        };
        foreach (GameObject t in targets)
            if (t != null && t.activeSelf != on) t.SetActive(on);
    }
}
