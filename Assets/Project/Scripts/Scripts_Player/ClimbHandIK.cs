using UnityEngine;

// Pose les mains sur le rebord pendant le climb de TestClimbDetection : elles partent de leur position au debut
// de la rotation et vont droit au rebord (sans monter au-dessus), y restent pendant que le perso se hisse,
// puis sont relachees quand il bascule.
// Ajoute tout seul par TestClimbDetection sur l'objet de l'Animator : OnAnimatorIK n'est appele que la.
// Demande "IK Pass" coche sur le Base Layer de l'Animator.
public class ClimbHandIK : MonoBehaviour
{
    [HideInInspector] public TestClimbDetection climb;

    private Animator animator;
    private bool reaching;
    private Vector3 leftStartLocal, rightStartLocal; // mains au debut de la rotation, en local du perso

    void Awake()
    {
        animator = GetComponent<Animator>();
    }

    void OnAnimatorIK(int layerIndex)
    {
        if (climb == null || animator == null) return;

        float weight = climb.HandPinWeight();
        float reach = climb.HandReach();

        if (weight <= 0f || reach < 0f)
        {
            reaching = false;
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            return;
        }

        if (!reaching)
        {
            reaching = true;
            leftStartLocal = transform.InverseTransformPoint(animator.GetIKPosition(AvatarIKGoal.LeftHand));
            rightStartLocal = transform.InverseTransformPoint(animator.GetIKPosition(AvatarIKGoal.RightHand));
        }

        PinHand(AvatarIKGoal.LeftHand, leftStartLocal, weight, reach);
        PinHand(AvatarIKGoal.RightHand, rightStartLocal, weight, reach);
    }

    private void PinHand(AvatarIKGoal goal, Vector3 startLocal, float weight, float reach)
    {
        Vector3 ledge = climb.HandTargetOnLedge(animator.GetIKPosition(goal));
        Vector3 start = transform.TransformPoint(startLocal);

        // La hauteur arrive avant l'avancee : la main passe au-dessus de l'arete sans la traverser
        float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(reach * 1.4f));
        float across = Mathf.SmoothStep(0f, 1f, reach);
        Vector3 target = new Vector3(
            Mathf.Lerp(start.x, ledge.x, across),
            Mathf.Lerp(start.y, ledge.y, up),
            Mathf.Lerp(start.z, ledge.z, across));

        animator.SetIKPositionWeight(goal, weight);
        animator.SetIKPosition(goal, target);
    }
}
