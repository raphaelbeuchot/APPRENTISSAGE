using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Remanence au tir de sentinelle : photo de l'ecran prise a l'instant du tir, posee par-dessus le jeu,
// qui s'estompe en grossissant et en tournant un peu. Le jeu continue dessous.
// Copie sur la carte graphique (CaptureScreenshotIntoRenderTexture) : pas de saccade.
// La photo prend tout l'ecran, HUD et cadre compris (et les deux ecrans en multi). Elle est posee en PREMIER enfant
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
    public static void Play(float startAlpha, float fade, float endScale, float endRotation)
    {
        if (instance == null)
        {
            GameObject go = new GameObject("TVShotGhost");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<TVShotGhost>();
        }
        if (instance.ghost != null) instance.StopCoroutine(instance.ghost);
        instance.ghost = instance.StartCoroutine(instance.GhostCoroutine(startAlpha, fade, endScale, endRotation));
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
        if (image != null) image.gameObject.SetActive(false);
        if (fallbackCanvas != null) fallbackCanvas.enabled = false;
    }

    // Place la photo en premier enfant du Canvas racine de CadreTV, ou sous le Canvas de secours
    void PlaceImage()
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

        if (image == null)
        {
            GameObject imgGo = new GameObject("ShotGhostPhoto", typeof(RectTransform));
            image = imgGo.AddComponent<RawImage>();
            image.raycastTarget = false;
        }

        RectTransform r = image.rectTransform;
        r.SetParent(parent, false);
        if (sibling >= 0)
            r.SetSiblingIndex(sibling); // premier enfant : tout le reste du Canvas se dessine devant

        // Etiree sur le Canvas racine entier (meme taille que l'ecran capture)
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.localScale = Vector3.one;
        r.localRotation = Quaternion.identity;
        image.gameObject.SetActive(true);
    }

    private IEnumerator GhostCoroutine(float startAlpha, float fade, float endScale, float endRotation)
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

        PlaceImage();
        image.texture = rt;
        // Selon la plateforme (DirectX), la capture arrive a l'envers
        image.uvRect = SystemInfo.graphicsUVStartsAtTop ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f);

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
