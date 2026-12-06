using UnityEngine;
using TMPro;
using Unity.Cinemachine;
using System;
using System.Collections;

public class VictoryUI : MonoBehaviour
{
    [Header("Containers")]
    [Tooltip("Container des textes — apparait apres le fade du fond")]
    [SerializeField] private RectTransform slideContainer;
    [Tooltip("CanvasGroup du fond colore — fade in sur les ghosts")]
    [SerializeField] private CanvasGroup colorBackground;
    [Tooltip("CanvasGroup du panel textes (interactabilite)")]
    [SerializeField] private CanvasGroup victoryCanvasGroup;

    [Header("Textes")]
    [SerializeField] private TextMeshProUGUI levelCompleteText;
    [SerializeField] private TextMeshProUGUI attemptsText;
    [SerializeField] private string levelCompleteMessage = "LEVEL COMPLETE";
    [SerializeField] private string attemptsPrefix = "Essais : ";

    [Header("Premier essai")]
    [Tooltip("Remplace le texte des essais quand le niveau est reussi du premier coup")]
    [SerializeField] private string firstTryMessage = "First try !";
    [SerializeField] private Color firstTryColorA = Color.white;
    [SerializeField] private Color firstTryColorB = Color.yellow;
    [Tooltip("Duree d'une couleur avant de passer a l'autre (temps reel)")]
    [SerializeField] private float firstTryBlinkInterval = 0.2f;
    private Coroutine firstTryBlink;
    private Color attemptsBaseColor;

    [Header("Timings")]
    [Tooltip("Duree du fade-in du fond sur les ghosts")]
    [SerializeField] private float bgFadeDuration = 0.4f;
    [Tooltip("Duree du slide des textes (titre depuis gauche, essais depuis droite)")]
    [SerializeField] private float textSlideDuration = 0.35f;
    [SerializeField] private AnimationCurve textSlideCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Sons")]
    [Tooltip("Son joue au debut du slide du titre")]
    [SerializeField] private AudioClip titleSlideSound;
    [Tooltip("Son joue au debut du slide de Essais")]
    [SerializeField] private AudioClip essaisSlideSound;
    private AudioSource audioSource;

    [Header("Quand afficher l'ecran")]
    [Tooltip("Au-dela de ce nombre d'essais : ecran \"Pas trop tot !\" (6 essais et plus avec 5)")]
    [SerializeField] private int lateAttemptsThreshold = 5;

    [Header("Options")]
    [Tooltip("Cocher pour toujours sauter l'ecran des textes : le fond colore cache la scene puis le wipe part tout seul, sans appui")]
    [SerializeField] private bool skipTexts = false;

    // Ecran choisi a la victoire (priorite : Fusee ou Pionnier > Nettoye > Tous morts > Premier coup > Pas trop tot)
    private enum VictoryCase { None, Rocket, Pioneer, Clean, AllDead, FirstTry, Late }
    private bool showTexts;

    [Header("Wipe")]
    [SerializeField] private float wipeDuration = 0.6f;
    [SerializeField] private AnimationCurve wipeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Camera Victory")]
    [HideInInspector] [SerializeField] private CinemachineCamera cm_victory;
    [SerializeField] private int cm_victoryPriority = 20;

    public event Action OnWipeComplete;

    private bool isActive = false;
    private bool isTransitioning = false;
    private Canvas parentCanvas;

    // ============================================
    // UNITY LIFECYCLE
    // ============================================

    void Start()
    {
        parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas == null)
            parentCanvas = FindObjectOfType<Canvas>();

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 0f;

        if (cm_victory == null)
        {
            GameObject go = GameObject.FindWithTag("CameraVictory");
            if (go != null) cm_victory = go.GetComponent<CinemachineCamera>();
        }

        if (attemptsText != null)
            attemptsBaseColor = attemptsText.color;

