using UnityEngine;
using TMPro;
using System.Collections.Generic;

public class OptionsPanelUI : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject optionsPanel;
    [Header("Audio")]
    [SerializeField] private UIAudioPlayer uiAudio;

    [Header("Option Texts")]
    [SerializeField] private TextMeshProUGUI gaugeText;
    [Tooltip("Plus affichee (difficulte choisie a Nouvelle partie) : masquee au lancement, les lignes suivantes remontent")]
    [SerializeField] private TextMeshProUGUI difficultyText;
    [SerializeField] private TextMeshProUGUI audioText;
    [Tooltip("Ligne du choix de langue (vide = ligne absente du menu)")]
    [SerializeField] private TextMeshProUGUI languageText;
    [Tooltip("Ligne du choix de resolution (vide = ligne absente du menu)")]
    [SerializeField] private TextMeshProUGUI resolutionText;

    [Header("Visual Settings")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color selectedColor = Color.yellow;
    [SerializeField] private float selectedScale = 1.2f;
    [SerializeField] private float transitionSpeed = 10f;

    private List<TextMeshProUGUI> optionTexts = new List<TextMeshProUGUI>();
    private int currentSelection = 0;
    private bool isOpen = false;

    private float navCooldown = 0f;
    private float cooldownDuration = 0.2f;

    void Awake()
    {
        if (uiAudio == null) uiAudio = FindObjectOfType<UIAudioPlayer>();

        // Difficulte = choix de partie (SoloPanelUI, Nouvelle partie), figee dans la sauvegarde :
        // plus de ligne dans les Options, ni menu ni pause. Masquee : le Vertical Layout Group
        // du conteneur Lignes fait remonter les suivantes.
        optionTexts.Add(gaugeText);
        optionTexts.Add(audioText);
        if (languageText != null) optionTexts.Add(languageText);
        if (resolutionText != null) optionTexts.Add(resolutionText);
        if (difficultyText != null) difficultyText.gameObject.SetActive(false);

        if (optionsPanel != null)
            optionsPanel.SetActive(false);
    }

    void Update()
    {
        if (!isOpen) return;

        if (navCooldown > 0f)
            navCooldown -= Time.unscaledDeltaTime;

        HandleNavigation();
        UpdateTexts();
        UpdateVisuals();
    }

    void HandleNavigation()
    {
        Vector2 input = PlayerInputManager.Instance.MoveInput;
        bool up = Input.GetKeyDown(KeyCode.UpArrow);
        bool down = Input.GetKeyDown(KeyCode.DownArrow);
        bool left = Input.GetKeyDown(KeyCode.LeftArrow);
        bool right = Input.GetKeyDown(KeyCode.RightArrow);

        if (navCooldown <= 0f)
        {
            if (input.y > 0.5f) up = true;
            else if (input.y < -0.5f) down = true;
            if (input.x < -0.5f) left = true;
            else if (input.x > 0.5f) right = true;

            if (up || down || left || right)
                navCooldown = cooldownDuration;
        }

        if (up)
        {
            currentSelection = (currentSelection - 1 + optionTexts.Count) % optionTexts.Count;
            if (uiAudio != null) uiAudio.PlayUp();
        }
        else if (down)
        {
            currentSelection = (currentSelection + 1) % optionTexts.Count;
            if (uiAudio != null) uiAudio.PlayDown();
        }

        if (left)
        {
            HandleHorizontal(true);
            if (uiAudio != null) uiAudio.PlayLeft();
        }
        else if (right)
        {
            HandleHorizontal(false);
            if (uiAudio != null) uiAudio.PlayRight();
        }

        if (Input.GetButtonDown("Cancel"))
        {
            if (uiAudio != null) uiAudio.PlayB();
            Close();
        }
    }

    void HandleHorizontal(bool goLeft)
    {
        if (OptionsManager.Instance == null) return;

        TextMeshProUGUI line = optionTexts[currentSelection];
        if (line == gaugeText)
        {
            OptionsManager.Instance.SetGaugeVisible(!OptionsManager.Instance.gaugeVisible);
        }
        else if (line == languageText)
        {
            int langCount = System.Enum.GetValues(typeof(Language)).Length;
            int lang = (int)Loc.Current;
            Loc.SetLanguage((Language)(goLeft ? (lang - 1 + langCount) % langCount : (lang + 1) % langCount));
        }
        else if (line == audioText)
        {
            OptionsManager.Instance.SetVolumeStep(OptionsManager.Instance.volumeStep + (goLeft ? -1 : 1));
        }
        else if (line == resolutionText)
        {
            // Bute aux deux bouts (pas de saut de la plus petite a la plus grande)
            OptionsManager.Instance.SetResolutionIndex(OptionsManager.Instance.resolutionIndex + (goLeft ? -1 : 1));
        }
    }

    void UpdateTexts()
    {
        if (OptionsManager.Instance == null) return;

        bool gaugeOn = OptionsManager.Instance.gaugeVisible;
        gaugeText.text = Loc.Get("options.timer", Loc.Get(gaugeOn ? "options.on" : "options.off"));

        audioText.text = Loc.Get("options.volume", OptionsManager.Instance.volumeStep * 100 / OptionsManager.VolumeSteps);

        if (languageText != null)
            languageText.text = Loc.Get("options.language", Loc.Get("options.lang." + Loc.Current.ToString().ToLowerInvariant()));

        if (resolutionText != null)
        {
            Vector2Int res = OptionsManager.Instance.resolution;
            resolutionText.text = Loc.Get("options.resolution", res.x + " x " + res.y);
        }
    }

    void UpdateVisuals()
    {
        for (int i = 0; i < optionTexts.Count; i++)
        {
            if (optionTexts[i] == null) continue;
            Color target = i == currentSelection ? selectedColor : normalColor;
            optionTexts[i].color = Color.Lerp(optionTexts[i].color, target, Time.unscaledDeltaTime * transitionSpeed);
            Vector3 targetScale = i == currentSelection ? Vector3.one * selectedScale : Vector3.one;
            optionTexts[i].transform.localScale = Vector3.Lerp(optionTexts[i].transform.localScale, targetScale, Time.unscaledDeltaTime * transitionSpeed);
        }
    }

    public void Open()
    {
        isOpen = true;
        currentSelection = 0;
        if (optionsPanel != null)
            optionsPanel.SetActive(true);
    }

    public void Close()
    {
        isOpen = false;
        if (optionsPanel != null)
            optionsPanel.SetActive(false);
    }

    public bool IsOpen() => isOpen;
}