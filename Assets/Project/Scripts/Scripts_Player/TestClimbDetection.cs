using UnityEngine;
using System.Collections;

public class TestClimbDetection : MonoBehaviour, IHandLedgeSource
{
    [SerializeField] private float detectionRadius = 0.45f;
    [SerializeField] private LayerMask obstacleLayer;
    [SerializeField] private float alignmentThreshold = 0f;
    [SerializeField] private PlayerPhysicsMovement playerMovement;
    [SerializeField] private float rotationDuration = 0.5f;
    [Header("UI")]
    public ClimbPromptUI climbPrompt;
    [Header("Input Buffer")]
    [SerializeField] private float inputBufferDuration = 0.7f;
    private Vector3 bufferedInputDirection;
    private float lastInputTime = -999f;
    [Header("Animation")]
    [SerializeField] private Animator animator;

    // Trajectoire du corps relevee dans le clip Climb (68 images), un point toutes les 4 images, unites du clip.
    // Le script place le corps ET l'image du clip : les mains restent plantees sur le rebord.
    public static readonly float[] ClipRise = { 0f, 0.05f, 0.21f, 0.40f, 0.60f, 0.81f, 0.99f, 1.15f, 1.26f, 1.34f, 1.40f, 1.46f, 1.51f, 1.55f, 1.58f, 1.58f, 1.54f, 1.38f };
    public static readonly float[] ClipForward = { 0f, -0.08f, -0.05f, 0.02f, 0.09f, 0.14f, 0.16f, 0.17f, 0.18f, 0.19f, 0.22f, 0.27f, 0.33f, 0.40f, 0.46f, 0.52f, 0.56f, 0.58f };
    public const float ClipSampleStep = 4f / 68f;
    [Header("Climb : calage sur le clip")]
    [Tooltip("Jusqu ou le clip Climb est joue (0.765 = image 53). Au-dela de 0.78, monter l Exit Time de la transition Climb vers Locomotion dans l Animator")]
    [Range(0.3f, 1f)] [SerializeField] private float clipEnd = 0.75f;
    [Tooltip("Distance du centre du joueur a la face au debut de la montee : plus petit = mains plus pres du mur")]
    [SerializeField] private float startDistance = 0.2f;
    private const float PastEdge = 0.05f;      // arrivee minimale au-dela du bord
    private Collider ignoredObstacle;

    [Header("Climb : mains sur le rebord (IK)")]
    [Tooltip("Hauteur du poignet au-dessus du dessus de l obstacle")]
    [SerializeField] private float handHeight = 0.04f;
    [Tooltip("Distance du poignet derriere l arete, sur le dessus de l obstacle")]
    [SerializeField] private float handInset = 0.2f;
    [Tooltip("Moments du clip ou les mains quittent le rebord : debut, fin du lacher")]
    [SerializeField] private Vector2 handReleaseWindow = new Vector2(0.27f, 0.75f);
    private Vector3 dbgFacePoint, dbgForward;
    private float dbgTopY, dbgClipTime = -1f;
    private float handReach = -1f; // 0 -> 1 pendant la rotation : les mains vont du bas au rebord

    private bool isClimbing = false;
    private PlayerLocalInput localInput;

    // Multi : input du joueur (PlayerLocalInput) s'il existe, sinon le singleton (solo inchange).
    private bool InputInteractPressed => localInput != null ? localInput.InteractPressed : PlayerInputManager.Instance.InteractPressed;

