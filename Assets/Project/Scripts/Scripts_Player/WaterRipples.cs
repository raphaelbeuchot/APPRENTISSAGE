using UnityEngine;

// Anneau d'eau autour du joueur : tant qu'il est dans une fosse spline d'eau, active un objet (ex. un quad
// portant le shader Ripple_Ring) et le place a sa position a la hauteur de la surface. La rotation
// (a plat) est reglee sur l'objet lui-meme. Hors de l'eau, desactive l'objet.
// A poser sur le Player (a cote de PlayerPitInteractable). L'objet peut etre un enfant du Player.
public class WaterRipples : MonoBehaviour
{
    [SerializeField] private GameObject ripple;
    [Tooltip("Decalage vertical par rapport a la surface du contenu de la fosse (ex. pour se caler sur un quad WaterEffect).")]
    [SerializeField] private float surfaceOffset = 0.02f;

    private PlayerPitInteractable pit;

    private void Awake()
    {
        pit = GetComponent<PlayerPitInteractable>();
        if (ripple != null) ripple.SetActive(false);
    }

    private void LateUpdate()
    {
        if (ripple == null) return;

        bool inWater = false;
        float surfaceY = 0f;
        if (pit != null && pit.IsInAnyWater())
        {
            PitContentType content = pit.CurrentSplinePitContent;
            inWater = content != null
                      && content.category == PitContentType.ContentCategory.Water
                      && pit.TryGetSplineFillSurfaceY(out surfaceY);
        }

        if (ripple.activeSelf != inWater) ripple.SetActive(inWater);
        if (!inWater) return;

        Vector3 p = transform.position;
        ripple.transform.position = new Vector3(p.x, surfaceY + surfaceOffset, p.z);
    }
}
