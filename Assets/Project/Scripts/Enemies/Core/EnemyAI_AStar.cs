using UnityEngine;
using System.Collections;
using Pathfinding;

[RequireComponent(typeof(Rigidbody))]
public class EnemyAI_AStar : MonoBehaviour
{

    private bool hasCalculatedAnticipatedPosition = false;
    private Vector3 lastChaseDirection = Vector3.zero;
    private bool isLookingAround = false;
    private bool isTemporarilyPushed = false;

    [Header("Enemy Stats")]
    public EnemyStats stats;
    public PlayerStats playerStats;



    // Wall staring detection
    private float wallStaringTimer = 0f;
    private float wallStaringThreshold = 5f;
    private float wallDetectionDistance = 1f;

    private Vector3 lastKnownPlayerPosition;
    private bool isGoingToLastKnownPosition = false;
    [SerializeField] private float arrivalThreshold = 0.5f;

    [Header("References")]
    protected Rigidbody rb;
    public Transform targetHuman;
    private Rigidbody lastSeenTargetRb;
    protected GameManager gameManager;
    protected EnemyHealth health;
    protected IAttackBehavior attackBehavior;
    private AIPath aiPath;
    private Seeker seeker;
    private BlinderWanderBehavior wanderBehavior;
    private EnemyPitInteractable pitInteractable;
    private Animator animator;

    [Header("Epervier Mode")]
    [HideInInspector] public bool isKnockedDownByEpervier = false;
    [HideInInspector] public bool wasAlreadyShotDuringSweep = false;
    [HideInInspector] public bool pendingSweepShot = false;
    [HideInInspector] public bool isInStandupPhase = false;
    [HideInInspector] public Vector3 pendingKnockbackDir = Vector3.zero;
    [HideInInspector] public bool hasPendingKnockback = false;
    // Incremente a chaque coup de balai : seul le dernier KnockdownTarget rend la main a l'IA
    [HideInInspector] public int broomKnockdownToken = 0;
    // Joueur qui a frappe : pris en chasse a la fin de la rotation vers l'impact
    Transform impactAttacker;



    [Header("Pit Mode")]
    [HideInInspector] public bool isInPitMode = false;
    [Tooltip("Multiplicateur de vitesse dans une fosse (deplacement direct, hors grille A*). " +
             "1 = meme vitesse qu'au sol (etait x2 jusqu'au 2026-12-17 : trop rapide)")]
    [Min(0f)] [SerializeField] private float pitSpeedMultiplier = 1f;

    [Header("Rotating Platform Mode")]
    [HideInInspector] public bool isOnRotatingPlatform = false;
    private float centrifugalDrift = 0f;
    [Tooltip("Marche titubante vers le joueur sur la rotplat : fraction de walkSpeed. 0 = reste immobile (ancien comportement)")]
    [Min(0f)] [SerializeField] private float rotPlatWalkSpeedFactor = 1f;
    [Tooltip("Rayon (m) dans lequel il sent le joueur depuis la rotplat (sans cone ni ligne de vue). Au-dela il reste sur place")]
    [Min(0f)] [SerializeField] private float rotPlatDetectionRadius = 12f;
    [Tooltip("Ecart max (degres) de la direction de marche autour de la direction du joueur : il titube")]
    [Range(0f, 90f)] [SerializeField] private float rotPlatWobbleAngle = 35f;
    [Tooltip("Vitesse a laquelle l'ecart de titubage change (plus haut = plus erratique)")]
    [Min(0f)] [SerializeField] private float rotPlatWobbleFrequency = 0.8f;
    [Tooltip("Vitesse de rotation (degres/s) pour se tourner vers sa direction de marche sur la rotplat")]
    [Min(0f)] [SerializeField] private float rotPlatTurnSpeed = 150f;
    private Vector3 rotPlatWalkVelocity = Vector3.zero;
    private int rotPlatWalkFrame = -10;
    private float rotPlatWobbleSeed;
    private float recoveryEndTime = 0f;
    private bool isRecoveringFromPlatform = false;

    [Header("Island Platform Mode")]
    [HideInInspector] public bool isOnIslandPlatform = false;
    private float islandCheckInterval = 0.2f;
    private float lastIslandCheckTime = 0f;

    [Header("Pathfinding Optimization")]
    [HideInInspector] public Vector3 lastPathDestination = Vector3.positiveInfinity;
    private float pathUpdateThreshold = 0.5f;

    private EnemyHealthBarUI healthBarUI;
    public bool canMove = true;
    [HideInInspector] public bool isStunnedBySentinel = false;

    private float lostTargetTime = -999f;
    private bool wasChasing = false;

    [HideInInspector] public bool isForcedChase = false;
    [HideInInspector] public bool isAttractedByBrightEyes = false;



    protected float lastWanderTime = 0f;
    protected float wanderTimer = 0f;
    protected float lastAttackTime = 0f;
    protected Vector3 wanderDirection;
    protected float currentSpeed;
    public bool isDead = false;
    [HideInInspector] public bool isDetectedBySentinel = false;
    [Header("Rotation To Impact")]
    private Vector3 impactDirection = Vector3.zero;
    private float rotationToImpactEndTime = 0f;
    private bool isRotatingToImpact = false;

    private bool isBlinder = false;
    public IMovingPlatform currentRotatingPlatform;

