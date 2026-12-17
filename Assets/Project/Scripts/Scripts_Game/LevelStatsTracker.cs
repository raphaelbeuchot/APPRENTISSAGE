using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Chantier 1 — Tracker des stats de run pour un niveau.
/// Pas d'affichage : les donnees sont lisibles via Instance.*
///
/// Setup : ajouter ce script comme composant sur le meme GO que LevelManager.
///
/// Autres scripts qui appellent RegisterXxx() :
///   - PlayerHealth.TakeSentinelShot    -> RegisterSentinelShot()
///   - PlayerDetectionFeedback.OnDetected -> RegisterDetection()
///   - GameManager.OnEnemyKilled        -> RegisterKill()
///   (les morts et les cleanups sont branches en interne)
/// </summary>
public class LevelStatsTracker : MonoBehaviour
{
    public static LevelStatsTracker Instance { get; private set; }

    // --- Stats de la run en cours ---
    public int DeathCount        { get; private set; }
    public int ShotReceivedCount { get; private set; }
    public int DetectionCount    { get; private set; }
    public int KillCount         { get; private set; }
    public int CleanupCount      { get; private set; }
    public float ElapsedTime     { get; private set; }

    /// <summary>
    /// Numero de la tentative en cours pour ce niveau (1 = premier essai).
    /// PlayerPrefs garde le nombre d'essais RATES (persiste entre sessions) : une mort ou "Recommencer le niveau"
    /// depuis la pause en ajoutent un ; quitter puis Continuer, non (decide le 2026-12-01). Remis a 0 quand le niveau est valide.
    /// </summary>
    public int AttemptCount { get; private set; }

    private bool timerRunning = false;
    private PlayerHealth trackedHealth;
    // Un seul essai rate par chargement (ex. mort puis Recommencer, ou deux morts sans rechargement)
    private bool failureRecorded = false;

    private string AttemptKey => AttemptKeyFor(SceneManager.GetActiveScene().buildIndex);
    private static string AttemptKeyFor(int buildIndex) => "Attempts_" + buildIndex;

    /// <summary>Efface le compteur d'essais d'un niveau (nouvelle partie).</summary>
    public static void ResetAttempts(int buildIndex)
    {
        PlayerPrefs.DeleteKey(AttemptKeyFor(buildIndex));
    }

    /// <summary>Essais rates du niveau en cours (lisible des Awake, sans attendre l'Instance) : HintReveal.</summary>
    public static int FailedAttemptsInActiveScene()
    {
        return PlayerPrefs.GetInt(AttemptKeyFor(SceneManager.GetActiveScene().buildIndex), 0);
    }

    /// <summary>DevPanel : la tentative en cours redevient la premiere (pour tester "First try !").</summary>
    public void SetCurrentRunAsFirstAttempt()
    {
        AttemptCount = 1;
        failureRecorded = false;
        PlayerPrefs.SetInt(AttemptKey, 0);
        PlayerPrefs.Save();
        Debug.Log($"[LevelStats] Essais remis a 1 — scene {SceneManager.GetActiveScene().name}");
    }

    // ============================================
    // UNITY LIFECYCLE
    // ============================================

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // Tentative en cours = essais rates + 1 (le chargement seul ne compte pas : quitter puis Continuer est gratuit)
        AttemptCount = PlayerPrefs.GetInt(AttemptKey, 0) + 1;

        Debug.Log($"[LevelStats] Tentative #{AttemptCount} — scene {SceneManager.GetActiveScene().name}");
    }

    void Start()
    {
        // Branchement mort joueur
        trackedHealth = FindObjectOfType<PlayerHealth>();
        if (trackedHealth != null)
        {
            trackedHealth.OnDeath += HandleDeath;
            trackedHealth.OnDying += HandleDying;
        }
        else
            Debug.LogWarning("[LevelStats] PlayerHealth introuvable — morts non traquees.");

        // Branchement cleanups (event statique existant)
        CorpsePitHandler.OnCorpseCleaned += HandleCleanup;

        timerRunning = true;
    }

    void Update()
    {
        if (timerRunning)
            ElapsedTime += Time.deltaTime;
    }

    void OnDestroy()
    {
        if (trackedHealth != null)
        {
            trackedHealth.OnDeath -= HandleDeath;
            trackedHealth.OnDying -= HandleDying;
        }

        CorpsePitHandler.OnCorpseCleaned -= HandleCleanup;
    }

    // ============================================
    // HANDLERS INTERNES
    // ============================================

    private void HandleDeath()
    {
        DeathCount++;
        Debug.Log($"[LevelStats] Morts : {DeathCount}");
    }

    // Au tout debut de la mort (pas a la fin de la DeathSequence) : comptee meme si le joueur quitte pendant l'animation
    private void HandleDying(DeathCause _)
    {
        RecordFailedAttempt();
        LevelProgressionManager progression = LevelProgressionManager.Existing;
        if (progression != null) progression.RegisterRunDeath();
    }

    /// <summary>Appeler depuis le menu pause, "Recommencer le niveau" : compte comme un essai rate.</summary>
    public void RegisterRestart()
    {
        RecordFailedAttempt();
    }

    private void RecordFailedAttempt()
    {
        if (failureRecorded) return;
        failureRecorded = true;
        PlayerPrefs.SetInt(AttemptKey, AttemptCount); // essai en cours rate : le prochain chargement sera AttemptCount + 1
        PlayerPrefs.Save();
        Debug.Log($"[LevelStats] Essai #{AttemptCount} rate - scene {SceneManager.GetActiveScene().name}");
    }

    private void HandleCleanup(CorpsePitHandler _)
    {
        CleanupCount++;
        Debug.Log($"[LevelStats] Cleanups : {CleanupCount}");
    }

    // ============================================
    // API — appeles par les autres scripts (1 ligne chacun)
    // ============================================

    /// <summary>Appeler depuis PlayerHealth.TakeSentinelShot</summary>
    public void RegisterSentinelShot()
    {
        ShotReceivedCount++;
        Debug.Log($"[LevelStats] Tirs sentinel : {ShotReceivedCount}");
    }

    /// <summary>Appeler depuis PlayerDetectionFeedback.OnDetected</summary>
    public void RegisterDetection()
    {
        DetectionCount++;
        Debug.Log($"[LevelStats] Detections : {DetectionCount}");
    }

    /// <summary>Appeler depuis GameManager.OnEnemyKilled</summary>
    public void RegisterKill()
    {
        KillCount++;
        Debug.Log($"[LevelStats] Kills : {KillCount}");
    }

    // ============================================
    // CONTROLE DU TIMER
    // ============================================

    public void PauseTimer()  => timerRunning = false;
    public void ResumeTimer() => timerRunning = true;

    // ============================================
    // FIN DE NIVEAU
    // ============================================

    /// <summary>
    /// Appeler depuis LevelManager quand le niveau est reussi (pas quand on restart).
    /// Stoppe le timer et remet le compteur d'essais a 0 pour cette scene.
    /// </summary>
    public void OnLevelCompleted()
    {
        PauseTimer();
        PlayerPrefs.SetInt(AttemptKey, 0);
        PlayerPrefs.Save();

        Debug.Log($"[LevelStats] NIVEAU COMPLETE — " +
                  $"Essais:{AttemptCount} | " +
                  $"Morts:{DeathCount} | " +
                  $"Tirs:{ShotReceivedCount} | " +
                  $"Detections:{DetectionCount} | " +
                  $"Kills:{KillCount} | " +
                  $"Cleanups:{CleanupCount} | " +
                  $"Temps:{ElapsedTime:F1}s");
    }
}
