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

    [Header("Options")]
    [Tooltip("Cocher pour afficher uniquement le fond colore sans les textes (titre + essais)")]
    [SerializeField] private bool skipTexts = false;

    [Header("Wipe")]
    [SerializeField] private float wipeDuration = 0.6f;
    [SerializeField] private AnimationCurve wipeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Tele qui bave")]
    [Tooltip("Cocher si l'ecran de victoire est sur son propre Canvas racine (VictoryCanvas du prefab UI) : il passe alors par la camera principale, donc par le post-process et TV_ChromaBleed. JAMAIS sur un Canvas partage avec le HUD (UI_Multi) : tout ce Canvas passerait par une seule camera")]
    [SerializeField] private bool renderThroughCamera = false;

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
        BindCameraCanvas();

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
        BindCameraCanvas(); // filet : camera pas encore prete au Start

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

        // Peupler textes
        if (levelCompleteText != null)
            levelCompleteText.text = Loc.Text(levelCompleteMessage);

        if (attemptsText != null)
        {
            int attempts = LevelStatsTracker.Instance != null
                ? LevelStatsTracker.Instance.AttemptCount : 1;
            if (firstTryBlink != null) StopCoroutine(firstTryBlink);
            attemptsText.color = attemptsBaseColor;

            if (attempts <= 1)
            {
                attemptsText.text = Loc.Text(firstTryMessage);
                firstTryBlink = StartCoroutine(FirstTryBlinkCoroutine());
            }
            else
            {
                attemptsText.text = Loc.Has("victory.attempts") ? Loc.Get("victory.attempts", attempts) : attemptsPrefix + attempts;
            }
        }

        StartCoroutine(ShowCoroutine());
    }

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

        // 3b. Si skipTexts : pas de slide, on active l'input directement
        if (skipTexts)
        {
            if (victoryCanvasGroup != null)
            {
                victoryCanvasGroup.interactable = true;
                victoryCanvasGroup.blocksRaycasts = true;
            }
            Time.timeScale = 0f;
            isActive = true;
            Debug.Log("[VictoryUI] Textes skipped — pret immediatement.");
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

    // Ecran de victoire sur son propre Canvas en Screen Space - Camera (CanvasVictory du prefab UI) : il passe par la camera,
    // donc par le post-process et la tele qui bave. Un prefab ne peut pas viser la camera de la scene : on la branche ici.
    // Plane Distance juste apres le near clip : aucun objet 3D ne passe devant le fond.
    private void BindCameraCanvas()
    {
        // Unity renvoie ScreenSpaceOverlay pour un Canvas en mode Camera tant qu'il n'a pas de camera :
        // on ne peut pas se fier a renderMode, d'ou la case renderThroughCamera (cochee dans le prefab UI seulement).
        if (!renderThroughCamera || parentCanvas == null) return;
        Canvas root = parentCanvas.rootCanvas;
        if (root.worldCamera != null) return;

        Camera cam = Camera.main;
        if (cam == null)
        {
            Debug.LogWarning("[VictoryUI] Canvas en Screen Space - Camera mais pas de Camera.main : ecran de victoire non branche.", this);
            return;
        }
        root.renderMode = RenderMode.ScreenSpaceCamera;
        root.worldCamera = cam;
        root.planeDistance = cam.nearClipPlane + 0.01f;
    }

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