    public enum State { Idle, Wandering, Chasing, Attacking, StunBySpray, OnRotatingPlatform, RotatingToImpact, OnIslandPlatform, Dead }
    public State currentState = State.Idle;

    protected virtual void Start()
    {
        if (stats == null)
        {
            return;
        }

        rb = GetComponent<Rigidbody>();
        gameManager = FindObjectOfType<GameManager>();
        health = GetComponent<EnemyHealth>();
        aiPath = GetComponent<AIPath>();
        seeker = GetComponent<Seeker>();
        wanderBehavior = GetComponent<BlinderWanderBehavior>();
        pitInteractable = GetComponent<EnemyPitInteractable>();
        animator = GetComponentInChildren<Animator>();
        animator.Play("Idle", 0, Random.value);

        isBlinder = stats.attackType == EnemyStats.AttackType.Blinder;

        if (aiPath != null)
        {
            aiPath.maxSpeed = stats.walkSpeed;
            aiPath.rotationSpeed = stats.rotationSpeed;
        }

        baseScale = transform.localScale;

        InitializeAttackBehavior();
        StartCoroutine(DetectionLoop());
    }

    // Echelle de depart : les pulsations (coup recu, windup du Grabber) la modifient en coroutine
    private Vector3 baseScale = Vector3.one;

    /// <summary>
    /// Reprise apres un gel qui a coupe toutes les coroutines de l'ennemi (BossTransition, ennemis gardes
    /// entre deux phases). Une coroutine ne se met pas en pause : on remet l'ennemi dans un etat neutre
    /// (debout, Idle, sans attaque en cours, taille et materiau d'origine) et on relance la detection.
    /// A appeler une fois les scripts reactives.
    /// </summary>
    public void ResumeAfterFreeze()
    {
        if (stats == null || isDead) return;

        // Attaque en cours (windup, grab, bourrade, verrou Idle) annulee, visuel remis
        if (attackBehavior is HitAttack hit) hit.ResetAfterFreeze();
        else if (attackBehavior is GrabAttack grab) grab.ResetAfterFreeze();

        // Etats tenus par des coroutines coupees
        isKnockedDownByEpervier = false;
        isInStandupPhase = false;
        wasAlreadyShotDuringSweep = false;
        isStunnedBySentinel = false;
        isLookingAround = false;
        isTemporarilyPushed = false;
        isRotatingToImpact = false;
        impactAttacker = null;
        hasPendingKnockback = false;
        pendingKnockbackDir = Vector3.zero;

        transform.localScale = baseScale;

        if (animator != null)
        {
            animator.ResetTrigger("EpervierKnockdown");
            animator.SetBool("CanStandUp", true);
            animator.Play("Idle", 0, Random.value);
        }

        currentState = State.Idle;
        ResetChaseState();
        canMove = true;
        if (aiPath != null)
        {
            aiPath.enabled = true;
            aiPath.canMove = true;
        }
        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        if (gameManager != null)
            gameManager.ResetSequenceTarget(gameObject);

        if (health != null) health.ResetAfterFreeze();

        StartCoroutine(DetectionLoop());
    }

    void InitializeAttackBehavior()
    {
        switch (stats.attackType)
        {
            case EnemyStats.AttackType.Grabber:
                attackBehavior = GetComponent<GrabAttack>() ?? gameObject.AddComponent<GrabAttack>();
                break;
            case EnemyStats.AttackType.Hitter:
                attackBehavior = GetComponent<HitAttack>() ?? gameObject.AddComponent<HitAttack>();
                break;
            case EnemyStats.AttackType.Spitter:
                break;

            default:
                break;
        }

        if (attackBehavior != null)
        {
            attackBehavior.Initialize(stats, playerStats, transform, rb);
        }
    }

