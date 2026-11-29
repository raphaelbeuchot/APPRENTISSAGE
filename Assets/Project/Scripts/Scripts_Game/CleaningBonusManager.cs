using UnityEngine;
using System.Collections.Generic;

public class CleaningBonusManager : MonoBehaviour
{
    public static CleaningBonusManager Instance { get; private set; }

    [Header("References")]
    [SerializeField] private EnemyIconsUI enemyIconsUI;

    [Header("Audio")]
    [SerializeField] private AudioClip cleanSound;
    [SerializeField] private AudioClip allClearSound;

    private AudioSource audioSource;
    private List<EnemyHealth> registeredEnemies = new List<EnemyHealth>();
    private int cleanedCount = 0;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 0f;
        audioSource.playOnAwake = false;
    }

    private void Start()
    {
        EnemyHealth[] allEnemies = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
        foreach (EnemyHealth enemy in allEnemies)
        {
            if (enemy.GetComponent<BrightEyesController>() == null)
                registeredEnemies.Add(enemy);
        }
        Debug.Log("[CleaningBonus] Ennemis enregistres : " + registeredEnemies.Count);
    }

    private void OnEnable()
    {
        CorpsePitHandler.OnCorpseCleaned += HandleCorpseCleaned;
        if (enemyIconsUI != null)
            enemyIconsUI.OnAllIconsCleaned += HandleAllIconsCleaned;
    }

    private void OnDisable()
    {
        CorpsePitHandler.OnCorpseCleaned -= HandleCorpseCleaned;
        if (enemyIconsUI != null)
            enemyIconsUI.OnAllIconsCleaned -= HandleAllIconsCleaned;
    }

    private void HandleCorpseCleaned(CorpsePitHandler corpse)
    {
        cleanedCount++;

        // Credit de nettoyage : feature en sommeil, AddCredit ne fait rien (voir CleaningCreditManager.Enabled)
        if (CleaningCreditManager.Instance != null)
            CleaningCreditManager.Instance.AddCredit();

        // Toutes les barres d'icones (une par joueur en multi, une seule en solo)
        if (corpse.sourceEnemy != null)
            foreach (EnemyIconsUI bar in FindObjectsByType<EnemyIconsUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                bar.SetIconCleaned(corpse.sourceEnemy);

        bool isLast = cleanedCount >= registeredEnemies.Count;

        if (!isLast)
        {
            if (audioSource != null && cleanSound != null)
                audioSource.PlayOneShot(cleanSound);
            CommentPanel.Show("comment.cleanedup");
        }

        Debug.Log("[CleaningBonus] Nettoye : " + cleanedCount + " / " + registeredEnemies.Count + " | Dernier : " + isLast);
    }

    private void HandleAllIconsCleaned()
    {
        if (audioSource != null && allClearSound != null)
            audioSource.PlayOneShot(allClearSound);
        CommentPanel.Show("comment.spicandspan");
        Debug.Log("[CleaningBonus] Tous les ennemis nettoyes.");
    }
    public void Shutdown()
    {
        CorpsePitHandler.OnCorpseCleaned -= HandleCorpseCleaned;
        if (enemyIconsUI != null)
            enemyIconsUI.OnAllIconsCleaned -= HandleAllIconsCleaned;
        if (CommentPanel.Instance != null)
        {
            CommentPanel.Instance.StopAllCoroutines();
            CommentPanel.Instance.gameObject.SetActive(false);
        }
        if (audioSource != null)
            audioSource.Stop();
    }

    public void PlayCleanFeedback()
    {
        if (audioSource != null && cleanSound != null)
            audioSource.PlayOneShot(cleanSound);
        CommentPanel.Show("comment.cleanedup");
    }
    // Ennemi active en cours de partie (GameManager.RegisterEnemyActivatedLater). Memes exclusions qu'au lancement.
    // Retourne false s'il n'est pas ajoute (BrightEyes, deja present).
    public bool RegisterEnemy(EnemyHealth enemy)
    {
        if (enemy == null || registeredEnemies.Contains(enemy)) return false;
        if (enemy.GetComponent<BrightEyesController>() != null) return false;
        registeredEnemies.Add(enemy);
        return true;
    }

    public List<EnemyHealth> GetRegisteredEnemies()
    {
        return registeredEnemies;
    }
}