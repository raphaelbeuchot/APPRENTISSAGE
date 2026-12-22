using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;
using System.Collections;

[RequireComponent(typeof(PlayerHealth))]
public class PlayerPitInteractable : MonoBehaviour, IPitInteractable, IHandLedgeSource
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
    [Tooltip("Duree de la rotation vers le bord au debut de la sortie (secondes)")]
    public float exitRotationDuration = 0.1f;
    [Tooltip("Distance du centre du joueur a la face du bord au debut de la montee : plus petit = mains plus pres du bord")]
    public float exitStartDistance = 0.2f;
    [Tooltip("Duree de la montee (secondes) : le clip ExitPit est joue jusqu a Exit Clip End pendant ce temps")]
    public float climbOutDuration = 1f;
    [Tooltip("Jusqu ou le clip ExitPit est joue (0.75 = comme le climb)")]
    [Range(0.3f, 1f)] public float exitClipEnd = 0.75f;
    [Tooltip("Avancee totale du corps pendant la sortie, depuis le debut de la montee (metres)")]
    public float climbOutDistance = 0.5f;

    [Header("Exit Settings : mains sur le bord (IK)")]
    [Tooltip("Hauteur des poignets au-dessus du sol du bord (metres)")]
    public float exitHandHeight = 0.04f;
    [Tooltip("Profondeur des mains sur le bord, depuis l arete (metres)")]
    public float exitHandInset = 0.2f;
    [Tooltip("Fenetre du clip ExitPit ou les mains lachent le bord (debut, fin)")]
    public Vector2 exitHandReleaseWindow = new Vector2(0.27f, 0.75f);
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
    private Collider lastPitWallCollider;
    private const float ExitPastEdge = 0.05f; // avancee minimale au-dela du bord pendant le clip
    // Mains pendant la sortie (lus par ClimbHandIK)
    private float exitHandReach = -1f;    // approche des mains pendant la rotation, -1 hors sortie
    private float exitClipTime = -1f;     // image du clip pendant la montee, -1 sinon
    private Vector3 exitFacePoint, exitForward;
    private float exitTopY;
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
        if (animator != null)
        {
            // Mains sur le bord pendant la sortie (script partage avec le climb, reglages propres a la sortie)
            ClimbHandIK handIK = animator.GetComponent<ClimbHandIK>();
            if (handIK == null) handIK = animator.gameObject.AddComponent<ClimbHandIK>();
            handIK.Register(this);
        }
        localInput = GetComponent<PlayerLocalInput>();

        if (capsuleCollider != null)
            characterCenterHeight = capsuleCollider.height / 2f;
    }

    // Une sortie coupee net (objet desactive : la coroutine meurt) ne doit pas laisser les mains collees au bord
    void OnDisable()
    {
        exitHandReach = -1f;
        exitClipTime = -1f;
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
            lastPitWallCollider = collision.collider;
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

        // Bord : distance a la face et collider du mur (ignore pendant la sortie : le corps passe plus pres
        // du mur que le rayon de la capsule, comme le climb)
        float radius = capsuleCollider != null ? capsuleCollider.radius : 0.3f;
        float faceDistance = radius;
        Collider wall = lastPitWallCollider;
        RaycastHit faceHit;
        if (Physics.Raycast(transform.position + Vector3.up * 0.3f, exitDirection, out faceHit, 1f,
                            LayerMask.GetMask("PitWall", "Ground")))
        {
            faceDistance = faceHit.distance;
            wall = faceHit.collider;
        }
        exitFacePoint = transform.position + exitDirection * faceDistance;
        exitForward = exitDirection;
        // Sans mur a ignorer, ne pas s'en approcher plus que la capsule ne le permet
        float startDistance = wall != null ? exitStartDistance : Mathf.Max(exitStartDistance, radius);
        if (wall != null && capsuleCollider != null)
            Physics.IgnoreCollision(capsuleCollider, wall, true);

        Vector3 rayOrigin = transform.position + exitDirection * 0.5f + Vector3.up * 2f;
        RaycastHit groundHit;
        float detectedGroundY = transform.position.y;
        if (Physics.Raycast(rayOrigin, Vector3.down, out groundHit, 5f, LayerMask.GetMask("Ground")))
            detectedGroundY = groundHit.point.y;
        else
            Debug.LogWarning("[ClimbOut] Ground raycast MISSED");
        exitTopY = detectedGroundY;
        exitHandReach = 0f;

        if (animator != null)
        {
            // PlayerPhysicsMovement est desactive : sans ca, Locomotion garderait les vitesses de course
            animator.SetFloat("SpeedX", 0f);
            animator.SetFloat("SpeedZ", 0f);
            animator.ResetTrigger("ExitPit");
            animator.ResetTrigger("ExitDone");
            animator.CrossFadeInFixedTime("ExitPit", 0.15f, 0, 0f);
        }

        // Phase 1 : rotation progressive vers le bord + glissade a la bonne distance de la face
        Vector3 slideFrom = transform.position;
        Vector3 slideTo = slideFrom + exitDirection * (faceDistance - startDistance);
        Quaternion rotFrom = transform.rotation;
        Quaternion rotTo = exitDirection != Vector3.zero ? Quaternion.LookRotation(exitDirection) : rotFrom;
        float elapsedTime = 0f;
        while (elapsedTime < exitRotationDuration)
        {
            elapsedTime += Time.fixedDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsedTime / exitRotationDuration);
            exitHandReach = Mathf.Clamp01(elapsedTime / exitRotationDuration);
            transform.rotation = Quaternion.Slerp(rotFrom, rotTo, t); // comme le climb (rotation gelee sur le Rigidbody)
            rb.MovePosition(Vector3.Lerp(slideFrom, slideTo, t));
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            yield return new WaitForFixedUpdate();
        }
        transform.rotation = rotTo;
        rb.MovePosition(slideTo);
        exitHandReach = 1f;

        // Phase 2 : montee, le corps suit la trajectoire du clip ExitPit (meme mouvement que le clip du climb,
        // releve dans TestClimbDetection) : le clip est joue image par image, cale sur le corps
        Vector3 startPos = slideTo;
        Vector3 forward = rotTo * Vector3.forward;
        float climbHeight = detectedGroundY - startPos.y;
        float clipDistance = startDistance + ExitPastEdge;
        float extraDistance = Mathf.Max(0f, climbOutDistance - clipDistance); // le reste se fait en fin de geste
        Vector3 finalPos = startPos + Vector3.up * climbHeight + forward * (clipDistance + extraDistance);

        float clipStart = 0f;
        if (animator != null && animator.GetCurrentAnimatorStateInfo(0).IsName("ExitPit"))
            clipStart = Mathf.Min(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 0.15f);
        float riseStart = TestClimbDetection.SampleClip(TestClimbDetection.ClipRise, clipStart);
        float riseEnd = TestClimbDetection.SampleClip(TestClimbDetection.ClipRise, exitClipEnd);
        float forwardStart = TestClimbDetection.SampleClip(TestClimbDetection.ClipForward, clipStart);
        float forwardEnd = TestClimbDetection.SampleClip(TestClimbDetection.ClipForward, exitClipEnd);

        elapsedTime = 0f;
        while (elapsedTime < climbOutDuration)
        {
            elapsedTime += Time.fixedDeltaTime;
            float t = Mathf.Clamp01(elapsedTime / climbOutDuration);
            float clipTime = Mathf.Lerp(clipStart, exitClipEnd, t);
            float up = (TestClimbDetection.SampleClip(TestClimbDetection.ClipRise, clipTime) - riseStart) / (riseEnd - riseStart);
            float ahead = (TestClimbDetection.SampleClip(TestClimbDetection.ClipForward, clipTime) - forwardStart) / (forwardEnd - forwardStart);
            float extra = Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 0.4f);

            rb.MovePosition(startPos + Vector3.up * (climbHeight * up)
                            + forward * (clipDistance * ahead + extraDistance * extra));
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            if (animator != null)
                animator.Play("ExitPit", 0, clipTime);
            exitClipTime = clipTime;
            yield return new WaitForFixedUpdate();
        }
        exitClipTime = -1f;
        exitHandReach = -1f;
        rb.MovePosition(finalPos);
        rb.linearVelocity = Vector3.zero;

        yield return new WaitForFixedUpdate(); // finalPos atteinte avant de retablir le contact avec le mur
        if (wall != null && capsuleCollider != null)
            Physics.IgnoreCollision(capsuleCollider, wall, false);

        // Retour direct a la marche (plus d'attente en haut ni de pas simule)
        if (animator != null)
        {
            // Plus de nage : sinon Locomotion repartirait aussitot vers Swim (IsSwimming ne retombe qu a la
            // sortie du volume d eau), d ou une pose de nage eclair a la fin de la sortie
            SetSwimAnimation(false);
            animator.CrossFadeInFixedTime("Locomotion", 0.15f, 0);
        }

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

    // Mains sur le bord (IHandLedgeSource, lu par ClimbHandIK) : memes regles que le climb
    public float HandPinWeight()
    {
        if (exitClipTime < 0f) return exitHandReach >= 0f ? 1f : 0f;
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(exitHandReleaseWindow.x, exitHandReleaseWindow.y, exitClipTime));
    }

    public float HandReach() { return exitClipTime >= 0f ? 1f : exitHandReach; }

    // Ecart lateral de l anim garde, hauteur et profondeur calees sur le bord
    public Vector3 HandTargetOnLedge(Vector3 animatedHand)
    {
        Vector3 side = Vector3.Cross(Vector3.up, exitForward).normalized;
        float lateral = Vector3.Dot(animatedHand - exitFacePoint, side);
        return exitFacePoint + side * lateral + exitForward * exitHandInset
               + Vector3.up * (exitTopY + exitHandHeight - exitFacePoint.y);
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