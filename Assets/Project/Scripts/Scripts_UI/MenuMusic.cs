using System.Collections;
using UnityEngine;

// Musique de l'ecran titre (AudioSource : Play On Awake + Loop).
// A la sortie vers l'ecran de chargement, MenuMusic.FadeOut() la garde en vie au changement de scene,
// baisse son volume jusqu'au silence, puis la detruit.
// A poser sur un GameObject a lui seul (il est detache de son parent et survit au changement de scene).
[RequireComponent(typeof(AudioSource))]
public class MenuMusic : MonoBehaviour
{
    public static MenuMusic Instance { get; private set; }

    [Tooltip("Duree du fondu de fermeture, en secondes (l'ecran de chargement dure au moins 1.5 s).")]
    [SerializeField] private float fadeDuration = 1.5f;

    private AudioSource audioSource;
    private bool leaving;

    void Awake()
    {
        Instance = this;
        audioSource = GetComponent<AudioSource>();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Sans musique de menu dans la scene : ne fait rien.
    public static void FadeOut()
    {
        if (Instance != null) Instance.StartFade();
    }

    void StartFade()
    {
        if (leaving) return;
        leaving = true;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        StartCoroutine(Fade());
    }

    IEnumerator Fade()
    {
        float startVolume = audioSource.volume;
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            audioSource.volume = Mathf.Lerp(startVolume, 0f, elapsed / fadeDuration);
            yield return null;
        }

        Destroy(gameObject);
    }
}
