using System.Collections;
using UnityEngine;

public class SentinelCycleManager : MonoBehaviour
{
    public enum GameState { GreenLight, Alert, RedLight, Release }
    public static event System.Action<GameState> OnCycleChanged;


    [Header("Sentinel Settings")]
    public SentinelSettings sentinelSettings;

    [Header("Dynamic Cycle Difficulty")]
    [Tooltip("Plus le chiffre est grand, moins la duree des cycles peut reduire. 0.3f = duree reduite jusqu'a 70%")]
    [SerializeField, Range(0.1f, 1f)] private float minCycleDurationMultiplier = 0.3f;
    [Tooltip("Coin Race : neutralise la pression basee sur la distance (sans porte, le calcul se replierait sur la distance a la sentinelle elle-meme, non voulu). Pression plate, duree de base constante. Faux = comportement inchange (solo et course).")]
    [SerializeField] private bool disableDistancePressure = false;
    [Tooltip("Distance etalon de la pression (m, en Z) : pression 0 a cette distance + 3 m de la porte, max a 3 m de la porte. 0 = automatique (distance du joueur a la porte au demarrage du cycle). A remplir pour un niveau qui ne part pas loin de la porte (niveau a l'envers).")]
    [SerializeField, Min(0f)] private float referenceDistance = 0f;

    private float initialPlayerSentinelDistance;

    [Header("References")]
    public Transform playerTransform;
    [Tooltip("Multi seulement : 2e joueur. Vide = comportement solo inchange (moyenne des deux si renseigne).")]
    public Transform playerTransform2;
    public Transform sentinelTransform;
    [SerializeField] private Transform startZoneTransform;
    public GameManager gameManager;
    [SerializeField] protected Light[] lightsToDisableInRedLight;
    [SerializeField] protected SentinelCentralLight sentinelCentralLight;
    [SerializeField] protected Light playerSpotLight;
    [SerializeField] private EpervierManager epervierManager;

    [SerializeField] private EpervierManagerNEW epervierManagerNEW;


    [SerializeField] private EpervierManagerLoop epervierManagerLoop;
    [SerializeField] private CanyonTileManager canyonTileManager;
    [Header("Pressure Gauge Target")]

    [SerializeField] private Transform goalDoorTransform;


    [Header("Audio")]
    private AudioSource audioSource;
    [SerializeField] private AudioClip greenLightMusicLoop;
    [Tooltip("Coche : feux verts silencieux jusqu'a l'appel de EnableGreenLightMusic (ex. TriggerAction). Decoche : musique des le premier feu vert.")]
    [SerializeField] private bool greenLightMusicAfterTrigger = false;
    [SerializeField] private AudioClip redLightMusicLoop;
    [SerializeField] private AudioClip alertSound;
    [SerializeField] private AudioClip alertIgnitionSound;

    [SerializeField, Range(1f, 3f)] private float maxMusicPitch = 1.5f;
    private AudioSource musicAudioSource;
    private AudioHighPassFilter musicHighPassFilter;
    [SerializeField, Range(0f, 1f)] private float musicVolume = 1f;
    [SerializeField] private float vinylSlowDownDuration = 0.8f;
    [SerializeField] private float vinylHighPassMaxFrequency = 8000f;
    private Coroutine vinylCoroutine;
    [SerializeField] private float vinylMinPitch = 0.2f;


    [Header("State")]
    public GameState currentState = GameState.GreenLight;
    /// <summary>Cycles commences depuis le chargement de la scene (= l'essai en cours) : 1 au premier feu vert, +1 au debut de chaque Release. 1 = niveau fini en un cycle.</summary>
    public int CycleCount { get; private set; }
    private float cycleTimer;
    private float targetDuration;
    private bool gameStarted = false;

    [Header("Sentinelle rouge (essai, migration vers SentinelSettings prevue)")]
    [Tooltip("Commence au rouge et y reste bloquee. Seul un interrupteur (RefillCycle) ouvre une fenetre : Release, vert, alerte, puis rouge bloque a nouveau.")]
    public bool holdInRedLight = false;

    [Header("Tutorial Mode")]
    public bool isTutorialMode = false;
    [SerializeField] private TutorialPromptUI tutorialPromptUI;
    [SerializeField] private Sprite redLightTutorialSprite;
    private bool hasTriggeredFirstRedLight = false;

    [SerializeField] private Light aerialLight;
    private float aerialLightOriginalIntensity;

