using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using System.Collections.Generic;

public class MainMenuUI : MonoBehaviour
{
    [Header("Menu Options")]
    [SerializeField] private SoloPanelUI soloPanelUI;
    [Tooltip("Panneau Options, commun solo / multi (2026-12-05 : sorti du panneau Solo)")]
    [SerializeField] private OptionsPanelUI optionsPanelUI;

    [SerializeField] private TextMeshProUGUI soloText;
    [SerializeField] private TextMeshProUGUI multiText;
    [Tooltip("Ligne Options, entre Versus et Quitter (vide = ligne absente)")]
    [SerializeField] private TextMeshProUGUI optionsText;
    [SerializeField] private TextMeshProUGUI quitText;

    [Header("Audio")]
    [SerializeField] private UIAudioPlayer uiAudio;

    [Header("Visual Settings")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color selectedColor = Color.yellow;
    [SerializeField] private Color lockedColor = new Color(0.3f, 0.3f, 0.3f, 1f);
    [SerializeField] private float selectedScale = 1.2f;
    [SerializeField] private float transitionSpeed = 10f;

    private List<TextMeshProUGUI> menuTexts = new List<TextMeshProUGUI>();
    private int currentSelection = 0;
    private Vector3 normalScale = Vector3.one;
    private float navigationCooldown = 0f;
    private float cooldownDuration = 0.2f;

    void Awake()
    {
        if (uiAudio == null) uiAudio = FindObjectOfType<UIAudioPlayer>();

        // Retour du multi : le solo retrouve sa propre difficulte (celle de la partie enregistree)
        if (OptionsManager.Instance != null) OptionsManager.Instance.ClearMatchDifficulty();
    }

    void Start()
    {
        Time.timeScale = 1f;

        menuTexts.Add(soloText);
        menuTexts.Add(multiText);
        if (optionsText != null) menuTexts.Add(optionsText);
        menuTexts.Add(quitText);

        UpdateVisuals();
    }

    void Update()
    {
        HandleNavigation();
        UpdateVisuals();
    }

    void HandleNavigation()
    {
        if (soloPanelUI != null && soloPanelUI.IsOpen()) return;
        if (OptionsOpen) return;
        if (TitleScreen.IsShowing) return;

        // Echap ne sort plus du plein ecran (2026-12-05, comme dans les autres jeux PC) : Alt+Entree bascule,
        // rappel affiche dans les Options (cle menu.altenter).

        if (navigationCooldown > 0f)
        {
            navigationCooldown -= Time.unscaledDeltaTime;
            return;
        }

        Vector2 input = PlayerInputManager.Instance.MoveInput;

        if (input.y > 0.5f)
        {
            currentSelection = (currentSelection - 1 + menuTexts.Count) % menuTexts.Count;
            navigationCooldown = cooldownDuration;
            if (uiAudio != null) uiAudio.PlayUp();
        }
        else if (input.y < -0.5f)
        {
            currentSelection = (currentSelection + 1) % menuTexts.Count;
            navigationCooldown = cooldownDuration;
            if (uiAudio != null) uiAudio.PlayDown();
        }

        if (AnyFaceButtonPressed())
        {
            if (uiAudio != null) uiAudio.PlayA();
            SelectCurrentOption();
        }
    }

    void SelectCurrentOption()
    {
        TextMeshProUGUI line = menuTexts[currentSelection];
        if (line == soloText) OpenSolo();
        else if (line == multiText) OpenMulti();
        else if (line == optionsText) OpenOptions();
        else if (line == quitText) Quit();
    }

    void OpenOptions()
    {
        if (optionsPanelUI != null)
            optionsPanelUI.Open();
    }

    bool OptionsOpen => optionsPanelUI != null && optionsPanelUI.IsOpen();

    void OpenSolo()
    {
        if (soloPanelUI != null)
            soloPanelUI.Open();
    }

    void OpenMulti()
    {
        SceneManager.LoadScene("MultiStart");
    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void UpdateVisuals()
    {
        // Panneau Solo ou Options ouvert : menu racine masque. Les panneaux
        // n'ont pas de fond opaque (fond = couleur de la camera), rien d'autre ne le cacherait.
        // Ecran titre a l'ecran : idem
        bool hidden = (soloPanelUI != null && soloPanelUI.IsOpen()) || OptionsOpen || TitleScreen.IsShowing;

        for (int i = 0; i < menuTexts.Count; i++)
        {
            if (menuTexts[i] == null) continue;
            menuTexts[i].enabled = !hidden;

            Color targetColor = (i == currentSelection) ? selectedColor : normalColor;
            menuTexts[i].color = Color.Lerp(menuTexts[i].color, targetColor, Time.unscaledDeltaTime * transitionSpeed);

            Vector3 targetScale = (i == currentSelection)
                ? normalScale * selectedScale
                : normalScale;
            menuTexts[i].transform.localScale = Vector3.Lerp(menuTexts[i].transform.localScale, targetScale, Time.unscaledDeltaTime * transitionSpeed);
        }
    }

    bool AnyFaceButtonPressed()
    {
        return Input.GetButtonDown("Submit");
    }
}