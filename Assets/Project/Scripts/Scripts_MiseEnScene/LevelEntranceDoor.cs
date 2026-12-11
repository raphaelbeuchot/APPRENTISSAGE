using UnityEngine;
using System.Collections;

/// <summary>
/// Porte d'entree automatique en debut de niveau.
/// S'ouvre seule apres le fade-in de la scene, se referme quand le joueur passe le trigger.
///
/// Setup :
///   - Ce script sur le meme GO que DoorBasic
///   - Assigner door -> DoorBasic (meme GO, startEnabled = false)
///   - Placer un GO enfant "EnterTrigger" avec Collider trigger + LevelEntranceTrigger.cs
/// </summary>
public class LevelEntranceDoor : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DoorBasic door;

    [Header("Timing")]
    [Tooltip("Delai en secondes apres le fade-in avant que la porte s'ouvre")]
    [SerializeField] private float delayAfterFade = 0.5f;

    [Header("Restart")]
    [Tooltip("Coche : au restart la porte reste fermee (respawn au pupitre). Decoche : elle s'ouvre comme a l'arrivee (respawn derriere la porte)")]
    [SerializeField] private bool stayClosedOnRestart = true;

    // Restart (Game Over -> Restart) : le joueur respawne au pupitre, la porte reste fermee.
    // Lu dans Awake : CountdownManager efface la cle dans son Start.
    private bool isRestart;

    private PlayerLoadout loadout;

    // ============================================
    // UNITY LIFECYCLE
    // ============================================

    private void Awake()
    {
        isRestart = PlayerPrefs.GetInt("AutoStartCountdown", 0) == 1;
    }

    private void Start()
    {
        if (isRestart && stayClosedOnRestart) return;

        // Balai cache jusqu'a l'ouverture de la porte (il depassait derriere la porte fermee)
        loadout = FindObjectOfType<PlayerLoadout>();
        if (loadout != null) loadout.SetBroomVisible(false);

        // Deplacement bloque (pas les autres commandes) jusqu'a ce que la porte commence a se lever
        SetPlayersMovementFrozen(true);

        if (SceneFader.Instance != null && SceneFader.Instance.IsFading)
            SceneFader.Instance.OnFadeOutComplete += OnSceneReady;
        else
            StartCoroutine(OpenAfterDelay());
    }

    private void OnDestroy()
    {
        if (SceneFader.Instance != null)
            SceneFader.Instance.OnFadeOutComplete -= OnSceneReady;
    }

    // ============================================
    // API PUBLIQUE
    // ============================================

    /// <summary>Appele par LevelEntranceTrigger quand le joueur franchit le seuil.</summary>
    public void OnPlayerEntered()
    {
        door?.ForceClose();
    }

    // ============================================
    // SEQUENCE
    // ============================================

    private void OnSceneReady()
    {
        SceneFader.Instance.OnFadeOutComplete -= OnSceneReady;
        StartCoroutine(OpenAfterDelay());
    }

    private IEnumerator OpenAfterDelay()
    {
        yield return new WaitForSeconds(delayAfterFade);
        door?.AutoOpen();
        SetPlayersMovementFrozen(false);
        if (loadout != null) loadout.SetBroomVisible(true);
    }

    // isFrozen coupe seulement le deplacement ; ForceStop evite la glissade et la course sur place
    private static void SetPlayersMovementFrozen(bool frozen)
    {
        foreach (PlayerPhysicsMovement player in FindObjectsOfType<PlayerPhysicsMovement>())
        {
            if (frozen) player.ForceStop();
            player.isFrozen = frozen;
        }
    }
}
