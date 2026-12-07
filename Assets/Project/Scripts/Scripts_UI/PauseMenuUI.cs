using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using System.Collections.Generic;
using System.Collections;

public class PauseMenuUI : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private CanvasGroup pauseCanvasGroup;
    [SerializeField] private Image backgroundOverlay;

    [Header("Caches pendant la pause")]
    [Tooltip("Elements restes en Overlay qui passeraient devant le menu pause (PausePanel dans CanvasBave, en mode Camera) : barres de vie ennemies, pastilles de lock, bulles... Mis a opacite 0 pendant la pause (pas desactives : leurs scripts continuent), opacite rendue au Resume")]
    [SerializeField] private GameObject[] hiddenDuringPause;
    private CanvasGroup[] hiddenGroups;
    private float[] hiddenAlphas;
    private bool overlayHidden; // evite d'ecraser l'opacite d'origine si Pause est appele deux fois

    [Header("Audio")]
    [SerializeField] private UIAudioPlayer uiAudio;

    [Header("Menu Options")]
    [SerializeField] private OptionsPanelUI optionsPanelUI;
    [SerializeField] private TextMeshProUGUI continueText;
    [SerializeField] private TextMeshProUGUI restartText;
    [SerializeField] private TextMeshProUGUI optionsText;
    [SerializeField] private TextMeshProUGUI quitText;
    [Tooltip("Decoche (UI_Multi) : ligne Redemarrer cachee et sautee. En multi, recharger la scene annulerait la manche en cours sans point (score du match garde) : abus possible.")]
    [SerializeField] private bool showRestart = true;

    [Header("Visual Settings")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color selectedColor = Color.yellow;
    [SerializeField] private float selectedScale = 1.2f;
    [SerializeField] private float transitionSpeed = 10f;

    private bool isPaused = false;
    private List<TextMeshProUGUI> menuTexts = new List<TextMeshProUGUI>();
    private int currentSelection = 0;
    private Vector3 normalScale = Vector3.one;

    private float navigationCooldown = 0f;
    private float cooldownDuration = 0.2f;

    private LevelManager levelManager;

    void Awake()
    {
        if (uiAudio == null) uiAudio = FindObjectOfType<UIAudioPlayer>();
        levelManager = FindObjectOfType<LevelManager>();
    }

    void Start()
    {
        // Setup liste textes menu
        menuTexts.Add(continueText);
        if (showRestart) menuTexts.Add(restartText);
        else if (restartText != null) restartText.gameObject.SetActive(false);
        menuTexts.Add(optionsText);
        menuTexts.Add(quitText);

        // Initialiser couleurs et scales
        foreach (var text in menuTexts)
        {
            if (text != null)
            {
                text.color = normalColor;
                text.transform.localScale = normalScale;
            }
        }

        // Cacher au demarrage
        if (pausePanel != null)
        {
            pausePanel.SetActive(true);
        }
        Hide();
    }

    void Update()
    {
        // Toggle pause avec Echap ou Start (manette)
        bool pausePressed = Input.GetKeyDown(KeyCode.Escape) || PlayerInputManager.Instance.PausePressed;

        // F2 et note de playtest : Echap annule la note, il n'ouvre pas la pause
        if (PlaytestNotesState.BlocksInput) pausePressed = false;

        // Cinematique de victoire / game over : pas d'ouverture de la pause
        if (pausePressed && !isPaused && levelManager != null && levelManager.IsPauseBlocked)
            pausePressed = false;

        if (pausePressed)
        {
            if (isPaused)
                Resume();
            else
                Pause();
            // Pas de navigation la frame de l'ouverture : "Cancel" (ancien Input Manager) vaut aussi Echap
            // et refermait la pause dans la meme frame (on n'entendait que le son B).
            return;
        }

        // Si pause active, gerer navigation
        if (isPaused)
        {
            HandleNavigation();
            UpdateVisuals();
        }
    }



    void HandleNavigation()
    {
        if (optionsPanelUI != null && optionsPanelUI.IsOpen()) return;

        if (navigationCooldown > 0f)
        {
            navigationCooldown -= Time.unscaledDeltaTime;
        }

        Vector2 moveInput = PlayerInputManager.Instance.MoveInput;
        bool upPressed = Input.GetKeyDown(KeyCode.UpArrow);
        bool downPressed = Input.GetKeyDown(KeyCode.DownArrow);

        if (navigationCooldown <= 0f)
        {
            if (moveInput.y > 0.5f) upPressed = true;
            else if (moveInput.y < -0.5f) downPressed = true;

            if (upPressed || downPressed)
                navigationCooldown = cooldownDuration;
        }

        if (upPressed)
        {
            currentSelection = (currentSelection - 1 + menuTexts.Count) % menuTexts.Count;
            if (uiAudio != null) uiAudio.PlayUp();
        }
        else if (downPressed)
        {
            currentSelection = (currentSelection + 1) % menuTexts.Count;
            if (uiAudio != null) uiAudio.PlayDown();
        }

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetButtonDown("Submit"))
        {
            if (uiAudio != null) uiAudio.PlayA();
            SelectCurrentOption();
        }

        if (Input.GetButtonDown("Cancel"))
        {
            if (uiAudio != null) uiAudio.PlayB();
            Resume();
        }
    }

    void UpdateVisuals()
    {
        // Options ouvertes par-dessus : lignes de la pause masquees (sinon visibles a travers un fond
        // d'options transparent). Seul l'affichage est coupe : le Layout Group ne bouge pas.
        bool optionsOpen = optionsPanelUI != null && optionsPanelUI.IsOpen();

        for (int i = 0; i < menuTexts.Count; i++)
        {
            if (menuTexts[i] == null) continue;
            menuTexts[i].enabled = !optionsOpen;

            // Couleur cible
            Color targetColor = (i == currentSelection) ? selectedColor : normalColor;
            menuTexts[i].color = Color.Lerp(menuTexts[i].color, targetColor, Time.unscaledDeltaTime * transitionSpeed);

            // Scale cible
            Vector3 targetScale = (i == currentSelection) ? normalScale * selectedScale : normalScale;
            menuTexts[i].transform.localScale = Vector3.Lerp(menuTexts[i].transform.localScale, targetScale, Time.unscaledDeltaTime * transitionSpeed);
        }
    }

    void SelectCurrentOption()
    {
        // Par le texte selectionne, pas par l'index : la ligne Redemarrer peut etre absente (showRestart)
        TextMeshProUGUI selected = menuTexts[currentSelection];
        if (selected == continueText) Resume();
        else if (selected == restartText) RestartLevel();
        else if (selected == optionsText) OpenOptions();
        else if (selected == quitText) QuitToMenu();
    }

    public void Pause()
    {
        PlayerInputManager.Instance.IsLocked = true;
        isPaused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;


        if (pauseCanvasGroup != null)
        {
            pauseCanvasGroup.alpha = 1f;
            pauseCanvasGroup.interactable = true;
            pauseCanvasGroup.blocksRaycasts = true;
        }

        currentSelection = 0;
        HideOverlayElements();

        // Pause ambient track
        CountdownManager countdown = FindObjectOfType<CountdownManager>();
        if (countdown != null) countdown.PauseAmbient();
        SentinelCycleManager cycle = FindObjectOfType<SentinelCycleManager>();
        if (cycle != null) cycle.PauseMusic();

    }

    public void Resume()
    {
        isPaused = false;
        StartCoroutine(UnlockNextFrame());
        PlayerInputManager.Instance.FlushInputs();
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Hide();
        RestoreOverlayElements();

        CountdownManager countdown = FindObjectOfType<CountdownManager>();
        if (countdown != null) countdown.ResumeAmbient();
        SentinelCycleManager cycle = FindObjectOfType<SentinelCycleManager>();
        if (cycle != null) cycle.ResumeMusic();
    }
    void Hide()
    {
        if (pauseCanvasGroup != null)
        {
            pauseCanvasGroup.alpha = 0f;
            pauseCanvasGroup.interactable = false;
            pauseCanvasGroup.blocksRaycasts = false;
        }
    }

    // Opacite 0 sur chaque element de hiddenDuringPause (CanvasGroup ajoute au besoin), opacite d'origine gardee
    void HideOverlayElements()
    {
        if (hiddenDuringPause == null || hiddenDuringPause.Length == 0 || overlayHidden) return;
        overlayHidden = true;
        if (hiddenGroups == null || hiddenGroups.Length != hiddenDuringPause.Length)
        {
            hiddenGroups = new CanvasGroup[hiddenDuringPause.Length];
            hiddenAlphas = new float[hiddenDuringPause.Length];
        }
        for (int i = 0; i < hiddenDuringPause.Length; i++)
        {
            GameObject go = hiddenDuringPause[i];
            if (go == null) continue;
            if (hiddenGroups[i] == null)
            {
                hiddenGroups[i] = go.GetComponent<CanvasGroup>();
                if (hiddenGroups[i] == null) hiddenGroups[i] = go.AddComponent<CanvasGroup>();
            }
            hiddenAlphas[i] = hiddenGroups[i].alpha;
            hiddenGroups[i].alpha = 0f;
        }
    }

    void RestoreOverlayElements()
    {
        if (hiddenGroups == null || !overlayHidden) return;
        overlayHidden = false;
        for (int i = 0; i < hiddenGroups.Length; i++)
            if (hiddenGroups[i] != null) hiddenGroups[i].alpha = hiddenAlphas[i];
    }

    void RestartLevel()
    {
        // Recommencer = un essai rate (quitter, lui, ne compte pas)
        if (LevelStatsTracker.Instance != null) LevelStatsTracker.Instance.RegisterRestart();

        Time.timeScale = 1f;
        AudioListener.pause = false;
        isPaused = false;

        // Stop ambient track avant restart
        CountdownManager countdown = FindObjectOfType<CountdownManager>();
        if (countdown != null) countdown.StopAmbient();

        LevelManager levelManager = FindObjectOfType<LevelManager>();
        if (levelManager != null)
        {
            levelManager.RestartLevel();
        }
        else
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name
            );
        }
    }

    void OpenOptions()
    {
        if (optionsPanelUI != null)
            optionsPanelUI.Open();
    }

    void QuitToMenu()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        isPaused = false;

        UnityEngine.SceneManagement.SceneManager.LoadScene(0);
    }

    public bool IsPaused()
    {
        return isPaused;
    }
    IEnumerator UnlockNextFrame()
    {
        yield return null;
        PlayerInputManager.Instance.IsLocked = false;
    }
}