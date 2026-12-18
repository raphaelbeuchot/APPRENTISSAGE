using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using System.Collections.Generic;

// Ecran de lancement multi (apres "Multi" depuis le menu principal) : choix du mode (Race/Coin
// Race), puis des parametres propres a ce mode (nombre de manches ou duree du chrono), puis du
// niveau. Meme pattern de navigation que MainMenuUI/LevelSelectUI (PlayerInputManager.MoveInput,
// Input.GetButtonDown("Submit")/"Cancel"). Une seule scene, etapes internes (pas de rechargement
// de scene entre elles) : le retour entre etapes est instantane.
public class MultiStartUI : MonoBehaviour
{
    private enum Step { Mode, Count, Level, Duration, CoinLevel, Difficulty }
    private enum GameMode { Race, CoinRace }

    [System.Serializable]
    private class ModeEntry
    {
        public TextMeshProUGUI label;
        public GameMode mode;
    }

    [Header("Etape 0 : mode (navigation verticale)")]
    [SerializeField] private GameObject modeRoot;
    [SerializeField] private List<ModeEntry> modeEntries;

    [Header("Etape 1 (Race) : manches a gagner (une ligne, gauche/droite = valeur, memes choix que la Coin Race)")]
    [Tooltip("Parent de la ligne, actif uniquement pendant cette etape.")]
    [SerializeField] private GameObject countRoot;
    [Tooltip("Anciens textes (First to 5 / 10 / Custom) : caches, le premier sert de modele (police, taille) a la ligne construite par le script.")]
    [SerializeField] private List<TextMeshProUGUI> countEntries;

    // Scene par reference, comme le LevelCatalog : SceneAsset n'existe que dans l'editeur, le jeu
    // lit scenePath (rempli par OnValidate). sceneName : ancien champ texte, garde pour reprendre
    // les lignes existantes, puis tenu a jour depuis la reference.
    [System.Serializable]
    private class LevelEntry
    {
        public TextMeshProUGUI label;
#if UNITY_EDITOR
        [Tooltip("Glisser la scene depuis le Project")]
        public UnityEditor.SceneAsset scene;
#endif
        [Tooltip("Rempli automatiquement depuis la scene (utilise en jeu)")]
        public string scenePath;
        [HideInInspector] public string sceneName;
    }

    [Header("Etape 2 (Race) : niveau (navigation verticale)")]
    [SerializeField] private GameObject levelRoot;
    [SerializeField] private List<LevelEntry> levelEntries;

    [Header("Etape 1 (Coin Race) : duree d'une manche + nombre de manches (haut/bas = ligne, gauche/droite = valeur)")]
    [Tooltip("Parent des lignes, actif uniquement pendant cette etape.")]
    [SerializeField] private GameObject durationRoot;
    [Tooltip("Anciens textes (1 min / 3 min / ...) : caches, le premier sert de modele (police, taille) aux lignes construites par le script.")]
    [SerializeField] private List<TextMeshProUGUI> durationEntries;
    [Tooltip("Durees proposees, en minutes, dans l'ordre de defilement.")]
    [SerializeField] private int[] roundDurationOptions = { 1, 2, 3, 5 };
    [SerializeField] private int defaultRoundDurationIndex = 1;
    [Tooltip("Nombres de manches a gagner (premier a N, comme la Race), dans l'ordre de defilement.")]
    [SerializeField] private int[] roundCountOptions = { 2, 5, 10 };
    [SerializeField] private int defaultRoundCountIndex = 1;

    [Header("Lignes Libelle ..... valeur (Race et Coin Race), facon bilan de fin solo")]
    [Tooltip("Largeur d'une ligne, facon generique TV : libelles cales a gauche, valeurs calees a droite, points entre les deux.")]
    [SerializeField] private float rowWidth = 450f;
    [SerializeField] private float rowHeight = 64f;
    [SerializeField] private Color rowColor = Color.yellow;
    [SerializeField] private Color rowSelectedColor = Color.white;
    [Header("Etape 2 (Coin Race) : niveau (navigation verticale)")]
    [SerializeField] private GameObject coinLevelRoot;
    [SerializeField] private List<LevelEntry> coinLevelEntries;

