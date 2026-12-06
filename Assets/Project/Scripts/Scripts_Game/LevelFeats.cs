using UnityEngine;

// Exploits du niveau en cours, lus a la victoire par l'ecran de victoire (VictoryUI) et par le bilan de partie
// (LevelProgressionManager) : niveau fini en un cycle, ennemis tous morts, ennemis tous nettoyes.
// Ennemis = icones de la barre EnemyIconsUI (sans icone : pas concerne par morts / nettoyage).
public static class LevelFeats
{
    // Cycles de l'essai en cours (un Release commence le suivant) (0 si pas de sentinelle dans la scene)
    public static int CycleCount()
    {
        SentinelCycleManager cycle = Object.FindObjectOfType<SentinelCycleManager>();
        return cycle != null ? cycle.CycleCount : 0;
    }

    public static bool SingleCycle => CycleCount() == 1;

    // Case "un cycle possible" du LevelCatalog pour la scene en cours. Scene hors campagne : vrai (pas d'ecran Pionnier).
    public static bool SingleCyclePlanned
    {
        get
        {
            LevelCatalog catalog = LevelCatalog.Get();
            LevelCatalogEntry entry = catalog != null
                ? catalog.FindByScenePath(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path) : null;
            return entry == null || entry.singleCyclePossible;
        }
    }

    // Barre cachee a la victoire : chercher aussi les objets inactifs
    private static EnemyIconsUI Bar()
    {
        EnemyIconsUI[] bars = Object.FindObjectsByType<EnemyIconsUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        return bars.Length > 0 ? bars[0] : null;
    }

    public static bool HasEnemies { get { EnemyIconsUI bar = Bar(); return bar != null && bar.HasEnemies; } }
    public static bool AllDead { get { EnemyIconsUI bar = Bar(); return bar != null && bar.AllDead; } }
    public static bool AllCleaned { get { EnemyIconsUI bar = Bar(); return bar != null && bar.AllCleaned; } }
    public static int EnemyCount { get { EnemyIconsUI bar = Bar(); return bar != null ? bar.EnemyCount : 0; } }
    public static int CleanedEnemyCount { get { EnemyIconsUI bar = Bar(); return bar != null ? bar.CleanedEnemyCount : 0; } }
}
