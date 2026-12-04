using UnityEngine;
public class TargetGroupProxy : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform player;
    [SerializeField] private Transform referenceMainSentinel;
    [SerializeField] private CameraPanningExtension cameraPanning;
    [Header("Y Offset")]
    [SerializeField] private float yOffsetMultiplier = 2f;
    [SerializeField] private float maxZTravelForYOffset = 5f;
    [Header("Z Offset")]
    [SerializeField] private float zOffsetMultiplier = 2f;
    [SerializeField] private float maxZTravelForZOffset = 5f;
    private float yOffset = 0f;
    private float zOffset = 0f;
    [SerializeField] private float offsetYdeBase = -10f ;
    private float positiveZTravel = 0f;
    private float lastPlayerZ;
    [Header("Approche de la porte")]
    [Tooltip("Coche : en approchant de GoalDoorNew, un bonus de Y s'ajoute au Y de MainSentinel")]
    [SerializeField] private bool doorApproachEnabled = true;
    [Tooltip("Ecart en Z (face avant de la porte - joueur) a partir duquel le bonus commence")]
    [SerializeField] private float doorApproachDistance = 10f;
    [Tooltip("Bonus de Y au contact de la porte")]
    [SerializeField] private float doorMaxYOffset = 10f;
    private Transform goalDoorTransform;
    private Collider goalDoorCollider;
    void Start()
    {
        if (player != null)
            lastPlayerZ = player.position.z;

        if (doorApproachEnabled)
        {
            GoalDoorNew door = FindObjectOfType<GoalDoorNew>();
            if (door != null)
            {
                goalDoorTransform = door.transform;
                goalDoorCollider = door.GetComponentInChildren<Collider>();
            }
        }
    }

    // Bonus de Y : 0 au-dela de doorApproachDistance, doorMaxYOffset au contact de la porte
    private float DoorApproachYOffset()
    {
        if (!doorApproachEnabled || goalDoorTransform == null) return 0f;
        float doorZ = goalDoorCollider != null ? goalDoorCollider.bounds.min.z : goalDoorTransform.position.z;
        float deltaZ = doorZ - player.position.z;
        float t = doorApproachDistance > 0f ? 1f - Mathf.Clamp01(deltaZ / doorApproachDistance) : 1f;
        return t * doorMaxYOffset;
    }
    void Update()
    {
        if (player == null) return;

        float playerZDelta = player.position.z - lastPlayerZ;
        lastPlayerZ = player.position.z;

        bool isLowView = cameraPanning != null && cameraPanning.isLowView;

        if (!isLowView)
        {
            if (playerZDelta < 0f)
            {
                yOffset += -playerZDelta;
                yOffset = Mathf.Min(yOffset, maxZTravelForYOffset);
            }
            else if (playerZDelta > 0f)
            {
                yOffset -= playerZDelta;
                yOffset = Mathf.Max(0f, yOffset);
            }
        }

        if (playerZDelta > 0f)
        {
            if (zOffset > 0f)
            {
                zOffset -= playerZDelta;
                zOffset = Mathf.Max(0f, zOffset);
            }
            else
            {
                positiveZTravel += playerZDelta;
                positiveZTravel = Mathf.Min(positiveZTravel, maxZTravelForZOffset);
            }
        }
        else if (playerZDelta < 0f)
        {
            if (positiveZTravel > 0f)
            {
                positiveZTravel += playerZDelta;
                positiveZTravel = Mathf.Max(0f, positiveZTravel);
            }
            else
            {
                zOffset += -playerZDelta;
                zOffset = Mathf.Min(zOffset, maxZTravelForZOffset);
            }
        }

        float baseY = referenceMainSentinel != null ? referenceMainSentinel.position.y : transform.position.y;
        baseY += DoorApproachYOffset();
        float baseZ = referenceMainSentinel != null ? referenceMainSentinel.position.z : transform.position.z;

        float proxyZ = baseZ + positiveZTravel - zOffset * zOffsetMultiplier;

        transform.position = new Vector3(
            player.position.x,
            baseY + player.position.y + offsetYdeBase,
            proxyZ+baseZ
        );
    }
    public void ResetOffsets()
    {
        yOffset = 0f;
        zOffset = 0f;
        positiveZTravel = 0f;
        if (player != null)
            lastPlayerZ = player.position.z;
    }
}