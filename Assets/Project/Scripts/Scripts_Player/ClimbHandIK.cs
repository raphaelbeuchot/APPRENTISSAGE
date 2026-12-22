using System.Collections.Generic;
using UnityEngine;

// Ce qu'un systeme de grimpe donne a ClimbHandIK : quand poser les mains et ou est le rebord.
// Implemente par TestClimbDetection (climb) et PlayerPitInteractable (sortie de pit), chacun avec ses reglages.
public interface IHandLedgeSource
{
    // Poids du blocage des mains (0 = mains de l anim)
    float HandPinWeight();
    // Avancee des mains vers le rebord : 0 a 1 pendant l approche, 1 une fois posees, -1 hors grimpe
    float HandReach();
    // Point du rebord pour une main, a partir de sa position dans l anim
    Vector3 HandTargetOnLedge(Vector3 animatedHand);
}

// Pose les mains sur le rebord pendant une grimpe : elles partent de leur position au debut de l'approche
// et vont droit au rebord (sans monter au-dessus), y restent pendant que le perso se hisse,
// puis sont relachees quand il bascule.
// Ajoute tout seul sur l'objet de l'Animator (OnAnimatorIK n'est appele que la) par chaque systeme de grimpe,
// qui s'y inscrit. Demande "IK Pass" coche sur le Base Layer de l'Animator.
public class ClimbHandIK : MonoBehaviour
{
    [Tooltip("Fige aussi l orientation des mains une fois posees (celle du clip a l instant du contact) : evite que le poignet se torde pendant que le corps se hisse")]
    public bool pinHandRotation = true;

    private readonly List<IHandLedgeSource> sources = new List<IHandLedgeSource>();

    private Animator animator;
    private IHandLedgeSource active;
    private Vector3 leftStartLocal, rightStartLocal; // mains au debut de l'approche, en local du perso
    private bool leftRotPinned, rightRotPinned;
    private Quaternion leftRot, rightRot; // orientation des mains au contact du rebord (monde)

    public void Register(IHandLedgeSource source)
    {
        if (source != null && !sources.Contains(source))
            sources.Add(source);
    }

    void Awake()
    {
        animator = GetComponent<Animator>();
    }

    void OnAnimatorIK(int layerIndex)
    {
        if (animator == null) return;

        // Une seule grimpe a la fois : la premiere source en cours
        IHandLedgeSource current = null;
        foreach (IHandLedgeSource s in sources)
        {
            if (s != null && s.HandReach() >= 0f && s.HandPinWeight() > 0f)
            {
                current = s;
                break;
            }
        }

        if (current == null)
        {
            active = null;
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
            leftRotPinned = rightRotPinned = false;
            return;
        }

        if (current != active)
        {
            active = current;
            leftStartLocal = transform.InverseTransformPoint(animator.GetIKPosition(AvatarIKGoal.LeftHand));
            rightStartLocal = transform.InverseTransformPoint(animator.GetIKPosition(AvatarIKGoal.RightHand));
            leftRotPinned = rightRotPinned = false;
        }

        float weight = current.HandPinWeight();
        float reach = current.HandReach();
        PinHand(current, AvatarIKGoal.LeftHand, leftStartLocal, weight, reach);
        PinHand(current, AvatarIKGoal.RightHand, rightStartLocal, weight, reach);
        PinRotation(AvatarIKGoal.LeftHand, ref leftRotPinned, ref leftRot, weight, reach);
        PinRotation(AvatarIKGoal.RightHand, ref rightRotPinned, ref rightRot, weight, reach);
    }

    // Orientation figee au contact (reach = 1) : prise sur le clip a cet instant, donc pas de saut, puis relachee
    // avec la position
    private void PinRotation(AvatarIKGoal goal, ref bool pinned, ref Quaternion rot, float weight, float reach)
    {
        if (!pinHandRotation)
        {
            pinned = false;
            animator.SetIKRotationWeight(goal, 0f);
            return;
        }
        if (!pinned && reach >= 1f)
        {
            pinned = true;
            rot = animator.GetIKRotation(goal);
        }
        animator.SetIKRotationWeight(goal, pinned ? weight : 0f);
        if (pinned) animator.SetIKRotation(goal, rot);
    }

    private void PinHand(IHandLedgeSource source, AvatarIKGoal goal, Vector3 startLocal, float weight, float reach)
    {
        Vector3 ledge = source.HandTargetOnLedge(animator.GetIKPosition(goal));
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
