using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Pic de la couleur qui bave (shader TV_ChromaBleed) : pousse la globale _TVStrongBlend de 0 (Intensite du materiau, douce)
// a 1 (Intensite du materiau poussee a 1), la tient, puis redescend.
// Globale de shader et pas propriete du materiau : rien n'est ecrit dans l'asset pendant le Play.
// Commune a toutes les cameras (en multi, les deux ecrans bavent ensemble).
// Pas de composant a poser : un objet DontDestroyOnLoad est cree au premier appel.
public class TVBleedPulse : MonoBehaviour
{
    private static readonly int StrongBlendId = Shader.PropertyToID("_TVStrongBlend");
    private static TVBleedPulse instance;

    private Coroutine pulse;

    // Globale remise a zero a chaque lancement : dans l'editeur elle survivrait d'un Play a l'autre
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ResetOnLoad()
    {
        Shader.SetGlobalFloat(StrongBlendId, 0f);
    }

    // hold : duree au maximum, fade : duree de la redescente (secondes reelles, insensibles au timeScale)
    public static void Play(float hold, float fade)
    {
        if (instance == null)
        {
            GameObject go = new GameObject("TVBleedPulse");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<TVBleedPulse>();
        }
        if (instance.pulse != null) instance.StopCoroutine(instance.pulse);
        instance.pulse = instance.StartCoroutine(instance.PulseCoroutine(hold, fade));
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        Shader.SetGlobalFloat(StrongBlendId, 0f);
    }

    // Changement de niveau en plein pic : on repart du reglage doux
    void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (pulse != null) StopCoroutine(pulse);
        pulse = null;
        Shader.SetGlobalFloat(StrongBlendId, 0f);
    }

    private IEnumerator PulseCoroutine(float hold, float fade)
    {
        Shader.SetGlobalFloat(StrongBlendId, 1f);
        if (hold > 0f) yield return new WaitForSecondsRealtime(hold);

        float t = 0f;
        while (t < fade)
        {
            t += Time.unscaledDeltaTime;
            Shader.SetGlobalFloat(StrongBlendId, 1f - Mathf.Clamp01(t / fade));
            yield return null;
        }
        Shader.SetGlobalFloat(StrongBlendId, 0f);
        pulse = null;
    }
}