    private Coroutine alertCoroutine;
    public float alertDuration;
    private GameObject tempAlertAudioGO = null;

    void OnEnable()
    {
        Debug.LogError("[CYCLE START] DEBUT OnEnable()");

        if (sentinelSettings == null)
        {
            Debug.LogError("SentinelCycleManager: SentinelSettings non assigne!");
            return;
        }

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        GameObject musicGO = new GameObject("MusicSource_GreenLight");
        musicGO.transform.SetParent(transform);
        musicAudioSource = musicGO.AddComponent<AudioSource>();
        musicAudioSource.spatialBlend = 0f;
        musicAudioSource.loop = true;
        musicAudioSource.playOnAwake = false;

        musicHighPassFilter = musicGO.AddComponent<AudioHighPassFilter>();
        musicHighPassFilter.cutoffFrequency = 10f;
        musicHighPassFilter.highpassResonanceQ = 1f;

        if (aerialLight != null)
        {
            aerialLightOriginalIntensity = aerialLight.intensity;
        }

        SetPlayerSpots(false);

        bool isRestart = PlayerPrefs.GetInt("AutoStartCountdown", 0) == 1;
        bool hasSeenTutorial = TutorialRedLightTrigger.hasSeenRedLightTutorial;

        Debug.LogError($"[CYCLE START] isRestart={isRestart}, hasSeenTutorial={hasSeenTutorial}, isTutorialMode={isTutorialMode}");

        if (!isRestart)
        {
            TutorialRedLightTrigger.hasSeenRedLightTutorial = false;
            Debug.Log("[CYCLE] Premier lancement - Reset hasSeenRedLightTutorial");
        }

        if (isRestart && hasSeenTutorial && isTutorialMode)
        {
            Debug.Log("[CYCLE] Restart + tutorial deja vu - Mode normal active");
            isTutorialMode = false;
            hasTriggeredFirstRedLight = true;

            TutorialRedLightTrigger triggerScript = FindObjectOfType<TutorialRedLightTrigger>();
            if (triggerScript != null)
            {
                triggerScript.gameObject.SetActive(false);
                Debug.Log("[CYCLE] GameObject triggerredcycle desactive");
            }

            StartGameCycle();
        }

        Time.timeScale = 1f;
    }

    void Update()
    {
        if (!gameStarted || sentinelSettings == null) return;

        cycleTimer += Time.deltaTime;

        if (currentState == GameState.Alert)
        {
            return;
        }

        if (currentState == GameState.Release)
        {
            if (cycleTimer >= sentinelSettings.releaseDuration)
            {
                StartNewCycle(GameState.GreenLight);
                return;
            }
            return;
        }

        if (cycleTimer >= targetDuration)
        {
            if (currentState == GameState.GreenLight)
            {
                if (isTutorialMode && !hasTriggeredFirstRedLight)
                {
                    return;
                }
                StartNewCycle(GameState.Alert);
            }
            else if (currentState == GameState.RedLight && !holdInRedLight)
                StartNewCycle(GameState.Release);
        }
    }

    public void TriggerFirstRedLight(float customDistance = -1f)
    {
        if (!isTutorialMode || hasTriggeredFirstRedLight || currentState != GameState.GreenLight)
            return;

        hasTriggeredFirstRedLight = true;

        if (!gameStarted)
        {
            gameStarted = true;

            if (customDistance > 0f)
            {
                initialPlayerSentinelDistance = customDistance;
                Debug.Log($"[TUTORIAL] Distance custom utilisee: {initialPlayerSentinelDistance:F1}m");
            }
            else if (playerTransform != null)
            {
                Transform distanceTarget = goalDoorTransform != null ? goalDoorTransform : sentinelTransform;
                initialPlayerSentinelDistance = Mathf.Abs(playerTransform.position.z - distanceTarget.position.z) - 3f;
                Debug.Log($"[TUTORIAL] Distance calculee: {initialPlayerSentinelDistance:F1}m");
            }
        }

        if (tutorialPromptUI != null && redLightTutorialSprite != null)
        {
            tutorialPromptUI.Show(redLightTutorialSprite);
        }

        StartNewCycle(GameState.Alert);
        Debug.Log("[TUTORIAL] Premier RedLight declenche par trigger !");
    }

