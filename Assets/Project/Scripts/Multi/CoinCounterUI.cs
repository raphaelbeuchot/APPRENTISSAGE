using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Coin Race : compteur de pieces d'un joueur, dans un fond a bords arrondis : chiffre a gauche + bande de pips.
// La bande montre la pool encore jouable pour ce joueur :
//   - pip plein (jaune) = une piece que j'ai ramassee ;
//   - trou (rouge-orange) = une piece au sol, ramassable maintenant (CoinPickup.AvailableCoins).
// Un spawn ajoute un trou ; si je ramasse, un trou devient plein ; si l'adversaire ramasse, un trou disparait ;
// si je meurs, mes pleins disparaissent. Le bloc entier (fond + chiffre + bande) se recentre a chaque
// changement : il bouge avec la pool, c'est voulu.
// A poser sur un RectTransform vide de la moitie d'ecran du joueur : ce point est le CENTRE du bloc.
// Contenu fabrique par code quand les barres de jeu apparaissent (MultiLevelStart -> Show).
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
    [Tooltip("Piece ramassee par ce joueur.")]
    [SerializeField] private Color pipColor = new Color(1f, 0.85f, 0.1f);
    [Tooltip("Trou : piece au sol, encore ramassable.")]
    [SerializeField] private Color holeColor = new Color(0.9f, 0.3f, 0.1f);
    [Tooltip("Coche : le trou est un vrai trou dans le fond (on voit le jeu a travers), Hole Color ignore. Decoche : pip de couleur Hole Color.")]
    [SerializeField] private bool cutHoles = false;
    [SerializeField] private Color outlineColor = Color.black;

    [Header("Fond")]
    [Tooltip("Rectangle a bords arrondis qui englobe le chiffre et la bande.")]
    [SerializeField] private bool showBackground = true;
    [SerializeField] private Color backgroundColor = Color.black;
    [Tooltip("Rayon des coins, en px.")]
    [SerializeField] private float cornerRadius = 12f;
    [Tooltip("Marge entre le bord du fond et le contenu, a gauche et a droite.")]
    [SerializeField] private float paddingX = 16f;
    [Tooltip("Marge entre le bord du fond et le contenu, en haut et en bas.")]
    [SerializeField] private float paddingY = 8f;

    [Header("Ramassage")]
    [Tooltip("Pulse du chiffre a chaque gain. 0 = pas de pulse.")]
    [SerializeField] private float pulseDuration = 0.25f;
    [SerializeField] private float pulseScale = 1.3f;

    [Header("Apercu editeur")]
    [SerializeField] private bool showPreview = true;
    [Tooltip("Pieces ramassees (pips pleins).")]
    [SerializeField] private int previewCoins = 7;
    [Tooltip("Pieces au sol (trous).")]
    [SerializeField] private int previewAvailable = 3;

    private PlayerCoinWallet wallet;
    private RectTransform backgroundRT;
    private TextMeshProUGUI numberText;
    private RectTransform outlinesRT;
    private RectTransform pipsRT;
    private RectTransform cuttersRT;
    private readonly List<Image> cutters = new List<Image>();
    private readonly List<Image> outlines = new List<Image>();
    private readonly List<Image> pips = new List<Image>();
    private bool builtForPreview;
    private int shownHeld = -1;
    private int shownAvailable = -1;
    private Coroutine pulseRoutine;

    private void Awake()
    {
        // Apercu reste d'une session editeur : jamais en jeu
        ClearGenerated();
    }

    // Appele par MultiLevelStart quand les barres de jeu apparaissent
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

        Build(false);
        Refresh(wallet.Count, Mathf.Max(0, CoinPickup.AvailableCoins));
    }

    private void Update()
    {
        if (wallet == null || numberText == null) return;

        int held = wallet.Count;
        int available = Mathf.Max(0, CoinPickup.AvailableCoins);
        if (held != shownHeld || available != shownAvailable)
            Refresh(held, available);
    }

    private void Refresh(int held, int available)
    {
        bool gained = shownHeld >= 0 && held > shownHeld;
        shownHeld = held;
        shownAvailable = available;

        Layout(held, available);

        if (gained && pulseDuration > 0f && Application.isPlaying)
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

    // Objets fixes : fond, chiffre, conteneurs des pips. Les pips eux-memes sont crees a la demande par Layout.
    private void Build(bool preview)
    {
        ClearGenerated();
        outlines.Clear();
        pips.Clear();
        cutters.Clear();
        builtForPreview = preview;
        shownHeld = -1;
        shownAvailable = -1;

        // Decoupeurs des trous avant le fond : ils marquent le stencil, le fond ne se dessine pas la ou ils sont
        cuttersRT = cutHoles && showBackground ? CreateChild("HoleCutters", transform) : null;

        // Fond en premier enfant : dessine derriere tout le reste
        backgroundRT = null;
        if (showBackground)
        {
            backgroundRT = CreateChild("Background", transform);
            Image bg = backgroundRT.gameObject.AddComponent<Image>();
            bg.sprite = RoundedRectSprite.Get(Mathf.Max(1, Mathf.RoundToInt(cornerRadius)));
            bg.type = Image.Type.Sliced;
            bg.color = backgroundColor;
            if (cuttersRT != null) bg.material = HoleStencil.BackgroundMaterial;
            bg.raycastTarget = false;
        }

        numberText = CreateChild("Number", transform).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) numberText.font = font;
        numberText.fontSize = fontSize;
        numberText.color = numberColor;
        numberText.alignment = TextAlignmentOptions.Midline;
        numberText.textWrappingMode = TextWrappingModes.NoWrap;
        numberText.raycastTarget = false;

        // Contours tous derriere les pips (meme rendu fondu que la barre de vie)
        outlinesRT = CreateChild("Outlines", transform);
        pipsRT = CreateChild("Pips", transform);
    }

    // Place tout pour "held" pleins + "available" trous, bloc centre sur ce RectTransform.
    // Ne touche jamais a la taille ni a la position de l'objet lui-meme (pas d'override dans les scenes).
    private void Layout(int held, int available)
    {
        int slots = held + available;
        float step = pipDiameter * overlapRatio;
        float outlineDiameter = pipDiameter + outlineExtra;
        float barWidth = slots > 0 ? (slots - 1) * step + outlineDiameter : 0f;

        numberText.text = held.ToString();
        Vector2 numberSize = numberText.GetPreferredValues(numberText.text);
        float height = Mathf.Max(outlineDiameter, numberSize.y);

        float contentWidth = numberSize.x + (slots > 0 ? gap + barWidth : 0f);
        float left = -contentWidth * 0.5f;

        numberText.rectTransform.sizeDelta = new Vector2(numberSize.x, height);
        numberText.rectTransform.anchoredPosition = new Vector2(left + numberSize.x * 0.5f, 0f);

        if (backgroundRT != null)
            backgroundRT.sizeDelta = new Vector2(contentWidth + paddingX * 2f, height + paddingY * 2f);

        while (pips.Count < slots)
        {
            int i = pips.Count;
            outlines.Add(CreatePip(outlinesRT, "Outline_" + i, outlineDiameter));
            pips.Add(CreatePip(pipsRT, "Pip_" + i, pipDiameter));
            if (cuttersRT != null)
            {
                Image cutter = CreatePip(cuttersRT, "Cutter_" + i, pipDiameter);
                cutter.material = HoleStencil.CutterMaterial;
                cutters.Add(cutter);
            }
        }

        float barLeft = left + numberSize.x + gap;
        for (int i = 0; i < pips.Count; i++)
        {
            bool on = i < slots;
            pips[i].gameObject.SetActive(on);
            outlines[i].gameObject.SetActive(on);
            if (cuttersRT != null && !on) cutters[i].gameObject.SetActive(false);
            if (!on) continue;

            Vector2 pos = new Vector2(barLeft + outlineDiameter * 0.5f + i * step, 0f);
            pips[i].rectTransform.anchoredPosition = pos;
            outlines[i].rectTransform.anchoredPosition = pos;
            pips[i].color = i < held ? pipColor : holeColor;
            if (cuttersRT != null)
            {
                bool hole = i >= held;
                pips[i].gameObject.SetActive(!hole);
                // Le contour est un disque plein : il reboucherait le trou
                outlines[i].gameObject.SetActive(!hole);
                cutters[i].gameObject.SetActive(hole);
                cutters[i].rectTransform.anchoredPosition = pos;
            }
        }
    }

    private Image CreatePip(RectTransform parent, string pipName, float diameter)
    {
        RectTransform rt = CreateChild(pipName, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = pipSprite;
        img.color = parent == outlinesRT ? outlineColor : pipColor;
        img.raycastTarget = false;
        rt.sizeDelta = new Vector2(diameter, diameter);
        return img;
    }

    // Enfant ancre au centre de son parent (positions en px depuis le centre du bloc)
    private RectTransform CreateChild(string childName, Transform parent)
    {
        GameObject go = new GameObject(childName, typeof(RectTransform));
        if (builtForPreview) go.hideFlags = HideFlags.DontSave;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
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
        if (transform.childCount > 0) return;

        Build(true);
        Refresh(Mathf.Max(0, previewCoins), Mathf.Max(0, previewAvailable));
    }
#endif
}
