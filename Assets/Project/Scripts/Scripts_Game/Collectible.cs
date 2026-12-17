using UnityEngine;

// Secret a ramasser (boite de cereales...). Compte pour la partie seulement si le joueur atteint la porte
// (CollectibleManager.ConfirmRunCollectibles) ; mort avant = perdu.
// L'identifiant est genere tout seul a la sauvegarde de la scene (Editor/CollectibleIdAssigner) : ne pas le taper.
public class Collectible : MonoBehaviour
{
    [Tooltip("Genere tout seul a la sauvegarde de la scene, unique dans la scene (une copie Ctrl+D se refait le sien)")]
    public string collectibleID;
    [Header("Feedback")]
    public AudioClip collectSound;
    public GameObject collectParticlesPrefab;
    [Header("Animation")]
    public float rotationSpeed = 90f;
    [Header("References")]
    public ParticleSystem idleParticles;
    private bool collected = false;

    void Start()
    {
        if (string.IsNullOrEmpty(collectibleID))
            Debug.LogWarning("[Collectible] ID vide sur " + gameObject.name + " : sauvegarder la scene pour le generer.");
    }

    void Update()
    {
        transform.Rotate(0f, rotationSpeed * Time.deltaTime, 0f);
    }

    void OnTriggerEnter(Collider other)
    {
        if (collected) return;
        if (other.gameObject.layer != LayerMask.NameToLayer("Human")) return;
        Collect();
    }

    void Collect()
    {
        collected = true;
        CollectibleManager.GetOrCreate().CollectThisRun(collectibleID);
        CollectibleManager.GetOrCreate().PlayCollectSound(collectSound);
        CommentPanel.Show("comment.secret");
        if (idleParticles != null)
            idleParticles.Stop();
        if (collectParticlesPrefab != null)
            Instantiate(collectParticlesPrefab, transform.position, Quaternion.identity);
        Destroy(transform.parent.gameObject);
    }
}