    private float GetAverageDistanceToTarget()
    {
        Transform distanceTarget = goalDoorTransform != null ? goalDoorTransform : sentinelTransform;
        float distance = Mathf.Abs(playerTransform.position.z - distanceTarget.position.z);

        if (playerTransform2 != null)
        {
            float distance2 = Mathf.Abs(playerTransform2.position.z - distanceTarget.position.z);
            distance = (distance + distance2) * 0.5f;
        }

        return distance;
    }

    protected virtual float GetDistanceFactor()
    {
        if (disableDistancePressure) return 0f;

        float distance = GetAverageDistanceToTarget();
        float reference = referenceDistance > 0f ? referenceDistance : initialPlayerSentinelDistance;
        return Mathf.Clamp01(1f - ((distance - 3f) / reference));
    }

    /// <summary>
    /// Pression du cycle (0 = calme, 1 = max) : distance, corrigee par la part d'ennemis tues.
    /// Seul endroit du calcul : durees, pitch musique, pitch alerte et jauge passent par ici.
    /// Remplacable par une classe enfant (ex : BossCycleManager, pression par phase).
    /// </summary>
    protected virtual float GetPressureFactor()
    {
        float distanceFactor = GetDistanceFactor();
        if (gameManager == null) return distanceFactor;

        int totalEnemies = gameManager.GetTotalEnemies();
        if (totalEnemies <= 0) return distanceFactor;

        int enemiesKilled = gameManager.GetEnemiesKilled();
        float enemyFactor = 1f - (float)(totalEnemies - enemiesKilled) / totalEnemies;
        return distanceFactor * (1f - enemyFactor * 0.5f);
    }

    protected virtual float GetDynamicGreenLightDuration()
    {
        if (gameManager == null)
        {
            Debug.LogWarning("[CYCLE] GameManager null, utilise duree par defaut");
            return sentinelSettings.GetRandomGreenlightDuration();
        }

        float combinedFactor = GetPressureFactor();
        float durationMultiplier = 1f - (combinedFactor * (1f - minCycleDurationMultiplier));

        float baseDuration = sentinelSettings.GetRandomGreenlightDuration();
        float finalDuration = baseDuration * durationMultiplier;

        Debug.Log($"[CYCLE] GreenLight dynamique - Pression: {combinedFactor:F2} - Duree: {finalDuration:F1}s (base: {baseDuration:F1}s, x{durationMultiplier:F2})");

        return finalDuration;
    }

    protected virtual float GetDynamicRedLightDuration()
    {
        if (gameManager == null)
        {
            Debug.LogWarning("[CYCLE] GameManager null, utilise duree par defaut");
            return sentinelSettings.GetRandomRedlightDuration();
        }

        float combinedFactor = GetPressureFactor();
        float durationMultiplier = 1f - (combinedFactor * (1f - minCycleDurationMultiplier));

        float baseDuration = sentinelSettings.GetRandomRedlightDuration();
        float finalDuration = baseDuration * durationMultiplier;

        Debug.Log($"[CYCLE] RedLight dynamique - Pression: {combinedFactor:F2} - Duree: {finalDuration:F1}s (base: {baseDuration:F1}s, x{durationMultiplier:F2})");

        return finalDuration;
    }

    private IEnumerator VinylSlowDownCoroutine()
    {
        float startPitch = musicAudioSource.pitch;
        float elapsed = 0f;

        while (elapsed < vinylSlowDownDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / vinylSlowDownDuration;
            musicAudioSource.pitch = Mathf.Lerp(startPitch, 0f, t);
            if (musicHighPassFilter != null)
                musicAudioSource.pitch = Mathf.Lerp(startPitch, vinylMinPitch, t);
            yield return null;
        }

        musicAudioSource.Stop();
        musicAudioSource.pitch = vinylMinPitch;
        if (musicHighPassFilter != null)
            musicHighPassFilter.cutoffFrequency = 10f;
        vinylCoroutine = null;
    }

