using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Remanence au tir de sentinelle : photo de l'ecran prise a l'instant du tir, posee par-dessus le jeu,
// qui s'estompe en grossissant et en tournant un peu. Le jeu continue dessous.
// Copie sur la carte graphique (CaptureScreenshotIntoRenderTexture) : pas de saccade.
// La photo prend tout l'ecran, HUD et cadre compris. En split-screen, seulement la moitie du joueur touche,
// collee sur sa moitie et coupee au milieu (RectMask2D) quand elle grossit. Elle est posee en PREMIER enfant
// du Canvas racine qui contient CadreTV : tout ce Canvas (cadre, HUD, fondu) passe devant, et le cadre de la photo,
// qui grossit, part sous le vrai cadre. Independant de l'organisation sous CadreTV (anciennes scenes : cadre = enfant
// VignetteTest). Sans CadreTV dans la scene : Canvas a part, au-dessus de tout.
// Pas de composant a poser : cree au premier appel, DontDestroyOnLoad.
public class TVShotGhost : MonoBehaviour
{
    private const string FrameName = "CadreTV";
    // Canvas de secours (scene sans CadreTV)
    private const int FallbackSortingOrder = 500;

    private static TVShotGhost instance;

    private Canvas fallbackCanvas;
    private RectTransform clip;  // cadre de la photo (RectMask2D) : tout l'ecran ou une moitie
    private RawImage image;      // vit dans la scene (sous le Canvas de l'UI) ou sous le Canvas de secours
    private RenderTexture rt;
    private Coroutine ghost;
    private float strength = 1f; // multiplie l'opacite de la photo en cours ; baisse par SetStrength (coup fatal)

    // Attenue la photo en cours ou a venir (0 = annulee). Sans photo en cours : rien
    public static void SetStrength(float value)
    {
        if (instance == null || instance.ghost == null) return;
        instance.strength = Mathf.Clamp01(value);
        if (instance.strength <= 0f)
        {
            instance.StopCoroutine(instance.ghost);
            instance.ghost = null;
            instance.HideImage();
        }
    }

    // startAlpha : opacite de la photo au depart ; fade : duree du fondu (secondes reelles)
    // endScale : taille a la fin (1 = pas de grossissement) ; endRotation : rotation a la fin (degres)
    // side : moitie d'ecran du joueur touche (null = tout l'ecran ; ignore si l'ecran n'est pas partage)
    public static void Play(float startAlpha, float fade, float endScale, float endRotation, PlayerScreenSide side = null)
    {
        if (instance == null)
        {
            GameObject go = new GameObject("TVShotGhost");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<TVShotGhost>();
        }
        if (instance.ghost != null) instance.StopCoroutine(instance.ghost);
        instance.ghost = instance.StartCoroutine(instance.GhostCoroutine(startAlpha, fade, endScale, endRotation, side));
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    void OnDestroy()
    {
        if (rt != null) rt.Release();
    }

    // Changement de niveau en plein fondu : on efface la photo (celle de la scene part avec elle)
    void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (ghost != null) StopCoroutine(ghost);
        ghost = null;
        HideImage();
    }

    void HideImage()
    {
        if (clip != null) clip.gameObject.SetActive(false);
        if (fallbackCanvas != null) fallbackCanvas.enabled = false;
    }

