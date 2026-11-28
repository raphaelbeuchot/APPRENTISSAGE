using System.Collections.Generic;
using UnityEngine;

// Trigger de "nettoyage" pour les props physiques (ex. DUMMY du Trou normand) :
// quand un PhysicsProp entre dans le collider, joue le son de nettoyage et affiche "Cleaned Up !".
// Une seule fois par prop. Ne compte rien (pas d'ennemi, pas de barre d'icones, pas de credit).
// A poser sur un GameObject avec un Collider coche Is Trigger.
[RequireComponent(typeof(Collider))]
public class PropCleanTrigger : MonoBehaviour
{
    [SerializeField] private AudioClip cleanSound;
    [SerializeField, Range(0f, 1f)] private float volume = 1f;
    [SerializeField] private string commentKey = "comment.cleanedup";

    private AudioSource audioSource;
    private readonly HashSet<PhysicsProp> cleaned = new HashSet<PhysicsProp>();

    private void Awake()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 0f;
        audioSource.playOnAwake = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        PhysicsProp prop = other.attachedRigidbody != null
            ? other.attachedRigidbody.GetComponentInParent<PhysicsProp>()
            : other.GetComponentInParent<PhysicsProp>();
        if (prop == null || !cleaned.Add(prop)) return;

        if (cleanSound != null)
            audioSource.PlayOneShot(cleanSound, volume);
        CommentPanel.Show(commentKey);
    }
}
