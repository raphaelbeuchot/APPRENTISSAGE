using System.Collections;
using UnityEngine;

public class PlayerDetectionFeedback : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private AudioClip detectionSound;

    [Header("Shot Flash Settings")]
    [SerializeField] private float shotFlashDuration = 0.4f;

    [Header("Hit Flash Settings (coup de Hitter)")]
    [Tooltip("Duree de la silhouette rouge. 0.55 = flash (0.15) + fondu (0.4) du pip de PlayerHealthUI.")]
    [SerializeField] private float hitFlashDuration = 0.55f;

    [Header("Silhouette Materials")]
    [SerializeField] private Material whiteMaterial;
    [SerializeField] private Material redMaterial;
    [SerializeField] private Material brightEyesMaterial;

    private SkinnedMeshRenderer[] playerMeshRenderers;
    private Material[][] originalMaterials;
    private Animator animator;

    // Etat de jeu, jamais sauvegarde : une valeur "true" enregistree dans le prefab Player faisait demarrer
    // chaque niveau "deja detecte" (silhouette blanche au premier rafraichissement, ex. BrightEyes, 2026-10-12)
    [System.NonSerialized]
    public bool isCurrentlyDetected = false;
    private bool isDetectedByBrightEyes = false;

    private AudioSource audioSource;

    // Flash rouge du coup recu, suivi a part pour pouvoir le couper (mort, desactivation) sans rester en rouge
    private Coroutine hitFlashCoroutine;
    private PlayerHealth playerHealth;

    void Awake()
    {
        playerHealth = GetComponent<PlayerHealth>();
    }

    void OnEnable()
    {
        if (playerHealth != null)
            playerHealth.OnDying += HandleDying;
    }

    void OnDisable()
    {
        if (playerHealth != null)
            playerHealth.OnDying -= HandleDying;
        // Desactive en plein flash : la coroutine meurt avec, on remet les materiaux d'origine
        if (hitFlashCoroutine != null)
        {
            hitFlashCoroutine = null;
            RestoreOriginalMaterials();
        }
    }

    void HandleDying(DeathCause _)
    {
        if (hitFlashCoroutine == null) return;
        StopCoroutine(hitFlashCoroutine);
        hitFlashCoroutine = null;
        RefreshSilhouette();
    }

    public void OnHitTaken()
    {
        if (playerHealth != null && playerHealth.IsDead()) return;
        // Etat HitTaken de PlayerAnimator : clip du tir de sentinelle, rythme cale sur le recul du coup (0.3 s)
        if (animator != null)
            animator.SetTrigger("HitTaken");
        if (hitFlashCoroutine != null)
            StopCoroutine(hitFlashCoroutine);
        hitFlashCoroutine = StartCoroutine(HitFlashCoroutine());
    }

    private IEnumerator HitFlashCoroutine()
    {
        SetAllRenderers(redMaterial);
        yield return new WaitForSeconds(hitFlashDuration);
        hitFlashCoroutine = null;
        RefreshSilhouette();
    }

    void Start()
    {
        GameManager gm = FindObjectOfType<GameManager>();
        if (gm != null)
            audioSource = gm.GetComponent<AudioSource>();

        playerMeshRenderers = GetComponentsInChildren<SkinnedMeshRenderer>();
        originalMaterials = new Material[playerMeshRenderers.Length][];
        for (int i = 0; i < playerMeshRenderers.Length; i++)
            originalMaterials[i] = playerMeshRenderers[i].materials;

        animator = GetComponentInChildren<Animator>();
        if (animator == null)
            Debug.LogWarning("[PlayerDetectionFeedback] Animator non trouve");
    }

    public void OnShotBySentinel()
    {
        StopAllCoroutines();
        hitFlashCoroutine = null;
        isCurrentlyDetected = false;
        if (animator != null)
            animator.SetTrigger("Shot");
        StartCoroutine(ShotFlashCoroutine());
    }
    public void OnShotBySentinelNoAnim()
    {
        isCurrentlyDetected = false;
        StartCoroutine(ShotFlashCoroutine());
    }
    private IEnumerator ShotFlashCoroutine()
    {
        SetAllRenderers(redMaterial);
        yield return new WaitForSeconds(shotFlashDuration);
        RefreshSilhouette();
    }

    public void OnShotBySentinelGroggy()
    {
        StartCoroutine(ShotFlashCoroutine());
    }

    public void OnDetected()
    {
        if (isCurrentlyDetected) return;
        isCurrentlyDetected = true;
        LevelStatsTracker.Instance?.RegisterDetection();
        if (audioSource != null && detectionSound != null)
            audioSource.PlayOneShot(detectionSound);
        RefreshSilhouette();
    }

    public void OnNoLongerDetected()
    {
        if (!isCurrentlyDetected) return;
        isCurrentlyDetected = false;
        RefreshSilhouette();
    }

    public void OnBrightEyesDetected()
    {
        if (isDetectedByBrightEyes) return;
        isDetectedByBrightEyes = true;
        RefreshSilhouette();
    }

    public void OnBrightEyesNoLongerDetected()
    {
        if (!isDetectedByBrightEyes) return;
        isDetectedByBrightEyes = false;
        RefreshSilhouette();
    }

    public void ResetForVictory()
    {
        StopAllCoroutines();
        hitFlashCoroutine = null;
        isCurrentlyDetected = false;
        isDetectedByBrightEyes = false;
        RestoreOriginalMaterials();
    }

    void RefreshSilhouette()
    {
        if (isCurrentlyDetected)
            SetAllRenderers(whiteMaterial);
        else if (isDetectedByBrightEyes)
            SetAllRenderers(brightEyesMaterial);
        else
            RestoreOriginalMaterials();
    }

    void SetAllRenderers(Material mat)
    {
        if (playerMeshRenderers == null || originalMaterials == null) return;
        for (int i = 0; i < playerMeshRenderers.Length; i++)
        {
            Material[] mats = new Material[originalMaterials[i].Length];
            for (int j = 0; j < mats.Length; j++)
                mats[j] = mat;
            playerMeshRenderers[i].materials = mats;
        }
    }

    void RestoreOriginalMaterials()
    {
        if (playerMeshRenderers == null || originalMaterials == null) return;
        for (int i = 0; i < playerMeshRenderers.Length; i++)
            playerMeshRenderers[i].materials = originalMaterials[i];
    }
}