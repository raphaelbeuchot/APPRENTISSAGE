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
    [Tooltip("Duree de chaque moitie du fondu au noir autour d'un changement de resolution (aller, puis retour)")]
    [SerializeField] private float resolutionFadeDuration = 0.15f;

    [Header("Visual Settings")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color selectedColor = Color.yellow;
    [SerializeField] private float selectedScale = 1.2f;
    [SerializeField] private float transitionSpeed = 10f;

    private List<TextMeshProUGUI> optionTexts = new List<TextMeshProUGUI>();
    private int currentSelection = 0;
    // Resolution affichee dans la ligne ; appliquee pendant un fondu au noir (ApplyPendingResolution),
    // -1 = rien en attente
    private int pendingResolutionIndex = -1;
    private bool isOpen = false;

    private float navCooldown = 0f;
    private float cooldownDuration = 0.2f;

    void Awake()
    {
        if (uiAudio == null) uiAudio = FindObjectOfType<UIAudioPlayer>();

        // Difficulte = choix de partie (SoloPanelUI, Nouvelle partie), figee dans la sauvegarde :
        // plus de ligne dans les Options, ni menu ni pause. Masquee : le Vertical Layout Group
        // du conteneur Lignes fait remonter les suivantes.
        // Chrono de la sentinelle : ligne retiree le 2026-12-05 (options communes solo / multi), toujours visible
        // (OptionsManager.Load). Pour la remettre : decommenter l Add, retirer le SetActive(false), decommenter UpdateTexts.
        // optionTexts.Add(gaugeText);
        if (gaugeText != null) gaugeText.gameObject.SetActive(false);
        optionTexts.Add(audioText);
        if (languageText != null) optionTexts.Add(languageText);
        if (resolutionText != null) optionTexts.Add(resolutionText);
        if (difficultyText != null) difficultyText.gameObject.SetActive(false);

        if (optionsPanel != null)
            optionsPanel.SetActive(false);
    }

    void Update()
    {
        // Avant le test isOpen : un choix fait juste avant de fermer est quand meme applique
        ApplyPendingResolution();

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
            // Le texte change tout de suite, la resolution au prochain fondu. Bute aux deux bouts.
            int count = OptionsManager.Instance.resolutions.Count;
            if (count > 0)
                pendingResolutionIndex = Mathf.Clamp(DisplayedResolutionIndex() + (goLeft ? -1 : 1), 0, count - 1);
        }
    }

    void UpdateTexts()
    {
        if (OptionsManager.Instance == null) return;

        // bool gaugeOn = OptionsManager.Instance.gaugeVisible;
        // gaugeText.text = Loc.Get("options.timer", Loc.Get(gaugeOn ? "options.on" : "options.off"));

        audioText.text = Loc.Get("options.volume", OptionsManager.Instance.volumeStep * 100 / OptionsManager.VolumeSteps);

        if (languageText != null)
            languageText.text = Loc.Get("options.language", Loc.Get("options.lang." + Loc.Current.ToString().ToLowerInvariant()));

        if (resolutionText != null)
        {
            int index = DisplayedResolutionIndex();
            Vector2Int res = index >= 0 ? OptionsManager.Instance.resolutions[index] : OptionsManager.Instance.resolution;
            resolutionText.text = Loc.Get("options.resolution", res.x + " x " + res.y);
        }
    }

    int DisplayedResolutionIndex()
    {
        return pendingResolutionIndex >= 0 ? pendingResolutionIndex : OptionsManager.Instance.resolutionIndex;
    }

    // Toute l'image saute au changement de resolution (cadre TV compris) : on le fait dans un noir total.
    // Plusieurs appuis pendant un fondu : la derniere valeur est lue au moment du noir, un seul fondu.
    void ApplyPendingResolution()
    {
        if (pendingResolutionIndex < 0 || OptionsManager.Instance == null) return;
        if (pendingResolutionIndex == OptionsManager.Instance.resolutionIndex)
        {
            pendingResolutionIndex = -1;
            return;
        }

        if (SceneFader.Instance == null)
        {
            OptionsManager.Instance.SetResolutionIndex(pendingResolutionIndex);
            pendingResolutionIndex = -1;
            return;
        }

        if (SceneFader.Instance.IsFading) return;
        SceneFader.Instance.FadeAroundFullBlack(() =>
        {
            if (pendingResolutionIndex >= 0 && OptionsManager.Instance != null)
                OptionsManager.Instance.SetResolutionIndex(pendingResolutionIndex);
        }, resolutionFadeDuration);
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