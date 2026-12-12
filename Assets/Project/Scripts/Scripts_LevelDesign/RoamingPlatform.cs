using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Splines;

// Plateforme qui se balade le long d'une spline (aller-retour ou boucle), et qui porte le joueur.
// Meme mouvement que RoamingObstacle, sans balayage ni sons : le joueur peut monter dessus.
// Transport : AnimatedPlatform (ajoute automatiquement) ; colliders du plateau sur le layer Ground.
// Fluidite : deplacement au pas de la physique (FixedUpdate), Rigidbody kinematic en Interpolate.
// Mode "Attend un lancement" : immobile jusqu a Launch() (ex. InteractSwitch dans le chariot),
// puis aller simple jusqu au bout de la spline, avec acceleration et freinage, et On Arrived.
// En edition : posee en direct sur la spline au Starting Progress (mode lancement : au depart, Start Margin compris).
[ExecuteAlways]
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(AnimatedPlatform))]
public class RoamingPlatform : MonoBehaviour
{
    [Header("Spline")]
    [SerializeField] private SplineContainer splineContainer;

    [Header("Mouvement")]
    [SerializeField] private float moveSpeed = 2f;
    [Tooltip("Coche : aller-retour entre les deux bouts. Decoche : boucle (spline fermee conseillee, sinon saut du bout au debut).")]
    [SerializeField] private bool usePingPong = true;
    [SerializeField] private bool reverseDirection = false;

    [Header("Lancement")]
    [Tooltip("Coche : immobile au bout de depart (decale de Start Margin) jusqu a Launch(), puis aller simple jusqu a l autre bout (decale de End Margin). Reverse Direction : de la fin vers le debut. Use Ping Pong et Starting Progress sont alors ignores.")]
    [SerializeField] private bool waitForLaunch = false;
    [Tooltip("Temps pour atteindre Move Speed apres le lancement (secondes). 0 = depart sec.")]
    [SerializeField, Min(0f)] private float accelerationTime = 1f;
    [Tooltip("Temps de freinage avant l arrivee (secondes). 0 = arret sec.")]
    [SerializeField, Min(0f)] private float decelerationTime = 1f;
    [Tooltip("Ecart entre le debut de la spline et le pivot du chariot au depart (metres). Ex. demi-longueur du chariot pour qu il ne depasse pas du bout de la piste.")]
    [SerializeField, Min(0f)] private float startMargin = 0f;
    [Tooltip("Ecart entre le pivot du chariot et la fin de la spline a l arrivee (metres).")]
    [SerializeField, Min(0f)] private float endMargin = 0f;
    [Tooltip("Delai entre l'arret au bout et On Arrived (secondes). La sentinelle juge le mouvement d'un scan a l'autre (0.2 s) : sans delai, la fin du freinage compte encore comme un mouvement.")]
    [SerializeField, Min(0f)] private float arrivedDelay = 0.5f;
    [Tooltip("Appele une fois au bout du trajet, apres Arrived Delay.")]
    [SerializeField] private UnityEvent onArrived;

    [Header("Placement")]
    [Tooltip("Point de depart sur la spline (0 = debut, 1 = fin). La plateforme s'y place en direct en edition.")]
    [SerializeField, Range(0f, 1f)] private float startingProgress = 0f;
    [Tooltip("Decalage par rapport a la spline, dans le sens de la marche : X = sur le cote, Y = en hauteur, Z = en avant / en arriere.")]
    [SerializeField] private Vector3 positionOffset = Vector3.zero;
    [Tooltip("Rotation ajoutee apres l'orientation dans le sens de la marche (degres).")]
    [SerializeField] private Vector3 rotationOffset = Vector3.zero;
    [Tooltip("Coche : la plateforme penche avec la pente de la spline (montee, descente). Decoche : toujours a plat.")]
    [SerializeField] private bool followSlope = false;

    private Rigidbody rb;
    private float currentProgress;
    private float currentDirection = 1f;
    private float splineLength;
    private bool launched;
    private bool arrived;
    private float currentSpeed;

    private void Reset()
    {
        SetupRigidbody();
    }

    private void Awake()
    {
        SetupRigidbody();
    }

    private void SetupRigidbody()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    private void Start()
    {
        if (!Application.isPlaying) return;

        if (splineContainer == null)
        {
            Debug.LogError("[RoamingPlatform] SplineContainer non assigne : " + name);
            enabled = false;
            return;
        }

        splineLength = splineContainer.CalculateLength();
        currentProgress = InitialProgress(splineLength);

        GetPose(currentProgress, out Vector3 position, out Quaternion rotation);
        transform.SetPositionAndRotation(position, rotation);
        rb.position = position;
        rb.rotation = rotation;
    }

    private void FixedUpdate()
    {
        if (!Application.isPlaying || splineContainer == null || splineLength <= 0.001f) return;

        if (waitForLaunch)
        {
            MoveLaunched();
            return;
        }

        float increment = moveSpeed * Time.fixedDeltaTime / splineLength;
        if (reverseDirection) increment = -increment;
        currentProgress += increment * currentDirection;

        if (usePingPong)
        {
            if (currentProgress >= 1f) { currentProgress = 1f; currentDirection = -1f; }
            else if (currentProgress <= 0f) { currentProgress = 0f; currentDirection = 1f; }
        }
        else
        {
            if (currentProgress > 1f) currentProgress -= 1f;
            else if (currentProgress < 0f) currentProgress += 1f;
        }

        GetPose(currentProgress, out Vector3 position, out Quaternion rotation);
        rb.MovePosition(position);
        rb.MoveRotation(rotation);
    }