    void Start()
    {
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }
        if (animator != null)
        {
            ClimbHandIK handIK = animator.GetComponent<ClimbHandIK>();
            if (handIK == null) handIK = animator.gameObject.AddComponent<ClimbHandIK>();
            handIK.Register(this);
        }
        localInput = playerMovement != null ? playerMovement.GetComponent<PlayerLocalInput>() : null;
    }

    void Update()
    {
        if (isClimbing)
        {
            if (climbPrompt != null)
                climbPrompt.Hide();
            return;
        }

        if (playerMovement.grabState != PlayerPhysicsMovement.GrabState.None)
        {
            if (climbPrompt != null)
                climbPrompt.Hide();
            return;
        }

        // NOUVEAU : Empecher climb en chute
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb.linearVelocity.y < -0.05f) // Chute significative
        {
            if (climbPrompt != null)
                climbPrompt.Hide();
            return;
        }


        // 1. RECUPERER INPUT ET CALCULER DIRECTION
        Vector2 input = playerMovement.InputMove;

        // Check si on a une direction bufferee valide
        bool hasValidBuffer = (Time.time - lastInputTime) <= inputBufferDuration;

        // Si ni input actuel ni buffer valide, on sort
        if (input.magnitude < 0.1f && !hasValidBuffer)
        {
            if (climbPrompt != null)
                climbPrompt.Hide();
            return;
        }

        // Utiliser soit l'input actuel soit le buffer
        Vector3 inputDirection;
        if (input.magnitude > 0.1f)
        {
            // Calculer vraie direction basée sur input + caméra
            Vector3 camForward = Camera.main.transform.forward;
            Vector3 camRight = Camera.main.transform.right;
            camForward.y = 0f;
            camRight.y = 0f;
            camForward.Normalize();
            camRight.Normalize();

            inputDirection = (camForward * input.y + camRight * input.x).normalized;
        }
        else
        {
            inputDirection = bufferedInputDirection;
        }

        // 2. DETECTION OBSTACLE
        Collider[] hits = Physics.OverlapSphere(transform.position, detectionRadius, obstacleLayer);

        ClimbableObject bestMatch = null;
        Collider bestCollider = null;
        float bestAlignment = -1f;

        foreach (Collider hit in hits)
        {
            ClimbableObject climbable = hit.GetComponent<ClimbableObject>();
            if (climbable == null)
                continue;

            Vector3 toObstacle = DirectionToObstacle(hit);
            toObstacle.y = 0f;

            float alignment = Vector3.Dot(inputDirection, toObstacle);

            if (alignment > bestAlignment)
            {
                bestAlignment = alignment;
                bestMatch = climbable;
                bestCollider = hit;
            }
        }

        // 3. CHECK SI CLIMB POSSIBLE
        bool canClimb = (bestMatch != null && bestAlignment > alignmentThreshold);

        // 4. MEMORISER DANS BUFFER SI OBSTACLE DETECTE ET INPUT ACTUEL VALIDE
        if (canClimb && input.magnitude > 0.1f)
        {
            bufferedInputDirection = inputDirection;
            lastInputTime = Time.time;
        }

        // 5. AFFICHER/CACHER PROMPT
        if (climbPrompt != null)
        {
            if (canClimb)
                climbPrompt.Show();
            else
                climbPrompt.Hide();
        }

        // Si pas possible, stop ici
        if (!canClimb)
            return;

        // Si E pas presse, stop ici
        if (!InputInteractPressed)
            return;

        // === CLIMB DECLENCHE ===
        Debug.LogWarning("[Climb] E PRESSE - grabState = " + playerMovement.grabState);

        // Cacher prompt
        if (climbPrompt != null)
            climbPrompt.Hide();

        // Verification ClimbType
        if (bestMatch.climbType == null)
        {
            Debug.LogError("[CLIMB ERROR] " + bestMatch.name + " n'a pas de ClimbType SO assigne!");
            return;
        }

        float obstacleHeight = GetObstacleHeight(bestCollider);

        Vector3 toObstacleRay = DirectionToObstacle(bestCollider);

        // Recule le point de depart pour eviter de commencer dans le collider
        Vector3 rayOrigin = transform.position + Vector3.up * 0.5f - toObstacleRay * (detectionRadius * 0.5f); RaycastHit hitInfo;

        int humanLayer = LayerMask.NameToLayer("Human");
        int finalMask = obstacleLayer & ~(1 << humanLayer);

        Vector3 climbDirection = toObstacleRay;
        float faceDistance;

        // SphereCast au lieu de Raycast
        float castDistance = detectionRadius * 1.5f;
        float castRadius = 0.15f; // Hardcodé
        if (Physics.SphereCast(rayOrigin, castRadius, toObstacleRay, out hitInfo, castDistance, finalMask))
        {
            // NOUVEAU : Vérifier que c'est bien le BON obstacle
            if (hitInfo.collider != bestCollider)
            {
                Debug.LogWarning($"[CLIMB] SphereCast a touche {hitInfo.collider.name} au lieu de {bestCollider.name} - CLIMB ANNULE");
                Debug.DrawRay(rayOrigin, toObstacleRay * hitInfo.distance, Color.yellow, 2f);

                isClimbing = false;
                playerMovement.isClimbing = false;
                playerMovement.canMove = true;
                playerMovement.enabled = true;
                return;
            }

            Debug.DrawRay(rayOrigin, toObstacleRay * hitInfo.distance, Color.green, 2f);
            climbDirection = -hitInfo.normal;
            climbDirection.y = 0f;
            climbDirection.Normalize();
            faceDistance = Vector3.Dot(hitInfo.point - transform.position, climbDirection);
            dbgFacePoint = hitInfo.point; dbgForward = climbDirection; dbgTopY = bestCollider.bounds.max.y;
            Debug.Log("[CLIMB] Normale trouvee: " + hitInfo.normal);
        }
        else
        {
            Debug.DrawRay(rayOrigin, toObstacleRay * castDistance, Color.red, 2f);
            Debug.LogWarning("[CLIMB] SphereCast rate, CLIMB ANNULE");

            isClimbing = false;
            playerMovement.isClimbing = false;
            playerMovement.canMove = true;
            playerMovement.enabled = true;
            return;
        }

        float distance = bestMatch.climbType.moveDistanceForward;
        float height = obstacleHeight;

        isClimbing = true;
        playerMovement.isClimbing = true;
        playerMovement.canMove = false;
        playerMovement.ResetAllInputs();
        playerMovement.enabled = false;

        if (playerMovement.IsCrouching())
        {
            playerMovement.ExitCrouch();
        }

        StartCoroutine(RotateAndClimbCoroutine(climbDirection, faceDistance, height, distance, bestMatch.climbType, bestCollider));
    }
    private float GetObstacleHeight(Collider obstacleCollider)
    {
        float groundLevel = transform.position.y;
        float obstacleTop = obstacleCollider.bounds.max.y;
        return obstacleTop - groundLevel;
    }

    void ReEnableMovement()
    {
        playerMovement.canMove = true;
        Debug.Log("[CLIMB] Mouvement reactive");
    }

    private IEnumerator RotateAndClimbCoroutine(Vector3 targetDirection, float faceDistance, float height, float distance, ClimbType climbType, Collider obstacle)
    {
        Quaternion startRotation = transform.rotation;
        Quaternion targetRotation = Quaternion.LookRotation(targetDirection);
        float elapsed = 0f;

        Debug.Log("[CLIMB] Debut rotation vers: " + targetDirection);

        // Les mains se levent vers le rebord pendant la rotation ; ClimbCoroutine reprend le clip la ou il en est
        if (animator != null)
        {
            animator.SetFloat("SpeedX", 0f);
            animator.SetFloat("SpeedZ", 0f);
            animator.CrossFadeInFixedTime("Climb", 0.15f, 0, 0f);
        }

        // Toujours la meme distance a la face au debut de la montee
        Rigidbody rb = GetComponent<Rigidbody>();
        Vector3 fromPos = rb.position;
        Vector3 alignedPos = fromPos + targetDirection * (faceDistance - startDistance);
        // Le corps vient plus pres que la capsule ne le permet : contact avec cet obstacle coupe pendant tout le climb
        IgnoreObstacle(obstacle);

        while (elapsed < rotationDuration)
        {
            if (playerMovement.grabState != PlayerPhysicsMovement.GrabState.None)
            {
                Debug.LogWarning("[CLIMB] ANNULE - Player grabbed pendant la rotation!");
                RestoreObstacle();
                handReach = -1f;

                isClimbing = false;
                playerMovement.isClimbing = false;
                playerMovement.enabled = true;
                playerMovement.canMove = true;
                yield break;
            }

            elapsed += Time.deltaTime;
            float t = elapsed / rotationDuration;
            transform.rotation = Quaternion.Slerp(startRotation, targetRotation, t);
            handReach = Mathf.Clamp01(t);
            Vector3 slide = Vector3.Lerp(fromPos, alignedPos, t);
            rb.MovePosition(new Vector3(slide.x, rb.position.y, slide.z));
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            yield return null;
        }

        transform.rotation = targetRotation;
        Debug.Log("[CLIMB] Rotation terminee!");

        yield return StartCoroutine(ClimbCoroutine(height, distance, climbType, obstacle));
    }

    private IEnumerator ClimbCoroutine(float height, float distance, ClimbType climbType, Collider obstacle)
    {
        Rigidbody rb = GetComponent<Rigidbody>();
        bool isVault = climbType.isVault;
        float startY = transform.position.y;
        Vector3 startPos = transform.position;

        playerMovement.isImmuneToGrab = true;

        int playerLayer = gameObject.layer;
        int zombieLayer = LayerMask.NameToLayer("Zombie");
        if (isVault)
        {
            Physics.IgnoreLayerCollision(playerLayer, zombieLayer, true);
            Debug.Log("[CLIMB] Vault detecte - collisions zombies desactivees");
        }

        RigidbodyConstraints oldConstraints = rb.constraints;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        float clipDistance = startDistance + PastEdge;
        float extraDistance = Mathf.Max(0f, distance - clipDistance); // murets : le reste se fait en fin de geste
        Vector3 finalPos = startPos + Vector3.up * height + transform.forward * (clipDistance + extraDistance);
        float climbDuration = climbType.phase1Duration;
        float elapsed = 0f;

        float clipStart = 0f;
        if (animator != null && animator.GetCurrentAnimatorStateInfo(0).IsName("Climb"))
            clipStart = Mathf.Min(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 0.15f);
        float riseStart = SampleClip(ClipRise, clipStart);
        float riseEnd = SampleClip(ClipRise, clipEnd);
        float forwardStart = SampleClip(ClipForward, clipStart);
        float forwardEnd = SampleClip(ClipForward, clipEnd);

        // Un seul geste, pilote par phase1Duration (phase2Duration et le Speed de l'etat Climb ne jouent plus ici)
        while (elapsed < climbDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / climbDuration);
            float clipTime = Mathf.Lerp(clipStart, clipEnd, t);
            float up = (SampleClip(ClipRise, clipTime) - riseStart) / (riseEnd - riseStart);
            float forward = (SampleClip(ClipForward, clipTime) - forwardStart) / (forwardEnd - forwardStart);
            float extra = Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 0.4f);

            rb.MovePosition(startPos + Vector3.up * (height * up)
                            + transform.forward * (clipDistance * forward + extraDistance * extra));
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            if (animator != null)
                animator.Play("Climb", 0, clipTime);
            dbgClipTime = clipTime;
            yield return new WaitForFixedUpdate();
        }

        dbgClipTime = -1f;
        handReach = -1f;
        rb.MovePosition(finalPos);
        rb.linearVelocity = Vector3.zero;

        yield return new WaitForFixedUpdate(); // finalPos atteinte avant de retablir le contact
        RestoreObstacle();

        // Climb ne se quitte qu'a son Exit Time : fondu force pour ne pas courir en pose d'escalade
        if (animator != null && animator.GetCurrentAnimatorStateInfo(0).IsName("Climb"))
            animator.CrossFadeInFixedTime("Locomotion", 0.15f, 0);

        if (isVault)
        {
            Debug.Log("[CLIMB] VAULT detecte, attente descente...");

            float descenteTimer = 0f;
            float maxDescenteTime = 3f;

            while (Mathf.Abs(transform.position.y - startY) >= 0.2f && descenteTimer < maxDescenteTime)
            {
                descenteTimer += Time.deltaTime;
                yield return null;
            }

            if (descenteTimer >= maxDescenteTime)
            {
                Debug.LogWarning("[CLIMB] Timeout descente vault - forcage au sol");
            }

            Debug.Log("[CLIMB] Descente terminee!");
        }

        if (isVault)
        {
            Physics.IgnoreLayerCollision(playerLayer, zombieLayer, false);
            Debug.Log("[CLIMB] Collisions zombies reactivees");
        }

        rb.constraints = oldConstraints;
        playerMovement.enabled = true;
        playerMovement.isClimbing = false;

        playerMovement.isImmuneToGrab = false;

        ReEnableMovement();
        
        yield return new WaitUntil(() => !InputInteractPressed);

        isClimbing = false;
        Debug.Log("[CLIMB] Climb termine, E relache, pret pour prochain climb");
    }

    // Poids du blocage des mains (0 hors climb) : plein de la rotation jusqu au lacher
    public float HandPinWeight()
    {
        if (dbgClipTime < 0f) return handReach >= 0f ? 1f : 0f;
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(handReleaseWindow.x, handReleaseWindow.y, dbgClipTime));
    }

    // Avancee des mains vers le rebord pendant la rotation (1 une fois arrivees, -1 hors climb)
    public float HandReach() { return dbgClipTime >= 0f ? 1f : handReach; }

    // Point du rebord pour une main : ecart lateral de l anim garde, hauteur et profondeur calees sur l obstacle
    public Vector3 HandTargetOnLedge(Vector3 animatedHand)
    {
        Vector3 side = Vector3.Cross(Vector3.up, dbgForward).normalized;
        float lateral = Vector3.Dot(animatedHand - dbgFacePoint, side);
        return dbgFacePoint + side * lateral + dbgForward * handInset
               + Vector3.up * (dbgTopY + handHeight - dbgFacePoint.y);
    }

    // Direction horizontale vers le point de l obstacle le plus proche (pas son centre : sur un mur long,
    // le centre est loin sur le cote et le climb partait en biais, vers le milieu du mur)
    private Vector3 DirectionToObstacle(Collider obstacle)
    {
        bool canClosest = !(obstacle is MeshCollider mc) || mc.convex;
        Vector3 closest = canClosest ? obstacle.ClosestPoint(transform.position) : obstacle.ClosestPointOnBounds(transform.position);
        Vector3 dir = closest - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
        {
            dir = obstacle.bounds.center - transform.position; // deja dedans : ancien comportement
            dir.y = 0f;
        }
        return dir.normalized;
    }

    public static float SampleClip(float[] curve, float normalizedTime)
    {
        float index = Mathf.Clamp(normalizedTime / ClipSampleStep, 0f, curve.Length - 1);
        int i = Mathf.Min((int)index, curve.Length - 2);
        return Mathf.Lerp(curve[i], curve[i + 1], index - i);
    }

    private void IgnoreObstacle(Collider obstacle)
    {
        ignoredObstacle = obstacle;
        Physics.IgnoreCollision(GetComponent<CapsuleCollider>(), obstacle, true);
    }

    private void RestoreObstacle()
    {
        if (ignoredObstacle != null)
            Physics.IgnoreCollision(GetComponent<CapsuleCollider>(), ignoredObstacle, false);
        ignoredObstacle = null;
    }

    public bool IsClimbing()
    {
        return isClimbing;
    }

    public void CancelClimb()
    {
        if (!isClimbing)
            return;

        Debug.LogWarning("[CLIMB] CLIMB ANNULE par tir sentinelle!");

        StopAllCoroutines();
        RestoreObstacle();
        dbgClipTime = -1f; // mains liberees (ClimbHandIK)
        handReach = -1f;

        // Arrêter l'animation si climb annulé
        if (animator != null)
        {
            animator.SetBool("DoClimb", false);
        }

        Rigidbody rb = GetComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezeRotation;

        playerMovement.enabled = true;
        playerMovement.isClimbing = false;
        playerMovement.canMove = true;

        isClimbing = false;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
    }
}