    [Header("Avant le niveau (les deux modes) : difficulte (navigation horizontale)")]
    [Tooltip("Parent des 3 lignes, actif uniquement pendant cette etape. Vide = etape sautee, difficulte du solo.")]
    [SerializeField] private GameObject difficultyRoot;
    [Tooltip("3 lignes dans l'ordre Easy / Normal / Hard (meme ordre que OptionsManager.Difficulty). Textes ecrits par le script.")]
    [SerializeField] private List<TextMeshProUGUI> difficultyEntries;
    [Tooltip("Optionnel : legende de la difficulte en surbrillance (cles difficulty.easy/normal/hard.desc). " +
             "Hors du difficultyRoot (son Layout Group la rangerait dans la ligne) ; visible seulement pendant cette etape.")]
    [SerializeField] private TextMeshProUGUI difficultyLegend;
    private static readonly string[] legendKeys = { "difficulty.easy.desc", "difficulty.normal.desc", "difficulty.hard.desc" };
    private int legendShown = -1;

    [Header("Audio (optionnel, meme pattern que LevelSelectUI)")]
    [SerializeField] private UIAudioPlayer uiAudio;

    [Header("Visuel")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color selectedColor = Color.yellow;
    [SerializeField] private float selectedScale = 1.2f;
    [SerializeField] private float transitionSpeed = 10f;

    private Step currentStep = Step.Mode;
    private GameMode chosenMode = GameMode.Race;
    private int modeSelection = 0;
    private int raceCountIndex;
    private int chosenTarget = 5;
    private int levelSelection = 0;
    private int durationSelection = 0; // ligne : 0 = duree, 1 = nombre de manches
    private int roundDurationIndex;
    private int roundCountIndex;
    private int chosenDurationSeconds = 120;
    private int chosenCoinTarget = 5;
    private int coinLevelSelection = 0;
    // Index = valeur de OptionsManager.Difficulty ; pas retenu d'un match a l'autre, premier choix (gauche) a chaque fois
    private int difficultySelection = (int)OptionsManager.Difficulty.Banco;
    private bool difficultyChosen = false;

    private float navigationCooldown = 0f;
    private const float cooldownDuration = 0.2f;
    private Vector3 normalScale = Vector3.one;

    // Ligne construite par le script : libelle a gauche, points qui s'etirent, valeur a droite.
    // Le libelle ne bouge jamais : seuls les points absorbent la largeur de la valeur.
    private class Row
    {
        public TextMeshProUGUI label;
        public TextMeshProUGUI dots;
        public TextMeshProUGUI value;
    }

    private readonly List<Row> durationRows = new List<Row>(); // 0 = duree, 1 = manches a gagner
    private readonly List<Row> countRows = new List<Row>();    // 0 = manches a gagner (Race)

    void Awake()
    {
        if (uiAudio == null) uiAudio = FindObjectOfType<UIAudioPlayer>();
        roundDurationIndex = Mathf.Clamp(defaultRoundDurationIndex, 0, roundDurationOptions.Length - 1);
        roundCountIndex = Mathf.Clamp(defaultRoundCountIndex, 0, roundCountOptions.Length - 1);
        raceCountIndex = roundCountIndex;

        BuildRows(durationRoot, durationEntries, 2, durationRows);
        BuildRows(countRoot, countEntries, 1, countRows);
    }

    private void BuildRows(GameObject root, List<TextMeshProUGUI> oldEntries, int count, List<Row> rows)
    {
        if (root == null) return;

        TextMeshProUGUI model = null;
        if (oldEntries != null)
        {
            foreach (TextMeshProUGUI t in oldEntries)
            {
                if (t == null) continue;
                if (model == null) model = t;
                t.gameObject.SetActive(false);
            }
        }

        for (int i = 0; i < count; i++)
        {
            RectTransform line = NewRect("Row" + i, root.transform, root.layer);
            line.sizeDelta = new Vector2(rowWidth, rowHeight);
            UnityEngine.UI.LayoutElement le = line.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.minWidth = rowWidth;
            le.preferredWidth = rowWidth;
            le.preferredHeight = rowHeight;

            UnityEngine.UI.HorizontalLayoutGroup h = line.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleLeft;
            h.spacing = 16f;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;

            Row row = new Row();
            row.label = NewRowText("Label", line, model, TextAlignmentOptions.BaselineLeft);
            row.dots = NewRowText("Dots", line, model, TextAlignmentOptions.BaselineLeft);
            row.dots.text = new string('.', 300);
            row.dots.overflowMode = TextOverflowModes.Truncate;
            UnityEngine.UI.LayoutElement dotsLayout = row.dots.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            dotsLayout.minWidth = 0f;
            dotsLayout.preferredWidth = 0f;
            dotsLayout.flexibleWidth = 1f;
            // Valeurs calees a droite sur une meme verticale ; les points absorbent leur longueur
            row.value = NewRowText("Value", line, model, TextAlignmentOptions.BaselineRight);
            rows.Add(row);
        }
    }

    private static RectTransform NewRect(string name, Transform parent, int layer)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = layer;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private TextMeshProUGUI NewRowText(string name, Transform parent, TextMeshProUGUI model, TextAlignmentOptions alignment)
    {
        RectTransform rt = NewRect(name, parent, parent.gameObject.layer);
        TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (model != null)
        {
            tmp.font = model.font;
            tmp.fontSize = model.fontSize;
        }
        tmp.color = rowColor;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        return tmp;
    }

    void Start()
    {
        Time.timeScale = 1f;
        UpdateVisuals();
    }

    void Update()
    {
        HandleNavigation();
        UpdateVisuals();
    }

    void HandleNavigation()
    {
        if (navigationCooldown > 0f)
        {
            navigationCooldown -= Time.unscaledDeltaTime;
            return;
        }

        switch (currentStep)
        {
            case Step.Mode: HandleModeNavigation(); break;
            case Step.Count: HandleCountNavigation(); break;
            case Step.Level: HandleLevelNavigation(); break;
            case Step.Duration: HandleDurationNavigation(); break;
            case Step.CoinLevel: HandleCoinLevelNavigation(); break;
            case Step.Difficulty: HandleDifficultyNavigation(); break;
        }
    }

    private bool HasDifficultyStep => difficultyRoot != null && difficultyEntries != null && difficultyEntries.Count == 3;

    // Apres manches (Race) ou duree (Coin Race) : choix de difficulte, puis niveau.
    // Lignes non branchees : etape sautee (avertissement), le match garde la difficulte du solo.
    private void EnterDifficultyStep()
    {
        difficultyChosen = false;
        if (!HasDifficultyStep)
        {
            Debug.LogWarning("[MultiStartUI] Lignes Easy / Normal / Hard non branchees : pas de choix de difficulte.");
            currentStep = chosenMode == GameMode.Race ? Step.Level : Step.CoinLevel;
            return;
        }
        difficultySelection = (int)OptionsManager.Difficulty.Banco;
        currentStep = Step.Difficulty;
    }

    // Retour depuis l'ecran de niveau : vers la difficulte, ou vers l'etape d'avant si elle est sautee
    private void BackFromLevelStep()
    {
        if (HasDifficultyStep) currentStep = Step.Difficulty;
        else currentStep = chosenMode == GameMode.Race ? Step.Count : Step.Duration;
    }

    private void HandleDifficultyNavigation()
    {
        Vector2 input = PlayerInputManager.Instance.MoveInput;
        int count = difficultyEntries.Count;

        if (input.x < -0.5f)
        {
            difficultySelection = (difficultySelection - 1 + count) % count;
            navigationCooldown = cooldownDuration;
            if (uiAudio != null) uiAudio.PlayLeft();
        }
        else if (input.x > 0.5f)
        {
            difficultySelection = (difficultySelection + 1) % count;
            navigationCooldown = cooldownDuration;
            if (uiAudio != null) uiAudio.PlayRight();
        }

        if (AnyFaceButtonPressed())
        {
            if (uiAudio != null) uiAudio.PlayA();
            navigationCooldown = cooldownDuration;
            difficultyChosen = true;
            currentStep = chosenMode == GameMode.Race ? Step.Level : Step.CoinLevel;
        }

        if (Input.GetButtonDown("Cancel"))
        {
            if (uiAudio != null) uiAudio.PlayB();
            difficultyChosen = false;
            currentStep = chosenMode == GameMode.Race ? Step.Count : Step.Duration;
            navigationCooldown = cooldownDuration;
        }
    }

    private void HandleModeNavigation()
    {
        if (modeEntries == null || modeEntries.Count == 0) return;

        Vector2 input = PlayerInputManager.Instance.MoveInput;

        if (input.y > 0.5f)
        {
            modeSelection = (modeSelection - 1 + modeEntries.Count) % modeEntries.Count;
            navigationCooldown = cooldownDuration;
            if (uiAudio != null) uiAudio.PlayUp();
        }
        else if (input.y < -0.5f)
        {
            modeSelection = (modeSelection + 1) % modeEntries.Count;
            navigationCooldown = cooldownDuration;
            if (uiAudio != null) uiAudio.PlayDown();
        }

        if (AnyFaceButtonPressed())
        {
            if (uiAudio != null) uiAudio.PlayA();
            navigationCooldown = cooldownDuration;

            chosenMode = modeEntries[modeSelection].mode;
            currentStep = chosenMode == GameMode.Race ? Step.Count : Step.Duration;
        }

        if (Input.GetButtonDown("Cancel"))
        {
            if (uiAudio != null) uiAudio.PlayB();
            SceneManager.LoadScene("MainMenu");
        }
    }

    private void HandleCountNavigation()
    {
        Vector2 input = PlayerInputManager.Instance.MoveInput;

        // Une seule ligne : gauche/droite = valeur, bornee (pas de rebouclage)
        if (input.x < -0.5f || input.x > 0.5f)
        {
            int delta = input.x > 0f ? 1 : -1;
            raceCountIndex = Mathf.Clamp(raceCountIndex + delta, 0, roundCountOptions.Length - 1);
            navigationCooldown = cooldownDuration;
            if (uiAudio != null) { if (delta > 0) uiAudio.PlayRight(); else uiAudio.PlayLeft(); }
        }

        if (AnyFaceButtonPressed())
        {
            if (uiAudio != null) uiAudio.PlayA();
            navigationCooldown = cooldownDuration;
            chosenTarget = roundCountOptions[raceCountIndex];
            EnterDifficultyStep();
        }

        if (Input.GetButtonDown("Cancel"))
        {
            if (uiAudio != null) uiAudio.PlayB();
            currentStep = Step.Mode;
            navigationCooldown = cooldownDuration;
        }
    }

    private void HandleLevelNavigation()
    {
        if (levelEntries == null || levelEntries.Count == 0) return;

        Vector2 input = PlayerInputManager.Instance.MoveInput;

        if (input.y > 0.5f)
        {
            levelSelection = (levelSelection - 1 + levelEntries.Count) % levelEntries.Count;
            navigationCooldown = cooldownDuration;
            if (uiAudio != null) uiAudio.PlayUp();
        }
        else if (input.y < -0.5f)
        {
            levelSelection = (levelSelection + 1) % levelEntries.Count;
            navigationCooldown = cooldownDuration;
            if (uiAudio != null) uiAudio.PlayDown();
        }

        if (AnyFaceButtonPressed())
        {
            if (uiAudio != null) uiAudio.PlayLevelSelectedAndSurvive();
            LaunchLevel(levelEntries[levelSelection]);
        }

        if (Input.GetButtonDown("Cancel"))
        {
            if (uiAudio != null) uiAudio.PlayB();
            BackFromLevelStep();
            navigationCooldown = cooldownDuration;
        }
    }

    private void HandleDurationNavigation()
    {
        Vector2 input = PlayerInputManager.Instance.MoveInput;

        // Haut/bas : ligne (duree / nombre de manches)
        if (input.y > 0.5f || input.y < -0.5f)
        {
            durationSelection = 1 - durationSelection;
            navigationCooldown = cooldownDuration;
            if (uiAudio != null) { if (input.y > 0f) uiAudio.PlayUp(); else uiAudio.PlayDown(); }
        }
        // Gauche/droite : valeur de la ligne, bornee (pas de rebouclage)
        else if (input.x < -0.5f || input.x > 0.5f)
        {
            int delta = input.x > 0f ? 1 : -1;
            if (durationSelection == 0)
                roundDurationIndex = Mathf.Clamp(roundDurationIndex + delta, 0, roundDurationOptions.Length - 1);
            else
                roundCountIndex = Mathf.Clamp(roundCountIndex + delta, 0, roundCountOptions.Length - 1);
            navigationCooldown = cooldownDuration;
            if (uiAudio != null) { if (delta > 0) uiAudio.PlayRight(); else uiAudio.PlayLeft(); }
        }

        if (AnyFaceButtonPressed())
        {
            if (uiAudio != null) uiAudio.PlayA();
            navigationCooldown = cooldownDuration;
            chosenDurationSeconds = roundDurationOptions[roundDurationIndex] * 60;
            chosenCoinTarget = roundCountOptions[roundCountIndex];
            EnterDifficultyStep();
        }

        if (Input.GetButtonDown("Cancel"))
        {
            if (uiAudio != null) uiAudio.PlayB();
            currentStep = Step.Mode;
            navigationCooldown = cooldownDuration;
        }
    }

    private void HandleCoinLevelNavigation()
    {
        if (coinLevelEntries == null || coinLevelEntries.Count == 0) return;

        Vector2 input = PlayerInputManager.Instance.MoveInput;

        if (input.y > 0.5f)
        {
            coinLevelSelection = (coinLevelSelection - 1 + coinLevelEntries.Count) % coinLevelEntries.Count;
            navigationCooldown = cooldownDuration;
            if (uiAudio != null) uiAudio.PlayUp();
        }
        else if (input.y < -0.5f)
        {
            coinLevelSelection = (coinLevelSelection + 1) % coinLevelEntries.Count;
            navigationCooldown = cooldownDuration;
            if (uiAudio != null) uiAudio.PlayDown();
        }

        if (AnyFaceButtonPressed())
        {
            if (uiAudio != null) uiAudio.PlayLevelSelectedAndSurvive();
            LaunchCoinLevel(coinLevelEntries[coinLevelSelection]);
        }

        if (Input.GetButtonDown("Cancel"))
        {
            if (uiAudio != null) uiAudio.PlayB();
            BackFromLevelStep();
            navigationCooldown = cooldownDuration;
        }
    }

    // Passe par le LoadingScreen du solo (meme pattern que MainMenuUI/LevelSelectUI) : il ne
    // connait qu'un index de build, pas un nom de scene, donc on resout l'index a la volee
    // plutot que de toucher a ce fichier partage. Si la scene n'est pas dans les Build Settings
    // (oubli), repli sur un chargement direct sans ecran de chargement plutot qu'un crash.
    private void LaunchLevel(LevelEntry entry)
    {
        MultiMatchScore.ResetMatch();
        MultiMatchScore.TargetScoreOverride = chosenTarget;
        LoadLevelScene(entry);
    }

    private void LaunchCoinLevel(LevelEntry entry)
    {
        MultiCoinRaceManager.RoundDurationOverride = chosenDurationSeconds;
        MultiMatchScore.ResetMatch();
        MultiMatchScore.TargetScoreOverride = chosenCoinTarget;
        LoadLevelScene(entry);
    }

    private void LoadLevelScene(LevelEntry entry)
    {
        // Appele la frame de la validation : on sait encore quel appareil a appuye.
        MultiDeviceAssignment.AssignFromConfirm(MultiDeviceAssignment.DetectConfirmDevice());

        // Difficulte du match : en memoire seulement, la partie solo n'est pas touchee
        if (difficultyChosen)
        {
            if (OptionsManager.Instance != null)
                OptionsManager.Instance.SetMatchDifficulty((OptionsManager.Difficulty)difficultySelection);
            else
                Debug.LogWarning("[MultiStartUI] Pas d'OptionsManager (scene lancee sans passer par le MainMenu) : difficulte ignoree.");
        }

        if (string.IsNullOrEmpty(entry.scenePath))
        {
            Debug.LogError("[MultiStartUI] Ligne de niveau sans scene assignee.");
            return;
        }

        int buildIndex = SceneUtility.GetBuildIndexByScenePath(entry.scenePath);
        if (buildIndex >= 0)
        {
            LoadingScreenManager.TargetSceneIndex = buildIndex;
            SceneManager.LoadScene(1);
        }
        else
        {
            Debug.LogWarning($"[MultiStartUI] '{entry.scenePath}' absente des Build Settings, chargement direct sans loading screen.");
            SceneManager.LoadScene(entry.scenePath);
        }
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        SyncScenes(levelEntries);
        SyncScenes(coinLevelEntries);
    }

    // Reprise des anciennes lignes (nom tape a la main -> reference), puis chemin et nom depuis la reference
    private static void SyncScenes(List<LevelEntry> entries)
    {
        if (entries == null) return;
        foreach (LevelEntry entry in entries)
        {
            if (entry == null) continue;
            if (entry.scene == null && !string.IsNullOrEmpty(entry.sceneName))
                entry.scene = FindSceneByName(entry.sceneName);

            entry.scenePath = entry.scene != null ? UnityEditor.AssetDatabase.GetAssetPath(entry.scene) : "";
            if (entry.scene != null) entry.sceneName = entry.scene.name;
        }
    }

    private static UnityEditor.SceneAsset FindSceneByName(string sceneName)
    {
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Scene " + sceneName))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == sceneName)
                return UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(path);
        }
        return null;
    }
#endif

