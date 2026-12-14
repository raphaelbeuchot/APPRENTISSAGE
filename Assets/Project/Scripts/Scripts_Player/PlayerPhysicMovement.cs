using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PlayerPhysicsMovement : MonoBehaviour
{
    [Header("Player Stats")]
    public PlayerStats stats;

    private Transform currentParent = null;

    [Header("Grab Immunity")]
    [HideInInspector] public bool isImmuneToGrab = false;
    [HideInInspector] public float lastGrabEndTime = -999f; 


    [Header("Camera")]
    public Transform cameraTransform;
    public TargetLockSystem lockSystem;

    [Header("State")]
    public bool isRedLight = false;
    public bool canMove;

    private bool isSlippery = false;
    private float slipperyAccel;
    private float slipperyBrake;
    private float slipperyRotation;

    private PauseMenuUI pauseMenuUI;


    // === BRIGHT EYES ATTRACTION ===
    private Transform brightEyesAttractor;
    private float brightEyesForce;
    private float brightEyesSlowdown = 1f;

    // === SWARM EFFECTS (sans grab) ===
    private float swarmSlowdownMultiplier = 1f;
    private float waterSlowdownMultiplier = 1f; // NOUVEAU

    private bool isInSwarmVision = false;

    [Header("Crouch")]
    private bool isCrouching = false;
    [SerializeField] private Transform playerMesh; // Assigner mesh dans Inspector
    private CapsuleCollider capsuleCollider;
    private float originalColliderHeight;
    private Vector3 originalColliderCenter;
    private Vector3 originalMeshScale;

    [Header("Step Climbing")]  // <--- AJOUTER ICI
    [SerializeField] private float maxStepHeight = 0.4f;
    [SerializeField] private float stepCheckDistance = 0.1f;
    [SerializeField] private float stepRayHeightOffset = 0.1f;
    private float lastStepClimbTime = 0f;



    private Material originalMaterial;

    public bool isClimbing = false;



    // Grab States
    public enum GrabState { None, Grabbed, Recoil, Knockdown }
    public GrabState grabState = GrabState.None;
    public float grabProgress = 0f;
    public bool isBeingGrabbed => grabState == GrabState.Grabbed;

    // Variables runtime
    private Rigidbody rb;
    private Vector3 moveInput;
    private Vector3 currentVelocity;
    // Vrai si HandleMovement a tourne au dernier FixedUpdate (sinon currentVelocity est figee : dash, push, grab...)
    private bool movementTicked = false;
    private float currentSpeed;
    private bool isGroggy = false;
    private Coroutine standUpCoroutine = null;
    private bool isPushing = false;
    private bool isSweeping = false;
    [HideInInspector] public bool isSweepImmune = false;
    // Multi : ignore par la sentinelle pendant le Red Light du kill apres un respawn (voir MultiRespawn)
    [HideInInspector] public bool respawnImmune = false;
    private bool wasBroomLowActive = false;


    private PlayerPitInteractable pitInteractable;


    private bool isGroggyReached = false;
    private bool isGroggyStunned = false;
    // Se relever en Red Light est puni comme tomber groggy en Red Light (meme regle),
    // sauf si deja shot pour cette raison durant ce Red Light precis (pas de double peine).
    // Remis a false a chaque changement d'etat du cycle.
    private bool wasShotThisRedLight = false;

    // Stamina runtime
    private float currentStamina;

    // Health
    private float currentHealth;

    // Dash
    [HideInInspector] public bool isDashing = false;
    private float lastDashTime = -999f;
    // Dernier instant ou la capsule touchait un appui par en dessous (OnCollisionStay, tous layers) :
    // autorise le lunge, avec un coyote time (stats.dashCoyoteTime)
    private float lastSupportTime = -999f;
    private Vector3 dashDirection;

    // Murs touches au dernier pas physique (normales horizontales, OnCollisionStay) : en l'air, on retire
    // la part de vitesse qui pousse dedans, sinon le frottement du mur retient la chute (perso colle au mur)
    private const int maxWallNormals = 4;
    private readonly Vector3[] wallNormals = new Vector3[maxWallNormals];
    private int wallNormalCount = 0;
    private float wallNormalsTime = -999f;

    // Reference
    public GameManager gameManager;

    // === FREEZE SYSTEM ===
    public bool isFrozen = false;
    private float freezeHoldTime = 0f;

    [Header("Freeze Feedback")]
    [SerializeField] private Renderer playerRenderer;
    [SerializeField] private Material normalMaterial;
    [SerializeField] private Material freezeMaterial;

    //Animations
    private Animator animator;

    // === MOVING PLATFORM SUPPORT ===
    private IMovingPlatform currentPlatform;
    private Vector3 lastPlatformPosition;

    // Salle animee (AnimatedPlatform) : suivi position + rotation, a part de currentPlatform
    private AnimatedPlatform animatedPlatform;
    private Vector3 lastAnimatedPlatformPosition;
    private Quaternion lastAnimatedPlatformRotation;

    [HideInInspector] public bool isInContactWithEnemy = false;
    private int enemyContactCount = 0;

    // Etat sentinelle propre a ce joueur (pas partage via GameManager, pour supporter plusieurs joueurs)
    [HideInInspector] public bool stunBySentinel = false;
    [HideInInspector] public bool playerAlarmTriggered = false;
    private PlayerDetectionFeedback detectionFeedback;

    // Input : composant local si present (multi), sinon singleton (solo). Pas de balai bas en multi.
    private PlayerLocalInput localInput;
    public Vector2 InputMove => localInput != null ? localInput.MoveInput : PlayerInputManager.Instance.MoveInput;
    private bool InputSprintPressed => localInput != null ? localInput.SprintPressed : PlayerInputManager.Instance.SprintPressed;
    private bool InputCrouchPressed => localInput != null ? localInput.CrouchPressed : PlayerInputManager.Instance.CrouchPressed;
    public bool InputMashEscapePressed => localInput != null ? localInput.MashEscapePressed : PlayerInputManager.Instance.MashEscapePressed;
    public bool InputBroomAttackPressed => localInput != null ? localInput.BroomAttackPressed : PlayerInputManager.Instance.BroomAttackPressed;
    public bool InputBroomLowActive => localInput == null && PlayerInputManager.Instance.BroomLowActive;
    private void InputForceBroomLowOff()
    {
        if (localInput == null) PlayerInputManager.Instance.ForceBroomLowOff();
    }

    void OnEnable()
    {
        SentinelCycleManager.OnCycleChanged += HandleCycleChangedForRedLightPunish;
    }

    void OnDisable()
    {
        SentinelCycleManager.OnCycleChanged -= HandleCycleChangedForRedLightPunish;
    }

    void HandleCycleChangedForRedLightPunish(SentinelCycleManager.GameState state)
    {
        wasShotThisRedLight = false;
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        pitInteractable = GetComponent<PlayerPitInteractable>();
        detectionFeedback = GetComponent<PlayerDetectionFeedback>();
        localInput = GetComponent<PlayerLocalInput>();
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

        // Camera
        if (cameraTransform == null)
        {
            GameObject camObj = GameObject.Find("MainCamera");
            if (camObj != null)
                cameraTransform = camObj.transform;
        }

        // GameManager
        if (gameManager == null)
        {
            gameManager = FindAnyObjectByType<GameManager>();
        }

        // Stats
        if (stats != null)
        {
            currentHealth = stats.maxHealth;
            currentStamina = stats.maxStamina;
        }
        

        // Renderer auto si non assign�
        if (playerRenderer == null)
            playerRenderer = GetComponentInChildren<Renderer>();

        if (playerRenderer != null)
        {
            originalMaterial = playerRenderer.material;
        }
    }

    void Start()
    {
        float enduranceMultiplier = ModifierApplier.Instance != null ? ModifierApplier.Instance.enduranceMultiplier : 1f;
        currentStamina = stats.maxStamina * enduranceMultiplier;

        animator = GetComponentInChildren<Animator>();

        


        if (gameManager == null)
        {
            gameManager = FindObjectOfType<GameManager>();
        }

        if (playerRenderer != null && normalMaterial == null)
        {
            normalMaterial = playerRenderer.sharedMaterial;
        }

        capsuleCollider = GetComponent<CapsuleCollider>();
        if (capsuleCollider != null)
        {
            originalColliderHeight = capsuleCollider.height;
            originalColliderCenter = capsuleCollider.center;
        }

        if (playerMesh != null)
        {
            originalMeshScale = playerMesh.localScale;
        }
        pauseMenuUI = FindObjectOfType<PauseMenuUI>();

    }

    void Update()
    {
        if (Time.timeScale == 0f) return;

        if (stats == null) return;

        HandleInput();
        HandleStamina();

        if (!canMove && grabState == GrabState.None && !stunBySentinel && !isGroggy && !isSweeping && !isGroggyStunned)
            canMove = true;

        if (isGroggy && isGroggyReached && !isSweeping && !isGroggyStunned && InputSprintPressed && standUpCoroutine == null)
        {
            standUpCoroutine = StartCoroutine(StandUpCoroutine());

            // Se relever en Red Light = puni comme tomber groggy en Red Light, sauf si deja
            // shot pour cette raison durant ce meme Red Light (pas de double peine). Delai
            // volontaire (pas instantane au press) : sinon pas le temps de voir le joueur
            // amorcer sa relevee avant d'etre repris.
            if (gameManager != null && gameManager.IsInRedLight() && !wasShotThisRedLight)
            {
                wasShotThisRedLight = true;
                StartCoroutine(DelayedRedLightStandUpPunish());
            }
        }

        if (InputCrouchPressed && (pauseMenuUI == null || !pauseMenuUI.IsPaused()))
        {
            if (isCrouching)
            {
                InputForceBroomLowOff();
                ExitCrouch();
            }
            else if (pitInteractable == null || !pitInteractable.IsInAnyWater())
            {
                InputForceBroomLowOff();
                EnterCrouch();
            }
        }

        if (InputSprintPressed && isCrouching)
        {
            InputForceBroomLowOff();
            ExitCrouch();
        }


        if (animator != null)
        {
            Vector3 animVelocity;

            if (isSlippery && moveInput.magnitude < 0.1f)
            {
                animVelocity = Vector3.zero;
            }
            else if (!isSlippery && movementTicked)
            {
                // Sol normal : vitesse de marche lissee (intention + accel/freinage, sans tapis,
                // plateformes ni knockback) -> l'anim suit la deceleration a l'arret
                animVelocity = transform.InverseTransformDirection(currentVelocity);
            }
            else if (moveInput.magnitude < 0.1f)
            {
                animVelocity = Vector3.zero;
            }
            else
            {
                Vector3 worldDir = GetCameraRelativeMovement(moveInput);
                float targetSpeed = CalculateSpeed();
                animVelocity = transform.InverseTransformDirection(worldDir * targetSpeed);
            }

            animator.SetFloat("SpeedX", animVelocity.x);
            animator.SetFloat("SpeedZ", animVelocity.z);

            animator.SetBool("IsCrouching", isCrouching);
            bool broomLowIdle = InputBroomLowActive && moveInput.magnitude < 0.1f;
            bool broomLowMoving = InputBroomLowActive && moveInput.magnitude >= 0.1f;
            animator.SetBool("BroomLowIdle", broomLowIdle);
            animator.SetBool("BroomLowMoving", broomLowMoving);
            int broomLowLayerIndex = animator.GetLayerIndex("BroomLow");
            float targetBroomLowWeight = broomLowMoving ? 1f : 0f;
            float currentBroomLowWeight = animator.GetLayerWeight(broomLowLayerIndex);
            animator.SetLayerWeight(broomLowLayerIndex, Mathf.Lerp(currentBroomLowWeight, targetBroomLowWeight, 10f * Time.deltaTime));
        }

        bool broomLowNow = InputBroomLowActive;
        if (broomLowNow && !wasBroomLowActive)
        {
            BroomLowFeedback feedback = GetComponent<BroomLowFeedback>();
            if (feedback != null) feedback.OnBroomLowEnter();
        }
        else if (!broomLowNow && wasBroomLowActive)
        {
            BroomLowFeedback feedback = GetComponent<BroomLowFeedback>();
            if (feedback != null) feedback.OnBroomLowExit();
        }
        wasBroomLowActive = broomLowNow;

        if (!isClimbing)
        {
            isImmuneToGrab = !IsGrounded() || isDashing;
        }
    }

    void FixedUpdate()
    {
        movementTicked = false;
        if (stats == null) return;
        if (grabState == GrabState.Recoil || grabState == GrabState.Knockdown) return;
        if (isFrozen) return;
        if (isGroggy) return;
        if (isPushing) return;
        if (isSweeping) return; // AJOUT
        if (isDashing) return;

        HandleStepClimb();
        HandleMovement();
        movementTicked = true;
    }

    void HandleInput()
    {
        if (Time.timeScale == 0f)
        {
            moveInput = Vector3.zero;
            return;
        }

        if (grabState != GrabState.None || stunBySentinel || !canMove || isClimbing || isGroggy || isSweeping)
        {
            moveInput = Vector3.zero;
            return;
        }


        if (isFrozen)
        {
            moveInput = Vector3.zero;
            return;
        }

        // Pilote automatique : la direction monde imposee remplace le stick (pleine course, pas de dash)
        if (forcedMoveWorld.HasValue)
        {
            moveInput = WorldToCameraInput(forcedMoveWorld.Value);
            return;
        }

        Vector2 inputVector = InputMove;

        // NOUVEAU : Garder la magnitude AVANT de normaliser
        float inputMagnitude = inputVector.magnitude;

        // Normaliser juste pour la direction
        Vector3 direction = new Vector3(inputVector.x, 0f, inputVector.y).normalized;

        // Multiplier par la magnitude originale pour garder l'intensit� du stick
        moveInput = direction * Mathf.Clamp01(inputMagnitude);

        // Anti-rebond : au relachement brusque, le ressort du stick depasse le centre et donne une
        // ou deux frames d'inclinaison faible dans la direction opposee -> le perso se retournait.
        // En mouvement (sol normal), une inclinaison opposee sous le seuil est traitee comme un relachement.
        if (!isSlippery && moveInput.magnitude < stats.stickReboundThreshold && moveInput.magnitude >= 0.1f
            && currentVelocity.magnitude > 0.5f)
        {
            Vector3 inputWorldDir = GetCameraRelativeMovement(moveInput);
            if (Vector3.Angle(inputWorldDir, currentVelocity) > 90f)
                moveInput = Vector3.zero;
        }

        // Dash
        if (InputSprintPressed && CanDash())
        {
            Vector3 dashDir = GetCameraRelativeMovement(moveInput);
            StartCoroutine(DashCoroutine(dashDir));
        }
    }

    void HandleStamina()
    {
        // Regen passive (pas de condition sprint)
        currentStamina += stats.staminaRegenPerSecond * Time.deltaTime;
        float enduranceMult = ModifierApplier.Instance != null ? ModifierApplier.Instance.enduranceMultiplier : 1f;
        currentStamina = Mathf.Min(stats.maxStamina * enduranceMult, currentStamina);
    }

    void HandleStepClimb()
    {
        // AJOUTER ICI : check conditions bloquantes
        if (isClimbing || grabState != GrabState.None || moveInput.magnitude < 0.1f)
            return;

        Vector3 moveDirection = GetCameraRelativeMovement(moveInput);

        Vector3 rayStart = transform.position + Vector3.up * stepRayHeightOffset;
        RaycastHit hitLower;

        if (Physics.Raycast(rayStart, moveDirection, out hitLower, stepCheckDistance, LayerMask.GetMask("Ground", "Obstacle")))
        {
            Vector3 upperRayStart = transform.position + moveDirection * stepCheckDistance + Vector3.up * maxStepHeight;
            RaycastHit hitUpper;

            if (Physics.Raycast(upperRayStart, Vector3.down, out hitUpper, maxStepHeight, LayerMask.GetMask("Ground", "Obstacle")))
            {
                float stepHeight = hitUpper.point.y - transform.position.y;

                if (stepHeight > 0.05f && stepHeight <= maxStepHeight)
                {
                    // CALCULER VELOCITY Y PROPORTIONNELLE
                    Vector3 currentVel = rb.linearVelocity;
                    float horizontalSpeed = new Vector3(currentVel.x, 0f, currentVel.z).magnitude;

                    float ratio = stepHeight / stepCheckDistance;
                    float targetVelocityY = stepHeight * 20f;

                    // APPLIQUER VELOCITY Y
                    Vector3 newVelocity = rb.linearVelocity;
                    newVelocity.y = targetVelocityY;
                    rb.linearVelocity = newVelocity;

                    return; // Step climb actif, Y reste unfreeze
                }
            }
        }

        
    }


    public void ApplyKnockdown(Vector3 knockbackDirection, float force, float duration)
    {
        if (grabState == GrabState.Grabbed)
        {
            GrabAttack[] allGrabs = FindObjectsByType<GrabAttack>(FindObjectsSortMode.None);
            foreach (GrabAttack grab in allGrabs)
            {
                if (grab.isGrabbing)
                {
                    grab.ForceStop();
                }
            }
        }

        StartCoroutine(KnockdownCoroutine(knockbackDirection, force, duration));
    }

    public void ApplyKnockback(Vector3 knockbackVelocity, float stunDuration = 0.3f)
    {
        StartCoroutine(KnockbackCoroutine(knockbackVelocity, stunDuration));
    }

    public void ApplyProgressivePush(Vector3 direction, float force, float duration)
    {
        StartCoroutine(ProgressivePushCoroutine(direction, force, duration));
    }


   IEnumerator SweepCoroutine()
{
        isSweepImmune = true;

        isSweeping = true;
    canMove = false;
    isGroggyReached = false;
    rb.linearVelocity = Vector3.zero;

    animator.SetTrigger("Sweep");

    yield return null;

    while (animator.GetCurrentAnimatorStateInfo(0).IsName("Sweep") &&
           animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 0.95f)
    {
        yield return null;
    }

    isSweeping = false;
    // EnterGroggyState() supprime
}

    IEnumerator SweepFromObstacleCoroutine()
    {
        isSweepImmune = true;
        isSweeping = true;
        canMove = false;
        isGroggyReached = false;
        rb.linearVelocity = Vector3.zero;

        animator.SetTrigger("Sweep");

        yield return null;

        while (animator.GetCurrentAnimatorStateInfo(0).IsName("Sweep") &&
               animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 0.95f)
        {
            yield return null;
        }

        isSweeping = false;
        // EnterGroggyState() supprime - c'est l'animation event qui s'en charge
    }

    IEnumerator ProgressivePushCoroutine(Vector3 direction, float force, float duration)
    {
        isPushing = true;

        float elapsed = 0f;
        float forcePerFrame = force / duration;

        while (elapsed < duration)
        {
            rb.AddForce(direction * forcePerFrame * Time.deltaTime, ForceMode.VelocityChange);
            elapsed += Time.deltaTime;
            yield return null;
        }

        isPushing = false;
    }
    public void EnterGroggyState()
    {
        if (standUpCoroutine != null)
        {
            StopCoroutine(standUpCoroutine);
            standUpCoroutine = null;
        }

        isGroggy = true;
        canMove = false;
        Debug.Log("[Player] Entre en etat groggy");
    }
    public void OnGroggyStart()
    {
        isSweeping = false;
        canMove = false;
        if (gameManager != null && gameManager.IsInRedLight())
        {
            isGroggyStunned = true;
            wasShotThisRedLight = true;
            gameManager.ExecutePlayerShotOnGroggy(this);
            StartCoroutine(GroggyStunCoroutine());
        }
        else
        {
            isGroggyReached = true;
            EnterGroggyState();
        }
    }

    IEnumerator GroggyStunCoroutine()
    {
        yield return new WaitForSeconds(gameManager.sentinel.stunDuration);
        isGroggyStunned = false;
        isGroggyReached = true;
        EnterGroggyState();
    }

    IEnumerator DelayedRedLightStandUpPunish()
    {
        yield return new WaitForSeconds(1f);

        if (!isGroggy) yield break; // deja debout (relevee terminee avant le delai) ou mort entre-temps
        if (gameManager == null || !gameManager.IsInRedLight()) yield break; // plus en Red Light, pas puni

        // Ne touche pas a StandUpCoroutine ni a l'animator : l'interrompre ici (EnterGroggyState)
        // desynchronise l'animator (reste a mi-chemin de l'anim StandUp, plus jamais capable de
        // retransitionner correctement) et bloque le joueur debout pour de bon. Les degats/feedback
        // suffisent comme punition ; si ca tue, DeathSequence + MultiRespawn gerent deja la suite
        // (ResetSweepGroggyState stoppe la coroutine fantome au respawn).
        gameManager.ExecutePlayerShotOnGroggy(this);
    }

    
    IEnumerator StandUpCoroutine()
    {
        CommentPanel.Hide();

        animator.SetTrigger("StandUp");

        yield return null;

        // Attendre d'etre bien dans StandUp
        yield return new WaitUntil(() => animator.GetCurrentAnimatorStateInfo(0).IsName("StandUp") && !animator.IsInTransition(0));

        // Puis attendre 70%
        while (animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 0.7f)
        {
            yield return null;
        }

        isGroggy = false;
        canMove = true;
        isGroggyReached = false;
        isSweepImmune = false;
        standUpCoroutine = null;
    }

    IEnumerator KnockbackCoroutine(Vector3 knockbackVel, float duration)
    {
        enabled = false;
        knockbackVel.y = rb.linearVelocity.y;
        rb.linearVelocity = knockbackVel;
        yield return new WaitForSeconds(duration);
        enabled = true;
    }

    IEnumerator KnockdownCoroutine(Vector3 direction, float force, float duration)
    {
        grabState = GrabState.Knockdown;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        rb.linearVelocity = direction * force;
        yield return new WaitForSeconds(duration);
        if (grabState == GrabState.Knockdown)
        {
            grabState = GrabState.None;
        }
    }

    public void HandleMovement()
    {
        float accelCoef = isSlippery ? slipperyAccel : 20f;
        float brakeCoef = isSlippery ? slipperyBrake : 15f;
        float rotCoef = isSlippery ? slipperyRotation : 40f;

        Vector3 moveDirection = Vector3.zero;

        if (moveInput.magnitude < 0.1f)
        {
            if (isSlippery)
                currentVelocity = Vector3.Lerp(currentVelocity, Vector3.zero, brakeCoef * Time.fixedDeltaTime);
            else if (stats.stopDuration <= 0f)
                currentVelocity = Vector3.zero;
            else
            {
                // Freinage lineaire : arret net au bout de stopDuration (depuis moveSpeed), sans traine residuelle
                float decel = stats.moveSpeed / stats.stopDuration;
                currentVelocity = Vector3.MoveTowards(currentVelocity, Vector3.zero, decel * Time.fixedDeltaTime);
            }
        }
        else
        {
            moveDirection = GetCameraRelativeMovement(moveInput);
            float targetSpeed = CalculateSpeed();
            Vector3 targetVelocity = moveDirection * targetSpeed;
            if (isSlippery)
                currentVelocity = Vector3.Lerp(currentVelocity, targetVelocity, accelCoef * Time.fixedDeltaTime);
            else if (stats.startDuration <= 0f)
                currentVelocity = targetVelocity;
            else
            {
                // Acceleration lineaire sur la norme seulement : pleine vitesse au bout de startDuration
                // (depuis l'arret). La direction est lissee a part (rotation autour de Y, meme coef que
                // l'ancien Lerp) : filtre les micro-tremblements du stick sans faire chuter la vitesse en virage
                float accel = stats.moveSpeed / stats.startDuration;
                float speed = Mathf.MoveTowards(currentVelocity.magnitude, targetSpeed, accel * Time.fixedDeltaTime);

                Vector3 direction = moveDirection;
                if (currentVelocity.sqrMagnitude > 0.0001f)
                {
                    Vector3 currentDir = currentVelocity.normalized;
                    float angle = Vector3.SignedAngle(currentDir, moveDirection, Vector3.up);
                    float t = Mathf.Clamp01(accelCoef * Time.fixedDeltaTime);
                    direction = Quaternion.AngleAxis(angle * t, Vector3.up) * currentDir;
                }
                currentVelocity = direction * speed;
            }
        }

        if (lockSystem != null && lockSystem.IsLocked)
        {
            Vector3 targetDirection = lockSystem.GetTargetDirection();
            if (targetDirection != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(targetDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotCoef * Time.fixedDeltaTime);
            }
        }
        else
        {
            if (moveInput.magnitude > 0.1f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotCoef * Time.fixedDeltaTime);
            }
        }

        Vector3 finalVelocity = new Vector3(currentVelocity.x, rb.linearVelocity.y, currentVelocity.z);

        if (brightEyesAttractor != null)
        {
            Vector3 directionToAttractor = (brightEyesAttractor.position - transform.position).normalized;
            directionToAttractor.y = 0f;
            finalVelocity += directionToAttractor * brightEyesForce;
        }

        DetectMovingPlatform();
        if (currentPlatform != null)
        {
            animatedPlatform = null;
            RotatingPlatform rotPlatform = currentPlatform.GetTransform().GetComponent<RotatingPlatform>();

            if (rotPlatform != null)
            {
                if (moveInput.magnitude < 0.1f)
                {
                    Vector3 pivotPoint = rotPlatform.GetTransform().position + new Vector3(
                        rotPlatform.settings.pivotOffset.x,
                        0f,
                        rotPlatform.settings.pivotOffset.y
                    );

                    float angleThisFrame = rotPlatform.settings.rotationSpeed * Time.fixedDeltaTime;
                    if (!rotPlatform.settings.clockwise)
                        angleThisFrame = -angleThisFrame;

                    Vector3 directionFromPivot = transform.position - pivotPoint;
                    directionFromPivot = Quaternion.Euler(0f, angleThisFrame, 0f) * directionFromPivot;
                    transform.position = pivotPoint + directionFromPivot;

                    transform.Rotate(Vector3.up, angleThisFrame);
                }
                else
                {
                    Vector3 tangentialVel = rotPlatform.GetTangentialVelocityAtPoint(transform.position);
                    finalVelocity.x += tangentialVel.x * rotPlatform.settings.playerInfluence;
                    finalVelocity.z += tangentialVel.z * rotPlatform.settings.playerInfluence;
                }
            }
            else
            {
                ConveyorBelt belt = currentPlatform.GetTransform().GetComponent<ConveyorBelt>();
                SplineConveyor splineBelt = currentPlatform.GetTransform().GetComponent<SplineConveyor>();
                // APRES : ajouter le else generique (LavaTrain, RisingPlatform depuis le sol, etc.)
                if (belt != null)
                {
                    if (moveInput.magnitude < 0.1f)
                        transform.position += belt.GetPlatformVelocity() * Time.fixedDeltaTime;
                    else
                    {
                        Vector3 beltVelocity = belt.GetPlatformVelocity();
                        finalVelocity.x += beltVelocity.x;
                        finalVelocity.z += beltVelocity.z;
                    }
                }
                else if (splineBelt != null)
                {
                    Vector3 beltVelocity = splineBelt.GetVelocityAtPoint(transform.position);
                    if (moveInput.magnitude < 0.1f)
                        transform.position += beltVelocity * Time.fixedDeltaTime;
                    else
                    {
                        finalVelocity.x += beltVelocity.x;
                        finalVelocity.z += beltVelocity.z;
                    }
                }
                else
                {
                    // Plateforme generique mobile (LavaTrain, etc.) : transport par delta de position
                    Vector3 platformDelta = currentPlatform.GetTransform().position - lastPlatformPosition;
                    transform.position += platformDelta;
                    lastPlatformPosition = currentPlatform.GetTransform().position;
                }
            }
        }
        else
        {
            DetectAnimatedPlatform();
            if (animatedPlatform != null)
                finalVelocity += GetAnimatedPlatformCarryVelocity();
        }

        rb.linearVelocity = RemoveWallPush(finalVelocity);
    }
    float CalculateSpeed()
    {
        float baseSpeed = stats.GetAdjustedSpeed(currentHealth);
        float stickMagnitude = moveInput.magnitude;
        baseSpeed *= stickMagnitude;

       

        // AJOUTE CES LIGNES :
        if (isCrouching)
        {
            baseSpeed *= stats.crouchSpeedMultiplier;
        }

        baseSpeed *= swarmSlowdownMultiplier;
        baseSpeed *= brightEyesSlowdown;
        baseSpeed *= waterSlowdownMultiplier;

        return baseSpeed;
    }

    // === PILOTE AUTOMATIQUE (fin du boss Rush Hour IV, BossEndRun) ===
    // Direction monde imposee (XZ) : remplace le stick dans HandleInput. null = stick normal.
    private Vector3? forcedMoveWorld;

    public bool HasForcedMove => forcedMoveWorld.HasValue;

    public void SetForcedMove(Vector3 worldDirection)
    {
        worldDirection.y = 0f;
        if (worldDirection.sqrMagnitude < 0.0001f) { forcedMoveWorld = null; return; }
        forcedMoveWorld = worldDirection.normalized;
    }

    public void ClearForcedMove()
    {
        forcedMoveWorld = null;
    }

    // Inverse de GetCameraRelativeMovement : direction monde -> faux stick (x = droite camera, z = avant camera)
    Vector3 WorldToCameraInput(Vector3 worldDir)
    {
        if (cameraTransform == null)
            return worldDir;

        Vector3 forward = cameraTransform.forward;
        Vector3 right = cameraTransform.right;
        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        return new Vector3(Vector3.Dot(worldDir, right), 0f, Vector3.Dot(worldDir, forward)).normalized;
    }

    Vector3 GetCameraRelativeMovement(Vector3 input)
    {
        if (cameraTransform == null)
            return input;

        Vector3 forward = cameraTransform.forward;
        Vector3 right = cameraTransform.right;

        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        return (forward * input.z + right * input.x).normalized;
    }

    public void ApplyBrightEyesAttraction(Transform attractor, float force, float slowdown)
    {
        brightEyesAttractor = attractor;
        brightEyesForce = force;
        brightEyesSlowdown = slowdown;
    }

    public void RemoveBrightEyesAttraction()
    {
        brightEyesAttractor = null;
        brightEyesForce = 0f;
        brightEyesSlowdown = 1f;
    }
    public void UpdateStamina(float newStamina)
    {
        currentStamina = Mathf.Clamp(newStamina, 0f, stats.maxStamina);
    }

    public void UpdateHealth(float newHealth)
    {
        currentHealth = newHealth;
    }

    public void ForceStop()
    {
        moveInput = Vector3.zero;
        currentVelocity = Vector3.zero;
        rb.linearVelocity = Vector3.zero;
    }

    public float GetCurrentStamina()
    {
        return currentStamina;
    }

    public float GetBaseMaxStamina()
    {
        return stats.maxStamina;
    }

    public float GetRealMaxStamina()
    {
        float enduranceMult = ModifierApplier.Instance != null ? ModifierApplier.Instance.enduranceMultiplier : 1f;
        return stats.maxStamina * enduranceMult;
    }

    public void ApplySwarmSlowdown(float multiplier)
    {
        swarmSlowdownMultiplier = multiplier;
    }

    public void RemoveSwarmSlowdown()
    {
        swarmSlowdownMultiplier = 1f;
    }

    public void ApplyWaterSlowdown(float multiplier)
    {
        waterSlowdownMultiplier = multiplier;
    }

    public void RemoveWaterSlowdown()
    {
        waterSlowdownMultiplier = 1f;
    }
    public void ApplySwarmVision(bool active)
    {
        isInSwarmVision = active;


    }

    void EnterCrouch()
    {
        isCrouching = true;

        // SUPPRIME TOUTE LA PARTIE MESH (lignes playerMesh.localScale)

        // GARDE ET CORRIGE le collider (d�tection sentinelle)
        if (capsuleCollider != null)
        {
            float newHeight = originalColliderHeight * 0.5f; //  CORRIGE ICI
            capsuleCollider.height = newHeight;
            capsuleCollider.center = new Vector3(
                originalColliderCenter.x,
                newHeight * 0.5f,
                originalColliderCenter.z
            );
        }
    }

    public void ExitCrouch()
    {
        if (!isCrouching) return;

        isCrouching = false;

        // SUPPRIME TOUTE LA PARTIE MESH

        // GARDE la restauration collider
        if (capsuleCollider != null)
        {
            capsuleCollider.height = originalColliderHeight;
            capsuleCollider.center = originalColliderCenter;
        }
    }

    public void ResetAllInputs()
    {
        moveInput = Vector3.zero;
        currentVelocity = Vector3.zero;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
    }
    public bool IsCrouching()
    {
        return isCrouching;
    }

    public bool IsSweeping()
    {
        return isSweeping;
    }

    public bool IsGroggy()
    {
        return isGroggy;
    }
    public bool IsGroggyStunned()
    {
        return isGroggyStunned;
    }

    // Multi : si le joueur meurt pendant Sweep/Groggy/StandUp/GroggyStun, la coroutine en
    // cours continue de tourner en arriere-plan - desactiver le composant (DeathSequence)
    // n'arrete pas ses coroutines deja lancees. Sans ca, elle finit par ecrire un etat perime
    // (canMove=false, isGroggy=true...) par-dessus le joueur deja respawn, qui reste alors
    // bloque (l'animator n'est plus dans le bon etat pour rejouer StandUp). A appeler au respawn.
    public void ResetSweepGroggyState()
    {
        StopAllCoroutines();

        isSweeping = false;
        isSweepImmune = false;
        isGroggy = false;
        isGroggyReached = false;
        isGroggyStunned = false;
        wasShotThisRedLight = false;
        standUpCoroutine = null;
    }

   

    
    public Vector3 GetMoveInput()
    {
        Vector2 input = InputMove;
        Vector3 input3D = new Vector3(input.x, 0f, input.y);
        return transform.TransformDirection(input3D);
    }
    // === FREEZE FUNCTIONS ===
    private Color originalColor; // <--- ajoute cette ligne dans tes variables priv�es

    void StartFreeze()
    {
        isFrozen = true;
        canMove = false;
        rb.linearVelocity = Vector3.zero;

        if (playerRenderer != null)
        {
            // On sauvegarde la couleur du mat�riau (pas le mat�riau lui-m�me)
            originalColor = playerRenderer.material.color;

            // Et on le rend bleu
            playerRenderer.material.color = Color.blue;
        }

        Debug.Log("Player is now FROZEN");
    }

    void EndFreeze()
    {
        isFrozen = false;
        canMove = true;

        if (playerRenderer != null)
        {
            // On restaure simplement la couleur sauvegard�e
            playerRenderer.material.color = originalColor;
        }

        Debug.Log("Player UNFROZEN");
    }

    private bool IsGrounded()
    {
        float rayLength = 0.3f;
        Vector3 rayStart = transform.position + Vector3.up * 0.1f; // L�g�rement au-dessus des pieds
        return Physics.Raycast(rayStart, Vector3.down, rayLength, LayerMask.GetMask("Ground", "LavaTrain"));
    }


    void DetectMovingPlatform()
    {
        if (!IsGrounded())
        {
            currentPlatform = null;
            return;
        }

        float rayLength = 0.3f;
        Vector3 rayStart = transform.position + Vector3.up * 0.1f;
        RaycastHit hit;

        if (Physics.Raycast(rayStart, Vector3.down, out hit, rayLength, LayerMask.GetMask("Ground", "LavaTrain")))
        {
            IMovingPlatform platform = hit.collider.GetComponent<IMovingPlatform>();

            if (platform != null)
            {
                if (currentPlatform != platform)
                {
                    // Nouvelle plateforme
                    currentPlatform = platform;
                    lastPlatformPosition = platform.GetTransform().position;
                }
            }
            else
            {
                currentPlatform = null;
            }
        }
        else
        {
            currentPlatform = null;
        }
    }
    void DetectAnimatedPlatform()
    {
        AnimatedPlatform found = null;

        if (IsGrounded())
        {
            Vector3 rayStart = transform.position + Vector3.up * 0.1f;
            if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 0.3f, LayerMask.GetMask("Ground")))
                found = hit.collider.GetComponentInParent<AnimatedPlatform>();
        }

        if (found != animatedPlatform && found != null)
        {
            lastAnimatedPlatformPosition = found.Position;
            lastAnimatedPlatformRotation = found.Rotation;
        }
        animatedPlatform = found;
    }

    // Deplacement + rotation de la salle depuis le pas precedent, converti en vitesse
    // (pas de teleport : garde l'interpolation du Rigidbody et les collisions)
    Vector3 GetAnimatedPlatformCarryVelocity()
    {
        Vector3 platformPosition = animatedPlatform.Position;
        Quaternion platformRotation = animatedPlatform.Rotation;
        Quaternion deltaRotation = platformRotation * Quaternion.Inverse(lastAnimatedPlatformRotation);

        Vector3 offset = rb.position - lastAnimatedPlatformPosition;
        Vector3 target = platformPosition + deltaRotation * offset;
        Vector3 carry = (target - rb.position) / Time.fixedDeltaTime;
        carry.y = 0f;

        // Ne touche a l'orientation du joueur que si la salle a tourne ce pas-ci
        if (Quaternion.Angle(deltaRotation, Quaternion.identity) > 0.01f)
        {
            Vector3 forward = deltaRotation * transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f)
                rb.MoveRotation(Quaternion.LookRotation(forward));
        }

        lastAnimatedPlatformPosition = platformPosition;
        lastAnimatedPlatformRotation = platformRotation;
        return carry;
    }

    bool CanDash()
    {
        if (isDashing) return false;
        // Le lunge est un vrai saut : pas de relance en l'air (double saut), sauf coyote time apres un bord
        if (Time.time - lastSupportTime > stats.dashCoyoteTime && !IsAboveRisingPlatform()) return false;
        if (isClimbing) return false;
        if (isCrouching) return false;
        if (grabState != GrabState.None) return false;
        if (stunBySentinel) return false;
        if (moveInput.magnitude < 0.1f) return false; // Pas de dash sur place
        if (currentStamina < stats.dashStaminaCost) return false;
        if (Time.time < lastDashTime + stats.dashCooldown) return false;
        if (pitInteractable != null && pitInteractable.IsInAnyWater()) return false;

        return true;
    }

    // RisingPlatform deplace son transform hors physique : en descente, la capsule decroche de quelques
    // millimetres a chaque pas et perd ses contacts (plus d'appui -> lunge refuse). Juste au-dessus
    // d'une RisingPlatform, on compte donc l'appui par un rayon court, tous layers (2026-12-14).
    private const float risingPlatformSupportGap = 0.08f;

    bool IsAboveRisingPlatform()
    {
        Vector3 rayStart = transform.position + Vector3.up * 0.1f;
        RaycastHit[] hits = Physics.RaycastAll(rayStart, Vector3.down, 0.1f + risingPlatformSupportGap,
            ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.GetComponentInParent<RisingPlatform>() != null)
                return true;
        }
        return false;
    }

    // Multi : declenchee par BroomAttackSystem quand ce joueur n'a pas de balai (bouton d'attaque
    // -> bousculade). Si un autre joueur est dans la portee/l'angle de la direction donnee, lui
    // applique un knockback (ApplyKnockback, deja utilise par les attaques ennemies). Inerte en solo
    // (aucun autre PlayerPhysicsMovement sur le layer Human).
    public void TryShove(Vector3 facingDir)
    {
        Collider[] hits = Physics.OverlapSphere(transform.position + Vector3.up * 1f, stats.shoveRange, LayerMask.GetMask("Human"));

        foreach (Collider hit in hits)
        {
            if (hit.gameObject == gameObject) continue;

            PlayerPhysicsMovement target = hit.GetComponent<PlayerPhysicsMovement>();
            if (target == null) continue;

            PlayerHealth targetHealth = hit.GetComponent<PlayerHealth>();
            if (targetHealth != null && targetHealth.IsDead()) continue;

            Vector3 toTarget = hit.transform.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.0001f) continue;
            toTarget.Normalize();

            if (Vector3.Angle(facingDir, toTarget) > stats.shoveAngle / 2f) continue;

            target.ApplyKnockback(toTarget * stats.shoveKnockbackForce, stats.shoveStunDuration);

            // Placeholder feedback en attendant une vraie anim de bousculade : reutilise l'anim/flash "Shot".
            PlayerDetectionFeedback targetFeedback = hit.GetComponent<PlayerDetectionFeedback>();
            if (targetFeedback != null)
                targetFeedback.OnImpactPlaceholder();
            break;
        }
    }

    IEnumerator DashCoroutine(Vector3 direction)
    {
        // Consommer stamina
        currentStamina -= stats.dashStaminaCost;
        currentStamina = Mathf.Max(0f, currentStamina);

        // Setup dash
        isDashing = true;
        lastDashTime = Time.time; // ICI au lieu de la fin
        lastSupportTime = -999f; // le coyote time ne doit pas rouvrir un lunge juste apres le decollage
        if (animator != null)
            animator.SetTrigger("DoDash");

        dashDirection = direction.normalized;
        float dashSpeed = stats.dashDistance / stats.dashDuration;

        // Bloquer inputs normaux
        canMove = false;

        // Vrai saut : impulsion verticale pour atteindre dashJumpHeight, la gravite fait la suite.
        // La capsule decolle (petits vides, marches plus hautes, plateforme a plateforme).
        if (stats.dashJumpHeight > 0f)
        {
            Vector3 v = rb.linearVelocity;
            v.y = Mathf.Sqrt(2f * Physics.gravity.magnitude * stats.dashJumpHeight);
            rb.linearVelocity = v;
        }

        float elapsed = 0f;
        while (elapsed < stats.dashDuration)
        {
            // Forcer velocity dans dashDirection
            Vector3 dashVelocity = dashDirection * dashSpeed;
            dashVelocity.y = rb.linearVelocity.y; // Garder gravit�
            rb.linearVelocity = RemoveWallPush(dashVelocity);

            elapsed += Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }

        // Fin dash
        isDashing = false;
        canMove = true;
    }

    public void TriggerSweep()
    {
        if (isSweeping || isSweepImmune) return;
        isSweeping = true;
        isDashing = false;
        canMove = false;

        if (gameManager != null && gameManager.IsInRedLight())
            StartCoroutine(SweepFeedbackCoroutine());

        StartCoroutine(SweepCoroutine());
    }

    IEnumerator SweepFeedbackCoroutine()
    {
        if (detectionFeedback != null) detectionFeedback.OnDetected();
        yield return new WaitForSeconds(0.5f);
        if (detectionFeedback != null) detectionFeedback.OnNoLongerDetected();
    }

    public void TriggerSweepFromObstacle()
    {
        isSweeping = true;
        isDashing = false;
        canMove = false;
        StartCoroutine(SweepFromObstacleCoroutine());
    }
    public RisingPlatform GetCurrentRisingPlatform()
    {
        float rayLength = 0.3f;
        Vector3 rayStart = transform.position + Vector3.up * 0.1f;
        RaycastHit hit;

        if (Physics.Raycast(rayStart, Vector3.down, out hit, rayLength, LayerMask.GetMask("Ground", "LavaTrain")))
        {
            return hit.collider.GetComponent<RisingPlatform>();
        }
        return null;
    }

    public IMovingPlatform GetCurrentPlatform()
    {
        return currentPlatform;
    }
    void OnCollisionEnter(Collision collision)
    {
        if (!InputBroomLowActive) return;
        EnemyHealth eh = collision.gameObject.GetComponent<EnemyHealth>();
        CorpseProjectile corpse = collision.gameObject.GetComponent<CorpseProjectile>();
        if (eh == null && corpse == null) return;
        enemyContactCount++;
        isInContactWithEnemy = true;
        Rigidbody hitRb = collision.rigidbody;
        if (hitRb != null)
            hitRb.linearVelocity = Vector3.zero;
    }

    // Appui pour le lunge : un contact dont la normale pointe vers le haut (pente < ~45 deg), quel que soit
    // le layer (sol, ile, fond de fosse, caisse, corps...). Pas d'appui sur un ennemi ni sur l'autre joueur.
    void OnCollisionStay(Collision collision)
    {
        bool fromBelow = false;
        bool fromSide = false;
        for (int i = 0; i < collision.contactCount; i++)
        {
            float ny = collision.GetContact(i).normal.y;
            if (ny > 0.7f) fromBelow = true;
            else if (Mathf.Abs(ny) < 0.3f) fromSide = true;
        }
        if (!fromBelow && !fromSide) return;

        if (collision.gameObject.GetComponentInParent<EnemyHealth>() != null) return;
        PlayerPhysicsMovement otherPlayer = collision.gameObject.GetComponentInParent<PlayerPhysicsMovement>();
        if (otherPlayer != null && otherPlayer != this) return;

        if (fromBelow)
            lastSupportTime = Time.time;

        if (fromSide)
        {
            // Nouveau pas physique : on oublie les murs du pas precedent
            if (wallNormalsTime != Time.fixedTime)
            {
                wallNormalCount = 0;
                wallNormalsTime = Time.fixedTime;
            }
            for (int i = 0; i < collision.contactCount && wallNormalCount < maxWallNormals; i++)
            {
                Vector3 n = collision.GetContact(i).normal;
                if (Mathf.Abs(n.y) >= 0.3f) continue;
                n.y = 0f;
                wallNormals[wallNormalCount++] = n.normalized;
            }
        }
    }

    // En l'air (aucun appui dessous depuis wallSlideSupportGrace), retire la part horizontale de la vitesse
    // qui rentre dans un mur touche au dernier pas physique. Au sol, rien ne change (gamefeel du frottement).
    private const float wallSlideSupportGrace = 0.05f;
    Vector3 RemoveWallPush(Vector3 velocity)
    {
        if (wallNormalCount == 0) return velocity;
        if (Time.fixedTime - wallNormalsTime > Time.fixedDeltaTime * 1.5f) return velocity;
        if (Time.time - lastSupportTime < wallSlideSupportGrace) return velocity;

        for (int i = 0; i < wallNormalCount; i++)
        {
            float into = velocity.x * wallNormals[i].x + velocity.z * wallNormals[i].z;
            if (into < 0f)
            {
                velocity.x -= wallNormals[i].x * into;
                velocity.z -= wallNormals[i].z * into;
            }
        }
        return velocity;
    }

    void OnCollisionExit(Collision collision)
    {
        EnemyHealth eh = collision.gameObject.GetComponent<EnemyHealth>();
        CorpseProjectile corpse = collision.gameObject.GetComponent<CorpseProjectile>();
        if (eh == null && corpse == null) return;
        enemyContactCount--;
        if (enemyContactCount <= 0)
        {
            enemyContactCount = 0;
            isInContactWithEnemy = false;
        }
    }

    // Remise a zero directe (MultiRespawn apres une mort : pas d'OnCollisionExit quand le collider est coupe).
    // Oublie aussi les zones glissantes en cours.
    public void SetSlippery(bool state, float accel, float brake, float rotation)
    {
        if (!state) slipperyContacts.Clear();
        isSlippery = state;
        slipperyAccel = accel;
        slipperyBrake = brake;
        slipperyRotation = rotation;
    }

    // Zones glissantes touchees (nombre de contacts par zone) : deux surfaces collees ne se marchent plus
    // dessus, quel que soit l'ordre entree/sortie au passage de l'une a l'autre.
    private readonly Dictionary<SlipperyZone, int> slipperyContacts = new Dictionary<SlipperyZone, int>();

    public void EnterSlipperyZone(SlipperyZone zone)
    {
        slipperyContacts.TryGetValue(zone, out int count);
        slipperyContacts[zone] = count + 1;
        // Reglages de la derniere zone touchee
        SetSlippery(true, zone.Accel, zone.Brake, zone.Rotation);
    }

    public void ExitSlipperyZone(SlipperyZone zone)
    {
        if (slipperyContacts.TryGetValue(zone, out int count))
        {
            if (count <= 1) slipperyContacts.Remove(zone);
            else slipperyContacts[zone] = count - 1;
        }

        // Zone detruite ou desactivee entre-temps : on l'oublie
        foreach (SlipperyZone z in new List<SlipperyZone>(slipperyContacts.Keys))
            if (z == null || !z.isActiveAndEnabled) slipperyContacts.Remove(z);

        if (slipperyContacts.Count == 0)
        {
            isSlippery = false;
            return;
        }

        // Encore sur une autre zone : on garde ses reglages
        foreach (SlipperyZone remaining in slipperyContacts.Keys)
        {
            SetSlippery(true, remaining.Accel, remaining.Brake, remaining.Rotation);
            break;
        }
    }

}
