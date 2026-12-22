using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;
using System.Collections;

[RequireComponent(typeof(PlayerHealth))]
public class PlayerPitInteractable : MonoBehaviour, IPitInteractable
{
    [Header("Pit Settings")]
    public float pitDamageMultiplier = 1f;

    private float lastClimbOutTime = -999f;
    private float climbOutCooldown = 1.5f;

    [Header("Character Dimensions")]
    public float characterCenterHeight = 1f;

    [Header("Water Settings")]
    [Tooltip("Profondeur de nage sous la surface (en metres)")]
    public float swimDepth = 0.3f;
    [Tooltip("Inclinaison du corps pendant la nage (degres, autour de X) : negatif = tete relevee, jambes plus bas")]
    public float swimTilt = -30f;
    [Tooltip("Duree de la mise en place de l inclinaison en entrant et sortant de l eau (secondes)")]
    public float swimTiltBlend = 0.25f;
    [Tooltip("Inclinaison du corps quand il fait du surplace dans l eau (degres)")]
    public float swimIdleTilt = -75f;
    [Tooltip("Profondeur sous la surface en surplace (metres), comme Swim Depth. Visuel seulement : la capsule reste a Swim Depth")]
    public float swimIdleDepth = 0.45f;
    [Tooltip("Vitesse du clip de nage en surplace (1 = vitesse normale). Demande le parametre Float SwimSpeed en multiplicateur de l etat Swim")]
    public float swimIdleSpeed = 0.4f;
    [Tooltip("Axe de rotation a la nage : 0 = autour du centre du joueur, 1 = autour de la tete (visuel seulement, la capsule ne bouge pas)")]
    [Range(0f, 1f)] public float swimHeadPivot = 1f;

    [Header("Exit Settings")]
    public KeyCode exitKey = KeyCode.E;
    [Tooltip("Duree de l'animation de sortie (en secondes)")]
    public float climbOutDuration = 1f;
    [Tooltip("Distance d'avancement lors de la sortie (en metres)")]
    public float climbOutDistance = 0.5f;
    [Tooltip("Hauteur maximale pour pouvoir sortir (en metres sous Y=0)")]
    public float maxClimbHeight = 1f;
    [Tooltip("Temps d'immunite apres sortie (pour eviter re-collision)")]
    public float exitImmunityDuration = 0.5f;

    // References
    private PlayerHealth playerHealth;
    private PlayerPhysicsMovement playerMovement;
    private CapsuleCollider capsuleCollider;
    private Rigidbody rb;
    private Animator animator;
    private PlayerLocalInput localInput;

    // Multi : input du joueur (PlayerLocalInput) s'il existe, sinon le singleton (solo inchange).
    private bool InputInteractPressed => localInput != null ? localInput.InteractPressed : PlayerInputManager.Instance.InteractPressed;

    // State - ancien systeme
    private bool isInPit = false;
    private bool isInWater = false;
    private bool isFloating = false;
    private bool isInShallowWater = false;
    private bool isClimbingOut = false;
    private bool hasExitImmunity = false;
    private PitZone currentPitZone;
    private PitFill currentPitFill;
    private float waterSurfaceY;
    private float targetFloatY;

    // State - spline systeme
    private SplinePitZone currentSplinePitZone;
    private bool isInSplinePit = false;
    private bool isInSplineFill = false;

    // Contenu de la fosse spline ou se trouve le joueur (null hors fosse). Lu par PlayerDeathCause.
    public PitContentType CurrentSplinePitContent =>
        isInSplinePit && currentSplinePitZone != null ? currentSplinePitZone.fillContentType : null;

    // Hauteur de la surface du contenu de la fosse spline courante. Lu par PlayerDeathCause (effets a la surface).
    public bool TryGetSplineFillSurfaceY(out float y)
    {
        y = 0f;
        if (!isInSplinePit || currentSplinePitZone == null) return false;
        y = GetSplineFillSurfaceHeight();
        return true;
    }