    // Place la photo en premier enfant du Canvas racine de CadreTV, ou sous le Canvas de secours
    void PlaceImage(Rect screenArea)
    {
        GameObject frame = GameObject.Find(FrameName);
        Canvas frameCanvas = frame != null ? frame.GetComponentInParent<Canvas>() : null;
        Transform parent;
        int sibling = -1;

        if (frameCanvas != null)
        {
            parent = frameCanvas.rootCanvas.transform;
            sibling = 0;
            if (fallbackCanvas != null) fallbackCanvas.enabled = false;
        }
        else
        {
            if (fallbackCanvas == null)
            {
                fallbackCanvas = gameObject.AddComponent<Canvas>();
                fallbackCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                fallbackCanvas.sortingOrder = FallbackSortingOrder;
            }
            fallbackCanvas.enabled = true;
            parent = transform;
        }

        if (clip == null)
        {
            GameObject clipGo = new GameObject("ShotGhostClip", typeof(RectTransform));
            clip = clipGo.GetComponent<RectTransform>();
            clipGo.AddComponent<RectMask2D>();

            GameObject imgGo = new GameObject("ShotGhostPhoto", typeof(RectTransform));
            image = imgGo.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.rectTransform.SetParent(clip, false);
        }

        clip.SetParent(parent, false);
        if (sibling >= 0)
            clip.SetSiblingIndex(sibling); // premier enfant : tout le reste du Canvas se dessine devant

        // Cadre : tout le Canvas racine (meme taille que l'ecran capture) ou la moitie du joueur touche
        clip.anchorMin = new Vector2(screenArea.xMin, screenArea.yMin);
        clip.anchorMax = new Vector2(screenArea.xMax, screenArea.yMax);
        clip.offsetMin = Vector2.zero;
        clip.offsetMax = Vector2.zero;
        clip.localScale = Vector3.one;
        clip.localRotation = Quaternion.identity;

        // Photo etiree sur son cadre
        RectTransform r = image.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.localScale = Vector3.one;
        r.localRotation = Quaternion.identity;
        clip.gameObject.SetActive(true);
    }

    // Zone d'ecran de la photo (0-1) : moitie du joueur touche si l'ecran est partage, sinon tout l'ecran
    static Rect ScreenArea(PlayerScreenSide side)
    {
        if (side == null) return new Rect(0f, 0f, 1f, 1f);

        bool split = false;
        foreach (Camera cam in Camera.allCameras)
        {
            if (cam.cameraType == CameraType.Game && cam.rect.width < 0.99f) { split = true; break; }
        }
        if (!split) return new Rect(0f, 0f, 1f, 1f);

        return side.side == PlayerScreenSide.Side.Left ? new Rect(0f, 0f, 0.5f, 1f) : new Rect(0.5f, 0f, 0.5f, 1f);
    }

    private IEnumerator GhostCoroutine(float startAlpha, float fade, float endScale, float endRotation, PlayerScreenSide side)
    {
        // Capture en fin d'image, une fois tout dessine (silhouette rouge du tir comprise), sans l'ancienne photo
        strength = 1f;
        HideImage();
        yield return new WaitForEndOfFrame();

        if (rt == null || rt.width != Screen.width || rt.height != Screen.height)
        {
            if (rt != null) rt.Release();
            rt = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
        }
        ScreenCapture.CaptureScreenshotIntoRenderTexture(rt);

        Rect area = ScreenArea(side);
        PlaceImage(area);
        image.texture = rt;
        // Seulement la zone de l'ecran voulue ; selon la plateforme (DirectX), la capture arrive a l'envers
        image.uvRect = SystemInfo.graphicsUVStartsAtTop
            ? new Rect(area.x, 1f - area.y, area.width, -area.height)
            : area;

        RectTransform r = image.rectTransform;
        Vector3 baseScale = r.localScale;
        Quaternion baseRotation = r.localRotation;

        float t = 0f;
        while (t < fade && image != null)
        {
            float k = Mathf.Clamp01(t / fade);
            image.color = new Color(1f, 1f, 1f, startAlpha * strength * (1f - k));
            r.localScale = baseScale * Mathf.Lerp(1f, endScale, k);
            r.localRotation = baseRotation * Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, endRotation, k));
            t += Time.unscaledDeltaTime;
            yield return null;
        }

        if (image != null)
        {
            r.localScale = baseScale;
            r.localRotation = baseRotation;
        }
        HideImage();
        ghost = null;
    }
}