    protected virtual void Update()
    {
        if (stats == null || isDead) return;

        if (currentState == State.Idle)
        {
            RaycastHit hit;
            if (Physics.Raycast(transform.position + Vector3.up * 0.5f, transform.forward, out hit, wallDetectionDistance, LayerMask.GetMask("Obstacle")))
            {
                wallStaringTimer += Time.deltaTime;

                if (wallStaringTimer >= wallStaringThreshold)
                {
                    float randomAngle = Random.Range(90f, 270f);
                    StartCoroutine(SmoothRotateAway(randomAngle));
                    wallStaringTimer = 0f;
                }
            }
            else
            {
                wallStaringTimer = 0f;
            }
        }
        else
        {
            wallStaringTimer = 0f;
        }

        if (rb != null && rb.angularVelocity.magnitude > 10f)
        {
            rb.angularVelocity = Vector3.zero;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
        }

        if (isStunnedBySentinel)
        {
            if (health == null || !health.isInKnockback)
                StopMovement();
            if (currentState != State.OnRotatingPlatform)
                currentState = State.Idle;
            return;
        }

        if (health != null && health.IsStunnedBySpray())
        {
            currentState = State.StunBySpray;
            if (!health.isInKnockback)
                StopMovement();
            return;
        }

        if (isRecoveringFromPlatform)
        {
            if (Time.time >= recoveryEndTime)
            {
                isRecoveringFromPlatform = false;
                if (aiPath != null)
                {
                    aiPath.enabled = true;
                }
            }
            else
            {
                StopMovement();
                return;
            }
        }
        if (Time.time - lastIslandCheckTime >= islandCheckInterval)
        {
            lastIslandCheckTime = Time.time;
            int islandLayer = LayerMask.GetMask("IslandPlatform");
            RaycastHit islandHit;
            CapsuleCollider cap = GetComponent<CapsuleCollider>();
            float halfHeight = cap != null ? cap.height / 2f : 1f;
            Vector3 origin = transform.position + Vector3.up * halfHeight + transform.forward * 0.2f;
            bool onIsland = Physics.Raycast(origin, Vector3.down, out islandHit, 3f, islandLayer);

            if (onIsland && !isOnIslandPlatform)
            {
                Debug.Log($"[Island] Enable island mode - hit={islandHit.collider?.name}");
                EnableIslandMode();
            }
            else if (!onIsland && isOnIslandPlatform)
            {
                Debug.Log($"[Island] Disable island mode");
                DisableIslandMode();
            }
        }
        if (!canMove)
        {
            if (aiPath != null)
                aiPath.canMove = false;
            return;
        }

        if (health != null && health.IsDead())
        {
            StopMovement();
            currentState = State.Dead;
            isDead = true;
            return;
        }
        if (isKnockedDownByEpervier || isInStandupPhase)
        {
            if (isInStandupPhase)
                StopMovement();
            return;
        }

        if (gameManager != null && gameManager.zombieStunBySentinel)
        {
            if (attackBehavior == null || !attackBehavior.IsInSpecialState())
            {
                StopMovement();
                return;
            }
        }

        if (attackBehavior != null && attackBehavior.IsAttacking())
        {
            StopMovement();
            return;
        }

        if (attackBehavior != null && attackBehavior.IsInSpecialState())
        {
            GrabAttack grab = attackBehavior as GrabAttack;
            bool inBourrade = grab != null && grab.isInBourradeDuration;
            if (!inBourrade)
                StopMovement();
            return;
        }

        if (currentState == State.Chasing && !isInPitMode)
        {
        }
        switch (currentState)
        {
            case State.Idle:
                HandleIdleState();
                break;
            case State.Wandering:
                HandleWanderingState();
                break;
            case State.Chasing:
                HandleChasingState();
                break;
            case State.Attacking:
                HandleAttackingState();
                break;
            case State.StunBySpray:
                HandleStunBySprayState();
                break;
            case State.OnRotatingPlatform:
                HandleOnRotatingPlatformState();
                break;
            case State.RotatingToImpact:
                HandleRotatingToImpactState();
                break;
            case State.OnIslandPlatform:
                HandleOnIslandPlatformState();
                break;
            case State.Dead:
                StopMovement();
                break;
        }

    }

