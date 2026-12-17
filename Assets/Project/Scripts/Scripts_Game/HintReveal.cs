using UnityEngine;

/// <summary>
/// Indice qui n'apparait qu'apres plusieurs essais rates dans le niveau (2026-12-17).
/// A poser sur l'objet de l'indice (TMP, avec son LocalizedText) : au chargement, l'objet reste visible
/// si le joueur a deja rate au moins "Morts avant affichage" essais, sinon il est desactive.
///
/// Compteur = celui de LevelStatsTracker (PlayerPrefs "Attempts_<buildIndex>") : une mort ou "Recommencer
/// le niveau" = un essai rate ; quitter puis Continuer ne compte pas ; remis a 0 quand le niveau est valide
/// (l'indice disparait donc si on rejoue un niveau deja reussi). Chaque mort recharge la scene : la decision
/// se prend une fois, au chargement. Sans LevelStatsTracker dans la scene (multi) : indice cache.
/// </summary>
public class HintReveal : MonoBehaviour
{
    [Tooltip("Nombre d'essais rates (morts ou Recommencer) a partir duquel l'indice s'affiche. 0 = toujours visible.")]
    [Min(0)] [SerializeField] private int deathsBeforeShowing = 3;

    private void Awake()
    {
        bool hasTracker = FindObjectOfType<LevelStatsTracker>() != null;
        int failed = LevelStatsTracker.FailedAttemptsInActiveScene();
        bool show = hasTracker && failed >= deathsBeforeShowing;

        Debug.Log($"[HintReveal] {name} : {failed} essai(s) rate(s), seuil {deathsBeforeShowing} -> {(show ? "visible" : "cache")}"
                  + (hasTracker ? "" : " (pas de LevelStatsTracker)"));
        if (!show) gameObject.SetActive(false);
    }
}
