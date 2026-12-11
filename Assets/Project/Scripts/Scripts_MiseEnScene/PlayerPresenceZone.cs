using System.Collections.Generic;
using UnityEngine;

// Zone trigger qui sait si le joueur (tag Player) est dedans. Ex. : la petite piece de depart d'It's Show Time,
// lue par DoorReturnTrigger (la porte ne se ferme pas tant que le joueur est dans la piece).
// Setup : un GO avec un Collider en Is Trigger qui couvre la piece, et ce script.
[RequireComponent(typeof(Collider))]
public class PlayerPresenceZone : MonoBehaviour
{
    // Colliders du joueur dans la zone (il peut en avoir plusieurs)
    private readonly HashSet<Collider> inside = new HashSet<Collider>();

    public bool PlayerInside
    {
        get
        {
            inside.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
            return inside.Count > 0;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) inside.Add(other);
    }

    private void OnTriggerExit(Collider other)
    {
        inside.Remove(other);
    }
}
