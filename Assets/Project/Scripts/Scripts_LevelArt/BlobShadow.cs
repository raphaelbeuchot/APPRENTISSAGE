using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Ombre en tache (blob) sous un personnage, projetee vers le bas par un Decal Projector URP :
/// elle epouse le relief (bord d'estrade, marche, rampe) au lieu de sauter d'une surface a l'autre.
/// Un raycast vers le bas (layers Ground + Obstacle par defaut) mesure seulement la hauteur :
/// l'ombre retrecit et palit en l'air, et disparait en douceur au-dessus du vide ou a la mort.
/// Le projecteur est un objet separe (pas un enfant) : il ne tourne pas avec le perso.
/// Prerequis : Renderer Feature "Decal" sur PC_Renderer ; materiau sur un shader Decal (Shader Graph, cible Decal).
/// Setup : sur la racine du personnage (prefab Player).
/// </summary>
public class BlobShadow : MonoBehaviour
{
    [Tooltip("Materiau de l'ombre : shader de type Decal (Shader Graph, cible Decal)")]
    [SerializeField] private Material shadowMaterial;
    [Tooltip("Surfaces qui comptent pour mesurer la hauteur (le decal, lui, se pose sur tout)")]
    [SerializeField] private LayerMask surfaceLayers = 0;

    [Header("Forme")]
    [Tooltip("A l'arret : largeur de l'ombre au sol, de l'epaule gauche a la droite du perso (m)")]
    [UnityEngine.Serialization.FormerlySerializedAs("size")]
    [SerializeField] private float sizeX = 0.8f;
    [Tooltip("A l'arret : longueur de l'ombre au sol, de l'avant a l'arriere du perso (m). Differente de Size X = ellipse")]
    [SerializeField] private float sizeZ = 0.8f;
    [Tooltip("En marche : largeur minimale de l'ombre (m), elle oscille entre Min et Max a chaque pas")]
    [SerializeField] private float moveSizeXMin = 0.35f;
    [Tooltip("En marche : largeur maximale de l'ombre (m)")]
    [SerializeField] private float moveSizeXMax = 0.45f;
    [Tooltip("Oscillations de largeur par boucle de l'anim de marche (2 = une par pas)")]
    [SerializeField] private float stepsPerCycle = 2f;
    [Tooltip("Decalage de l'oscillation dans le cycle (0-1) : pour caler la largeur max sur la pose des pieds")]
    [Range(0f, 1f)] [SerializeField] private float stepPhaseOffset = 0f;
    [Tooltip("En marche : longueur de l'ombre (m)")]
    [SerializeField] private float moveSizeZ = 0.6f;
    [Tooltip("Vitesse de marche (lue dans l'Animator, SpeedX / SpeedZ) a partir de laquelle l'ombre a sa taille en marche. Voir Debug Anim Speed")]
    [SerializeField] private float speedForFullMove = 3f;
    [Tooltip("Taille de l'ombre juste avant de disparaitre, relative au diametre (0.4 = 40 %)")]
    [Range(0f, 1f)] [SerializeField] private float minScale = 0.4f;
    [Tooltip("Opacite au sol")]
    [Range(0f, 1f)] [SerializeField] private float maxOpacity = 0.6f;
    [Tooltip("Hauteur au-dessus de la surface (m) ou l'ombre a disparu")]
    [SerializeField] private float fadeHeight = 3f;
    [Tooltip("Temps de lissage de la taille et de l'opacite (s) : evite les sauts en montant sur une estrade ou au bord du vide")]
    [SerializeField] private float smoothTime = 0.08f;
    [Tooltip("Decalage de l'ombre dans le monde (m), en X et Z : compense l'angle de la camera (ex. Z negatif)")]
    [SerializeField] private Vector2 worldOffset = Vector2.zero;

    // Reglages figes (valeurs validees sur le prefab Player le 2026-11-29)
    // Haut de la boite au-dessus des pieds (m) : plus haut, l'ombre monte sur les marches mais salit les tibias
    private const float topMargin = 0.02f;
    // Profondeur de la boite sous les pieds (m) : au moins Fade Height, sinon l'ombre est coupee en plein saut
    private const float depthBelowFeet = 3.5f;
    // Profondeur de la boite sous la surface trouvee par le raycast (m) : l'ombre deborde encore sur une marche
    // ou un bord d'estrade, mais n'atteint plus un etage du dessous (2026-12-03, AcidFloor I)
    private const float depthBelowSurface = 0.6f;
    // Angles de surface (degres, 0 = sol plat) du debut et de la fin de l'effacement : murs, flancs
    private const float startAngleFade = 40f;
    private const float endAngleFade = 70f;
    // Pivot du Player = ses pieds (verifie : hauteur 0 au sol)
    private const float pivotAboveFeet = 0f;
    // Depart du raycast au-dessus du pivot, et longueur max sous les pieds (m)
    private const float rayStartOffset = 0.5f;
    private const float maxDistance = 20f;

    [Header("Debug")]
    [Tooltip("En jeu : vitesse de marche lue dans l'Animator (pour regler Speed For Full Move)")]
    [SerializeField] private float debugAnimSpeed;

    private static readonly int SpeedXId = Animator.StringToHash("SpeedX");
    private static readonly int SpeedZId = Animator.StringToHash("SpeedZ");
    private Animator animator;
    private static readonly int LocomotionId = Animator.StringToHash("Locomotion");
    private static readonly int CrouchLocomotionId = Animator.StringToHash("Crouch Locomotion");
    private float currentMove;
    private float moveVelocity;
    private float stepWave = 0.5f;
    private float stepWeight;
    private float stepWeightVelocity;
    private DecalProjector projector;
    private PlayerHealth health;
    private float currentOpacity;
    private float currentScale = 1f;
    private float opacityVelocity;
    private float scaleVelocity;

