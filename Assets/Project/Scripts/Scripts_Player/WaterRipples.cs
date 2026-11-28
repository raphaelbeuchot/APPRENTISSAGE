using UnityEngine;

// Anneaux d'eau autour du joueur : tant qu'il est dans une fosse spline d'eau, place un Particle System
// a sa position, a la hauteur de la surface, et allume son emission. Hors de l'eau, coupe l'emission
// (les anneaux deja lances finissent leur vie).
// A poser sur le Player (a cote de PlayerPitInteractable). Le Particle System est a regler dans l'editeur :
// Simulation Space World (sillage), Rate over Distance + petit Rate over Time, particules a plat.
public class WaterRipples : MonoBehaviour
{
    [SerializeField] private ParticleSystem ripples;
    [Tooltip("Decalage vertical par rapport a la surface du contenu de la fosse (ex. pour se caler sur un quad WaterEffect).")]
    [SerializeField] private float surfaceOffset = 0.02f;

    private PlayerPitInteractable pit;
    private bool emitting;

    private void Awake()
    {
        pit = GetComponent<PlayerPitInteractable>();
        if (ripples != null)
        {
            ParticleSystem.EmissionModule emission = ripples.emission;
            emission.enabled = false;
        }
    }

    private void LateUpdate()
    {
        if (ripples == null) return;

        bool inWater = false;
        float surfaceY = 0f;
        if (pit != null && pit.IsInAnyWater())
        {
            PitContentType content = pit.CurrentSplinePitContent;
            inWater = content != null
                      && content.category == PitContentType.ContentCategory.Water
                      && pit.TryGetSplineFillSurfaceY(out surfaceY);
        }

        if (inWater)
        {
            Vector3 p = transform.position;
            ripples.transform.position = new Vector3(p.x, surfaceY + surfaceOffset, p.z);
        }

        if (inWater != emitting)
        {
            emitting = inWater;
            ParticleSystem.EmissionModule emission = ripples.emission;
            emission.enabled = inWater;
            if (inWater && !ripples.isPlaying) ripples.Play();
        }
    }
}