    // Wall contact detection (ancien systeme)
    private bool isCollidingWithPitWall = false;
    private Vector3 pitWallNormal;
    private float lastWallContactTime = -999f;
    private float wallContactPersistence = 0.2f;

    void Awake()
    {
        playerHealth = GetComponent<PlayerHealth>();
        playerMovement = GetComponent<PlayerPhysicsMovement>();
        capsuleCollider = GetComponent<CapsuleCollider>();
        rb = GetComponent<Rigidbody>();
        animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            // Inclinaison du corps a la nage : OnAnimatorIK n est appele que sur l objet de l Animator
            SwimBodyTilt tilt = animator.GetComponent<SwimBodyTilt>();
            if (tilt == null) tilt = animator.gameObject.AddComponent<SwimBodyTilt>();
            tilt.pit = this;
        }
        localInput = GetComponent<PlayerLocalInput>();

        if (capsuleCollider != null)
            characterCenterHeight = capsuleCollider.height / 2f;
    }

    void Update()
    {
        if (isClimbingOut) return;

        if (isInPit && InputInteractPressed)
            TryClimbOut();
    }

    void FixedUpdate()
    {
        if (!isInWater || isClimbingOut) return;
        if (!isInSplineFill && currentPitFill == null) return;

        if (isInSplineFill)
            waterSurfaceY = GetSplineFillSurfaceHeight();
        else
            waterSurfaceY = currentPitFill.GetFillSurfaceHeight();

        targetFloatY = waterSurfaceY - swimDepth;

        float playerY = transform.position.y;

        if (!isFloating && playerY <= targetFloatY)
            StartFloating();

        if (isFloating)
            MaintainFloating();
    }

    void OnCollisionStay(Collision collision)
    {
        if (collision.gameObject.layer == LayerMask.NameToLayer("PitWall"))
        {
            isCollidingWithPitWall = true;
            lastWallContactTime = Time.time;

            if (collision.contactCount > 0)
            {
                Vector3 avg = Vector3.zero;
                for (int i = 0; i < collision.contactCount; i++)
                    avg += collision.contacts[i].normal;
                avg.Normalize();
                pitWallNormal = avg;
            }
        }
    }

    void OnCollisionExit(Collision collision)
    {
        // Persistence geree par lastWallContactTime
    }

    private bool CanClimbOut(out float groundY)
    {
        if (isInSplinePit && currentSplinePitZone != null)
            groundY = currentSplinePitZone.transform.position.y;
        else
            groundY = currentPitZone != null ? currentPitZone.transform.position.y : 0f;

        if (capsuleCollider == null) return false;

        float feetY = transform.position.y - (capsuleCollider.height / 2f);

        if (isInWater || isInShallowWater)
        {
            float distanceFromGround = groundY - feetY;
            return distanceFromGround <= maxClimbHeight;
        }

        return feetY >= -maxClimbHeight && feetY <= 0f;
    }

    private void TryClimbOut()
    {
        if (Time.time - lastClimbOutTime < climbOutCooldown) return;
        if (isClimbingOut) return;
        // Pas de sortie pendant un dash : DashCoroutine continue de tourner meme composant desactive
        if (playerMovement != null && playerMovement.isDashing) return;
        // ExitPit n est atteignable que depuis Locomotion ou Swim (sortie de l eau) : pas de sortie pendant la fin du lunge,
        // un Shot, un StandUp, etc. (sinon la sortie se joue sans son anim)
        if (animator != null && (animator.IsInTransition(0) || !IsInExitableState()))
            return;

        if (!CanClimbOut(out float groundY)) return;

        // Spline : un mur PitWall touche a l'instant a la priorite (flancs d'une ile, comme dans l'ancien
        // systeme) ; sinon, direction vers le point le plus proche du contour de la fosse
        bool recentWallContact = Time.time - lastWallContactTime < wallContactPersistence;
        if (isInSplinePit && currentSplinePitZone != null && !recentWallContact)
        {
            SplineContainer sc = currentSplinePitZone.GetSplineContainer();
            if (sc != null)
            {
                float3 localPos = (float3)sc.transform.InverseTransformPoint(transform.position);
                SplineUtility.GetNearestPoint(sc.Spline, localPos, out float3 nearestLocal, out float t);
                Vector3 nearestWorld = sc.transform.TransformPoint((Vector3)nearestLocal);
                Vector3 toPlayer = transform.position - nearestWorld;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.001f)
                {
                    pitWallNormal = toPlayer.normalized;
                    isCollidingWithPitWall = true;
                    lastWallContactTime = Time.time;
                }
            }
        }

        // Check contact mur (avec persistence)
        bool hasWallContact = isCollidingWithPitWall ||
                              (Time.time - lastWallContactTime < wallContactPersistence);
        if (!hasWallContact) return;

        // Check input mouvement
        if (playerMovement != null)
        {
            Vector3 moveInput = playerMovement.GetMoveInput();
            if (moveInput.magnitude < 0.1f) return;
        }

        Vector3 exitDirection = -pitWallNormal;
        exitDirection.y = 0f;
        exitDirection.Normalize();

        // Raycast : bloquer si mur climbable
        Vector3 checkPosition = new Vector3(transform.position.x, 0.1f, transform.position.z);
        float rayDistance = 0.75f;
        Debug.DrawRay(checkPosition, exitDirection * rayDistance, Color.red, 2f);

        RaycastHit hit;
        if (Physics.Raycast(checkPosition, exitDirection, out hit, rayDistance, LayerMask.GetMask("Obstacle")))
        {
            ClimbableObject climbable = hit.collider.GetComponent<ClimbableObject>();
            if (climbable != null) return;
        }

        // Pas de sol devant (joueur trop loin du mur) : pas de sortie. Sinon la sortie se joue
        // a vide et ExitPit() marque le joueur hors du pit alors qu'il est encore au fond.
        Vector3 groundRayOrigin = transform.position + exitDirection * 0.5f + Vector3.up * 2f;
        if (!Physics.Raycast(groundRayOrigin, Vector3.down, 5f, LayerMask.GetMask("Ground")))
            return;

        StartCoroutine(ClimbOutAnimation(exitDirection, groundY));
    }

    private IEnumerator ClimbOutAnimation(Vector3 exitDirection, float groundY)
    {
        isClimbingOut = true;

        if (playerMovement != null)
        {
            playerMovement.enabled = false;
            playerMovement.canMove = false;
            playerMovement.ResetAllInputs();
        }

        RigidbodyConstraints oldConstraints = rb.constraints;
        rb.constraints = RigidbodyConstraints.FreezeRotation;

        exitDirection.y = 0f;
        if (exitDirection.sqrMagnitude > 0.01f)
            exitDirection.Normalize();

        if (exitDirection != Vector3.zero)
            transform.rotation = Quaternion.LookRotation(exitDirection);

        Vector3 rayOrigin = transform.position + exitDirection * 0.5f + Vector3.up * 2f;
        RaycastHit groundHit;
        float detectedGroundY = transform.position.y;
        if (Physics.Raycast(rayOrigin, Vector3.down, out groundHit, 5f, LayerMask.GetMask("Ground")))
        {
            detectedGroundY = groundHit.point.y;
            Debug.Log($"[ClimbOut] Ground hit: {groundHit.collider.name} at Y={detectedGroundY:F2}");
        }
        else
        {
            Debug.LogWarning("[ClimbOut] Ground raycast MISSED");
        }

        float climbHeight = detectedGroundY - transform.position.y;
        Vector3 startPos = transform.position;
        Vector3 topPos = startPos + Vector3.up * climbHeight;

        Debug.Log($"[ClimbOut] playerY={transform.position.y:F2} | detectedGroundY={detectedGroundY:F2} | climbHeight={climbHeight:F2}");
        Debug.Log($"[ClimbOut] pitWallNormal={pitWallNormal} | exitDirection={exitDirection}");
        Debug.Log($"[ClimbOut] startPos={startPos} | topPos={topPos}");

        // Phase 1 : montee verticale
        if (animator != null)
        {
            // PlayerPhysicsMovement est desactive : sans ca, Locomotion garderait les vitesses de course
            animator.SetFloat("SpeedX", 0f);
            animator.SetFloat("SpeedZ", 0f);
            // Un ExitDone reste en attente d'une sortie precedente ferait quitter ExitPit aussitot
            animator.ResetTrigger("ExitDone");
            animator.SetTrigger("ExitPit");
        }

        float tractionDuration = 0.6f;
        float elapsedTime = 0f;
        while (elapsedTime < tractionDuration)
        {
            elapsedTime += Time.fixedDeltaTime;
            float t = elapsedTime / tractionDuration;
            rb.MovePosition(Vector3.Lerp(startPos, topPos, t));
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            yield return new WaitForFixedUpdate();
        }
        rb.MovePosition(topPos);

        // Attente de la fin de l'anim ExitPit : le corps est maintenu en haut (sinon la gravite
        // le fait retomber dans le pit, il est encore au-dessus du vide). Timeout si l'anim ne
        // demarre jamais (ExitPit n'est atteignable que depuis Locomotion). Sortie anticipee si
        // l'anim est interrompue (Shot et Sweep partent de Any State).
        float maxAnimWait = 3f;
        float animWait = 0f;
        bool exitPitStarted = false;
        while (animWait < maxAnimWait && animator != null)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.IsName("ExitPit"))
            {
                exitPitStarted = true;
                if (state.normalizedTime >= 1f) break;
            }
            else if (exitPitStarted)
            {
                break;
            }

            animWait += Time.fixedDeltaTime;
            rb.MovePosition(topPos);
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            yield return new WaitForFixedUpdate();
        }
        if (animWait >= maxAnimWait)
            Debug.LogWarning("[ClimbOut] Timeout : l'anim ExitPit n'a pas ete jouee jusqu'au bout");

        // Retour en Locomotion avant le pas (sinon glissade figee sur la derniere image d'ExitPit)
        if (animator != null)
        {
            // Plus de nage : sinon Locomotion repartirait aussitot vers Swim (IsSwimming ne retombe qu a la
            // sortie du volume d eau), d ou une pose de nage eclair a la fin de la sortie
            SetSwimAnimation(false);
            animator.SetTrigger("ExitDone");
        }

        // Phase 2 : pas horizontal
        float stepDuration = 0.4f;
        float stepDistance = 0.5f;
        Vector3 finalPos = topPos + exitDirection * stepDistance;

        elapsedTime = 0f;
        while (elapsedTime < stepDuration)
        {
            elapsedTime += Time.fixedDeltaTime;
            float t = elapsedTime / stepDuration;
            rb.MovePosition(Vector3.Lerp(topPos, finalPos, t));
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            // Marche simulee pendant le pas (meme principe que TestClimbDetection)
            if (animator != null)
                animator.SetFloat("SpeedZ", 0.5f);
            yield return new WaitForFixedUpdate();
        }
        rb.MovePosition(finalPos);

        // Aucun trigger de sortie ne doit survivre a cette sortie
        if (animator != null)
        {
            animator.ResetTrigger("ExitPit");
            animator.ResetTrigger("ExitDone");
        }

        rb.constraints = oldConstraints;
        ExitPit();

        if (playerMovement != null)
        {
            playerMovement.enabled = true;
            playerMovement.canMove = true;
        }

        StartCoroutine(ExitImmunityCoroutine());
        isClimbingOut = false;
        lastClimbOutTime = Time.time;
    }

    private IEnumerator ExitImmunityCoroutine()
    {
        hasExitImmunity = true;
        yield return new WaitForSeconds(exitImmunityDuration);
        hasExitImmunity = false;

        if (currentPitZone != null)
            OnEnterPit(currentPitZone);
    }

    private void ExitPit()
    {
        // Ancien systeme : nettoyer PitFillDamageController
        if (currentPitZone != null)
        {
            PitFill pitFill = currentPitZone.GetComponent<PitFill>();
            if (pitFill != null)
            {
                PitFillDamageController damageController = pitFill.GetComponent<PitFillDamageController>();
                if (damageController != null)
                    damageController.ForceRemoveEntity(gameObject);
            }
        }

        // Spline systeme : nettoyer fill state
        if (isInSplineFill)
        {
            isInSplineFill = false;
            if (isInShallowWater) isInShallowWater = false;
            if (isInWater) ExitWater();
        }

        if (isInShallowWater)
            isInShallowWater = false;

        if (isInWater)
            ExitWater();

        if (playerMovement != null)
            playerMovement.RemoveWaterSlowdown();

        isCollidingWithPitWall = false;
        lastWallContactTime = -999f;

        isInPit = false;
        isInSplinePit = false;
        currentPitZone = null;
        currentSplinePitZone = null;
        currentPitFill = null;
    }

    // =====================================================
    // SPLINE PIT API
    // =====================================================

    public void OnEnterSplinePit(SplinePitZone zone)
    {
        if (hasExitImmunity)
        {
            isInPit = true;
            isInSplinePit = true;
            currentSplinePitZone = zone;
            return;
        }

        isInPit = true;
        isInSplinePit = true;
        currentSplinePitZone = zone;

        if (playerMovement != null && playerMovement.IsCrouching())
            playerMovement.ExitCrouch();

        Debug.Log("[PlayerPit] Entered spline pit: " + zone.name);
    }

    public void OnExitSplinePit()
    {
        if (isClimbingOut) return;
        ExitPit();
        Debug.Log("[PlayerPit] Exited spline pit");
    }

    public void OnEnterSplineFill(SplinePitZone zone)
    {
        if (isInSplineFill) return;

        isInSplineFill = true;
        currentSplinePitZone = zone;

        bool isShallow = zone.fillLevel <= 1.0f;

        if (isShallow)
        {
            isInShallowWater = true;
            isInWater = false;
            isFloating = false;
            SetSwimAnimation(false);
            if (playerMovement != null && zone.fillContentType != null)
                playerMovement.ApplyWaterSlowdown(zone.fillContentType.swimSpeedMultiplier);
            Debug.Log("[PlayerPit] Spline shallow water - slowdown applied");
        }
        else
        {
            isInShallowWater = false;
            isInWater = true;

            waterSurfaceY = GetSplineFillSurfaceHeight();
            targetFloatY = waterSurfaceY - swimDepth;

            if (transform.position.y <= targetFloatY)
            {
                StartFloating();
                transform.position = new Vector3(transform.position.x, targetFloatY, transform.position.z);
            }

            Debug.Log("[PlayerPit] Spline deep water - swim mode activated");
        }
    }

    public void OnExitSplineFill()
    {
        if (!isInSplineFill) return;

        isInSplineFill = false;

        if (isInShallowWater)
            isInShallowWater = false;

        if (isInWater)
            ExitWater();

        if (playerMovement != null)
            playerMovement.RemoveWaterSlowdown();

        Debug.Log("[PlayerPit] Exited spline fill");
    }

    private float GetSplineFillSurfaceHeight()
    {
        if (currentSplinePitZone == null) return 0f;
        return currentSplinePitZone.transform.position.y
               - currentSplinePitZone.GetDepth()
               + currentSplinePitZone.fillLevel;
    }

    // =====================================================
    // ANCIEN SYSTEME
    // =====================================================

    public void OnEnterPit(PitZone pitZone)
    {
        if (hasExitImmunity)
        {
            isInPit = true;
            currentPitZone = pitZone;
            return;
        }

        isInPit = true;
        currentPitZone = pitZone;

        if (playerMovement != null && playerMovement.IsCrouching())
        {
            playerMovement.ExitCrouch();
            Debug.Log("[PlayerPit] Crouch cancelled by pit entry");
        }

        PitFill pitFill = pitZone.GetComponent<PitFill>();
        if (pitFill == null)
            pitFill = pitZone.GetComponentInChildren<PitFill>();

        if (pitFill != null && pitFill.fillType != null &&
            pitFill.fillType.category == PitContentType.ContentCategory.Water)
        {
            currentPitFill = pitFill;

            float fillHeight = pitFill.GetFillHeightMeters();
            bool isShallow = fillHeight <= 1.0f;

            if (isShallow)
            {
                isInShallowWater = true;
                isInWater = false;
                isFloating = false;
                SetSwimAnimation(false);
                if (playerMovement != null)
                    playerMovement.ApplyWaterSlowdown(pitFill.fillType.swimSpeedMultiplier);
            }
            else
            {
                isInShallowWater = false;
                isInWater = true;

                waterSurfaceY = pitFill.GetFillSurfaceHeight();
                targetFloatY = waterSurfaceY - swimDepth;

                if (transform.position.y <= targetFloatY)
                {
                    StartFloating();
                    transform.position = new Vector3(transform.position.x, targetFloatY, transform.position.z);
                }
            }
        }
    }

    public void OnExitPit(PitZone pitZone)
    {
        // Compatibilite IPitInteractable
    }

    private void StartFloating()
    {
        isFloating = true;
        SetSwimAnimation(true);

        if (rb != null)
        {
            Vector3 vel = rb.linearVelocity;
            vel.y = 0f;
            rb.linearVelocity = vel;
            rb.useGravity = false;
        }

        if (playerMovement != null)
        {
            PitContentType contentType = null;
            if (isInSplineFill && currentSplinePitZone != null)
                contentType = currentSplinePitZone.fillContentType;
            else if (currentPitFill != null)
                contentType = currentPitFill.fillType;

            if (contentType != null)
                playerMovement.ApplyWaterSlowdown(contentType.swimSpeedMultiplier);
        }
    }

    private void MaintainFloating()
    {
        if (rb == null) return;

        Vector3 pos = transform.position;
        pos.y = targetFloatY;
        transform.position = pos;

        Vector3 vel = rb.linearVelocity;
        vel.y = 0f;
        rb.linearVelocity = vel;
    }

    private void ExitWater()
    {
        if (!isInWater) return;

        isInWater = false;
        isFloating = false;
        SetSwimAnimation(false);

        if (playerMovement != null)
            playerMovement.RemoveWaterSlowdown();

        if (rb != null)
            rb.useGravity = true;

        currentPitFill = null;
    }

    // Anim de nage : suit le mode flottant (eau profonde). Remise a faux a la sortie de l eau seulement,
    // pas a l appui de sortie : Swim part directement vers ExitPit
    private void SetSwimAnimation(bool swimming)
    {
        if (animator != null)
            animator.SetBool("IsSwimming", swimming);
    }

    private bool IsInExitableState()
    {
        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        return state.IsName("Locomotion") || state.IsName("Swim");
    }

    public void TakePitDamage(float damage, PitDamageType damageType)
    {
        if (!CanTakePitDamage()) return;
        float finalDamage = damage * pitDamageMultiplier;
        playerHealth.TakeDamage(finalDamage);
    }

    public bool CanTakePitDamage()
    {
        if (playerHealth == null) return false;
        return !playerHealth.IsDead();
    }

    public Vector3 GetCharacterCenter()
    {
        return transform.position + Vector3.up * characterCenterHeight;
    }

    public GameObject GetGameObject()
    {
        return gameObject;
    }

    // Multi : au respawn, le collider est coupe pendant le ragdoll donc OnTriggerExit ne part pas forcement.
    // Remet a zero l'etat pit/eau (comme une sortie normale) plutot que de le laisser perimer sur l'objet reutilise.
    public void ResetPitState()
    {
        if (isClimbingOut) return;
        ExitPit();
    }

    public bool IsClimbingOut() { return isClimbingOut; }
    public bool IsInPit() { return isInPit; }
    public bool IsInWater() { return isInWater; }
    public bool IsInAnyWater() { return isInWater || isInShallowWater; }
    public PitZone GetCurrentPitZone() { return currentPitZone; }
}