    // Point de depart : Starting Progress, ou en mode lancement le bout de depart decale de Start Margin.
    private float InitialProgress(float length)
    {
        if (!waitForLaunch) return startingProgress;
        float m = length > 0.001f ? Mathf.Clamp01(startMargin / length) : 0f;
        return reverseDirection ? 1f - m : m;
    }

    // Point d arrivee du mode lancement : le bout d arrivee decale de End Margin.
    private float LaunchTarget(float length)
    {
        float m = length > 0.001f ? Mathf.Clamp01(endMargin / length) : 0f;
        return reverseDirection ? m : 1f - m;
    }

    // Lance l'aller simple (mode Wait For Launch). Ignore si deja parti ou arrive.
    public void Launch()
    {
        if (!waitForLaunch || launched || arrived) return;
        launched = true;
        currentSpeed = 0f;
    }

    // Aller simple : accelere jusqu a Move Speed, freine pour s'arreter pile au bout
    private void MoveLaunched()
    {
        if (!launched || arrived) return;

        float dt = Time.fixedDeltaTime;
        float target = LaunchTarget(splineLength);
        float remaining = Mathf.Abs(target - currentProgress) * splineLength;

        float speed = accelerationTime > 0f
            ? currentSpeed + moveSpeed / accelerationTime * dt
            : moveSpeed;
        speed = Mathf.Min(speed, moveSpeed);
        // Vitesse max qui permet encore de freiner avant le bout
        if (decelerationTime > 0f)
            speed = Mathf.Min(speed, Mathf.Sqrt(2f * (moveSpeed / decelerationTime) * remaining));
        currentSpeed = speed;

        float step = speed * dt;
        if (step >= remaining)
        {
            currentProgress = target;
            arrived = true;
            currentSpeed = 0f;
        }
        else
        {
            currentProgress += (reverseDirection ? -step : step) / splineLength;
        }

        GetPose(currentProgress, out Vector3 position, out Quaternion rotation);
        rb.MovePosition(position);
        rb.MoveRotation(rotation);

        if (arrived) StartCoroutine(InvokeArrivedAfterDelay());
    }

    private System.Collections.IEnumerator InvokeArrivedAfterDelay()
    {
        if (arrivedDelay > 0f) yield return new WaitForSeconds(arrivedDelay);
        onArrived?.Invoke();
    }

    // Pose sur la spline : point, cap de la marche (tangente a plat), puis offsets
    private void GetPose(float progress, out Vector3 position, out Quaternion rotation)
    {
        position = splineContainer.EvaluatePosition(progress);
        Vector3 tangent = (Vector3)splineContainer.EvaluateTangent(progress);
        if (!followSlope || Mathf.Abs(tangent.normalized.y) > 0.99f) tangent.y = 0f;
        Quaternion heading = tangent.sqrMagnitude > 0.000001f
            ? Quaternion.LookRotation(tangent.normalized)
            : transform.rotation * Quaternion.Inverse(Quaternion.Euler(rotationOffset));

        rotation = heading * Quaternion.Euler(rotationOffset);
        position += heading * positionOffset;
    }

    // ============================================
    // EDITION : plateforme tenue par sa spline
    // ============================================

#if UNITY_EDITOR
    private Vector3 lastSnapPosition;
    private Quaternion lastSnapRotation;
    private Matrix4x4 lastSplineMatrix;

    private void OnEnable()
    {
        if (Application.isPlaying) return;
        Spline.Changed += OnSplineChanged;
        UnityEditor.EditorApplication.update += EditorWatch;
        SnapInEditor();
    }

    private void OnDisable()
    {
        Spline.Changed -= OnSplineChanged;
        UnityEditor.EditorApplication.update -= EditorWatch;
    }

    // Deplacer un transform pendant OnValidate provoque des avertissements : on decale d'une frame d'editeur
    private void OnValidate()
    {
        if (Application.isPlaying) return;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null) SnapInEditor();
        };
    }

    private void OnSplineChanged(Spline spline, int knotIndex, SplineModification modification)
    {
        if (splineContainer != null && splineContainer.Spline == spline) SnapInEditor();
    }

    // Spline deplacee en bloc, ou plateforme deplacee a la main : on la remet sur la spline
    private void EditorWatch()
    {
        if (this == null || Application.isPlaying || splineContainer == null) return;
        if (transform.position != lastSnapPosition || transform.rotation != lastSnapRotation ||
            splineContainer.transform.localToWorldMatrix != lastSplineMatrix)
            SnapInEditor();
    }

    private void SnapInEditor()
    {
        if (Application.isPlaying || splineContainer == null || splineContainer.Spline == null) return;
        // Prefab ouvert en mode Prefab sans sa spline : rien a faire
        if (splineContainer.Spline.Count < 2) return;

        GetPose(InitialProgress(splineContainer.CalculateLength()), out Vector3 position, out Quaternion rotation);
        transform.SetPositionAndRotation(position, rotation);
        lastSnapPosition = transform.position;
        lastSnapRotation = transform.rotation;
        lastSplineMatrix = splineContainer.transform.localToWorldMatrix;
    }
#endif
}
