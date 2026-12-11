using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Bouton "Passer" apres l'ecran de victoire : "Maintenir [Interact] pour passer" centre en bas, a la place du CommentPanel (objet a part),
// jaune qui se remplit de rouge sombre pendant l appui long (comme "Maintenir A pour quitter" du bilan de fin). Rempli : fondu au noir et
// niveau suivant tout de suite (TransitionRoomDoor.SkipToNextLevel), sans la sequence lumieres / decor / TransitionRoom.
// Construit par le code (rien a poser dans la scene) : PostVictorySequencer appelle TryShow a la fin du wipe.
// Seulement si le niveau du LevelCatalog a la case allowSkip ("Passer" dans le Game Catalog), en solo.
// Disparait quand le joueur franchit la porte de la TransitionRoom.
public class PostVictorySkipUI : MonoBehaviour
{
    // Couleurs de "Maintenir A pour quitter" (BossEndRun) inversees : texte jaune, remplissage rouge sombre
    private static readonly Color BaseColor = new Color(1f, 0.85f, 0.1f, 1f);
    private static readonly Color FillColor = new Color(0.31f, 0f, 0f, 1f);
    private const float HoldDuration = 1.5f;
    private const float FontSize = 30f;

    private TransitionRoomDoor door;
    private TextMeshProUGUI baseText;
    private TextMeshProUGUI fillText;
    private RectMask2D fillMask;
    private float held;
    private bool waitRelease = true;
    private bool done;

    public static void TryShow(TransitionRoomDoor door)
    {
        if (door == null || !SkipAllowed()) return;
        if (FindObjectsOfType<PlayerPhysicsMovement>().Length > 1) return; // multi : pas de bouton

        // A la place du CommentPanel (meme parent, meme cadre), mais objet a part : le CommentPanel s active et se cache seul
        CommentPanel comment = FindObjectOfType<CommentPanel>(true);
        Transform parent = comment != null ? comment.transform.parent : null;
        if (parent == null)
        {
            Debug.LogWarning("[PostVictorySkip] CommentPanel introuvable : pas de bouton Passer.");
            return;
        }
        RectTransform commentRect = (RectTransform)comment.transform;

        GameObject go = new GameObject("PostVictorySkip", typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = commentRect.anchorMin;
        rt.anchorMax = commentRect.anchorMax;
        rt.pivot = commentRect.pivot;
        rt.anchoredPosition = commentRect.anchoredPosition;
        rt.sizeDelta = commentRect.sizeDelta;
        rt.SetAsLastSibling();

        PostVictorySkipUI ui = go.AddComponent<PostVictorySkipUI>();
        ui.door = door;
        ui.Build(comment.GetComponentInChildren<TMP_Text>(true));
        Debug.Log("[PostVictorySkip] Bouton Passer affiche.");
    }

    // fadeDuration > 0 : s'efface en fondu (fin de la sequence de victoire) ; 0 : tout de suite (porte franchie).
    // Plus d'appui pris en compte des le debut du fondu.
    public static void HideAll(float fadeDuration = 0f)
    {
        foreach (PostVictorySkipUI ui in FindObjectsOfType<PostVictorySkipUI>())
        {
            ui.done = true;
            if (fadeDuration > 0f && ui.isActiveAndEnabled) ui.StartCoroutine(ui.FadeOutAndDestroy(fadeDuration));
            else Destroy(ui.gameObject);
        }
    }

    private System.Collections.IEnumerator FadeOutAndDestroy(float duration)
    {
        CanvasGroup group = gameObject.AddComponent<CanvasGroup>();
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / duration;
            yield return null;
        }
        Destroy(gameObject);
    }

    private static bool SkipAllowed()
    {
        LevelCatalog catalog = LevelCatalog.Get();
        LevelCatalogEntry entry = catalog != null ? catalog.FindByScenePath(SceneManager.GetActiveScene().path) : null;
        return entry != null && entry.allowSkip;
    }

    private void Build(TMP_Text fontSource)
    {
        baseText = NewText("Base", transform, BaseColor, fontSource);
        fillMask = NewRect("Fill", transform).gameObject.AddComponent<RectMask2D>();
        Stretch(fillMask.rectTransform);
        fillText = NewText("Text", fillMask.transform, FillColor, fontSource);
        RefreshText();
        SetProgress(0f);
        InputPrompts.DeviceChanged += RefreshText;
    }

    private void OnDestroy()
    {
        InputPrompts.DeviceChanged -= RefreshText;
    }

    private void RefreshText()
    {
        string text = Loc.Get("victory.skip");
        if (baseText != null) baseText.text = text;
        if (fillText != null) fillText.text = text;
    }

    private void Update()
    {
        if (done || PlayerInputManager.Instance == null) return;
        bool pressed = PlayerInputManager.Instance.InteractHeld;

        // L'appui deja en cours a l'apparition doit d'abord etre relache ; lacher avant la fin = jauge a zero
        if (waitRelease)
        {
            if (!pressed) waitRelease = false;
            return;
        }

        held = pressed ? held + Time.unscaledDeltaTime : 0f;
        SetProgress(held / HoldDuration);
        if (held < HoldDuration) return;

        done = true;
        UIAudioPlayer uiAudio = FindObjectOfType<UIAudioPlayer>();
        if (uiAudio != null) uiAudio.PlayA();
        door.SkipToNextLevel();
        Destroy(gameObject);
    }

    // Remplissage de gauche a droite sur la largeur du texte (meme principe que EndRunSummaryUI.SetHoldProgress)
    private void SetProgress(float progress)
    {
        progress = Mathf.Clamp01(progress);
        fillMask.gameObject.SetActive(progress > 0f);
        if (progress <= 0f) return;

        baseText.ForceMeshUpdate();
        Bounds b = baseText.textBounds;
        Rect r = baseText.rectTransform.rect;
        float fillX = Mathf.Lerp(b.min.x, b.max.x, progress);
        fillMask.padding = new Vector4(0f, 0f, Mathf.Max(0f, r.xMax - fillX), 0f);
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, Color color, TMP_Text fontSource)
    {
        RectTransform rt = NewRect(name, parent);
        Stretch(rt);
        TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (fontSource != null && fontSource.font != null) tmp.font = fontSource.font;
        tmp.fontSize = FontSize;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