    private void Reset()
    {
        surfaceLayers = LayerMask.GetMask("Ground", "Obstacle");
    }

    private void Awake()
    {
        if (surfaceLayers.value == 0) surfaceLayers = LayerMask.GetMask("Ground", "Obstacle");
        health = GetComponentInParent<PlayerHealth>();
        animator = GetComponentInChildren<Animator>();

        GameObject go = new GameObject("BlobShadow_" + name);
        projector = go.AddComponent<DecalProjector>();
        if (shadowMaterial != null) projector.material = shadowMaterial;
        else Debug.LogWarning("[BlobShadow] Pas de materiau Decal sur " + name);
        projector.fadeFactor = 0f;
    }

    private void OnEnable()
    {
        // Repart de zero : l'ombre revient en fondu (ex. reapparition du perso apres les vagues de victoire)
        currentOpacity = 0f;
        opacityVelocity = 0f;
        if (projector != null)
        {
            projector.fadeFactor = 0f;
            projector.enabled = true;
        }
    }

    private void OnDisable()
    {
        if (projector != null) projector.enabled = false;
    }

    private void OnDestroy()
    {
        if (projector != null) Destroy(projector.gameObject);
    }

    private void LateUpdate()
    {
        if (projector == null) return;

        float feetY = transform.position.y - pivotAboveFeet;
        float targetOpacity = 0f;
        float targetScale = minScale;

        bool dead = health != null && health.IsDead();
        // Sans surface sous le perso (vide) : boite pleine profondeur, l'ombre y est de toute facon effacee
        float boxBelowFeet = depthBelowFeet;
        RaycastHit hit;
        Vector3 origin = transform.position + Vector3.up * rayStartOffset;
        if (!dead && Physics.Raycast(origin, Vector3.down, out hit, maxDistance + rayStartOffset + pivotAboveFeet, surfaceLayers, QueryTriggerInteraction.Ignore))
        {
            float height = Mathf.Max(0f, feetY - hit.point.y);
            float t = fadeHeight > 0f ? Mathf.Clamp01(height / fadeHeight) : 0f;
            targetOpacity = maxOpacity * (1f - t);
            targetScale = Mathf.Lerp(1f, minScale, t);
            boxBelowFeet = Mathf.Min(depthBelowFeet, height + depthBelowSurface);
        }

        // Marche : vitesse d'intention envoyee a l'Animator (pas la vitesse physique : tapis, plateformes)
        float targetMove = 0f;
        float targetStepWeight = 0f;
        if (animator != null && animator.isActiveAndEnabled)
        {
            float speed = new Vector2(animator.GetFloat(SpeedXId), animator.GetFloat(SpeedZId)).magnitude;
            debugAnimSpeed = speed;
            targetMove = speedForFullMove > 0f ? Mathf.Clamp01(speed / speedForFullMove) : 0f;

            // Avancement de la boucle de marche (blend tree Locomotion / Crouch Locomotion du Base Layer)
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash == LocomotionId || state.shortNameHash == CrouchLocomotionId)
            {
                float phase = state.normalizedTime - Mathf.Floor(state.normalizedTime);
                stepWave = 0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * (phase * stepsPerCycle + stepPhaseOffset));
                targetStepWeight = 1f;
            }
            else targetStepWeight = 0f;
        }

        if (smoothTime > 0f)
        {
            currentMove = Mathf.SmoothDamp(currentMove, targetMove, ref moveVelocity, smoothTime);
            stepWeight = Mathf.SmoothDamp(stepWeight, targetStepWeight, ref stepWeightVelocity, smoothTime);
            currentOpacity = Mathf.SmoothDamp(currentOpacity, targetOpacity, ref opacityVelocity, smoothTime);
            currentScale = Mathf.SmoothDamp(currentScale, targetScale, ref scaleVelocity, smoothTime);
        }
        else
        {
            currentMove = targetMove;
            stepWeight = targetStepWeight;
            currentOpacity = targetOpacity;
            currentScale = targetScale;
        }

        // Boite : du haut (topMargin au-dessus des pieds) vers le bas, axe de projection = forward
        float depth = topMargin + boxBelowFeet;
        Transform p = projector.transform;
        p.position = new Vector3(transform.position.x + worldOffset.x, feetY + topMargin, transform.position.z + worldOffset.y);
        // Tourne avec le perso (lacet seulement) : Size X = largeur du perso, Size Z = sa longueur avant-arriere
        Vector3 facing = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (facing.sqrMagnitude < 0.0001f) facing = Vector3.forward;
        p.rotation = Quaternion.LookRotation(Vector3.down, facing);
        // Largeur en marche : oscille avec les pas dans la boucle de marche, milieu Min-Max ailleurs (dash, balai...)
        float moveX = Mathf.Lerp(0.5f * (moveSizeXMin + moveSizeXMax), Mathf.Lerp(moveSizeXMin, moveSizeXMax, stepWave), stepWeight);
        float sx = Mathf.Lerp(sizeX, moveX, currentMove);
        float sz = Mathf.Lerp(sizeZ, moveSizeZ, currentMove);
        projector.size = new Vector3(sx * currentScale, sz * currentScale, depth);
        projector.pivot = new Vector3(0f, 0f, depth * 0.5f);
        projector.fadeFactor = currentOpacity;
        projector.startAngleFade = startAngleFade;
        projector.endAngleFade = endAngleFade;
    }
}