    public void StartNewCycle(GameState newState)
    {
        currentState = newState;
        if (newState == GameState.Release || (newState == GameState.GreenLight && CycleCount == 0))
            CycleCount++;
        cycleTimer = 0f;
        OnCycleChanged?.Invoke(newState);


        if (newState == GameState.GreenLight)
        {
            if (gameManager != null)
                gameManager.ResetAllTracking();
            if (epervierManager != null)
                epervierManager.OnGreenLight();
            if (epervierManagerLoop != null)
                epervierManagerLoop.OnGreenLight();
            if (epervierManagerNEW != null)
                epervierManagerNEW.OnGreenLight();

            targetDuration = GetDynamicGreenLightDuration();
            Debug.Log(string.Format("[CYCLE] GreenLight - Duree: {0:F1}s", targetDuration));

            if (!greenLightMusicAfterTrigger)
                PlayGreenLightMusic();

            if (sentinelCentralLight != null)
                sentinelCentralLight.TurnOff();

            SetPlayerSpots(false);
        }
        else if (newState == GameState.Alert)
        {
            if (vinylCoroutine != null)
                StopCoroutine(vinylCoroutine);
            vinylCoroutine = StartCoroutine(VinylSlowDownCoroutine());

            if (audioSource != null && audioSource.loop)
            {
                audioSource.loop = false;
                audioSource.Stop();
            }

            if (audioSource != null && alertIgnitionSound != null)
            {
                audioSource.spatialBlend = 0f;
                audioSource.PlayOneShot(alertIgnitionSound);
            }

            if (alertCoroutine != null)
                StopCoroutine(alertCoroutine);

            alertCoroutine = StartCoroutine(BeethovenAlertCoroutine());
            Debug.Log("[CYCLE] Alert - duree = duree du son");
        }
        else if (newState == GameState.RedLight)
        {
            if (vinylCoroutine != null)
            {
                StopCoroutine(vinylCoroutine);
                vinylCoroutine = null;
            }
            if (musicAudioSource != null)
                musicAudioSource.Stop();
            if (gameManager != null)
                gameManager.ResetAllTracking();
            if (epervierManager != null)
                epervierManager.OnRedLight();
            if (epervierManagerNEW != null)
                epervierManagerNEW.OnRedLight();
            if (epervierManagerLoop != null)
                epervierManagerLoop.OnRedLight();

            if (canyonTileManager != null)
                canyonTileManager.OnRedLight();

            targetDuration = GetDynamicRedLightDuration();

            if (audioSource != null && sentinelSettings.redlightIgnitionSound != null)
            {
                audioSource.spatialBlend = 0f;
                audioSource.PlayOneShot(sentinelSettings.redlightIgnitionSound);
            }

            if (audioSource != null && sentinelSettings.redlightSound != null)
            {
                audioSource.clip = sentinelSettings.redlightSound;
                audioSource.loop = true;
                audioSource.Play();
            }
            if (musicAudioSource != null && redLightMusicLoop != null)
            {
                float combinedFactor = GetPressureFactor();
                musicAudioSource.volume = musicVolume;
                musicAudioSource.pitch = Mathf.Lerp(1f, maxMusicPitch, combinedFactor);
                musicAudioSource.clip = redLightMusicLoop;
                musicAudioSource.Play();
                Debug.Log(string.Format("[MUSIC] RedLight - pitch: {0:F2}", musicAudioSource.pitch));
            }

            Debug.Log(string.Format("[CYCLE] RedLight - Duree: {0:F1}s", targetDuration));

            SetPlayerSpots(true);

            if (sentinelCentralLight != null)
                sentinelCentralLight.StartRedLightPattern();

            if (lightsToDisableInRedLight != null)
            {
                foreach (Light light in lightsToDisableInRedLight)
                {
                    if (light != null)
                        light.enabled = false;
                }
            }
        }
        else if (newState == GameState.Release)
        {
            targetDuration = sentinelSettings.releaseDuration;

            if (gameManager != null)
                gameManager.ResetAllTracking();

            if (audioSource != null)
            {
                audioSource.Stop();
            }

            if (audioSource != null && sentinelSettings.greenlightAmbientSound != null)
            {
                audioSource.clip = sentinelSettings.greenlightAmbientSound;
                audioSource.loop = false;
                audioSource.volume = 1f;
                audioSource.spatialBlend = 0f;
                audioSource.Play();
                Debug.Log("[AUDIO] GreenLight loop started (Release)");
            }

            Debug.Log(string.Format("[CYCLE] Release - Duree: {0:F1}s", targetDuration));

            SetPlayerSpots(false);

            if (sentinelCentralLight != null)
                sentinelCentralLight.TurnOff();

            if (lightsToDisableInRedLight != null)
            {
                foreach (Light light in lightsToDisableInRedLight)
                {
                    if (light != null)
                        light.enabled = true;
                }
            }
        }
    }