    void UpdateVisuals()
    {
        bool modeStep = currentStep == Step.Mode;
        bool countStep = currentStep == Step.Count;
        bool levelStep = currentStep == Step.Level;
        bool durationStep = currentStep == Step.Duration;
        bool coinLevelStep = currentStep == Step.CoinLevel;

        if (modeRoot != null) modeRoot.SetActive(modeStep);

        if (modeEntries != null)
        {
            for (int i = 0; i < modeEntries.Count; i++)
                SetTextVisual(modeEntries[i].label, modeStep && i == modeSelection);
        }

        if (countRoot != null) countRoot.SetActive(countStep);

        if (countRows.Count > 0)
            SetRow(countRows[0], Loc.Get("multi.roundcount"), roundCountOptions[raceCountIndex].ToString(), countStep);

        if (levelRoot != null) levelRoot.SetActive(levelStep);

        if (levelEntries != null)
        {
            for (int i = 0; i < levelEntries.Count; i++)
                SetTextVisual(levelEntries[i].label, levelStep && i == levelSelection);
        }

        if (durationRoot != null) durationRoot.SetActive(durationStep);

        if (durationRows.Count > 1)
        {
            SetRow(durationRows[0], Loc.Get("multi.roundlength"), Loc.Get("multi.minutes", roundDurationOptions[roundDurationIndex]), durationStep && durationSelection == 0);
            SetRow(durationRows[1], Loc.Get("multi.roundcount"), roundCountOptions[roundCountIndex].ToString(), durationStep && durationSelection == 1);
        }

        if (coinLevelRoot != null) coinLevelRoot.SetActive(coinLevelStep);

        if (coinLevelEntries != null)
        {
            for (int i = 0; i < coinLevelEntries.Count; i++)
                SetTextVisual(coinLevelEntries[i].label, coinLevelStep && i == coinLevelSelection);
        }

        bool difficultyStep = currentStep == Step.Difficulty;
        if (difficultyRoot != null) difficultyRoot.SetActive(difficultyStep);

        if (difficultyEntries != null)
        {
            string[] keys = { "options.easy", "options.normal", "options.hard" };
            for (int i = 0; i < difficultyEntries.Count && i < keys.Length; i++)
            {
                if (difficultyEntries[i] == null) continue;
                if (difficultyStep) difficultyEntries[i].text = Loc.Get(keys[i]);
                SetTextVisual(difficultyEntries[i], difficultyStep && i == difficultySelection);
            }
        }

        // Legende de la difficulte en surbrillance (meme cles que le solo)
        if (difficultyLegend != null)
        {
            difficultyLegend.gameObject.SetActive(difficultyStep);
            if (difficultyStep && difficultySelection != legendShown && difficultySelection < legendKeys.Length)
            {
                legendShown = difficultySelection;
                difficultyLegend.text = Loc.Get(legendKeys[difficultySelection]);
            }
            if (!difficultyStep) legendShown = -1;
        }
    }

    // Selection = couleur seule (pas d'agrandissement : le libelle ne doit pas bouger)
    private void SetRow(Row row, string label, string value, bool isSelected)
    {
        row.label.text = label;
        row.value.text = value;
        Color target = isSelected ? rowSelectedColor : rowColor;
        float t = Time.unscaledDeltaTime * transitionSpeed;
        row.label.color = Color.Lerp(row.label.color, target, t);
        row.dots.color = Color.Lerp(row.dots.color, target, t);
        row.value.color = Color.Lerp(row.value.color, target, t);
    }

    void SetTextVisual(TextMeshProUGUI txt, bool isSelected)
    {
        if (txt == null) return;
        txt.color = Color.Lerp(txt.color, isSelected ? selectedColor : normalColor, Time.unscaledDeltaTime * transitionSpeed);
        txt.transform.localScale = Vector3.Lerp(txt.transform.localScale, isSelected ? normalScale * selectedScale : normalScale, Time.unscaledDeltaTime * transitionSpeed);
    }

    bool AnyFaceButtonPressed()
    {
        return Input.GetButtonDown("Submit");
    }
}