        Hide();
    }

    void Update()
    {
        if (!isActive || isTransitioning) return;
        if (PlaytestNotesState.BlocksInput) return; // F2 et note de playtest : l ecran reste

        if (Input.anyKeyDown || Input.GetButtonDown("Submit") || Input.GetButtonDown("Jump") ||
            Input.GetButtonDown("Fire1") || Input.GetButtonDown("Fire2") || Input.GetButtonDown("Fire3"))
        {
            isTransitioning = true;
            StartCoroutine(WipeCoroutine());
        }
    }

    // ============================================
    // SHOW
    // ============================================

    public void Show(PlayerHealth playerHealth = null)
    {
        isActive = false;
        isTransitioning = false;

        // Container invisible au depart
        if (slideContainer != null)
            slideContainer.localScale = Vector3.zero;

        // Fond invisible au depart
        if (colorBackground != null)
            colorBackground.alpha = 0f;

        if (victoryCanvasGroup != null)
        {
            victoryCanvasGroup.alpha = 1f;
            victoryCanvasGroup.interactable = false;
            victoryCanvasGroup.blocksRaycasts = false;
        }

        // Choisir l'ecran : sinon, pas de textes et le wipe part tout seul
        int attempts = LevelStatsTracker.Instance != null
            ? LevelStatsTracker.Instance.AttemptCount : 1;
        VictoryCase victoryCase = PickCase(attempts);
        showTexts = !skipTexts && victoryCase != VictoryCase.None;
        Debug.Log($"[VictoryUI] Essais {attempts}, cycles {CycleCount()} -> ecran {victoryCase}" + (skipTexts ? " (Skip Texts coche)" : ""));

        if (firstTryBlink != null) StopCoroutine(firstTryBlink);
        if (attemptsText != null) attemptsText.color = attemptsBaseColor;

        if (showTexts)
        {
            string title, sub;
            switch (victoryCase)
            {
                case VictoryCase.Rocket:
                    title = Loc.Get("victory.rocket");
                    sub   = Loc.Get("victory.rocket.sub");
                    break;
                case VictoryCase.Pioneer:
                    title = Loc.Get("victory.pioneer");
                    sub   = Loc.Get("victory.pioneer.sub");
                    break;
                case VictoryCase.Clean:
                    title = Loc.Get("victory.clean");
                    sub   = Loc.Get("victory.clean.sub");
                    break;
                case VictoryCase.AllDead:
                    title = Loc.Get("victory.alldead");
                    sub   = Loc.Get("victory.alldead.sub");
                    break;
                case VictoryCase.Late:
                    title = Loc.Get("victory.late");
                    sub   = Loc.Get("victory.late.sub", attempts - 1);
                    break;
                default: // FirstTry
                    title = Loc.Text(levelCompleteMessage);
                    sub   = Loc.Text(firstTryMessage);
                    break;
            }

            if (levelCompleteText != null) levelCompleteText.text = title;
            if (attemptsText != null)
            {
                attemptsText.text = sub;
                firstTryBlink = StartCoroutine(FirstTryBlinkCoroutine());
            }
        }

        StartCoroutine(ShowCoroutine());
    }

    // Fusee et Nettoye / Tous morts ne se croisent pas en pratique (nettoyer prend plus d'un cycle)
    private VictoryCase PickCase(int attempts)
    {
        // Un cycle la ou le catalogue ne le prevoit pas : Pionnier
        if (LevelFeats.SingleCycle) return LevelFeats.SingleCyclePlanned ? VictoryCase.Rocket : VictoryCase.Pioneer;
        if (LevelFeats.AllCleaned) return VictoryCase.Clean;
        if (LevelFeats.AllDead) return VictoryCase.AllDead;
        if (attempts <= 1) return VictoryCase.FirstTry;
        if (attempts > lateAttemptsThreshold) return VictoryCase.Late;
        return VictoryCase.None;
    }

    private int CycleCount() => LevelFeats.CycleCount();

    private IEnumerator ShowCoroutine()
    {
        // 1. Stop sentinel
        SentinelCycleManager cycle = FindObjectOfType<SentinelCycleManager>();
        if (cycle != null) cycle.StopCycleForVictory();

        // 2. Fond fade in sur les ghosts
        if (colorBackground != null)
        {
            float e = 0f;
            while (e < bgFadeDuration)
            {
                e += Time.unscaledDeltaTime;
                colorBackground.alpha = Mathf.Clamp01(e / bgFadeDuration);
                yield return null;
            }
            colorBackground.alpha = 1f;
        }

        // 3. Kill ghosts (couverts par le fond)
        VictoryGhostBillboard[] ghosts = FindObjectsByType<VictoryGhostBillboard>(FindObjectsSortMode.None);
        foreach (var ghost in ghosts)
            if (ghost != null) Destroy(ghost.gameObject);

        // 3a. Fin du VictoryScale, scene couverte par le fond : objets a desactiver + retour en vue normale
        if (PostVictorySequencer.Instance != null)
            PostVictorySequencer.Instance.OnVictoryScreenCovered();

        // 3b. Pas d'ecran a montrer (ou Skip Texts) : pas de textes ni d'attente d'un appui, le wipe part tout seul
        if (!showTexts)
        {
            isTransitioning = true;
            Debug.Log("[VictoryUI] Textes skipped — wipe direct.");
            yield return WipeCoroutine();
            yield break;
        }

        // 4. Rendre le container visible (scale 1), textes hors-ecran
        if (slideContainer != null)
            slideContainer.localScale = Vector3.one;

        RectTransform titleRT  = levelCompleteText != null ? levelCompleteText.GetComponent<RectTransform>() : null;
        RectTransform essaisRT = attemptsText      != null ? attemptsText.GetComponent<RectTransform>()      : null;

        // Positions normales (definies dans le layout)
        Vector2 titleNormal  = titleRT  != null ? titleRT.anchoredPosition  : Vector2.zero;
        Vector2 essaisNormal = essaisRT != null ? essaisRT.anchoredPosition : Vector2.zero;

        float w = CanvasWidth();

        // Positions de depart : titre depuis gauche, essais depuis droite
        Vector2 titleStart  = new Vector2(titleNormal.x  - w, titleNormal.y);
        Vector2 essaisStart = new Vector2(essaisNormal.x + w, essaisNormal.y);

        if (titleRT  != null) titleRT.anchoredPosition  = titleStart;
        if (essaisRT != null) essaisRT.anchoredPosition = essaisStart;

        // 5a. Titre slide depuis la gauche
        if (titleSlideSound != null) audioSource.PlayOneShot(titleSlideSound);
        float elapsed = 0f;
        while (elapsed < textSlideDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = textSlideCurve.Evaluate(Mathf.Clamp01(elapsed / textSlideDuration));
            if (titleRT != null) titleRT.anchoredPosition = Vector2.Lerp(titleStart, titleNormal, t);
            yield return null;
        }
        if (titleRT != null) titleRT.anchoredPosition = titleNormal;

        // 5b. Essais slide depuis la droite (declenche quand titre est arrive)
        if (essaisSlideSound != null) audioSource.PlayOneShot(essaisSlideSound);
        elapsed = 0f;
        while (elapsed < textSlideDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = textSlideCurve.Evaluate(Mathf.Clamp01(elapsed / textSlideDuration));
            if (essaisRT != null) essaisRT.anchoredPosition = Vector2.Lerp(essaisStart, essaisNormal, t);
            yield return null;
        }
        if (essaisRT != null) essaisRT.anchoredPosition = essaisNormal;

        // 6. Activer input
        if (victoryCanvasGroup != null)
        {
            victoryCanvasGroup.interactable = true;
            victoryCanvasGroup.blocksRaycasts = true;
        }
        Time.timeScale = 0f;
        isActive = true;
        Debug.Log("[VictoryUI] Pret — appuyer sur un bouton pour continuer");
    }

    // Clignotement de "First try !" : temps reel, le jeu est en pause (timeScale 0) pendant l'ecran
    private IEnumerator FirstTryBlinkCoroutine()
    {
        bool useA = true;
        while (true)
        {
            attemptsText.color = useA ? firstTryColorA : firstTryColorB;
            useA = !useA;
            yield return new WaitForSecondsRealtime(firstTryBlinkInterval);
        }
    }

    // ============================================
    // WIPE
    // ============================================

    private IEnumerator WipeCoroutine()
    {
        Time.timeScale = 1f;

        if (cm_victory != null)
            cm_victory.Priority = cm_victoryPriority;

        Vector2 startPos = slideContainer != null ? slideContainer.anchoredPosition : Vector2.zero;
        Vector2 endPos   = new Vector2(startPos.x + CanvasWidth(), startPos.y);
        float   bgStart  = colorBackground != null ? colorBackground.alpha : 0f;

        float elapsed = 0f;
        while (elapsed < wipeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = wipeCurve.Evaluate(Mathf.Clamp01(elapsed / wipeDuration));

            if (slideContainer != null)
                slideContainer.anchoredPosition = Vector2.Lerp(startPos, endPos, t);

            if (colorBackground != null)
                colorBackground.alpha = Mathf.Lerp(bgStart, 0f, t);

            yield return null;
        }

        Hide();
        Debug.Log("[VictoryUI] Wipe termine.");
        OnWipeComplete?.Invoke();
    }

    // ============================================
    // HIDE
    // ============================================

    public void Hide()
    {
        isActive = false;

        if (firstTryBlink != null)
        {
            StopCoroutine(firstTryBlink);
            firstTryBlink = null;
        }
        if (attemptsText != null)
            attemptsText.color = attemptsBaseColor;

        if (colorBackground != null)
            colorBackground.alpha = 0f;

        if (victoryCanvasGroup != null)
        {
            victoryCanvasGroup.interactable = false;
            victoryCanvasGroup.blocksRaycasts = false;
        }

        if (slideContainer != null)
        {
            slideContainer.anchoredPosition = Vector2.zero;
            slideContainer.localScale = Vector3.zero;
        }
    }

    // ============================================
    // HELPERS
    // ============================================

    private float CanvasWidth()
    {
        if (parentCanvas != null)
        {
            float w = parentCanvas.GetComponent<RectTransform>().rect.width;
            if (w > 0f) return w;
        }
        return Screen.width;
    }
}
