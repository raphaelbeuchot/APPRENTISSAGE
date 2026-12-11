using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Pic de la couleur qui bave (shader TV_ChromaBleed) : pousse la globale _TVStrongBlend de 0 (Intensite du materiau, douce)
// a 1 (Intensite du materiau poussee a 1), la tient, puis redescend.
// Globale de shader et pas propriete du materiau : rien n'est ecrit dans l'asset pendant le Play.
// Un pic par cote d'ecran (tout l'ecran / moitie gauche / moitie droite). La globale est reecrite juste avant le rendu
// de chaque camera (beginCameraRendering) : en split-screen, seule la moitie du joueur touche bave.
// Camera plein ecran (solo) : prend le plus fort des pics, quel que soit le cote demande.
// Pas de composant a poser : un objet DontDestroyOnLoad est cree au premier appel.
public class TVBleedPulse : MonoBehaviour
{
    private static readonly int StrongBlendId = Shader.PropertyToID("_TVStrongBlend");
    private static TVBleedPulse instance;

    // Index : 0 = tout l'ecran, 1 = moitie gauche, 2 = moitie droite
    private readonly float[] values = new float[3];
    private readonly float[] strengths = { 1f, 1f, 1f }; // 1 = pic complet ; baisse par SetStrength (coup fatal)
    private readonly Coroutine[] pulses = new Coroutine[3];

    // Cote d'ecran d'un joueur (null = tout l'ecran : solo, ou joueur sans PlayerScreenSide)
    public static int SideIndex(PlayerScreenSide side)
    {
        if (side == null) return 0;
        return side.side == PlayerScreenSide.Side.Left ? 1 : 2;
    }

    // Attenue le pic en cours de ce cote (0 = coupe net). Sans pic en cours : rien
    public static void SetStrength(float value, PlayerScreenSide side = null)
    {
        if (instance == null) return;
        int i = SideIndex(side);
        if (instance.pulses[i] == null) return;
        instance.strengths[i] = Mathf.Clamp01(value);
        if (instance.strengths[i] <= 0f)
        {
            instance.StopCoroutine(instance.pulses[i]);
            instance.pulses[i] = null;
            instance.values[i] = 0f;
        }
    }

    // Globale remise a zero a chaque lancement : dans l'editeur elle survivrait d'un Play a l'autre
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ResetOnLoad()
    {
        Shader.SetGlobalFloat(StrongBlendId, 0f);
    }

    // hold : duree au maximum, fade : duree de la redescente (secondes reelles, insensibles au timeScale)
    // side : moitie d'ecran du joueur touche (null = tout l'ecran)
    public static void Play(float hold, float fade, PlayerScreenSide side = null)
    {
        if (instance == null)
        {
            GameObject go = new GameObject("TVBleedPulse");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<TVBleedPulse>();
        }
        int i = SideIndex(side);
        if (instance.pulses[i] != null) instance.StopCoroutine(instance.pulses[i]);
        instance.pulses[i] = instance.StartCoroutine(instance.PulseCoroutine(i, hold, fade));
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
        RenderPipelineManager.beginCameraRendering += HandleBeginCamera;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        RenderPipelineManager.beginCameraRendering -= HandleBeginCamera;
        Shader.SetGlobalFloat(StrongBlendId, 0f);
    }

    // Changement de niveau en plein pic : on repart du reglage doux
    void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StopAllCoroutines();
        for (int i = 0; i < 3; i++)
        {
            pulses[i] = null;
            values[i] = 0f;
        }
        Shader.SetGlobalFloat(StrongBlendId, 0f);
    }

    // Juste avant le rendu d'une camera : la valeur du pic de sa moitie d'ecran
    void HandleBeginCamera(ScriptableRenderContext context, Camera cam)
    {
        float v;
        if (cam.cameraType != CameraType.Game)
            v = 0f;
        else if (cam.rect.width >= 0.99f)
            v = Mathf.Max(values[0], Mathf.Max(values[1], values[2]));   // plein ecran : tous les pics
        else
            v = Mathf.Max(values[0], cam.rect.center.x < 0.5f ? values[1] : values[2]);
        Shader.SetGlobalFloat(StrongBlendId, v);
    }

    private IEnumerator PulseCoroutine(int i, float hold, float fade)
    {
        strengths[i] = 1f;
        // Tenue : valeur reecrite a chaque image pour suivre SetStrength
        float h = 0f;
        do
        {
            values[i] = strengths[i];
            h += Time.unscaledDeltaTime;
            yield return null;
        } while (h < hold);

        float t = 0f;
        while (t < fade)
        {
            t += Time.unscaledDeltaTime;
            values[i] = strengths[i] * (1f - Mathf.Clamp01(t / fade));
            yield return null;
        }
        values[i] = 0f;
        pulses[i] = null;
    }
}
