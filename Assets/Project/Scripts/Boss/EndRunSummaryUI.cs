using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ecran bilan de fin de partie (apres l'ecran noir du boss), facon vieux generique :
///   Libelle ............................ valeur
/// Construit entierement par le code (aucun objet a poser dans la scene) : appele par BossEndRun.
/// Lignes : niveaux reussis du premier coup, en un cycle, taux de nettoyage (ennemis nettoyes / tous),
/// Sentinel Escape (% de tirs esquives), morts (vraies morts de toute la partie). Puis "Maintenir A pour quitter" (appui long, jauge de gauche a droite).
/// Chiffres : LevelProgressionManager (bilan de la partie en cours, 0 si le boss est lance hors MainMenu).
/// Textes : Sheet VF (cles endrun.*, input.enter). Style : police et couleurs du menu pause.
/// Place dans le CanvasBave du prefab UI (tele qui bave, cadre TV par-dessus) avec son propre fond noir ;
/// BossEndRun efface alors son image noire de fin. Sans CanvasBave : Canvas Overlay au-dessus du noir.
/// </summary>
public class EndRunSummaryUI : MonoBehaviour
{
    // Couleurs du menu pause (PauseMenuUI du prefab UI : orange = normal, blanc = selection)
    private static readonly Color LabelColor = new Color(1f, 0.657f, 0.0094f, 1f);
    private static readonly Color ValueColor = Color.white;

    private const float LineWidth = 1000f;
    private const float LineHeight = 64f;
    private const float FontSize = 44f;
    private const float SpaceBeforeQuit = 70f;

    private TMP_FontAsset font;
    private Color quitBaseColor;
    private Color quitFillColor;
    private TextMeshProUGUI quitBase;
    private RectMask2D quitMask;

    /// <summary>Vrai : le bilan est dans le CanvasBave (sous le cadre TV, avec son propre fond noir) ;
    /// l'image noire de fin peut alors etre effacee pour laisser voir le cadre.</summary>
    public bool InCameraCanvas { get; private set; }

    /// <summary>Affiche le bilan : dans le CanvasBave de la scene (prefab UI) s'il existe, sinon sur un
    /// Canvas Overlay d'ordre Fallback Sorting Order (au-dessus du noir de fin, cadre TV cache).</summary>
    public static EndRunSummaryUI Show(int fallbackSortingOrder, Color quitBaseColor, Color quitFillColor)
    {
        CameraCanvasBinder bave = FindObjectOfType<CameraCanvasBinder>();
        GameObject go = new GameObject("EndRunSummary", typeof(RectTransform));
        EndRunSummaryUI ui = go.AddComponent<EndRunSummaryUI>();
        ui.quitBaseColor = quitBaseColor;
        ui.quitFillColor = quitFillColor;

        if (bave != null)
        {
            // Plein ecran dans le CanvasBave, dessine par-dessus ses autres elements
            go.layer = bave.gameObject.layer;
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(bave.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.SetAsLastSibling();
            ui.InCameraCanvas = true;
        }
        else
        {
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = fallbackSortingOrder;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Debug.LogWarning("[EndRunSummary] Pas de CanvasBave (CameraCanvasBinder) dans la scene : bilan en Overlay, sans cadre TV.");
        }

        ui.Build();
        return ui;
    }

    private void Build()
    {
        font = FindGameFont();

        // Fond noir plein ecran (remplace l'image noire de fin, qui passerait devant le CanvasBave)
        RectTransform background = NewRect("Background", transform);
        background.anchorMin = Vector2.zero;
        background.anchorMax = Vector2.one;
        background.offsetMin = background.offsetMax = Vector2.zero;
        Image black = background.gameObject.AddComponent<Image>();
        black.color = Color.black;
        black.raycastTarget = false;

        // Colonne centree a l'ecran (dans le trou du cadre TV, 1170 x 894 en 1920 x 1080)
        RectTransform column = NewRect("Lines", transform);
        column.anchorMin = column.anchorMax = new Vector2(0.5f, 0.5f);
        column.pivot = new Vector2(0.5f, 0.5f);
        column.sizeDelta = new Vector2(LineWidth, 0f);
        VerticalLayoutGroup v = column.gameObject.AddComponent<VerticalLayoutGroup>();
        v.childAlignment = TextAnchor.MiddleCenter;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        ContentSizeFitter fitter = column.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        LevelProgressionManager run = LevelProgressionManager.Existing;
        int levelsDone = run != null ? run.RunLevelsDone : 0;
        int firstTry = run != null ? run.RunFirstTry : 0;
        // Sentinel Escape : tirs esquives / (esquives + tirs recus), tous les essais ; aucun tir -> "-"
        int escapes = run != null ? run.RunEscapes : 0;
        int shots = escapes + (run != null ? run.RunSentinelHits : 0);
        string escapeRate = shots > 0 ? Mathf.RoundToInt(100f * escapes / shots) + " %" : "-";
        int singleCycle = run != null ? run.RunSingleCycle : 0;
        // Sur les niveaux coches "un cycle possible" dans le catalogue (plus ceux finis en un cycle quand meme)
        int singleCyclePossible = run != null ? run.RunSingleCyclePossible : 0;
        int enemies = run != null ? run.RunEnemies : 0;
        int cleaned = run != null ? run.RunEnemiesCleaned : 0;
        int deaths = run != null ? run.RunDeaths : 0;

        AddLine(column, Loc.Get("endrun.firsttry"), firstTry + "/" + levelsDone);
        AddLine(column, Loc.Get("endrun.singlecycle"), singleCycle + "/" + singleCyclePossible);
        // Taux de nettoyage : ennemis nettoyes / tous les ennemis (nettoyes + tues + vivants) ; aucun ennemi -> "-"
        string cleanRate = enemies > 0 ? Mathf.RoundToInt(100f * cleaned / enemies) + " %" : "-";
        AddLine(column, Loc.Get("endrun.clean"), cleanRate);
        AddLine(column, Loc.Get("endrun.escapes"), escapeRate);
        AddLine(column, Loc.Get("endrun.deaths"), deaths.ToString());
        // Secrets valides a la porte pendant cette partie (remis a zero a New Game) / total du jeu (Analyser les scenes).
        // Aucun secret pose dans le jeu -> pas de ligne (pas de "0/0")
        int secretsTotal = run != null ? run.TotalSecrets : 0;
        if (secretsTotal > 0)
            AddLine(column, Loc.Get("endrun.secrets"), CollectibleManager.GetOrCreate().GetPermanentCount() + "/" + secretsTotal);

        // Espace puis "Maintenir A pour quitter" : texte de base, qui se remplit de la couleur de remplissage
        // de gauche a droite pendant l'appui long (SetHoldProgress)
        RectTransform space = NewRect("Space", column);
        space.gameObject.AddComponent<LayoutElement>().preferredHeight = SpaceBeforeQuit;

        RectTransform quit = NewRect("HoldToQuit", column);
        quit.gameObject.AddComponent<LayoutElement>().preferredHeight = LineHeight;
        string key = InputPrompts.Current == InputPrompts.Device.Gamepad ? "A" : Loc.Get("input.enter");
        string quitText = string.Format(Loc.Get("endrun.holdquit"), key);
        quitBase = NewText("Base", quit, quitText, quitBaseColor, TextAlignmentOptions.Center);
        Stretch(quitBase.rectTransform);

        quitMask = NewRect("Fill", quit).gameObject.AddComponent<RectMask2D>();
        Stretch(quitMask.rectTransform);
        TextMeshProUGUI fill = NewText("Text", quitMask.transform, quitText, quitFillColor, TextAlignmentOptions.Center);
        Stretch(fill.rectTransform);
        SetHoldProgress(0f);

        Debug.Log("[EndRunSummary] Bilan : premier coup " + firstTry + "/" + levelsDone + " | un cycle " + singleCycle + "/" + singleCyclePossible + " | nettoyes " + cleaned + "/" + enemies
            + " | escape " + escapeRate + " | morts " + deaths);
    }

    /// <summary>Jauge de "Maintenir A pour quitter" : 0 = tout en couleur de base, 1 = tout rempli.
    /// Le remplissage suit la largeur reelle du texte (pas celle de la ligne).</summary>
    public void SetHoldProgress(float progress)
    {
        if (quitBase == null || quitMask == null) return;
        progress = Mathf.Clamp01(progress);
        // A 0, le texte de remplissage est coupe (la mise en page n'est pas encore calculee a la construction)
        quitMask.gameObject.SetActive(progress > 0f);
        if (progress <= 0f) return;

        quitBase.ForceMeshUpdate();
        Bounds b = quitBase.textBounds; // repere local du texte, centre sur son pivot
        Rect r = quitBase.rectTransform.rect;
        float fillX = Mathf.Lerp(b.min.x, b.max.x, progress);
        quitMask.padding = new Vector4(0f, 0f, Mathf.Max(0f, r.xMax - fillX), 0f);
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // Libelle a gauche, points qui s'etirent, valeur a droite
    private void AddLine(RectTransform parent, string label, string value)
    {
        RectTransform line = NewRect("Line", parent);
        line.gameObject.AddComponent<LayoutElement>().preferredHeight = LineHeight;
        HorizontalLayoutGroup h = line.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleLeft;
        h.spacing = 16f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;

        NewText("Label", line, label, LabelColor, TextAlignmentOptions.BaselineLeft);

        // Points : prennent toute la place restante, coupes au bord (pas de largeur propre)
        TextMeshProUGUI dots = NewText("Dots", line, new string('.', 300), LabelColor, TextAlignmentOptions.BaselineLeft);
        dots.overflowMode = TextOverflowModes.Truncate;
        LayoutElement dotsLayout = dots.gameObject.AddComponent<LayoutElement>();
        dotsLayout.minWidth = 0f;
        dotsLayout.preferredWidth = 0f;
        dotsLayout.flexibleWidth = 1f;

        NewText("Value", line, value, ValueColor, TextAlignmentOptions.BaselineRight);
    }

    private TextMeshProUGUI NewText(string name, Transform parent, string text, Color color, TextAlignmentOptions alignment)
    {
        RectTransform rt = NewRect(name, parent);
        TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.fontSize = FontSize;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        tmp.text = text;
        return tmp;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    // Police des menus (KeeponTruckin), prise sur un texte deja present dans la scene ; sinon police TMP par defaut
    private static TMP_FontAsset FindGameFont()
    {
        foreach (TMP_Text t in FindObjectsOfType<TMP_Text>(true))
            if (t.font != null && t.font.name.Contains("KeeponTruckin")) return t.font;
        return TMP_Settings.defaultFontAsset;
    }
}
