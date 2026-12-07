using UnityEngine;

// Coin Race : piece ramassable au sol. Meme detection que KeyCollectible (layer Human),
// mais credite le PlayerCoinWallet du joueur touche au lieu de debloquer une porte.
[RequireComponent(typeof(Collider))]
public class CoinPickup : MonoBehaviour
{
    [SerializeField] private int value = 1;

    [Header("Feedback")]
    [SerializeField] private AudioClip collectSound;
    [SerializeField] private GameObject collectParticlesPrefab;

    [Header("Animation")]
    [SerializeField] private float rotationSpeed = 90f;

    private bool collected;
    // Vrai tant que la valeur de cette piece est comptee dans AvailableCoins
    private bool counted;

    // Somme des valeurs des pieces au sol, ramassables maintenant (toutes scenes confondues : une piece
    // detruite au dechargement se retire seule). Lu par CoinCounterUI pour dessiner les trous.
    public static int AvailableCoins { get; private set; }

    private void OnEnable()
    {
        if (collected) return;
        AvailableCoins += value;
        counted = true;
    }

    private void OnDisable()
    {
        Uncount();
    }

    private void Uncount()
    {
        if (!counted) return;
        AvailableCoins -= value;
        counted = false;
    }

    // Permet au tas de pieces largue a la mort (PlayerCoinWallet) de porter un montant
    // different de la valeur par defaut du prefab (value, utilisee par le spawn normal).
    public void SetValue(int amount)
    {
        if (counted) AvailableCoins += amount - value;
        value = amount;
    }

    private void Start()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void Update()
    {
        transform.Rotate(0f, rotationSpeed * Time.deltaTime, 0f);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected) return;
        if (other.gameObject.layer != LayerMask.NameToLayer("Human")) return;

        PlayerCoinWallet wallet = other.GetComponentInParent<PlayerCoinWallet>();
        if (wallet == null) return;

        Collect(wallet);
    }

    private void Collect(PlayerCoinWallet wallet)
    {
        collected = true;
        // Tout de suite, pas au Destroy de fin de frame : sinon une frame ou la piece compte deux fois (au sol + dans le wallet)
        Uncount();

        wallet.AddCoins(value);

        if (collectParticlesPrefab != null)
            Instantiate(collectParticlesPrefab, transform.position, Quaternion.identity);

        if (collectSound != null)
        {
            GameObject tempAudio = new GameObject("TempAudio_CoinCollect");
            tempAudio.transform.position = transform.position;
            AudioSource tempAS = tempAudio.AddComponent<AudioSource>();
            tempAS.clip = collectSound;
            tempAS.spatialBlend = 0f;
            tempAS.Play();
            Destroy(tempAudio, collectSound.length + 0.1f);
        }

        Destroy(gameObject);
    }
}
