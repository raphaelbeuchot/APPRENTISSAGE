using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Coin Race : compteur de pieces d'un joueur, chiffre a gauche + bande de pips a droite (un pip par piece).
// A poser sur un RectTransform vide de la moitie d'ecran du joueur : ce point est le CENTRE du bloc.
// Tout le contenu (chiffre et pips) est fabrique par code, une seule fois, quand les barres de jeu
// apparaissent (MultiLevelStart -> Show) : la largeur est calculee pour le nombre max de pieces de la
// manche (duree / intervalle du spawner), le bloc est centre, puis plus rien ne bouge pendant la partie.
// Le chiffre a une case reservee a la largeur du plus grand nombre, calee contre la bande : passer de 9
// a 10 s'etend vers la gauche sans pousser la bande.
// Pas de PlayerCoinWallet du bon cote (niveaux Race) : rien n'est construit, le compteur reste invisible.
// Apercu en editeur (objets DontSave, jamais enregistres) : meme principe que PlayerHealthUI.
public class CoinCounterUI : MonoBehaviour
{
    [Tooltip("Joueur suivi (PlayerScreenSide du joueur).")]
    [SerializeField] private PlayerScreenSide.Side side = PlayerScreenSide.Side.Left;

    [Header("Chiffre")]
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private float fontSize = 36f;
    [SerializeField] private Color numberColor = Color.white;
    [Tooltip("Ecart entre le chiffre et le premier pip.")]
    [SerializeField] private float gap = 12f;

    [Header("Pips")]
    [SerializeField] private Sprite pipSprite;
    [SerializeField] private float pipDiameter = 25f;
    [SerializeField] private float outlineExtra = 4f;
    [Tooltip("Pas entre deux pips, en fraction du diametre (0.5 = se chevauchent a moitie).")]
    [SerializeField] private float overlapRatio = 0.5f;
    [SerializeField] private Color pipColor = new Color(1f, 0.85f, 0.1f);
    [SerializeField] private Color outlineColor = Color.black;

    [Header("Ramassage")]
    [Tooltip("Pulse du chiffre a chaque gain. 0 = pas de pulse.")]
    [SerializeField] private float pulseDuration = 0.25f;
    [SerializeField] private float pulseScale = 1.3f;

    [Header("Repli")]
    [Tooltip("Utilise si le MultiCoinRaceManager ou le CoinSpawner manque dans la scene.")]
    [SerializeField] private int fallbackMaxCoins = 20;

    [Header("Apercu editeur")]
    [SerializeField] private bool showPreview = true;
    [SerializeField] private int previewMaxCoins = 13;
    [SerializeField] private int previewCoins = 7;

    private PlayerCoinWallet wallet;
    private TextMeshProUGUI numberText;
    private readonly List<GameObject> outlines = new List<GameObject>();
    private readonly List<GameObject> pips = new List<GameObject>();
    private int displayedCount = -1;
    private Coroutine pulseRoutine;

    private void Awake()
    {
        // Apercu reste d'une session editeur : jamais en jeu
        ClearGenerated();
    }

    // Appele par MultiLevelStart quand les barres de jeu apparaissent (tous les Start sont passes :
    // la duree du menu est deja appliquee au MultiCoinRaceManager).
    public void Show()
    {
        foreach (PlayerCoinWallet w in FindObjectsByType<PlayerCoinWallet>(FindObjectsSortMode.None))
        {
            PlayerScreenSide s = w.GetComponent<PlayerScreenSide>();
            if (s != null && s.side == side) { wallet = w; break; }
        }

        if (wallet == null)
        {
            Debug.Log("[CoinCounterUI] " + name + " : pas de PlayerCoinWallet cote " + side + ", compteur cache");
            return;
        }

        int max = ComputeMaxCoins();
        Debug.Log("[CoinCounterUI] " + name + " : joueur " + wallet.name + ", " + max + " pieces max");
        Build(max, false);
        displayedCount = -1;
        Refresh(wallet.Count, false);
    }

    // Le spawner pose une piece a son Start puis une toutes les SpawnInterval, jusqu'a la fin du chrono
    // qui demarre maintenant : pieces aux temps k * intervalle <= temps ecoule + duree.
    private int ComputeMaxCoins()
    {
        MultiCoinRaceManager manager = FindFirstObjectByType<MultiCoinRaceManager>();
        CoinSpawner spawner = FindFirstObjectByType<CoinSpawner>();
        if (manager == null || spawner == null || spawner.SpawnInterval <= 0f)
            return Mathf.Max(1, fallbackMaxCoins);

        float end = Time.timeSinceLevelLoad + manager.RoundDuration;
        return Mathf.FloorToInt(end / spawner.SpawnInterval) + 1;
    }

    private void Update()
    {
        if (wallet == null || numberText == null) return;
        if (wallet.Count != displayedCount)
            Refresh(wallet.Count, wallet.Count > displayedCount && displayedCount >= 0);
    }

    private void Refresh(int count, bool gained)
    {
        displayedCount = count;
        numberText.text = count.ToString();

        // Au-dela du max prevu, la bande reste pleine et seul le chiffre compte
        for (int i = 0; i < pips.Count; i++)
        {
            bool on = i < count;
            pips[i].SetActive(on);
            outlines[i].SetActive(on);
        }

        if (gained && pulseDuration > 0f)
        {
            if (pulseRoutine != null) StopCoroutine(pulseRoutine);
            pulseRoutine = StartCoroutine(PulseRoutine());
        }
    }