    private IEnumerator FadeAerialLightCoroutine(float duration)
    {
        if (aerialLight == null) yield break;

        float elapsed = 0f;
        float startIntensity = aerialLight.intensity;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            aerialLight.intensity = Mathf.Lerp(startIntensity, 0f, t);
            yield return null;
        }

        aerialLight.intensity = 0f;
    }

    private IEnumerator BeethovenAlertCoroutine()
    {
        Debug.Log("[ALERT] Debut - son unique avec pitch variable");

        if (alertSound == null)
        {
            Debug.LogWarning("[ALERT] alertSound est NULL!");
            StartNewCycle(GameState.RedLight);
            yield break;
        }

        float combinedFactor = GetPressureFactor();
        float pitch = Mathf.Lerp(1.0f, sentinelSettings.maxPitch, combinedFactor);

        Debug.Log($"[ALERT] Pression: {combinedFactor:F2}, Pitch: {pitch:F2}");

        PlaySoundAtPitch(alertSound, pitch);

        float soundDuration = alertSound.length / pitch;
        alertDuration = soundDuration;

        yield return new WaitForSeconds(soundDuration);

        Debug.Log("[ALERT] Son termine - transition RedLight");
        StartNewCycle(GameState.RedLight);
    }

    private AudioSource PlaySoundAtPitch(AudioClip clip, float pitch)
    {
        if (clip == null || audioSource == null) return null;

        if (tempAlertAudioGO != null)
        {
            Destroy(tempAlertAudioGO);
        }

        tempAlertAudioGO = new GameObject("TempAudio_Alert");
        tempAlertAudioGO.transform.position = sentinelTransform.position;
        AudioSource tempAS = tempAlertAudioGO.AddComponent<AudioSource>();
        tempAS.clip = clip;
        tempAS.pitch = pitch;
        tempAS.spatialBlend = 0f;
        tempAS.volume = audioSource.volume;
        tempAS.Play();
        Destroy(tempAlertAudioGO, clip.length / pitch + 0.1f);

        return tempAS;
    }

    public virtual void StartGameCycle()
    {
        if (gameStarted) return;
        gameStarted = true;

        if (playerTransform != null)
        {
            initialPlayerSentinelDistance = GetAverageDistanceToTarget() - 3f;
            Debug.Log($"[CYCLE] Distance initiale player-goal: {initialPlayerSentinelDistance:F1}m");
        }
        else
        {
            initialPlayerSentinelDistance = 50f;
            Debug.LogWarning("[CYCLE] References manquantes, utilise distance fallback 50m");
        }

        // Sentinelle rouge : demarre directement au rouge (bloque), sans vert ni alerte
        StartNewCycle(holdInRedLight ? GameState.RedLight : GameState.GreenLight);
        Debug.Log("[CYCLE] Demarrage du jeu !" + (holdInRedLight ? " (sentinelle rouge : bloquee au rouge)" : ""));
    }

    // Spot du joueur allume en RedLight, eteint sinon. Multi : le champ ne porte que le spot du J1 ;
    // les autres joueurs ont le meme spot (meme prefab) : lumieres du meme nom placees dans un joueur.
    // Recherche a chaque appel (rare : changements d'etat) pour attraper un joueur apparu en cours de partie.
    protected void SetPlayerSpots(bool on)
    {
        if (playerSpotLight == null) return;
        playerSpotLight.enabled = on;

        string spotName = playerSpotLight.gameObject.name;
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l == playerSpotLight || l.gameObject.name != spotName) continue;
            if (l.GetComponentInParent<PlayerPhysicsMovement>() == null) continue;
            l.enabled = on;
        }
    }

    public bool IsInRedLight()
    {
        return currentState == GameState.RedLight;
    }

    public bool IsInGreenLight()
    {
        return currentState == GameState.GreenLight;
    }

    public bool IsInAlert()
    {
        return currentState == GameState.Alert;
    }

    public GameState GetCurrentState()
    {
        return currentState;
    }

    public bool IsGameStarted()
    {
        return gameStarted;
    }

    public void StopCycle()
    {
        Debug.Log("[CYCLE] ARRET COMPLET - GoalDoor atteinte !");

        gameStarted = false;

        // Porte atteinte pendant un feu rouge : sans ca le spot reste allume sur le joueur pendant la victoire
        SetPlayerSpots(false);

        if (alertCoroutine != null)
        {
            StopCoroutine(alertCoroutine);
            alertCoroutine = null;
        }

        if (vinylCoroutine != null)
        {
            StopCoroutine(vinylCoroutine);
            vinylCoroutine = null;
        }
        if (musicAudioSource != null)
            musicAudioSource.Stop();

        if (audioSource != null)
        {
            audioSource.Stop();
            audioSource.loop = false;
        }

        if (tempAlertAudioGO != null)
        {
            Destroy(tempAlertAudioGO);
            tempAlertAudioGO = null;
            Debug.Log("[CYCLE] BeethovenAlert temporaire detruit");
        }

        Debug.Log("[CYCLE] Cycle arrete - Sons coupes");
    }

    /// <summary>
    /// Interrupteur de LD (InteractSwitch.onPressed) : relance un Release, quel que soit l'etat
    /// (vert, alerte, rouge, Release en cours : le Release repart du debut, non cumulatif), puis vert neuf.
    /// Coupe d'abord ce que l'etat interrompu laisse tourner (alerte qui lancerait le rouge, vinyle, musique).
    /// Chaque appui compte un cycle (le Release incremente CycleCount).
    /// </summary>
    public void RefillCycle()
    {
        if (!gameStarted) return;

        if (alertCoroutine != null)
        {
            StopCoroutine(alertCoroutine);
            alertCoroutine = null;
        }
        if (vinylCoroutine != null)
        {
            StopCoroutine(vinylCoroutine);
            vinylCoroutine = null;
        }
        if (tempAlertAudioGO != null)
        {
            Destroy(tempAlertAudioGO);
            tempAlertAudioGO = null;
        }
        if (musicAudioSource != null)
            musicAudioSource.Stop();
        if (audioSource != null)
            audioSource.loop = false;

        Debug.Log("[CYCLE] Interrupteur : Release relance (etat precedent : " + currentState + ")");
        StartNewCycle(GameState.Release);
    }

    /// <summary>
    /// Arrete le cycle ET remet tous les CycleReactiveRenderer en etat GreenLight (neutre/victoire).
    /// Appeler depuis VictoryUI a la place de StopCycle().
    /// </summary>
    public void StopCycleForVictory()
    {
        StopCycle();
        // Reset visuel de tous les CycleReactiveRenderer (stop pulse + material GreenLight)
        OnCycleChanged?.Invoke(GameState.GreenLight);
        Debug.Log("[CYCLE] Visuel reset -> GreenLight (victoire)");
    }

    private void PlayGreenLightMusic()
    {
        if (musicAudioSource == null || greenLightMusicLoop == null) return;

        float combinedFactor = GetPressureFactor();
        musicAudioSource.volume = musicVolume;
        musicAudioSource.pitch = Mathf.Lerp(1f, maxMusicPitch, combinedFactor);
        musicAudioSource.clip = greenLightMusicLoop;
        musicAudioSource.Play();
        Debug.Log($"[MUSIC] GreenLight - pitch: {musicAudioSource.pitch:F2}");
    }

    // Lance la musique du feu vert quand greenLightMusicAfterTrigger est coche (ex. TriggerAction : On Object Enter).
    // En plein feu vert : tout de suite ; sinon au prochain feu vert. Ensuite, musique a chaque feu vert comme d'habitude.
    public void EnableGreenLightMusic()
    {
        if (!greenLightMusicAfterTrigger) return;
        greenLightMusicAfterTrigger = false;
        if (gameStarted && currentState == GameState.GreenLight)
            PlayGreenLightMusic();
    }

    public void PauseMusic()
    {
        if (musicAudioSource != null && musicAudioSource.isPlaying)
            musicAudioSource.Pause();
    }

    public void ResumeMusic()
    {
        if (musicAudioSource != null && !musicAudioSource.isPlaying && currentState == GameState.GreenLight)
            musicAudioSource.UnPause();
    }

    public float GetCurrentPressureFactor()
    {
        if (gameManager == null || playerTransform == null || sentinelTransform == null)
            return 0f;

        return GetPressureFactor();
    }

    public float GetCycleProgress()
    {
        if (!gameStarted) return 0f;
        if (currentState == GameState.Alert)
            return alertDuration > 0f ? Mathf.Clamp01(cycleTimer / alertDuration) : 1f;
        return targetDuration > 0f ? Mathf.Clamp01(cycleTimer / targetDuration) : 0f;
    }
}