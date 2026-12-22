using UnityEngine;

// Incline tout le modele pendant la nage (IsSwimming de l'Animator) : le clip de brasse est trop a plat,
// on releve la tete et on descend les jambes en pivotant autour du bassin.
// En surplace : meme clip, plus lent (parametre SwimSpeed), plus redresse (swimIdleTilt), a sa propre profondeur (swimIdleDepth).
// Le haut du corps garde l inclinaison de nage en surplace.
// Fait pivoter l'objet de l'Animator lui-meme (le Rigidbody et la capsule, sur la racine, ne bougent pas).
// Ajoute tout seul par PlayerPitInteractable sur l'objet de l'Animator.
public class SwimBodyTilt : MonoBehaviour
{
    [HideInInspector] public PlayerPitInteractable pit;

    // Hauteur du bassin dans la pose de nage, au-dessus du pivot du modele (metres)
    private const float PivotHeight = 0.3f;
    // En dessous de cette vitesse d'anim (SpeedX / SpeedZ, m/s), il fait du surplace
    private const float MovingThreshold = 0.1f;

    private Animator animator;
    private Vector3 baseLocalPosition;
    private Quaternion baseLocalRotation;
    private float weight; // 0 hors de l eau, 1 en pleine nage
    private float moving; // 0 surplace, 1 nage en avancant
    private bool hasSwimSpeed;
    private bool parametersChecked;
    private Transform spine;
    private Quaternion spineAnimated;    // rotation locale ecrite par l anim
    private Quaternion spineWritten;     // rotation locale ecrite par ce script
    private bool spineTouched;
    private Transform head;
    private Vector3 headShift; // decalage du modele qui ramene la tete sur l axe, dans le repere du joueur (lisse)
    private const float HeadShiftSmoothing = 0.2f; // secondes : gomme le va-et-vient de la tete pendant la brasse

    void Awake()
    {
        animator = GetComponent<Animator>();
        if (animator != null && animator.isHuman)
        {
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
        }
        baseLocalPosition = transform.localPosition;
        baseLocalRotation = transform.localRotation;
    }

    void LateUpdate()
    {
        if (pit == null || animator == null) return;

        if (!parametersChecked)
        {
            parametersChecked = true;
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.name == "SwimSpeed" && p.type == AnimatorControllerParameterType.Float)
                    hasSwimSpeed = true;
        }

        float step = pit.swimTiltBlend > 0f ? Time.deltaTime / pit.swimTiltBlend : 1f;
        // Coupe des le debut de la sortie de l eau (IsSwimming ne retombe qu a la fin de la sortie)
        bool swimming = animator.GetBool("IsSwimming") && !pit.IsClimbingOut();
        weight = Mathf.MoveTowards(weight, swimming ? 1f : 0f, step);

        float speed = new Vector2(animator.GetFloat("SpeedX"), animator.GetFloat("SpeedZ")).magnitude;
        moving = Mathf.MoveTowards(moving, speed > MovingThreshold ? 1f : 0f, step);

        if (hasSwimSpeed)
            animator.SetFloat("SwimSpeed", Mathf.Lerp(pit.swimIdleSpeed, 1f, moving));

        // Rotation autour de l axe lateral du modele (negatif = tete relevee), le bassin reste en place.
        // Toujours recalcule depuis la pose d origine : jamais de cumul
        float angle = Mathf.Lerp(pit.swimIdleTilt, pit.swimTilt, moving) * weight;
        Quaternion tilt = Quaternion.AngleAxis(angle, Vector3.right);
        Vector3 pivot = Vector3.up * PivotHeight;
        transform.localRotation = baseLocalRotation * tilt;
        // Surplace : le modele monte ou descend de l ecart entre les deux profondeurs (la capsule reste a Swim Depth)
        float lift = (pit.swimDepth - pit.swimIdleDepth) * (1f - moving) * weight;
        Vector3 liftLocal = transform.parent != null ? transform.parent.InverseTransformVector(Vector3.up * lift) : Vector3.up * lift;
        transform.localPosition = baseLocalPosition + baseLocalRotation * (pivot - tilt * pivot) + liftLocal;

        KeepShouldersSwimming((pit.swimTilt - pit.swimIdleTilt) * (1f - moving) * weight);
        CenterOnHead();
    }

    // Recule le modele pour que la tete soit sur l axe du joueur : il tourne autour de sa tete, pas de son
    // bassin (sinon un demi-tour envoie la tete loin de l autre cote). Mesure apres inclinaison, a chaque image.
    private void CenterOnHead()
    {
        if (head == null || transform.parent == null) return;

        Transform root = pit.transform;
        Vector3 offset = head.position - root.position;
        offset.y = 0f;
        Vector3 target = root.InverseTransformVector(-offset) * (pit.swimHeadPivot * weight);
        float k = 1f - Mathf.Exp(-Time.deltaTime / HeadShiftSmoothing);
        headShift = weight > 0f ? Vector3.Lerp(headShift, target, k) : Vector3.zero;

        transform.localPosition += transform.parent.InverseTransformVector(root.TransformVector(headShift));
    }

    // Surplace : le haut du corps garde l inclinaison de nage (sinon les bras de la brasse battent en l air),
    // seuls bassin et jambes se redressent. Contre-rotation de la colonne autour de l axe lateral.
    // L anim n ecrit les os qu aux pas physiques (Animate Physics) : si l os n a pas ete reecrit depuis notre
    // passage, on repart de la pose de l anim gardee, pour ne jamais cumuler.
    private void KeepShouldersSwimming(float counterAngle)
    {
        if (spine == null) return;

        if (!spineTouched || spine.localRotation != spineWritten)
            spineAnimated = spine.localRotation;

        spine.localRotation = spineAnimated;
        if (Mathf.Abs(counterAngle) > 0.01f)
            spine.rotation = Quaternion.AngleAxis(counterAngle, transform.right) * spine.rotation;

        spineWritten = spine.localRotation;
        spineTouched = true;
    }
}