    private IEnumerator PulseRoutine()
    {
        Transform t = numberText.transform;
        float elapsed = 0f;
        while (elapsed < pulseDuration)
        {
            elapsed += Time.deltaTime;
            float k = Mathf.Clamp01(elapsed / pulseDuration);
            float scale = k < 0.5f
                ? Mathf.Lerp(1f, pulseScale, k * 2f)
                : Mathf.Lerp(pulseScale, 1f, (k - 0.5f) * 2f);
            t.localScale = Vector3.one * scale;
            yield return null;
        }
        t.localScale = Vector3.one;
        pulseRoutine = null;
    }

    // Construit chiffre + bande pour maxCoins, centre sur ce RectTransform. Ne touche jamais a la taille
    // ni a la position de l'objet lui-meme (pas d'override dans les scenes).
    private void Build(int maxCoins, bool preview)
    {
        ClearGenerated();
        outlines.Clear();
        pips.Clear();

        maxCoins = Mathf.Max(1, maxCoins);
        float step = pipDiameter * overlapRatio;
        float outlineDiameter = pipDiameter + outlineExtra;
        float barWidth = (maxCoins - 1) * step + outlineDiameter;

        // Chiffre : case a la largeur du plus grand nombre (8 = chiffre le plus large dans la plupart des polices)
        numberText = CreateChild("Number", preview).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) numberText.font = font;
        numberText.fontSize = fontSize;
        numberText.color = numberColor;
        numberText.alignment = TextAlignmentOptions.MidlineRight;
        numberText.textWrappingMode = TextWrappingModes.NoWrap;
        numberText.raycastTarget = false;
        Vector2 widest = numberText.GetPreferredValues(new string('8', maxCoins.ToString().Length));
        float numberWidth = widest.x;
        float height = Mathf.Max(outlineDiameter, widest.y);

        float totalWidth = numberWidth + gap + barWidth;
        float left = -totalWidth * 0.5f;

        RectTransform numberRT = numberText.rectTransform;
        // Pivot sur le bord colle a la bande : le pulse grossit vers la gauche, jamais sur les pips
        numberRT.pivot = new Vector2(1f, 0.5f);
        numberRT.sizeDelta = new Vector2(numberWidth, height);
        numberRT.anchoredPosition = new Vector2(left + numberWidth, 0f);

        // Contours tous derriere les pips (meme rendu fondu que la barre de vie)
        RectTransform outlinesRT = CreateChild("Outlines", preview);
        RectTransform pipsRT = CreateChild("Pips", preview);
        float barLeft = left + numberWidth + gap;

        for (int i = 0; i < maxCoins; i++)
        {
            float x = barLeft + outlineDiameter * 0.5f + i * step;
            outlines.Add(CreatePip(outlinesRT, "Outline_" + i, outlineColor, outlineDiameter, x, preview));
            pips.Add(CreatePip(pipsRT, "Pip_" + i, pipColor, pipDiameter, x, preview));
        }
    }

    private GameObject CreatePip(RectTransform parent, string pipName, Color color, float diameter, float x, bool preview)
    {
        RectTransform rt = CreateChild(pipName, preview, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = pipSprite;
        img.color = color;
        img.raycastTarget = false;
        rt.sizeDelta = new Vector2(diameter, diameter);
        rt.anchoredPosition = new Vector2(x, 0f);
        return rt.gameObject;
    }

    // Enfant ancre au centre de ce RectTransform (positions en px depuis le centre du bloc)
    private RectTransform CreateChild(string childName, bool preview, Transform parent = null)
    {
        GameObject go = new GameObject(childName, typeof(RectTransform));
        if (preview) go.hideFlags = HideFlags.DontSave;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent != null ? parent : transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        return rt;
    }

    // Tout le contenu est genere : on vide tous les enfants
    private void ClearGenerated()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }
        numberText = null;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (Application.isPlaying) return;
        UnityEditor.EditorApplication.delayCall -= RefreshPreview;
        UnityEditor.EditorApplication.delayCall += RefreshPreview;
    }

    private void OnDisable()
    {
        if (Application.isPlaying) return;
        UnityEditor.EditorApplication.delayCall -= RefreshPreview;
    }

    private void RefreshPreview()
    {
        if (this == null || Application.isPlaying) return;
        // Uniquement les enfants d'apercu : un vrai enfant enregistre ne serait jamais efface hors jeu
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if ((child.hideFlags & HideFlags.DontSaveInEditor) != 0)
                DestroyImmediate(child);
        }
        if (!isActiveAndEnabled || !showPreview) return;

        BuildPreviewOnly();
    }

    private void BuildPreviewOnly()
    {
        int max = Mathf.Max(1, previewMaxCoins);
        // Build vide tous les enfants : on ne l'appelle que s'il n'y a que de l'apercu
        if (transform.childCount > 0) return;
        Build(max, true);
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t != transform) t.gameObject.hideFlags = HideFlags.DontSave;

        int shown = Mathf.Clamp(previewCoins, 0, max);
        numberText.text = previewCoins.ToString();
        for (int i = 0; i < pips.Count; i++)
        {
            pips[i].SetActive(i < shown);
            outlines[i].SetActive(i < shown);
        }
    }
#endif
}
