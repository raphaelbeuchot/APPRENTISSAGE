using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Musique de l'ecran titre (AudioSource : Play On Awake + Loop).
// Continue d'une scene de menu a l'autre (menuScenes : menu principal <-> menu Versus), sans repartir de zero :
// la copie posee dans la scene rechargee est supprimee. Hors des menus (chargement, niveau) : fondu de fermeture
// puis destruction. MenuMusic.FadeOut() lance ce fondu plus tot (Nouvelle partie, Continuer).
// A poser sur un GameObject a lui seul (il est detache de son parent et survit au changement de scene).
[RequireComponent(typeof(AudioSource))]
public class MenuMusic : MonoBehaviour
{
    public static MenuMusic Instance { get; private set; }

    [Tooltip("Duree du fondu de fermeture, en secondes (l'ecran de chargement dure au moins 1.5 s).")]
    [SerializeField] private float fadeDuration = 1.5f;
    [Tooltip("Scenes ou la musique continue. Toute autre scene lance le fondu de fermeture.")]
    [SerializeField] private string[] menuScenes = { "MainMenu", "MultiStart" };

    private AudioSource audioSource;
    private bool leaving;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();

        // Retour dans une scene de menu alors que la musique joue deja : on garde celle qui joue
        if (Instance != null && Instance != this && !Instance.leaving)
        {
            audioSource.playOnAwake = false;
            audioSource.Stop();
            Destroy(gameObject);
            return;
        }

        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this) Instance = null;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (System.Array.IndexOf(menuScenes, scene.name) < 0)
            StartFade();
    }

    // Sans musique de menu : ne fait rien.
    public static void FadeOut()
    {
        if (Instance != null) Instance.StartFade();
    }

    void StartFade()
    {
        if (leaving) return;
        leaving = true;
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
