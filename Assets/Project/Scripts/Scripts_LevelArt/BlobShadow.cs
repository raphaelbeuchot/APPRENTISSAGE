using UnityEngine;

/// <summary>
/// Ombre en tache (blob) sous un personnage : un quad pose sur la surface touchee par un raycast vers le bas
/// (layers Ground + Obstacle par defaut), oriente selon la pente, qui retrecit et palit avec la hauteur.
/// Cachee s'il n'y a rien dessous (fosse, vide) ou si le joueur est mort.
/// Le quad est un objet separe (pas un enfant) : il ne tourne pas et ne saute pas avec le perso.
/// Le materiau recoit l'opacite par la propriete _Opacity (reference a reprendre telle quelle dans le Shader Graph).
/// Setup : sur la racine du personnage (prefab Player).
/// </summary>
public class BlobShadow : MonoBehaviour
{
    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");

    [Tooltip("Materiau de l'ombre (transparent, lit _Opacity). Vide = materiau provisoire (shader Project/BlobShadow_Provisoire)")]
    [SerializeField] private Material shadowMaterial;
    [Tooltip("Surfaces ou l'ombre se pose")]
    [SerializeField] private LayerMask surfaceLayers = 0;

    [Header("Forme")]
    [Tooltip("Diametre de l'ombre au sol (m)")]
    [SerializeField] private float size = 0.8f;
    [Tooltip("Taille de l'ombre juste avant de disparaitre, relative au diametre (0.4 = 40 %)")]
    [Range(0f, 1f)] [SerializeField] private float minScale = 0.4f;
    [Tooltip("Opacite au sol")]
    [Range(0f, 1f)] [SerializeField] private float maxOpacity = 0.6f;
    [Tooltip("Hauteur au-dessus de la surface (m) ou l'ombre a disparu")]
    [SerializeField] private float fadeHeight = 3f;

    [Header("Raycast")]
    [Tooltip("Hauteur du pivot du perso au-dessus de ses pieds (m) : voir Debug Height, perso pose au sol")]
    [SerializeField] private float pivotAboveFeet = 0f;
    [Tooltip("Depart du raycast au-dessus du pivot (m), pour ne pas partir sous un sol en pente")]
    [SerializeField] private float rayStartOffset = 0.5f;
    [Tooltip("Longueur max du raycast sous le pivot (m) ; au-dela, pas d'ombre")]
    [SerializeField] private float maxDistance = 20f;
    [Tooltip("Decalage au-dessus de la surface (m), contre le scintillement")]
    [SerializeField] private float surfaceOffset = 0.02f;

    [Header("Debug")]
    [Tooltip("En jeu : hauteur des pieds au-dessus de la surface (m). Perso au sol : doit valoir ~0, sinon regler Pivot Above Feet")]
    [SerializeField] private float debugHeight;

    private Transform shadow;
    private MeshRenderer shadowRenderer;
    private MaterialPropertyBlock block;
    private PlayerHealth health;
    private Material ownMaterial;

    private void Reset()
    {
        surfaceLayers = LayerMask.GetMask("Ground", "Obstacle");
    }

    private void Awake()
    {
        if (surfaceLayers.value == 0) surfaceLayers = LayerMask.GetMask("Ground", "Obstacle");
        health = GetComponentInParent<PlayerHealth>();
        block = new MaterialPropertyBlock();

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "BlobShadow_" + name;
        Destroy(go.GetComponent<Collider>());
        shadow = go.transform;
        shadowRenderer = go.GetComponent<MeshRenderer>();
        shadowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        shadowRenderer.receiveShadows = false;

        Material mat = shadowMaterial;
        if (mat == null)
        {
            Shader s = Shader.Find("Project/BlobShadow_Provisoire");
            if (s != null) mat = ownMaterial = new Material(s);
            else Debug.LogWarning("[BlobShadow] Pas de materiau ni de shader provisoire sur " + name);
        }
        if (mat != null) shadowRenderer.sharedMaterial = mat;
        go.SetActive(false);
    }

    private void OnDisable()
    {
        if (shadow != null) shadow.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (shadow != null) Destroy(shadow.gameObject);
        if (ownMaterial != null) Destroy(ownMaterial);
    }

    private void LateUpdate()
    {
        if (shadow == null) return;
        if (health != null && health.IsDead()) { shadow.gameObject.SetActive(false); return; }

        Vector3 origin = transform.position + Vector3.up * rayStartOffset;
        RaycastHit hit;
        if (!Physics.Raycast(origin, Vector3.down, out hit, maxDistance + rayStartOffset, surfaceLayers, QueryTriggerInteraction.Ignore))
        {
            shadow.gameObject.SetActive(false);
            return;
        }

        float height = Mathf.Max(0f, transform.position.y - pivotAboveFeet - hit.point.y);
        debugHeight = height;
        float t = fadeHeight > 0f ? Mathf.Clamp01(height / fadeHeight) : 0f;
        float opacity = maxOpacity * (1f - t);
        if (opacity <= 0.001f) { shadow.gameObject.SetActive(false); return; }

        shadow.gameObject.SetActive(true);
        shadow.position = hit.point + hit.normal * surfaceOffset;
        // Face visible du quad Unity = -Z : on pointe +Z vers la surface
        shadow.rotation = Quaternion.LookRotation(-hit.normal, Vector3.ProjectOnPlane(transform.forward, hit.normal).sqrMagnitude > 0.001f ? transform.forward : Vector3.forward);
        float d = size * Mathf.Lerp(1f, minScale, t);
        shadow.localScale = new Vector3(d, d, 1f);

        shadowRenderer.GetPropertyBlock(block);
        block.SetFloat(OpacityId, opacity);
        shadowRenderer.SetPropertyBlock(block);
    }
}
