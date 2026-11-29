using System.Collections;
using UnityEngine;

// Petit arret du temps au moment ou le joueur prend un coup qui enleve de la vie (appele par HitAttack).
// Solo uniquement : en multi, figer le temps figerait aussi l'autre joueur.
// Ne casse pas la pause : ne part que si le temps tourne normalement (timeScale 1), attend en temps reel,
// et ne remet 1 a la fin que si personne n'a touche au timeScale entre-temps (pause, DevPanel, F2...).
// D'ou une echelle de 0.01 et pas 0 : 0 se confondrait avec la pause.
public class HitStop : MonoBehaviour
{
    [SerializeField] private bool hitStopEnabled = true;
    [Tooltip("Duree de l'arret, en secondes reelles.")]
    [SerializeField] private float duration = 0.06f;
    [Tooltip("Echelle de temps pendant l'arret. Jamais 0 (confondu avec la pause).")]
    [SerializeField] private float frozenTimeScale = 0.01f;

    private Coroutine stopCoroutine;

    public void Play()
    {
        if (!hitStopEnabled || duration <= 0f) return;
        if (stopCoroutine != null) return;            // deja en cours : pas d'empilement
        if (!Mathf.Approximately(Time.timeScale, 1f)) return;
        if (FindObjectsOfType<PlayerHealth>().Length > 1) return; // multi

        stopCoroutine = StartCoroutine(FreezeCoroutine());
    }

    private IEnumerator FreezeCoroutine()
    {
        float scale = Mathf.Max(0.001f, frozenTimeScale);
        Time.timeScale = scale;
        yield return new WaitForSecondsRealtime(duration);
        if (Mathf.Approximately(Time.timeScale, scale))
            Time.timeScale = 1f;
        stopCoroutine = null;
    }

    void OnDisable()
    {
        // Desactive en plein arret : on rend le temps, sauf si quelqu'un d'autre l'a pris
        if (stopCoroutine != null)
        {
            if (Mathf.Approximately(Time.timeScale, Mathf.Max(0.001f, frozenTimeScale)))
                Time.timeScale = 1f;
            stopCoroutine = null;
        }
    }
}
