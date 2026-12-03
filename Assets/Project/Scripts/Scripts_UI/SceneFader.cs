using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System;
using System.Collections;

public class SceneFader : MonoBehaviour
{
    public static SceneFader Instance { get; private set; }

    [SerializeField] private float fadeDuration = 0.4f;
    [Tooltip("Images gardees au noir apres le chargement, avant d'eclaircir (les premieres images d'un niveau sont lentes)")]
    [SerializeField] private int blackFramesAfterLoad = 3;

    // Plafond du temps compte par image pendant un fondu : une image lente (chargement, shaders)
    // ne doit pas avaler le fondu d'un coup
    private const float MaxFadeStep = 1f / 30f;

    public event Action OnFadeOutComplete;

    public bool IsFading => isFading;

    private Image fadeImage;
    private bool isFading = false;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        // Creer le canvas et l'image en code
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9999;

        gameObject.AddComponent<CanvasScaler>();
        gameObject.AddComponent<GraphicRaycaster>();

        GameObject imgGO = new GameObject("FadeImage");
        imgGO.transform.SetParent(transform, false);

        fadeImage = imgGO.AddComponent<Image>();
        fadeImage.color = new Color(0f, 0f, 0f, 0f);

        RectTransform rt = fadeImage.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        fadeImage.raycastTarget = false;

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        if (Instance == this) SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // Scene chargee en pleine transition (apres les Awake, avant la premiere image) : le noir passe
    // tout de suite sur l'image de la nouvelle scene, ou sur le noir du fader si elle n'en a pas.
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (isFading) SetAlpha(1f);
    }

    // Noir sous le cadre TV (ScreenFadeTarget de la scene) si present, sinon le noir du fader (devant tout)
    private void SetAlpha(float alpha)
    {
        if (ScreenFadeTarget.Current != null)
        {
            ScreenFadeTarget.Current.SetAlpha(alpha);
            fadeImage.color = new Color(0f, 0f, 0f, 0f);
        }
        else
        {
            fadeImage.color = new Color(0f, 0f, 0f, alpha);
        }
    }

    // Noir total (devant tout, cadre TV compris), action pendant le noir, retour a l'image.
    // Pour un changement qui fait sauter toute l'image (resolution). Tourne ici, objet toujours actif :
    // fermer le menu qui l'a lance ne peut pas laisser l'ecran noir.
    public void FadeAroundFullBlack(Action atBlack, float halfDuration)
    {
        if (isFading) return;
        StartCoroutine(FadeAroundFullBlackCoroutine(atBlack, halfDuration));
    }

    private IEnumerator FadeAroundFullBlackCoroutine(Action atBlack, float halfDuration)
    {
        isFading = true;
        yield return StartCoroutine(FadeOwnImage(0f, 1f, halfDuration));
        atBlack?.Invoke();
        // Screen.SetResolution s'applique en fin d'image : laisser passer le saut dans le noir
        yield return null;
        yield return null;
        yield return StartCoroutine(FadeOwnImage(1f, 0f, halfDuration));
        isFading = false;
    }

    private IEnumerator FadeOwnImage(float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFadeStep);
            fadeImage.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, elapsed / duration));
            yield return null;
        }
        fadeImage.color = new Color(0f, 0f, 0f, to);
    }

    public void FadeToScene(int sceneIndex)
    {
        if (isFading) return;
        StartCoroutine(FadeToSceneCoroutine(sceneIndex));
    }

    /// <summary>
    /// Charge la scene en async (allowSceneActivation=false), l'active quand prete,
    /// puis fade out. Fire OnFadeOutComplete quand la transition est terminee.
    /// </summary>
    public void FadeToSceneAsync(int sceneIndex)
    {
        if (isFading) return;
        StartCoroutine(FadeToSceneAsyncCoroutine(sceneIndex));
    }

    private IEnumerator FadeToSceneAsyncCoroutine(int sceneIndex)
    {
        isFading = true;

        yield return StartCoroutine(Fade(0f, 1f));

        AsyncOperation op = SceneManager.LoadSceneAsync(sceneIndex);
        op.allowSceneActivation = false;

        while (op.progress < 0.9f)
            yield return null;

        op.allowSceneActivation = true;

        while (!op.isDone)
            yield return null;

        yield return null; // frame pour que Start() s'execute
        for (int i = 0; i < blackFramesAfterLoad; i++) yield return null;

        yield return StartCoroutine(Fade(1f, 0f));

        isFading = false;
        OnFadeOutComplete?.Invoke();
    }

    public void FadeToSceneWithLoadingScreen(int sceneIndex)
    {
        if (isFading) return;
        LoadingScreenManager.TargetSceneIndex = sceneIndex;
        FadeToScene(1);
    }

    private IEnumerator FadeToSceneCoroutine(int sceneIndex)
    {
        isFading = true;

        // Fade in (transparent -> noir)
        yield return StartCoroutine(Fade(0f, 1f));

        SceneManager.LoadScene(sceneIndex);

        // Attendre que la scene soit chargee
        yield return null;
        yield return null;
        for (int i = 0; i < blackFramesAfterLoad; i++) yield return null;

        // Fade out (noir -> transparent)
        yield return StartCoroutine(Fade(1f, 0f));

        isFading = false;
    }

    private IEnumerator Fade(float from, float to)
    {
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFadeStep);
            float alpha = Mathf.Lerp(from, to, elapsed / fadeDuration);
            SetAlpha(alpha);
            yield return null;
        }
        SetAlpha(to);
    }
}