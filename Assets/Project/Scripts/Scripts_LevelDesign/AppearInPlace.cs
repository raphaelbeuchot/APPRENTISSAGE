using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Objet cache au lancement, qui arrive a sa place quand on appelle Appear() (ex. pupitre de la grue de WesternFlow,
/// declenche par un CinemachineTriggerAction : On Object Entered -> Appear, Repeat Count 0).
/// Depart positif : descend d'au-dessus (Auto Height = juste hors ecran). Negatif : monte de sous le sol.
/// Cache = renderers, lumieres et colliders coupes ; InteractSwitch de l'objet verrouille (pas de bulle) jusqu'a l'arrivee.
/// La scene recharge a la mort : l'objet repart cache, rien a remettre.
/// </summary>
public class AppearInPlace : MonoBehaviour
{
    [Header("Mouvement")]
    [Tooltip("Ecart vertical de depart par rapport a la place (m). Positif = descend d'au-dessus, negatif = monte de sous le sol.")]
    [SerializeField] private float startOffset = -1.2f;
    [Tooltip("Duree du mouvement (s)")]
    [Min(0.01f)] [SerializeField] private float duration = 1f;

    [Header("Hauteur auto (descente seulement)")]
    [Tooltip("Coche et Start Offset positif : part juste hors ecran au-dessus (+ Margin), calcule avec la camera au moment de l'appel.")]
    [SerializeField] private bool autoHeight = true;
    [SerializeField] private float margin = 1f;
    [SerializeField] private float maxAutoHeight = 30f;

    [Header("Condition (vide = aucune)")]
    [Tooltip("Appear() ne fait rien tant que cet objet n'est pas descendu de Fall Distance sous sa place de depart (ex. poutre tombee). " +
             "Le trigger qui appelle Appear doit alors etre Repeating.")]
    [SerializeField] private ResetToStartPose requireFallen;
    [SerializeField] private float fallDistance = 0.5f;

    [Header("Son au depart du mouvement (vide = rien)")]
    [SerializeField] private AudioClip moveSound;
    [SerializeField] [Range(0f, 1f)] private float soundVolume = 1f;

    private readonly List<Renderer> renderers = new List<Renderer>();
    private readonly List<Light> lights = new List<Light>();
    private readonly List<Collider> colliders = new List<Collider>();
    private InteractSwitch[] switches;
    private Vector3 placePos;
    private bool hidden;
    private bool done;
    private AudioSource audioSource;

    private void Start()
    {
        placePos = transform.position;
        switches = GetComponentsInChildren<InteractSwitch>(true);
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) if (r.enabled) renderers.Add(r);
        foreach (Light l in GetComponentsInChildren<Light>(true)) if (l.enabled) lights.Add(l);
        foreach (Collider c in GetComponentsInChildren<Collider>(true)) if (c.enabled) colliders.Add(c);
        Hide();
    }

    private void Hide()
    {
        hidden = true;
        foreach (Renderer r in renderers) r.enabled = false;
        foreach (Light l in lights) l.enabled = false;
        foreach (Collider c in colliders) c.enabled = false;
        foreach (InteractSwitch s in switches) s.Lock();
    }

    [ContextMenu("Appear")]
    public void Appear()
    {
        if (done || !hidden) return;
        if (requireFallen != null && requireFallen.transform.position.y > requireFallen.StartPosition.y - fallDistance) return;
        done = true;
        StartCoroutine(Move());
    }

    private IEnumerator Move()
    {
        float offset = startOffset;
        if (startOffset > 0f && autoHeight) offset = HeightOffscreen();
        Vector3 from = placePos + Vector3.up * offset;

        transform.position = from;
        foreach (Renderer r in renderers) if (r != null) r.enabled = true;
        foreach (Light l in lights) if (l != null) l.enabled = true;
        Play(moveSound);

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            transform.position = Vector3.Lerp(from, placePos, Mathf.SmoothStep(0f, 1f, t / duration));
            yield return null;
        }
        transform.position = placePos;

        foreach (Collider c in colliders) if (c != null) c.enabled = true;
        foreach (InteractSwitch s in switches) if (s != null) s.Unlock();
        hidden = false;
        Debug.Log("[AppearInPlace] " + name + " en place");
    }

    // Hauteur pour que tout l'objet (ses renderers) soit hors ecran au-dessus de sa place
    private float HeightOffscreen()
    {
        Camera cam = Camera.main;
        if (cam == null || renderers.Count == 0) return startOffset;
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        b.center += placePos - transform.position;

        for (float h = 0f; h <= maxAutoHeight; h += 0.25f)
        {
            bool allOut = true;
            for (int i = 0; i < 8 && allOut; i++)
            {
                Vector3 c = b.center + Vector3.up * h + Vector3.Scale(b.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 v = cam.WorldToViewportPoint(c);
                if (v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f) allOut = false;
            }
            if (allOut) return h + margin;
        }
        return startOffset;
    }

    private void Play(AudioClip clip)
    {
        if (clip == null) return;
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
        }
        audioSource.PlayOneShot(clip, soundVolume);
    }
}