    protected IEnumerator DetectionLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(stats.detectionCheckInterval);
            if (isDead) continue;
            if (isKnockedDownByEpervier) continue;
            if (isInStandupPhase) continue;
            if (gameManager != null && gameManager.zombieStunBySentinel) continue;
            if (isStunnedBySentinel) continue;
            GrabAttack grab = GetComponent<GrabAttack>();
            if (grab != null && (grab.isInWindup || Time.time - grab.windupEndTime < 0.5f)) continue;
            DetectHumans();
        }
    }

    private IEnumerator SmoothRotateAway(float angle)
    {
        Quaternion startRotation = transform.rotation;
        Quaternion targetRotation = startRotation * Quaternion.Euler(0, angle, 0);

        float elapsed = 0f;
        float rotationDuration = 1f;

        while (elapsed < rotationDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / rotationDuration;
            transform.rotation = Quaternion.Slerp(startRotation, targetRotation, t);
            yield return null;
        }

        transform.rotation = targetRotation;
    }

    private IEnumerator LookAroundCoroutine()
    {
        isLookingAround = true;
        StopMovement();

        Vector3 lookDirection = lastChaseDirection;
        lookDirection.y = 0;

        if (lookDirection.magnitude < 0.1f)
        {
            wasChasing = false;
            isGoingToLastKnownPosition = false;
            isLookingAround = false;
            currentState = State.Idle;
            yield break;
        }

        lookDirection.Normalize();

        Quaternion startRotation = transform.rotation;
        Quaternion targetRotation = Quaternion.LookRotation(lookDirection);

        float elapsed = 0f;
        float rotationDuration = 1f;

        while (elapsed < rotationDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / rotationDuration;
            transform.rotation = Quaternion.Slerp(startRotation, targetRotation, t);
            yield return null;
        }

        transform.rotation = targetRotation;

        yield return new WaitForSeconds(0.8f);

        wasChasing = false;
        isGoingToLastKnownPosition = false;
        isLookingAround = false;
        currentState = State.Idle;
    }


    public virtual void DetectHumans()
    {
        GrabAttack grab = GetComponent<GrabAttack>();
        if (grab != null && grab.isLockedInIdle) return;

        if (grab != null && grab.isInWindup) return;

        if (currentState == State.StunBySpray)
            return;

        if (currentState == State.OnRotatingPlatform)
            return;

        if (isBlinder)
        {
            targetHuman = null;
            if (currentState == State.Chasing || currentState == State.Attacking)
                currentState = State.Idle;

            return;
        }

        // Multi : cible arrivee a la porte -> poursuite forcee abandonnee (detection normale ci-dessous)
        if (isForcedChase && targetHuman != null)
        {
            PlayerHealth forcedTargetHealth = targetHuman.GetComponent<PlayerHealth>();
            if (forcedTargetHealth != null && forcedTargetHealth.IgnoredByEnemies)
                isForcedChase = false;
        }

        if (isForcedChase && targetHuman != null)
        {
            currentState = State.Chasing;
            return;
        }

        float effectiveDetectionRadius = (currentState == State.RotatingToImpact)
            ? stats.detectionRadius * 2f
            : stats.detectionRadius;

        Collider[] hits = Physics.OverlapSphere(transform.position, effectiveDetectionRadius, stats.targetLayer);
        Transform closestHuman = null;
        float closestDistance = Mathf.Infinity;

        foreach (Collider hit in hits)
        {
            PlayerHealth humanHealth = hit.GetComponent<PlayerHealth>();
            if (humanHealth != null && !humanHealth.IsDead() && !humanHealth.IgnoredByEnemies)
            {
                float distance = Vector3.Distance(transform.position, hit.transform.position);
                Vector3 directionToTarget = (hit.transform.position - transform.position).normalized;
                float angle = Vector3.Angle(transform.forward, directionToTarget);

                if (angle > stats.detectionAngle / 2f)
                    continue;

                Vector3 eyePos = transform.position + Vector3.up * 1.0f;
                Vector3 targetEyePos = hit.transform.position + Vector3.up * 1.0f;

                Vector3 dir = (targetEyePos - eyePos).normalized;
                float dist = Vector3.Distance(eyePos, targetEyePos);

                if (Physics.Raycast(eyePos, dir, out RaycastHit wallHit, dist, stats.obstacleMask))
                {
                    if (!wallHit.collider.GetComponent<PlayerHealth>())
                    {
                        continue;
                    }
                }

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestHuman = hit.transform;
                }
            }
        }

        if (closestHuman != null)
        {
            targetHuman = closestHuman;
            lastSeenTargetRb = closestHuman.GetComponent<Rigidbody>();
            lastKnownPlayerPosition = closestHuman.position;
            isGoingToLastKnownPosition = false;
            wasChasing = true;
            lostTargetTime = -999f;
            hasCalculatedAnticipatedPosition = false;

            if (!isOnIslandPlatform)
            {
                if (closestDistance <= stats.attackRange)
                    currentState = State.Attacking;
                else
                    currentState = State.Chasing;
            }
        }
        else
        {
            if (wasChasing && !isForcedChase)
            {
                targetHuman = null;

                if (!hasCalculatedAnticipatedPosition)
                {
                    Vector3 directionToLastPos = (lastKnownPlayerPosition - transform.position).normalized;
                    lastKnownPlayerPosition = lastKnownPlayerPosition + directionToLastPos * 0.75f;

                    Rigidbody playerRb = lastSeenTargetRb;
                    if (playerRb != null)
                    {
                        Vector3 playerVelocity = playerRb.linearVelocity;
                        playerVelocity.y = 0;

                        if (playerVelocity.magnitude > 0.5f)
                        {
                            lastChaseDirection = playerVelocity.normalized;
                        }
                        else
                        {
                            lastChaseDirection = directionToLastPos;
                        }
                    }

                    hasCalculatedAnticipatedPosition = true;
                }

                if (!isOnIslandPlatform)
                {
                    isGoingToLastKnownPosition = true;
                    currentState = State.Chasing;
                }
            }
            else if (!isForcedChase)
            {
                targetHuman = null;
                wasChasing = false;
                isGoingToLastKnownPosition = false;

                if (!isOnIslandPlatform && (currentState == State.Chasing || currentState == State.Attacking))
                    currentState = State.Idle;
            }
        }
    }

    protected virtual void HandleIdleState()
    {
        if (isOnIslandPlatform)
        {
            currentState = State.OnIslandPlatform;
            return;
        }
        StopMovement();
    }

    void OnCollisionEnter(Collision collision)
    {
        Debug.Log($"[Epervier] OnCollisionEnter - tag={collision.gameObject.tag} isDead={isDead} isKnockedDown={isKnockedDownByEpervier}");
        if (isDead) return;
        if (isKnockedDownByEpervier) return;
        if (collision.gameObject.CompareTag("EpervierObstacle"))
        {
            Debug.Log("[Epervier] Knockdown lance !");
            StartCoroutine(EpervierKnockdownCoroutine());
            return;
        }

        EnemyAI_AStar otherEnemy = collision.gameObject.GetComponent<EnemyAI_AStar>();
        if (otherEnemy != null && otherEnemy.isKnockedDownByEpervier)
        {
            Vector3 pushDir = (transform.position - otherEnemy.transform.position).normalized;
            pushDir.y = 0;
            StartCoroutine(TemporaryPushCoroutine(pushDir * collision.relativeVelocity.magnitude * 100f, 1f));
        }
    }

    IEnumerator EpervierKnockdownCoroutine()
    {
        isKnockedDownByEpervier = true;
        canMove = false;
        StopMovement();
        if (aiPath != null) aiPath.enabled = false;

        if (animator != null)
        {
            animator.SetBool("CanStandUp", false);
            animator.SetTrigger("EpervierKnockdown");
        }

        if (hasPendingKnockback)
        {
            rb.AddForce(pendingKnockbackDir, ForceMode.VelocityChange);
            hasPendingKnockback = false;
            pendingKnockbackDir = Vector3.zero;
        }

        yield return new WaitUntil(() =>
            animator.GetCurrentAnimatorStateInfo(0).IsName("Sweep") &&
            !animator.IsInTransition(0)
        );

        float sweepLength = animator.GetCurrentAnimatorStateInfo(0).length;
        yield return new WaitForSeconds(sweepLength);

        if (gameManager != null && gameManager.IsInRedLight() && !wasAlreadyShotDuringSweep)
        {
            gameManager.ExecuteSequenceShot(gameObject);
            yield return new WaitForSeconds(gameManager.sentinelSettings.stunZombieDuration);
        }

        isKnockedDownByEpervier = false;
        isInStandupPhase = true;

        if (animator != null)
            animator.SetBool("CanStandUp", true);

        yield return new WaitUntil(() =>
            animator.GetCurrentAnimatorStateInfo(0).IsName("Sad Idle") &&
            !animator.IsInTransition(0)
        );

        isInStandupPhase = false;
        wasAlreadyShotDuringSweep = false;
        lastPathDestination = Vector3.positiveInfinity;
        if (aiPath != null)
        {
            aiPath.enabled = true;
            aiPath.canMove = true;
        }
        canMove = true;
        if (gameManager != null)
            gameManager.ResetSequenceTarget(gameObject);
    }

    protected virtual void HandleWanderingState()
    {
        if (wanderBehavior == null) return;

        if (!wanderBehavior.IsWandering())
        {
            currentState = State.Idle;
        }
    }

    protected virtual void HandleChasingState()
    {
        if (isBlinder) return;

        if (isLookingAround)
        {
            StopMovement();
            return;
        }

        if (wanderBehavior != null) wanderBehavior.StopWandering();

        if (targetHuman != null)
        {
            float distance = Vector3.Distance(transform.position, targetHuman.position);
            if (distance <= stats.attackRange)
            {
                currentState = State.Attacking;
                return;
            }

            if (isInPitMode)
                MoveInPitMode();
            else
            {
                Vector3 direction = (targetHuman.position - transform.position).normalized;
                MoveInDirection(direction, stats.chaseSpeed);
            }
        }
        else if (isGoingToLastKnownPosition)
        {
            float distanceToLastPos = Vector3.Distance(transform.position, lastKnownPlayerPosition);
            if (distanceToLastPos <= arrivalThreshold)
            {
                StartCoroutine(LookAroundCoroutine());
                return;
            }
            if (isInPitMode)
                MoveInPitMode();
            else
            {
                Vector3 direction = (lastKnownPlayerPosition - transform.position).normalized;
                MoveInDirection(direction, stats.chaseSpeed);
            }
        }
        else
        {
            currentState = State.Idle;
        }
    }

    protected virtual void HandleAttackingState()
    {
        if (isBlinder) return;

        if (wanderBehavior != null) wanderBehavior.StopWandering();

        if (targetHuman == null)
        {
            currentState = State.Idle;
            return;
        }

        float distance = Vector3.Distance(transform.position, targetHuman.position);
        if (distance > stats.attackRange * 1.5f)
        {
            currentState = State.Chasing;
            return;
        }

        Vector3 direction = (targetHuman.position - transform.position).normalized;
        direction.y = 0;

        if (direction.magnitude > 0.1f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * stats.rotationSpeed);
        }

        if (attackBehavior != null && attackBehavior.CanAttack())
        {
            if (Time.time - lastAttackTime >= stats.attackCooldown)
            {
                lastAttackTime = Time.time;

                GrabAttack grabAttack = attackBehavior as GrabAttack;
                HitAttack hitAttack = attackBehavior as HitAttack;

                if (grabAttack != null)
                {
                    grabAttack.StartWindup();
                }
                else if (hitAttack != null)
                {
                    hitAttack.StartWindup();
                }
                else
                {
                    attackBehavior.AttemptAttack(targetHuman.gameObject);
                }
            }
        }
    }

    protected virtual void MoveInDirection(Vector3 direction, float speed)
    {
        if (aiPath == null) return;

        aiPath.canMove = true;

        float finalSpeed = speed;

        if (pitInteractable != null && pitInteractable.isInShallowWater)
        {
            finalSpeed = finalSpeed * pitInteractable.waterSlowdownMultiplier;
        }

        aiPath.maxSpeed = finalSpeed;

        Vector3 newDestination;
        if (targetHuman != null)
            newDestination = targetHuman.position;
        else
            newDestination = transform.position + direction * 3f;

        if (Vector3.Distance(newDestination, lastPathDestination) > pathUpdateThreshold)
        {
            aiPath.destination = newDestination;
            lastPathDestination = newDestination;
        }

        Vector3 moveDir = aiPath.desiredVelocity;
        moveDir.y = 0;

        if (moveDir.magnitude > 0.1f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(moveDir);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * stats.rotationSpeed);
        }
    }

    protected virtual void MoveInPitMode()
    {
        Vector3 targetPosition;
        if (targetHuman != null)
        {
            targetPosition = targetHuman.position;
        }
        else if (isGoingToLastKnownPosition)
        {
            targetPosition = lastKnownPlayerPosition;
        }
        else
        {
            return;
        }

        Vector3 directionToTarget = (targetPosition - transform.position);
        directionToTarget.y = 0;
        directionToTarget.Normalize();

        if (directionToTarget.magnitude > 0.1f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(directionToTarget);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRotation,
                Time.deltaTime * stats.rotationSpeed
            );
        }

        bool isChasing = (currentState == State.Chasing || currentState == State.Attacking);
        float pitMoveSpeed = (isChasing ? stats.chaseSpeed : stats.walkSpeed) * pitSpeedMultiplier;
        Vector3 moveDirection = transform.forward * pitMoveSpeed;
        rb.linearVelocity = new Vector3(moveDirection.x, rb.linearVelocity.y, moveDirection.z);
    }


    public void StopMovement()
    {
        rotPlatWalkVelocity = Vector3.zero;
        if (isTemporarilyPushed) return;

        if (aiPath != null)
        {
            aiPath.destination = transform.position;
            aiPath.canMove = false;
        }

        // Pendant un recul (balai, sentinelle, bourrade...) on arrete le pathfinding mais on
        // laisse la vitesse : sinon n'importe quel appel ici fige l'ennemi en plein recul.
        if (health != null && health.isInKnockback) return;

        if (!isAttractedByBrightEyes)
            rb.linearVelocity = new Vector3(0, rb.linearVelocity.y, 0);
    }

    public void ResetChaseState()
    {
        wasChasing = false;
        isGoingToLastKnownPosition = false;
        targetHuman = null;
        lastPathDestination = Vector3.positiveInfinity;
    }

    public void UpdateSpeed(float currentHealth, bool isCrawler)
    {
        if (stats == null) return;

        bool isChasing = (currentState == State.Chasing || currentState == State.Attacking);
        currentSpeed = stats.GetAdjustedSpeed(currentHealth, isChasing, isCrawler);
    }

    public void ResetAfterBourrade()
    {
        if (!isDead)
        {
            currentState = State.Chasing;
            if (aiPath != null)
            {
                aiPath.canMove = true;
                aiPath.maxSpeed = stats.walkSpeed;
            }
        }
    }

    public void SetDead(bool value)
    {
        isDead = value;
        if (value) currentState = State.Dead;
    }

    public void CancelLastKnownPositionSearch()
    {
        if (isGoingToLastKnownPosition)
        {
            targetHuman = null;
            wasChasing = false;
            isGoingToLastKnownPosition = false;
            currentState = State.Idle;
        }
    }

    public AIPath GetAIPath()
    {
        return aiPath;
    }

    public void EnablePitMode()
    {
        isInPitMode = true;
        if (aiPath != null)
        {
            aiPath.enabled = false;
        }
    }

    public void DisablePitMode()
    {
        isInPitMode = false;
        if (aiPath != null)
        {
            aiPath.enabled = true;
        }
    }

    public void EnableRotatingPlatformMode(IMovingPlatform platform)
    {
        if (isDead) return;
        isOnRotatingPlatform = true;
        currentRotatingPlatform = platform;
        centrifugalDrift = 0f;
        rotPlatWalkVelocity = Vector3.zero;
        rotPlatWobbleSeed = Random.value * 100f;
        currentState = State.OnRotatingPlatform;

        if (aiPath != null)
        {
            aiPath.enabled = false;
        }
        if (health != null) health.ShowSpiral();
        if (animator != null)
            animator.SetLayerWeight(1, 1f);
        if (animator != null)
            animator.SetBool("OnRotPlat", true);
    }

    public void DisableRotatingPlatformMode()
    {
        isOnRotatingPlatform = false;
        currentRotatingPlatform = null;
        rotPlatWalkVelocity = Vector3.zero;

        isRecoveringFromPlatform = true;
        recoveryEndTime = Time.time + 1.5f;

        currentState = State.Idle;
        if (health != null) health.HideSpiral();
        if (animator != null)
            animator.SetLayerWeight(1, 0f);
        if (animator != null)
            animator.SetBool("OnRotPlat", false);
    }

    public void EnableIslandMode()
    {
        if (isDead) return;
        isOnIslandPlatform = true;
        currentState = State.OnIslandPlatform;
        if (aiPath != null)
            aiPath.enabled = false;
        Debug.Log($"[IslandMode] {name} enabled");
    }

    public void DisableIslandMode()
    {
        isOnIslandPlatform = false;
        if (currentState == State.OnIslandPlatform)
            currentState = State.Idle;
        if (aiPath != null)
            aiPath.enabled = true;
        Debug.Log($"[IslandMode] {name} disabled");
    }

    /// <summary>
    /// Sur la rotplat (piste C, 2026-12-26) : l'ennemi, groggy, marche lentement vers le joueur le plus
    /// proche en titubant (direction bruitee). La rotation de la plateforme le fait deriver ; s'il
    /// atteint le bord, il en sort (OnCollisionExit de RotatingPlatform) et reprend son IA normale.
    /// La vitesse de marche est relue par RotatingPlatform (GetRotPlatWalkVelocity), qui sinon l'annulerait.
    /// </summary>
    protected virtual void HandleOnRotatingPlatformState()
    {
        Transform target = FindRotPlatTarget();
        if (target == null || rotPlatWalkSpeedFactor <= 0f || rb == null)
        {
            StopMovement();
            return;
        }

        Vector3 toTarget = target.position - transform.position;
        toTarget.y = 0f;
        if (toTarget.magnitude <= stats.attackRange)
        {
            StopMovement();
            return;
        }

        // Titubage : ecart d'angle qui varie doucement (bruit de Perlin propre a chaque ennemi)
        float noise = Mathf.PerlinNoise(rotPlatWobbleSeed, Time.time * rotPlatWobbleFrequency) * 2f - 1f;
        Vector3 wantedDir = Quaternion.Euler(0f, noise * rotPlatWobbleAngle, 0f) * toTarget.normalized;

        Quaternion wantedRot = Quaternion.LookRotation(wantedDir, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, wantedRot, rotPlatTurnSpeed * Time.deltaTime);

        // Marche dans le sens ou il regarde : la plateforme le tourne, il devie
        Vector3 walk = transform.forward * (stats.walkSpeed * rotPlatWalkSpeedFactor);
        walk.y = 0f;
        rotPlatWalkVelocity = walk;
        rotPlatWalkFrame = Time.frameCount;

        if (health == null || !health.isInKnockback)
            rb.linearVelocity = new Vector3(walk.x, rb.linearVelocity.y, walk.z);
    }

    /// <summary>Vitesse de marche propre de l'ennemi sur la rotplat (zero si plus a jour).</summary>
    public Vector3 GetRotPlatWalkVelocity()
    {
        if (Time.frameCount - rotPlatWalkFrame > 1) return Vector3.zero;
        return rotPlatWalkVelocity;
    }

    // Joueur vivant le plus proche dans le rayon de detection, sans cone ni ligne de vue :
    // groggy, il sait ou tu es
    private Transform FindRotPlatTarget()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, rotPlatDetectionRadius, stats.targetLayer);
        Transform closest = null;
        float closestDistance = Mathf.Infinity;
        foreach (Collider hit in hits)
        {
            PlayerHealth humanHealth = hit.GetComponent<PlayerHealth>();
            if (humanHealth == null || humanHealth.IsDead() || humanHealth.IgnoredByEnemies) continue;
            float distance = Vector3.Distance(transform.position, hit.transform.position);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = hit.transform;
            }
        }
        return closest;
    }

    protected virtual void HandleOnIslandPlatformState()
    {
        if (targetHuman == null)
        {
            StopMovement();
            return;
        }

        float distance = Vector3.Distance(transform.position, targetHuman.position);
        if (distance <= stats.attackRange)
        {
            StopMovement();
            if (attackBehavior != null && attackBehavior.CanAttack())
            {
                if (Time.time - lastAttackTime >= stats.attackCooldown)
                {
                    lastAttackTime = Time.time;
                    GrabAttack grabAttack = attackBehavior as GrabAttack;
                    HitAttack hitAttack = attackBehavior as HitAttack;
                    if (grabAttack != null)
                        grabAttack.StartWindup();
                    else if (hitAttack != null)
                        hitAttack.StartWindup();
                }
            }
            return;
        }

        MoveOnIslandPlatform();
    }

    protected virtual void MoveOnIslandPlatform()
    {
        CapsuleCollider cap = GetComponent<CapsuleCollider>();
        float halfHeight = cap != null ? cap.height / 2f : 1f;
        int islandLayer = LayerMask.GetMask("IslandPlatform");

        Vector3 forwardCheckOrigin = transform.position + Vector3.up * halfHeight + transform.forward * 0.4f;
        bool groundAhead = Physics.Raycast(forwardCheckOrigin, Vector3.down, 2f, islandLayer);

        Vector3 directionToPlayer = (targetHuman.position - transform.position);
        directionToPlayer.y = 0;
        directionToPlayer.Normalize();

        if (!groundAhead)
        {
            Vector3 rightOrigin = transform.position + Vector3.up * halfHeight + transform.right * 0.4f;
            Vector3 leftOrigin = transform.position + Vector3.up * halfHeight - transform.right * 0.4f;

            bool groundRight = Physics.Raycast(rightOrigin, Vector3.down, 2f, islandLayer);
            bool groundLeft = Physics.Raycast(leftOrigin, Vector3.down, 2f, islandLayer);

            Vector3 strafeDir = Vector3.zero;

            if (groundRight && groundLeft)
            {
                float dotRight = Vector3.Dot(transform.right, directionToPlayer);
                strafeDir = dotRight >= 0f ? transform.right : -transform.right;
            }
            else if (groundRight)
            {
                strafeDir = transform.right;
            }
            else if (groundLeft)
            {
                strafeDir = -transform.right;
            }
            else
            {
                rb.linearVelocity = new Vector3(0, rb.linearVelocity.y, 0);
                return;
            }

            if (directionToPlayer.magnitude > 0.1f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(directionToPlayer);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * stats.rotationSpeed);
            }

            rb.linearVelocity = new Vector3(strafeDir.x * stats.walkSpeed, rb.linearVelocity.y, strafeDir.z * stats.walkSpeed);
            return;
        }

        if (directionToPlayer.magnitude > 0.1f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(directionToPlayer);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * stats.rotationSpeed);
        }

        rb.linearVelocity = new Vector3(transform.forward.x * stats.walkSpeed, rb.linearVelocity.y, transform.forward.z * stats.walkSpeed);
    }

    protected virtual void HandleStunBySprayState()
    {
        StopMovement();
        if (health != null && health.GetSprayStunTimeRemaining() <= 0f)
        {
            if (isOnIslandPlatform)
                currentState = State.OnIslandPlatform;
            else
                currentState = State.Idle;
            lastPathDestination = Vector3.positiveInfinity;
            DetectHumans();
        }
    }

    protected virtual void OnDrawGizmosSelected()
    {
        if (stats == null) return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, stats.detectionRadius);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, stats.attackRange);
    }

    protected virtual void HandleRotatingToImpactState()
    {
        StopMovement();
        if (Time.time >= rotationToImpactEndTime)
        {
            isRotatingToImpact = false;
            currentState = State.Idle;
            ChaseImpactAttacker();
            return;
        }
        if (impactDirection.magnitude > 0.1f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(impactDirection);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * stats.rotationSpeed);
        }
    }

    // Fin de la rotation vers l'impact : l'ennemi prend en chasse celui qui l'a frappe, meme
    // sans le voir. Au tour de detection suivant, s'il ne le voit pas, il bascule sur la
    // derniere position connue (puis regarde autour et abandonne), comme une poursuite normale.
    void ChaseImpactAttacker()
    {
        Transform attacker = impactAttacker;
        impactAttacker = null;
        if (attacker == null || isBlinder || isDead) return;

        PlayerHealth attackerHealth = attacker.GetComponentInParent<PlayerHealth>();
        if (attackerHealth == null || attackerHealth.IsDead() || attackerHealth.IgnoredByEnemies) return;

        targetHuman = attackerHealth.transform;
        lastSeenTargetRb = attackerHealth.GetComponent<Rigidbody>();
        lastKnownPlayerPosition = targetHuman.position;
        isGoingToLastKnownPosition = false;
        wasChasing = true;
        lostTargetTime = -999f;
        hasCalculatedAnticipatedPosition = false;
        lastPathDestination = Vector3.positiveInfinity;

        if (isOnIslandPlatform)
            currentState = State.OnIslandPlatform;
        else
            currentState = State.Chasing;
    }

    // Apres une attaque ratee : reprend tout de suite, sans oublier la poursuite en cours
    // (s'il ne voit plus sa cible, il va a la derniere position connue).
    public void ResumeChaseAfterMiss()
    {
        if (isDead) return;
        lastPathDestination = Vector3.positiveInfinity;
        DetectHumans();
        if (isOnIslandPlatform)
            currentState = State.OnIslandPlatform;
    }

    public void StartRotationToImpact(Vector3 impactDir, float duration, Transform attacker = null)
    {
        impactAttacker = attacker;
        impactDirection = impactDir;
        impactDirection.y = 0;
        impactDirection.Normalize();
        rotationToImpactEndTime = Time.time + duration;
        isRotatingToImpact = true;
        currentState = State.RotatingToImpact;
    }

    public void CancelRotationToImpact()
    {
        impactAttacker = null;
        if (isRotatingToImpact)
        {
            isRotatingToImpact = false;
            impactDirection = Vector3.zero;

            if (currentState == State.RotatingToImpact)
            {
                currentState = State.Idle;
            }
        }
    }

    public void StartBlastStun(float duration)
    {
        StartCoroutine(BlastStunCoroutine(duration));
    }

    IEnumerator BlastStunCoroutine(float duration)
    {
        AIPath aiPath = GetAIPath();
        if (aiPath != null)
            aiPath.enabled = false;
        enabled = false;

        yield return new WaitForSeconds(duration);

        if (aiPath != null)
            aiPath.enabled = true;
        enabled = true;
        currentState = State.Idle;
        lastPathDestination = Vector3.positiveInfinity;
    }

    public void TriggerSweepFromBlast()
    {
        if (animator != null)
            animator.SetTrigger("EpervierKnockdown");
    }

    public void OnStandUpAnimationEvent()
    {
        if (wasAlreadyShotDuringSweep) return;
        if (gameManager == null) return;
        if (!gameManager.IsInRedLight()) return;

        gameManager.ForceScheduleShot(gameObject);
    }

    public void OnSweepDetected()
    {
        if (gameManager == null || !gameManager.IsInRedLight()) return;
        if (wasAlreadyShotDuringSweep) return;
        EnemyDetectionFeedback feedback = GetComponent<EnemyDetectionFeedback>();
        if (feedback != null) feedback.OnDetected();
    }

    public void OnStandUpStart()
    {
        if (isKnockedDownByEpervier) return;

        isInStandupPhase = true;

        if (wasAlreadyShotDuringSweep) return;
        if (gameManager == null) return;
        if (!gameManager.IsInRedLight()) return;

        pendingSweepShot = true;
        gameManager.NotifyStandUpDetected(gameObject);
    }

    public void OnStandUpComplete()
    {
        if (isKnockedDownByEpervier) return;

        if (!pendingSweepShot)
        {
            isInStandupPhase = false;
            return;
        }
        pendingSweepShot = false;

        if (gameManager == null || !gameManager.IsInRedLight())
        {
            isInStandupPhase = false;
            return;
        }

        if (animator != null) animator.speed = 0f;
        gameManager.ExecuteSequenceShot(gameObject);
        StartCoroutine(StandupStunCoroutine());
    }

    IEnumerator StandupStunCoroutine()
    {
        yield return new WaitForSeconds(gameManager.sentinelSettings.stunZombieDuration);
        if (animator != null) animator.speed = 1f;
        isInStandupPhase = false;
        if (gameManager != null)
            gameManager.ResetSequenceTarget(gameObject);
    }

    public void StartSweepSequence()
    {
        if (isDead) return;
        if (isKnockedDownByEpervier) return;
        StartCoroutine(EpervierKnockdownCoroutine());
    }
    IEnumerator TemporaryPushCoroutine(Vector3 pushVelocity, float duration)
    {
        isTemporarilyPushed = true;
        rb.linearVelocity = pushVelocity;
        yield return new WaitForSeconds(duration);
        isTemporarilyPushed = false;
    }
}