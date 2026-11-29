using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class LevelManager : MonoBehaviour
{
    [Header("References")]
    public GoalDoor goalDoor;
    public GoalDoorNew goalDoorNew;
    public GameManager gameManager;
    public PlayerPhysicsMovement player;
    public PlayerHealth playerHealth;

    [Header("UI")]
    public VictoryUI victoryUI;
    public GameOverUI gameOverUI;
    private PlayerVictoryScale playerVictoryScale;



    [Header("Configuration")]
    public float delayBeforeNextLevel = 3f;
    public float delayBeforeRestart = 2f;

    [Header("Level Rules")]
    [Tooltip("Si coche, skip l'ecran Victory UI et passe direct au niveau suivant")]
    public bool skipVictoryUI = false;

    [Tooltip("Si coche, la porte reste fermee jusqu'a ce que tous les ennemis soient tues")]
    public bool requireAllEnemiesKilled = false;

    [Header("Multi")]
    [Tooltip("Course multi : l'arrivee a la porte ne lance pas le flux de victoire solo (voir MultiRaceManager)")]
    public bool multiRaceMode = false;

    [Header("Level End (Legacy)")]
    [SerializeField] private bool isTutorialLevel = false;

    private bool levelCompleted = false;
    private bool gameOver = false;
    private bool doorHasBeenActivated = false;

    // Pause interdite pendant la cinematique de victoire (contact GoalDoor -> reprise du controle,
    // cf. PostVictorySequencer.Step5a) et pendant le game over.
    private bool pauseBlocked = false;
    public bool IsPauseBlocked => pauseBlocked;
    public void AllowPause() { pauseBlocked = false; }
    public void BlockPause() { pauseBlocked = true; }

    void Awake()
    {
        if (ModifierApplier.Instance == null)
        {
            GameObject go = new GameObject("ModifierApplier");
            go.AddComponent<ModifierApplier>();
        }
    }

    void Start()
    {
        if (ModifierApplier.Instance == null)
        {
            GameObject go = new GameObject("ModifierApplier");
            go.AddComponent<ModifierApplier>();
        }

        if (goalDoor == null)
            goalDoor = FindObjectOfType<GoalDoor>();

        if (goalDoor != null && goalDoorNew == null)
            goalDoorNew = goalDoor.GetComponent<GoalDoorNew>();

        if (goalDoorNew != null)
            goalDoorNew.OnPlayerReached += OnPlayerReachedGoal;

        if (gameManager == null)
            gameManager = FindObjectOfType<GameManager>();

        //if (CleaningBonusManager.Instance != null)
          //  CleaningBonusManager.Instance.OnAllCorpsesCleaned += OnAllCorpsesCleaned;

        if (player == null)
            player = FindObjectOfType<PlayerPhysicsMovement>();
        if (playerVictoryScale == null)
            playerVictoryScale = FindObjectOfType<PlayerVictoryScale>();

        if (playerHealth == null && player != null)
            playerHealth = player.GetComponent<PlayerHealth>();

        if (CleaningCreditManager.Instance != null)
            CleaningCreditManager.Instance.ResetCredits();

        if (victoryUI == null)
        {
            VictoryUI[] allVictoryUI = Resources.FindObjectsOfTypeAll<VictoryUI>();
            foreach (VictoryUI ui in allVictoryUI)
            {
                if (ui.gameObject.scene.name != null)
                {
                    victoryUI = ui;
                    break;
                }
            }
        }

        if (gameOverUI == null)
        {
            GameOverUI[] allGameOverUI = Resources.FindObjectsOfTypeAll<GameOverUI>();
            foreach (GameOverUI ui in allGameOverUI)
            {
                if (ui.gameObject.scene.name != null)
                {
                    gameOverUI = ui;
                    break;
                }
            }
        }

        if (goalDoor != null)
        {
            goalDoor.OnPlayerReached += OnPlayerReachedGoal;

            if (requireAllEnemiesKilled)
                goalDoor.SetActive(false);
        }
        else
        {
            Debug.LogWarning("LevelManager: Aucune GoalDoor trouvee dans la scene!");
        }

        if (playerHealth != null)
            playerHealth.OnDeath += OnPlayerDeath;
        else
            Debug.LogWarning("LevelManager: PlayerHealth non trouve!");

        Time.timeScale = 1f;
    }

    void Update()
    {
        if (requireAllEnemiesKilled && !doorHasBeenActivated && gameManager != null && goalDoor != null)
        {
            if (gameManager.enemiesKilled >= gameManager.totalEnemies && gameManager.totalEnemies > 0)
            {
                doorHasBeenActivated = true;
                StartCoroutine(ActivateDoorDelayed());
            }
        }
    }

    IEnumerator ActivateDoorDelayed()
    {
        yield return new WaitForSeconds(1f);

        if (goalDoor != null)
        {
            goalDoor.ActivateDoor();
            Debug.Log("[LevelManager] Porte activee apres delai 1s");
        }
    }

    // ============================================
    // VICTOIRE
    // ============================================
    private void OnAllCorpsesCleaned()
    {
        if (doorHasBeenActivated) return;
        doorHasBeenActivated = true;
        StartCoroutine(ActivateDoorDelayed());
    }
    void OnPlayerReachedGoal(GameObject playerObject)
    {
        if (multiRaceMode) return;

        CleaningBonusManager.Instance?.Shutdown();
        GetComponent<GoalDoorDebug>()?.TriggerDebug();
        if (levelCompleted || gameOver) return;

        if (SceneManager.GetActiveScene().buildIndex == 3)
        {
            if (player != null) player.enabled = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(4);
            return;
        }

        levelCompleted = true;
        pauseBlocked = true;
        LevelStatsTracker.Instance?.OnLevelCompleted();

        // Ennemis figes sur place (desactives ensuite sous l'ecran de victoire)
        if (PostVictorySequencer.Instance != null)
            PostVictorySequencer.Instance.FreezeEnemies();

        // Joueur arrete net au contact : sans ca le Rigidbody garde sa vitesse de course (script de mouvement
        // coupe) et glisse pendant le VictoryScale, et l'Animator continue de courir puis finit sa transition
        // vers l'idle a la reapparition. Animator remis a l'arret ici : transition terminee pendant qu'il est cache.
        if (player != null)
        {
            player.ForceStop();
            Rigidbody playerRb = player.GetComponent<Rigidbody>();
            if (playerRb != null && !playerRb.isKinematic) playerRb.angularVelocity = Vector3.zero;
            Animator playerAnimator = player.GetComponentInChildren<Animator>();
            if (playerAnimator != null)
            {
                playerAnimator.SetFloat("SpeedX", 0f);
                playerAnimator.SetFloat("SpeedZ", 0f);
            }
        }

        // Joueur retenu dans une boite jusqu'a la salle de transition (pas de chute hors du decor)
        PostVictoryBounds.Activate(player);
        Debug.Log("=== NIVEAU COMPLETE! ===");

        // Plus de bascule vue basse jusqu'a la fin du niveau (le retour en vue normale
        // se fait sous l'ecran de victoire, cf. PostVictorySequencer.OnVictoryScreenCovered).
        foreach (CameraPanningExtension panning in FindObjectsOfType<CameraPanningExtension>())
            panning.LockViewToggle();

        if (CollectibleManager.Instance != null)
            CollectibleManager.Instance.ConfirmRunCollectibles();

        // NOUVEAU : notifie la progression, exception tuto2
        if (LevelProgressionManager.Instance != null)
        {
            int sceneToComplete = SceneManager.GetActiveScene().buildIndex == 4 ? 3 : SceneManager.GetActiveScene().buildIndex;
            
            LevelProgressionManager.Instance.CompleteLevel(sceneToComplete);
        }

        CountdownManager countdown = FindObjectOfType<CountdownManager>();
        if (countdown != null) countdown.StopAmbient();

        if (player != null)
            player.enabled = false;

        // Lancer VictoryScale et attendre sa completion avant de continuer
        if (playerVictoryScale != null)
        {
            playerVictoryScale.OnVictoryScaleComplete += OnVictoryScaleComplete;
            playerVictoryScale.TriggerScale();
        }
        else
        {
            // Pas de VictoryScale dans la scene : continuer directement
            OnVictoryScaleComplete();
        }
    }

    // Appele quand VictoryScale a fini (naturellement ou par skip)
    private void OnVictoryScaleComplete()
    {
        if (playerVictoryScale != null)
            playerVictoryScale.OnVictoryScaleComplete -= OnVictoryScaleComplete;

        if (skipVictoryUI)
        {
            // Pas d'overlay : lancer directement la suite
            OnVictoryWipeComplete();
        }
        else
        {
            if (victoryUI != null)
            {
                victoryUI.OnWipeComplete += OnVictoryWipeComplete;
                victoryUI.Show(playerHealth);
            }
            else
            {
                // Pas de VictoryUI dans la scene : continuer directement
                OnVictoryWipeComplete();
            }
        }
    }

    // Appele quand le wipe est termine (ou directement si skipVictoryUI)
    private void OnVictoryWipeComplete()
    {
        if (victoryUI != null)
            victoryUI.OnWipeComplete -= OnVictoryWipeComplete;

        if (PostVictorySequencer.Instance != null)
            PostVictorySequencer.Instance.StartPostVictorySequence();
        else
        {
            // Fallback si le sequencer n'est pas dans la scene
            Debug.LogWarning("[LevelManager] PostVictorySequencer absent — fallback LoadWheelOrLevelSelect.");
            LoadWheelOrLevelSelect();
        }
    }
    // Roue : feature en sommeil, credits toujours a 0 (voir CleaningCreditManager.Enabled) -> niveau suivant
    public void LoadWheelOrLevelSelect()
    {
        if (CleaningCreditManager.Instance != null && CleaningCreditManager.Instance.HasCredits())
            LoadWheelOfFortune();
        else
        {
            if (LevelProgressionManager.Instance != null)
                LevelProgressionManager.Instance.SetActiveModifier(ModifierType.None);
            LoadNextLevel();
        }
    }

    // ============================================
    // DEFAITE
    // ============================================

    void OnPlayerDeath()
    {
        if (multiRaceMode) return; // multi : respawn gere par MultiRespawn
        if (gameOver || levelCompleted) return;
        gameOver = true;
        pauseBlocked = true;
        if (player != null) player.enabled = false;
        if (gameOverUI != null)
        {
            PlayerDeathCause deathCause = playerHealth != null ? playerHealth.GetComponent<PlayerDeathCause>() : null;
            gameOverUI.Show(deathCause != null ? deathCause.Current : null);
        }
        else
            Invoke(nameof(RestartLevel), delayBeforeRestart);
    }

    // ============================================
    // NAVIGATION DE NIVEAU
    // ============================================

    public void LoadLevelSelect()
    {
        Time.timeScale = 1f;
        LoadingScreenManager.TargetSceneIndex = 2;
        SceneManager.LoadScene(1);
    }

    public void LoadWheelOfFortune()
    {
        Time.timeScale = 1f;
        if (SceneFader.Instance != null)
            SceneFader.Instance.FadeToScene(19);
        else
        {
            LoadingScreenManager.TargetSceneIndex = 2;
            SceneManager.LoadScene(1);
        }
    }

    public void RestartLevel()
    {
       

        CountdownManager countdown = FindObjectOfType<CountdownManager>();
        if (countdown != null) countdown.StopAmbient();

        PlayerPrefs.SetInt("AutoStartCountdown", 1); // Toujours set, tuto ou non

        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void QuitGame()
    {
        Debug.Log("Quitter le jeu...");

        Time.timeScale = 1f;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void OnPlayerReachedLevelEnd(GameObject playerObject)
    {
        if (levelCompleted || gameOver) return;

        levelCompleted = true;

        CountdownManager countdown = FindObjectOfType<CountdownManager>();
        if (countdown != null) countdown.StopAmbient();

        if (player != null)
            player.enabled = false;

        Invoke(nameof(LoadLevelSelect), 0.5f);
    }

    public void LoadNextLevel()
    {
        Time.timeScale = 1f;
        int nextScene = -1;
        if (LevelProgressionManager.Instance != null)
            nextScene = LevelProgressionManager.Instance.GetNextLevelSceneIndex(SceneManager.GetActiveScene().buildIndex);

        if (nextScene == -1)
        {
            LoadLevelSelect();
            return;
        }
        LoadingScreenManager.TargetSceneIndex = nextScene;
        SceneManager.LoadScene(1);
    }

    // ============================================
    // CLEANUP
    // ============================================


    void OnDestroy()
    {
        if (goalDoor != null)
            goalDoor.OnPlayerReached -= OnPlayerReachedGoal;

        if (goalDoorNew != null)
            goalDoorNew.OnPlayerReached -= OnPlayerReachedGoal;

        if (playerHealth != null)
            playerHealth.OnDeath -= OnPlayerDeath;

        if (playerVictoryScale != null)
            playerVictoryScale.OnVictoryScaleComplete -= OnVictoryScaleComplete;

        if (victoryUI != null)
            victoryUI.OnWipeComplete -= OnVictoryWipeComplete;

        //if (CleaningBonusManager.Instance != null)
          //  CleaningBonusManager.Instance.OnAllCorpsesCleaned -= OnAllCorpsesCleaned;
    }
}