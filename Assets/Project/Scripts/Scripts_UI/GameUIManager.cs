using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameUIManager : MonoBehaviour
{
    [Header("Damage Vignette")]
    [SerializeField] private Image damageVignette;
    [SerializeField] private float damageFlashDuration = 0.3f;
    [SerializeField] private Color damageColor = new Color(1f, 0f, 0f, 0.5f);

    [Header("Grab UI")]
    [SerializeField] private TextMeshProUGUI mashText;
    [SerializeField] private float mashBlinkSpeed = 2f;
    [Tooltip("Multi seulement : distance entre le bas du cadre du joueur (ScreenArea_J1 / J2) et le texte d'invite")]
    [SerializeField] private float multiMashBottomMargin = 40f;

    // Multi : un texte d'invite par joueur, cale en bas au centre de son cadre (vide en solo)
    private PlayerPhysicsMovement[] mashPlayers;
    private TextMeshProUGUI[] mashTexts;

    [Header("Countdown UI")]
    [SerializeField] private TextMeshProUGUI countdownText;
    [SerializeField] private float countdownFontSize = 100f;
    private CountdownTextConfig countdownConfig;

    [Header("References")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private GrabAttack[] zombies;
    [SerializeField] private GameObject pressureGauge;
    [Tooltip("Multi seulement : 2e jauge de pression (meme donnee, cote joueur 2). Vide = comportement solo inchange.")]
    [SerializeField] private GameObject pressureGauge2;
    [SerializeField] private GameObject creditBar;
    [SerializeField] private GameObject enemyIconsContainer;

    private GameObject healthBar;
    private GameObject healthBar2;
    private GameObject staminaBar;
    private GameObject staminaBar2;
    private GameObject sprayBar;
    // Compteurs de tomates (un par joueur en multi). Caches a la victoire, jamais reaffiches ici :
    // TomatoUI gere seule son apparition (cachee tant qu'aucune tomate n'a ete ramassee).
    private TomatoUI[] tomatoUIs;

    private bool isGrabbed = false;

    public void HideGameplayBars()
    {
        if (healthBar != null) healthBar.SetActive(false);
        if (healthBar2 != null) healthBar2.SetActive(false);
        if (staminaBar != null) staminaBar.SetActive(false);
        if (staminaBar2 != null) staminaBar2.SetActive(false);
        if (sprayBar != null) sprayBar.SetActive(false);
        if (pressureGauge != null) pressureGauge.SetActive(false);
        if (pressureGauge2 != null) pressureGauge2.SetActive(false);
        if (creditBar != null) creditBar.SetActive(false);
        if (enemyIconsContainer != null) enemyIconsContainer.SetActive(false);
        if (tomatoUIs != null)
            foreach (TomatoUI t in tomatoUIs)
                if (t != null) t.gameObject.SetActive(false);
    }

    public void ShowGameplayBars()
    {
        ShowHealthBar(healthBar);
        ShowHealthBar(healthBar2);
        if (staminaBar != null) staminaBar.SetActive(true);
        if (staminaBar2 != null) staminaBar2.SetActive(true);
        if (pressureGauge != null) pressureGauge.SetActive(true);
        if (pressureGauge2 != null) pressureGauge2.SetActive(true);
        if (enemyIconsContainer != null) enemyIconsContainer.SetActive(true);
    }

    private void ShowHealthBar(GameObject bar)
    {
        if (bar == null) return;
        PlayerHealthUI phui = bar.GetComponent<PlayerHealthUI>();
        if (phui == null || phui.ShouldShow) bar.SetActive(true);
    }

    void Start()
    {
        zombies = FindObjectsOfType<GrabAttack>();
        SprayAmmoUI sprayAmmoUI = FindObjectOfType<SprayAmmoUI>(true);
        if (sprayAmmoUI != null) sprayBar = sprayAmmoUI.gameObject;
        tomatoUIs = FindObjectsOfType<TomatoUI>(true);

        StaminaBarFollower[] staminaBarFollowers = FindObjectsOfType<StaminaBarFollower>(true);
        if (staminaBarFollowers.Length > 0) staminaBar = staminaBarFollowers[0].gameObject;
        if (staminaBarFollowers.Length > 1) staminaBar2 = staminaBarFollowers[1].gameObject;

        // Multi : 2e barre de vie (joueur 2) ; solo : une seule, healthBar2 reste null
        PlayerHealthUI[] playerHealthUIs = FindObjectsOfType<PlayerHealthUI>(true);
        if (playerHealthUIs.Length > 0) healthBar = playerHealthUIs[0].gameObject;
        if (playerHealthUIs.Length > 1) healthBar2 = playerHealthUIs[1].gameObject;

        // === FIX : Trouver PlayerHealth automatiquement si non assign� ===
        if (playerHealth == null)
        {
            playerHealth = FindObjectOfType<PlayerHealth>();
            if (playerHealth == null)
            {
                Debug.LogError("GameUIManager: PlayerHealth non trouv�!");
            }
        }

        // Setup initial
        if (damageVignette != null)
        {
            Color c = damageVignette.color;
            c.a = 0f;
            damageVignette.color = c;
        }
        else
        {
            Debug.LogError("GameUIManager: damageVignette non assign�e!");
        }

        if (mashText != null)
        {
            mashText.gameObject.SetActive(false);
        }
        SetupMultiMashTexts();

        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(false);
        }
        // NOUVEAU : R�cup�rer la config
        countdownConfig = countdownText.GetComponent<CountdownTextConfig>();
        if (countdownConfig == null)
        {
            Debug.LogWarning("CountdownTextConfig non trouve sur CountdownText !");
        }

        // S'abonner UNIQUEMENT au damage flash
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged += OnPlayerDamaged;
            Debug.Log("GameUIManager: Abonn� aux events PlayerHealth");
        }

        HideGameplayBars();
    }
    void Update()
    {
        CheckGrabStatus();
    }

    // Vie au dernier evenement (-1 = pas encore recue)
    private float lastHealth = -1f;

    void OnPlayerDamaged(float currentHealth, float maxHealth)
    {
        // Flash seulement si la vie baisse. L'annonce de la vie de depart (PlayerHealth.Start, vie
        // pleine), un soin ou une resurrection ne flashent pas (avant : flash rouge au lancement du niveau).
        bool tookDamage = currentHealth < maxHealth - 0.01f
                          && (lastHealth < 0f || currentHealth < lastHealth - 0.01f);
        lastHealth = currentHealth;
        if (tookDamage) StartCoroutine(DamageFlash());
    }

    IEnumerator DamageFlash()
    {
        if (damageVignette == null) yield break;

        // Apparition rapide
        float elapsed = 0f;
        while (elapsed < damageFlashDuration * 0.3f)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(0f, damageColor.a, elapsed / (damageFlashDuration * 0.3f));
            Color c = damageColor;
            c.a = alpha;
            damageVignette.color = c;
            yield return null;
        }

        // Disparition lente
        elapsed = 0f;
        while (elapsed < damageFlashDuration * 0.7f)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(damageColor.a, 0f, elapsed / (damageFlashDuration * 0.7f));
            Color c = damageColor;
            c.a = alpha;
            damageVignette.color = c;
            yield return null;
        }

        Color finalColor = damageVignette.color;
        finalColor.a = 0f;
        damageVignette.color = finalColor;
    }

    // Multi (joueurs avec PlayerScreenSide) : le texte d'invite est duplique, un par joueur, et cale en bas au centre
    // du cadre de ce joueur (ScreenArea_J1 a gauche, ScreenArea_J2 a droite). Solo : rien, mashText reste tel quel.
    void SetupMultiMashTexts()
    {
        if (mashText == null) return;
        PlayerScreenSide[] sides = FindObjectsOfType<PlayerScreenSide>();
        if (sides.Length < 2) return;

        mashPlayers = new PlayerPhysicsMovement[sides.Length];
        mashTexts = new TextMeshProUGUI[sides.Length];
        for (int i = 0; i < sides.Length; i++)
        {
            mashPlayers[i] = sides[i].GetComponent<PlayerPhysicsMovement>();
            TextMeshProUGUI t = i == 0 ? mashText : Instantiate(mashText, mashText.transform.parent);
            t.name = "MashText_" + sides[i].side;

            bool right = sides[i].side == PlayerScreenSide.Side.Right;
            GameObject area = GameObject.Find(right ? "ScreenArea_J2" : "ScreenArea_J1");
            RectTransform r = t.rectTransform;
            if (area != null)
            {
                r.SetParent(area.transform, false);
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
            }
            else
            {
                // Sans cadre trouve : bas de la moitie d'ecran du joueur
                float x = right ? 0.75f : 0.25f;
                r.anchorMin = r.anchorMax = new Vector2(x, 0f);
            }
            r.pivot = new Vector2(0.5f, 0f);
            r.anchoredPosition = new Vector2(0f, multiMashBottomMargin);
            t.gameObject.SetActive(false);
            mashTexts[i] = t;
        }
    }

    // Multi : chaque texte s'affiche et clignote seulement si son joueur est tenu par un Grabber
    void UpdateMultiMashTexts()
    {
        float cycleTime = 1f / mashBlinkSpeed;
        bool blinkOn = (Time.time % cycleTime) < (cycleTime * 0.5f);
        for (int i = 0; i < mashTexts.Length; i++)
        {
            if (mashTexts[i] == null) continue;
            bool held = false;
            if (zombies != null && mashPlayers[i] != null)
                foreach (GrabAttack zombie in zombies)
                    if (zombie != null && zombie.IsHolding(mashPlayers[i])) { held = true; break; }

            if (mashTexts[i].gameObject.activeSelf != held)
                mashTexts[i].gameObject.SetActive(held);
            if (held) mashTexts[i].enabled = blinkOn;
        }
    }

    void CheckGrabStatus()
    {
        if (mashTexts != null)
        {
            UpdateMultiMashTexts();
            return;
        }

        if (zombies == null || zombies.Length == 0) return;

        bool currentlyGrabbed = false;

        foreach (GrabAttack zombie in zombies)
        {
            if (zombie != null && zombie.IsGrabbing())
            {
                currentlyGrabbed = true;
                break;
            }
        }

        if (currentlyGrabbed && !isGrabbed)
        {
            StartCoroutine(ShowMashPrompt());
        }
        else if (!currentlyGrabbed && isGrabbed)
        {
            HideMashPrompt();
        }

        isGrabbed = currentlyGrabbed;
    }

    IEnumerator ShowMashPrompt()
    {
        if (mashText == null) yield break;

        Debug.Log("MASH PROMPT STARTED");
        mashText.gameObject.SetActive(true);

        while (true)
        {
            bool stillGrabbed = false;
            foreach (GrabAttack zombie in zombies)
            {
                if (zombie != null && zombie.IsGrabbing())
                {
                    stillGrabbed = true;
                    break;
                }
            }

            if (!stillGrabbed) break;

            float cycleTime = 1f / mashBlinkSpeed;
            mashText.enabled = (Time.time % cycleTime) < (cycleTime * 0.5f);

            yield return null;
        }

        Debug.Log("MASH PROMPT STOPPED");
        HideMashPrompt();
    }

    void HideMashPrompt()
    {
        if (mashText != null)
        {
            mashText.gameObject.SetActive(false);
        }
    }

    public void ShowCountdown(bool skipText = false)
    {
        Debug.Log($"[GameUIManager] ShowCountdown appele avec skipText = {skipText}"); // NOUVEAU

        if (!skipText)
        {
            Debug.Log("[GameUIManager] Lancement CountdownSequence"); // NOUVEAU
            StartCoroutine(CountdownSequence());
        }
        else
        {
            Debug.Log("[GameUIManager] Skip CountdownSequence (restart)"); // NOUVEAU
        }
    }

    IEnumerator CountdownSequence()
    {
        if (countdownText == null) yield break;

        countdownText.gameObject.SetActive(true);
        countdownText.fontSize = countdownFontSize;

        // R�cup�rer config
        string titleText = countdownConfig != null
            ? countdownConfig.GetTitle()
            : "Super Panopticon!";

        float rotationDuration = countdownConfig != null
            ? countdownConfig.GetRotationDuration()
            : 2f;

        float fadeOutDuration = countdownConfig != null
            ? countdownConfig.GetFadeOutDuration()
            : 1f;

        // Afficher le texte
        countdownText.text = titleText;
        countdownText.transform.localScale = Vector3.one;
        Color c = countdownText.color;
        c.a = 1f;
        countdownText.color = c;

        // PHASE 1 : Rotation 360 degr�s
        float elapsed = 0f;
        Quaternion startRotation = countdownText.transform.localRotation;

        // NOUVEAU : Direction de rotation
        bool clockwise = countdownConfig != null ? countdownConfig.IsClockwise() : true;
        float rotationDirection = clockwise ? 360f : -360f;

        while (elapsed < rotationDuration)
        {
            elapsed += Time.deltaTime;
            float angle = Mathf.Lerp(0f, rotationDirection, elapsed / rotationDuration); // Modifi�
            countdownText.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            yield return null;
        }

        // Reset rotation
        countdownText.transform.localRotation = startRotation;

        // PHASE 2 : Fade out
        elapsed = 0f;
        while (elapsed < fadeOutDuration)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, elapsed / fadeOutDuration);
            c = countdownText.color;
            c.a = alpha;
            countdownText.color = c;
            yield return null;
        }

        // Cleanup
        countdownText.gameObject.SetActive(false);
        countdownText.transform.localRotation = startRotation;
        c = countdownText.color;
        c.a = 1f;
        countdownText.color = c;
    }

    public void UpdateZombiesList()
    {
        zombies = FindObjectsOfType<GrabAttack>();
    }

    public void RegisterGrab(GrabAttack grab)
    {
        if (!zombies.Contains(grab))
        {
            var newList = zombies.ToList();
            newList.Add(grab);
            zombies = newList.ToArray();
        }
    }

    void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged -= OnPlayerDamaged;
        }
    }
}