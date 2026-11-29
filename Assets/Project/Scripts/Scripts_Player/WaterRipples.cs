using UnityEngine;

// Rides d'eau autour du joueur, tant qu'il est dans une fosse spline d'eau :
// - Anneau (GameObject, ex. sprite avec le shader Ripple_Ring) : affiche sous le joueur quand il est
//   quasi immobile, cache quand il bouge. Sa rotation (a plat) est reglee sur l'objet lui-meme.
// - Sillages (ParticleSystems, un ou plusieurs : arcs, anneaux...) : places sous le joueur a la surface ;
//   chaque particule nait tournee dans le sens de la marche et garde cet angle. Regler chaque Particle System
//   en Simulation Space World, Horizontal Billboard, Rate over Distance : les rides qui grandissent forment le V.
// Hors de l'eau : anneau cache, emission des sillages coupee (les rides deja lancees finissent leur vie).
// A poser sur le Player (a cote de PlayerPitInteractable).
public class WaterRipples : MonoBehaviour
{
    [Header("Anneau a l'arret")]
    [SerializeField] private GameObject ripple;
    [Tooltip("Au-dessus de cette vitesse (m/s), l'anneau est cache.")]
    [SerializeField, Min(0f)] private float vitesseMaxAnneau = 0.5f;

    [Header("Sillages en mouvement")]
    [SerializeField] private ParticleSystem[] wakes;
    [Tooltip("Correction de l'angle des particules (degres) si elles ne pointent pas vers l'avant : essayer 90, 180, -90.")]
    [SerializeField] private float decalageAngle = 0f;
    [Tooltip("Cocher si les particules tournent dans le mauvais sens quand le joueur tourne.")]
    [SerializeField] private bool inverserAngle = false;

    [Header("Surface")]
    [Tooltip("Decalage vertical par rapport a la surface du contenu de la fosse.")]
    [SerializeField] private float surfaceOffset = 0.02f;

    private PlayerPitInteractable pit;
    private Vector3 lastPos;
    private float speed;
    private float heading;
    private bool wasInWater;

    private void Awake()
    {
        pit = GetComponent<PlayerPitInteractable>();
        if (ripple != null) ripple.SetActive(false);
        SetWakeEmission(false);
        lastPos = transform.position;
    }

    private void LateUpdate()
    {
        bool inWater = false;
        float surfaceY = 0f;
        if (pit != null && pit.IsInAnyWater())
        {
            PitContentType content = pit.CurrentSplinePitContent;
            inWater = content != null
                      && content.category == PitContentType.ContentCategory.Water
                      && pit.TryGetSplineFillSurfaceY(out surfaceY);
        }

        // Vitesse et direction horizontales du joueur, d'apres son deplacement reel
        Vector3 p = transform.position;
        Vector3 delta = p - lastPos;
        delta.y = 0f;
        lastPos = p;
        float dt = Time.deltaTime;
        speed = dt > 0f ? delta.magnitude / dt : 0f;
        if (delta.sqrMagnitude > 0.000001f)
            heading = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;

        Vector3 surfacePos = new Vector3(p.x, surfaceY + surfaceOffset, p.z);

        // Anneau : seulement dans l'eau et quasi immobile
        if (ripple != null)
        {
            bool showRing = inWater && speed <= vitesseMaxAnneau;
            if (ripple.activeSelf != showRing) ripple.SetActive(showRing);
            if (showRing) ripple.transform.position = surfacePos;
        }

        // Sillages : emetteurs sous le joueur, particules tournees dans le sens de la marche
        if (inWater && wakes != null)
        {
            float angle = ((inverserAngle ? -heading : heading) + decalageAngle) * Mathf.Deg2Rad;
            foreach (ParticleSystem wake in wakes)
            {
                if (wake == null) continue;
                wake.transform.position = surfacePos;
                ParticleSystem.MainModule main = wake.main;
                main.startRotation = angle;
                // Le systeme peut avoir ete arrete (objet reactive, Stop exterieur) : le relancer
                if (!wake.isPlaying) wake.Play();
            }
        }
        if (inWater != wasInWater) SetWakeEmission(inWater);

        wasInWater = inWater;
    }

    private void SetWakeEmission(bool on)
    {
        if (wakes == null) return;
        foreach (ParticleSystem wake in wakes)
        {
            if (wake == null) continue;
            ParticleSystem.EmissionModule emission = wake.emission;
            emission.enabled = on;
            if (on && !wake.isPlaying) wake.Play();
        }
    }
}
