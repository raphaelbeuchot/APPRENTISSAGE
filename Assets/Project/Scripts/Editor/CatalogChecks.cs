using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System;
using System.Collections.Generic;
using System.Linq;

// Verifications "observees" des catalogues (Game Catalog, LD Catalog) : une colonne = une ligne dans All.
// "Analyser les scenes" ouvre chaque scene de la campagne en arriere-plan (sans la modifier) et range les
// resultats dans le LevelCatalog (champs editeur seulement, sauf secretCount, lu en jeu par le bilan). La verite reste le contenu de la scene.
// Present = l'objet qui porte le composant est actif (lui et ses parents) ET le composant est active.
internal enum CheckStatus { Absent = 0, Warning = 1, Ok = 2 }

internal class CheckResult
{
    public CheckStatus Status;
    public string Detail = "";

    public static CheckResult Ok(string detail) => new CheckResult { Status = CheckStatus.Ok, Detail = detail };
    public static CheckResult Warn(string detail) => new CheckResult { Status = CheckStatus.Warning, Detail = detail };
    public static CheckResult None() => new CheckResult { Status = CheckStatus.Absent };
}

internal class CatalogCheck
{
    public readonly string Id;
    public readonly string Label;
    public readonly string Catalog;
    public readonly Func<SceneScan, CheckResult> Evaluate;

    public CatalogCheck(string id, string label, string catalog, Func<SceneScan, CheckResult> evaluate)
    {
        Id = id;
        Label = label;
        Catalog = catalog;
        Evaluate = evaluate;
    }
}

// Contenu actif d'une scene, lu une fois et partage par toutes les verifications
internal class SceneScan
{
    public readonly List<MonoBehaviour> Components = new List<MonoBehaviour>();
    public readonly List<GameObject> ActiveObjects = new List<GameObject>();

    public SceneScan(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(false))
                ActiveObjects.Add(t.gameObject);
            Components.AddRange(root.GetComponentsInChildren<MonoBehaviour>(false));
        }
        // Scripts manquants, composants desactives (pas isActiveAndEnabled : peut renvoyer faux hors Play)
        Components.RemoveAll(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
    }

    public CheckResult Find(Func<MonoBehaviour, bool> match)
    {
        List<MonoBehaviour> found = Components.Where(match).ToList();
        if (found.Count == 0) return CheckResult.None();
        return CheckResult.Ok(CatalogChecks.Describe(found[0].gameObject, found[0].GetType().Name, found.Count));
    }
}

internal static class CatalogChecks
{
    public const string GameCatalog = "Game";
    public const string LDCatalog = "LD";
    // Verifications analysees mais sans colonne : lues par d'autres affichages (ex. couleur de la case Balai)
    public const string HiddenCatalog = "Hidden";

    private const string OldStartZonePrefix = "Assets/Project/Prefabs/LevelEssentiels/StartZone_";

    public static readonly List<CatalogCheck> All = new List<CatalogCheck>
    {
        // Game Catalog
        new CatalogCheck("tomatoCrate", "Caisse", GameCatalog, s => s.Find(c => c is TomatoCrate)),
        new CatalogCheck("enemies", "Ennemis", GameCatalog, s => s.Find(IsEnemy)),
        new CatalogCheck("brightEyes", "BrightEyes", GameCatalog, s => s.Find(c => c is BrightEyesController)),
        new CatalogCheck("bombs", "Bombes", GameCatalog, s => s.Find(c => c is BombSpawner)),
        new CatalogCheck("broomPedestal", "Socle balai", GameCatalog, CheckBroomPedestal),

        // LD Catalog
        new CatalogCheck("levelEssentiels", "LevelEssentiels", LDCatalog, CheckLevelEssentiels),
        new CatalogCheck("startDoor", "Start Door", LDCatalog, CheckStartDoor),
        new CatalogCheck("pupitre", "Pupitre", LDCatalog, CheckPupitre),
        new CatalogCheck("goalDoor", "GoalDoor", LDCatalog, s => s.Find(c => c is GoalDoorNew)),
        new CatalogCheck("key", "Cle", LDCatalog, s => s.Find(c => c is KeyCollectible)),
        new CatalogCheck("victory", "Fin de niveau", LDCatalog, CheckVictory),
        new CatalogCheck("curtain", "Rideau", LDCatalog, CheckCurtain),
        new CatalogCheck("circles", "Cercles", LDCatalog, CheckCircles),
        new CatalogCheck("transitionRoom", "Transition Room", LDCatalog, s => s.Find(c => c is TransitionRoomDoor)),
        new CatalogCheck("victoryBounds", "Bornes victoire", LDCatalog, CheckVictoryBounds),
        new CatalogCheck("uiAudio", "UI Audio", LDCatalog, CheckUIAudio),

        // Sans colonne
        new CatalogCheck("broomPickup", "Socle de Prise", HiddenCatalog,
            s => s.Find(c => c is BroomPedestal p && p.Mode == BroomPedestal.PedestalMode.Pickup)),
    };

    // Resultat d'une verification pour un niveau, tel que range par la derniere analyse (Absent si jamais analyse)
    public static CheckStatus StatusOf(LevelCatalogEntry entry, string id)
    {
        ObservedCheck result = entry != null && entry.observed != null ? entry.observed.FirstOrDefault(o => o.id == id) : null;
        return result != null ? (CheckStatus)result.status : CheckStatus.Absent;
    }

    public static bool HasBroomPickup(LevelCatalogEntry entry) => StatusOf(entry, "broomPickup") != CheckStatus.Absent;

    public static List<CatalogCheck> For(string catalog) => All.Where(c => c.Catalog == catalog).ToList();

    // Zombies et essaims (y compris generes en jeu par un SwarmSpawner) ; les BrightEyes ont leur propre colonne
    private static bool IsEnemy(MonoBehaviour c)
    {
        bool enemyComponent = c is EnemyHealth || c is EnemyAI_AStar || c is EnemyAI_PitMode
            || c is SwarmController_AStar || c is SwarmSpawner;
        return enemyComponent && c.GetComponent<BrightEyesController>() == null;
    }

    // Socles du balai, par mode (Prise, Depot) : information seulement, le loadout reste pilote par Has Broom.
    // La coherence avec le pupitre est controlee cote LD (colonne Pupitre).
    private static CheckResult CheckBroomPedestal(SceneScan s)
    {
        List<BroomPedestal> found = s.Components.OfType<BroomPedestal>().ToList();
        if (found.Count == 0) return CheckResult.None();
        string modes = string.Join(" + ", found.Select(p => p.Mode == BroomPedestal.PedestalMode.Pickup ? "Prise" : "Depot").Distinct());
        return CheckResult.Ok(Describe(found[0].gameObject, modes, found.Count));
    }

    // Pupitre de lancement. Socle Depot et case Must Put Away Broom vont ensemble : socle sans la case = on
    // lance le niveau balai en main ; case sans socle = joueur bloque au pupitre s'il arrive avec le balai.
    private static CheckResult CheckPupitre(SceneScan s)
    {
        List<PupitreInteraction> pupitres = s.Components.OfType<PupitreInteraction>().ToList();
        List<PupitreInteraction> mustPutAway = pupitres.Where(p => new SerializedObject(p).FindProperty("mustPutAwayBroom")?.boolValue == true).ToList();
        bool hasDeposit = s.Components.OfType<BroomPedestal>().Any(p => p.Mode == BroomPedestal.PedestalMode.Deposit);

        if (pupitres.Count == 0)
            return hasDeposit ? CheckResult.Warn("Socle balai en mode Depot mais aucun pupitre actif") : CheckResult.None();
        if (hasDeposit && mustPutAway.Count == 0)
            return CheckResult.Warn("Socle balai en mode Depot mais Must Put Away Broom decoche (" + Describe(pupitres[0].gameObject, null, pupitres.Count) + ") : on peut lancer le niveau balai en main");
        if (!hasDeposit && mustPutAway.Count > 0)
            return CheckResult.Warn("Must Put Away Broom coche (" + Describe(mustPutAway[0].gameObject, null, mustPutAway.Count) + ") mais aucun socle balai actif en mode Depot : joueur bloque s'il arrive avec le balai");
        return CheckResult.Ok(Describe(pupitres[0].gameObject, hasDeposit ? "depot du balai exige" : null, pupitres.Count));
    }

    // Objet "LevelEssentiels" ; tague Sentinel pour monter avec le groupe a la victoire (PostVictorySequencer)
    private static CheckResult CheckLevelEssentiels(SceneScan s)
    {
        List<GameObject> found = s.ActiveObjects.Where(g => g.name == "LevelEssentiels").ToList();
        if (found.Count == 0) return CheckResult.None();
        GameObject tagged = found.FirstOrDefault(g => g.CompareTag("Sentinel"));
        if (tagged != null) return CheckResult.Ok(Describe(tagged, "tague Sentinel", found.Count));
        return CheckResult.Warn(Describe(found[0], "PAS tague Sentinel", found.Count));
    }

    // Nouvelle start zone = porte d'entree (LevelEntranceDoor) ; ancienne = prefabs LevelEssentiels/StartZone_*m
    private static CheckResult CheckStartDoor(SceneScan s)
    {
        CheckResult door = s.Find(c => c is LevelEntranceDoor);
        if (door.Status == CheckStatus.Ok) return door;

        List<GameObject> oldZones = s.ActiveObjects.Where(g => PrefabUtility.IsAnyPrefabInstanceRoot(g)
            && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g).StartsWith(OldStartZonePrefix)).ToList();
        if (oldZones.Count > 0) return CheckResult.Warn("Ancienne start zone, sans porte d'entree : " + Describe(oldZones[0], null, oldZones.Count));
        return CheckResult.None();
    }

    // Nouvelle fin de niveau (PostVictorySequencer) : tout ce dont la sequence a besoin pour aller au bout
    private static CheckResult CheckVictory(SceneScan s)
    {
        MonoBehaviour sequencer = s.Components.FirstOrDefault(c => c is PostVictorySequencer);
        if (sequencer == null) return CheckResult.None();

        SerializedObject so = new SerializedObject(sequencer);
        List<string> missing = new List<string>();

        SerializedProperty skip = so.FindProperty("skipDecorExit");
        if (skip != null && !skip.boolValue)
            missing.Add("Skip Decor Exit decoche (ancienne sortie du decor)");

        // Global Volume : doit etre le volume PostVictory (tague VolumePostVictory, dans TRANSITIONROOM).
        // Assigne a la main, il passe avant le tag : s'il pointe sur le volume du niveau, flashs et fondu
        // s'appliquent au mauvais volume (cas Flower01, 2026-10-12). Vide = trouve par le tag.
        Volume assigned = so.FindProperty("globalVolume")?.objectReferenceValue as Volume;
        GameObject taggedVolume = s.ActiveObjects.FirstOrDefault(g => g.CompareTag("VolumePostVictory"));
        Volume volume = assigned != null ? assigned : (taggedVolume != null ? taggedVolume.GetComponent<Volume>() : null);
        if (volume == null)
            missing.Add("pas de Global Volume (objet actif tague VolumePostVictory) : pas de flashs ni d'extinction");
        else
        {
            if (assigned != null && !assigned.CompareTag("VolumePostVictory"))
                missing.Add("Global Volume assigne a la main = '" + assigned.name + "' au lieu du volume PostVictory (vider le champ ou y mettre PostVictory)");
            if (volume.sharedProfile == null || !volume.sharedProfile.Has<ColorAdjustments>())
                missing.Add("profil du Global Volume sans Color Adjustments : pas de flashs");
        }

        GameObject cam = s.ActiveObjects.FirstOrDefault(g => g.CompareTag("CameraTransitionRoom"));
        if (cam == null || cam.GetComponent<CinemachineCamera>() == null)
            missing.Add("pas de camera Cinemachine taguee CameraTransitionRoom : pas de passage a la salle de transition");

        if (!s.Components.Any(c => c is TransitionRoomDoor))
            missing.Add("pas de TransitionRoomDoor");
        if (!s.Components.Any(c => c is EndCurtainRise))
            missing.Add("pas de rideau (EndCurtainRise)");
        if (!s.ActiveObjects.Any(g => g.CompareTag("Sentinel")))
            missing.Add("aucun objet tague Sentinel : rien ne monte");

        if (missing.Count > 0) return CheckResult.Warn(string.Join(" ; ", missing));
        return CheckResult.Ok(Describe(sequencer.gameObject, "configuration complete", 1));
    }

    // A la victoire, tout objet tague Sentinel monte puis est desactive : le rideau ne doit pas etre dessous
    // (il serait desactive pendant sa propre montee)
    private static CheckResult CheckCurtain(SceneScan s)
    {
        CheckResult curtain = s.Find(c => c is EndCurtainRise);
        if (curtain.Status != CheckStatus.Ok) return curtain;

        MonoBehaviour rise = s.Components.First(c => c is EndCurtainRise);
        Transform tagged = TaggedSentinelAncestor(rise.transform);
        if (tagged != null)
            return CheckResult.Warn("Range sous un objet tague Sentinel (" + tagged.name + ") : desactive pendant sa montee. Le sortir de ce groupe.");
        return curtain;
    }

    // Cercles hors des objets tagues Sentinel = ne montent que grace a la rustine de PostVictorySequencer
    private static CheckResult CheckCircles(SceneScan s)
    {
        List<MonoBehaviour> circles = s.Components.Where(c => c is ConcentricCirclesSpawner).ToList();
        if (circles.Count == 0) return CheckResult.None();

        List<MonoBehaviour> outside = circles.Where(c => TaggedSentinelAncestor(c.transform) == null).ToList();
        if (outside.Count > 0)
            return CheckResult.Warn("Hors des objets tagues Sentinel (montent grace a la rustine) : " + Describe(outside[0].gameObject, null, outside.Count) + ". Les taguer ou les ranger sous un objet tague.");
        return CheckResult.Ok(Describe(circles[0].gameObject, "sous un objet tague Sentinel", circles.Count));
    }

    // Boite qui retient le joueur apres la victoire (absente = a completer) : une seule, et elle doit contenir la GoalDoor et la porte
    // de la salle de transition (sinon le joueur ne peut pas sortir du niveau). Controle en X/Z seulement.
    private static CheckResult CheckVictoryBounds(SceneScan s)
    {
        List<PostVictoryBounds> boxes = s.Components.OfType<PostVictoryBounds>().ToList();
        if (boxes.Count == 0)
            return CheckResult.Warn("Pas de boite PostVictoryBounds : le joueur peut tomber hors du decor apres la victoire");

        List<string> problems = new List<string>();
        if (boxes.Count > 1)
            problems.Add(boxes.Count + " boites actives : une seule est utilisee, au hasard");

        Bounds b = boxes[0].GetWorldBounds();
        MonoBehaviour goal = s.Components.FirstOrDefault(c => c is GoalDoor || c is GoalDoorNew);
        if (goal != null && !ContainsXZ(b, goal.transform.position))
            problems.Add("la GoalDoor est hors de la boite");
        MonoBehaviour door = s.Components.FirstOrDefault(c => c is TransitionRoomDoor);
        if (door != null && !ContainsXZ(b, door.transform.position))
            problems.Add("la porte de la salle de transition est hors de la boite : joueur bloque");

        if (problems.Count > 0)
            return CheckResult.Warn(Describe(boxes[0].gameObject, null, boxes.Count) + " : " + string.Join(" ; ", problems));
        return CheckResult.Ok(Describe(boxes[0].gameObject, "contient GoalDoor et salle de transition", 1));
    }

    // Sons des menus (pause, options...) : les menus trouvent l'UIAudioPlayer par FindObjectOfType, qui ignore
    // les objets inactifs. Sans UIAudioPlayer actif dans la scene, le menu pause est muet.
    private static CheckResult CheckUIAudio(SceneScan s)
    {
        CheckResult audio = s.Find(c => c is UIAudioPlayer);
        if (audio.Status == CheckStatus.Ok) return audio;
        if (s.Components.Any(c => c is PauseMenuUI))
            return CheckResult.Warn("PauseMenuUI sans UIAudioPlayer actif dans la scene : menu pause muet");
        return audio;
    }

    private static bool ContainsXZ(Bounds b, Vector3 p)
    {
        return p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z;
    }

    // L'objet lui-meme ou son premier parent tague Sentinel, null sinon
    private static Transform TaggedSentinelAncestor(Transform t)
    {
        for (; t != null; t = t.parent)
            if (t.CompareTag("Sentinel")) return t;
        return null;
    }

    public static string Describe(GameObject go, string what, int count)
    {
        string path = go.name;
        for (Transform t = go.transform.parent; t != null; t = t.parent)
            path = t.name + "/" + path;
        string text = string.IsNullOrEmpty(what) ? path : path + " (" + what + ")";
        return count > 1 ? text + " + " + (count - 1) + " autre(s)" : text;
    }

    // Analyse toutes les scenes de la campagne pour toutes les verifications (des deux catalogues)
    public static void AnalyzeAll(LevelCatalog catalog)
    {
        if (catalog == null) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Undo.RecordObject(catalog, "Analyser les scenes");
        // Secrets : identifiant -> scenes ou il apparait (doublon entre scenes = un seul compte en jeu)
        var secretScenes = new Dictionary<string, List<string>>();
        try
        {
            for (int i = 0; i < catalog.levels.Count; i++)
            {
                LevelCatalogEntry entry = catalog.levels[i];
                if (entry == null || entry.scene == null) continue;

                string path = AssetDatabase.GetAssetPath(entry.scene);
                EditorUtility.DisplayProgressBar("Analyser les scenes", path, (float)i / catalog.levels.Count);

                Scene scene = SceneManager.GetSceneByPath(path);
                bool wasOpen = scene.isLoaded;
                if (!wasOpen) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

                SceneScan scan = new SceneScan(scene);
                entry.observed = new List<ObservedCheck>();
                foreach (CatalogCheck check in All)
                {
                    CheckResult result = check.Evaluate(scan);
                    entry.observed.Add(new ObservedCheck { id = check.Id, status = (int)result.Status, detail = result.Detail });
                    if (result.Status != CheckStatus.Absent)
                        Debug.Log("[Catalog] " + entry.scene.name + " : " + check.Label + (result.Status == CheckStatus.Warning ? " (A COMPLETER)" : "") + " <- " + result.Detail);
                }

                // Secrets : Collectible actifs (lui, ses parents et le composant) ; total lu en jeu par le bilan
                List<Collectible> secrets = scan.Components.OfType<Collectible>().ToList();
                entry.secretCount = secrets.Count;
                foreach (Collectible c in secrets)
                {
                    if (string.IsNullOrEmpty(c.collectibleID))
                    {
                        Debug.LogWarning("[Catalog] " + entry.scene.name + " : secret sans identifiant (" + Describe(c.gameObject, null, 1) + ") : ouvrir la scene, la modifier et la sauvegarder.");
                        continue;
                    }
                    if (!secretScenes.TryGetValue(c.collectibleID, out List<string> where))
                        secretScenes[c.collectibleID] = where = new List<string>();
                    where.Add(entry.scene.name + " / " + Describe(c.gameObject, null, 1));
                }
                if (secrets.Count > 0)
                    Debug.Log("[Catalog] " + entry.scene.name + " : " + secrets.Count + " secret(s)");

                if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        foreach (var pair in secretScenes.Where(p => p.Value.Count > 1))
            Debug.LogWarning("[Catalog] Secret en double (un seul compte en jeu), identifiant " + pair.Key + " : " + string.Join(" ; ", pair.Value)
                             + ". Supprimer l'identifiant de l'une des boites puis sauvegarder sa scene : un nouveau sera genere.");

        catalog.lastAnalysis = DateTime.Now.ToString("dd/MM/yyyy 'a' HH:mm");
        EditorUtility.SetDirty(catalog);
        Debug.Log("[Catalog] Scenes analysees (" + catalog.levels.Count + " niveaux), " + catalog.levels.Sum(e => e != null ? e.secretCount : 0) + " secret(s) au total.");
    }

    // --- Affichage partage par les fenetres ---

    public static void DrawAnalysisToolbar(LevelCatalog catalog)
    {
        // Differe : dialogue + ouverture de scenes en plein OnGUI casseraient la mise en page
        if (GUILayout.Button("Analyser les scenes", EditorStyles.toolbarButton, GUILayout.Width(130f)))
            EditorApplication.delayCall += () => AnalyzeAll(catalog);
        GUILayout.Label(string.IsNullOrEmpty(catalog.lastAnalysis) ? "  jamais analyse" : "  analyse le " + catalog.lastAnalysis, EditorStyles.miniLabel);
    }

    private static UnityEditorInternal.ReorderableList.Defaults headerDefaults;

    // En-tete de colonnes dessine hors du scroll (reste visible) : la liste est creee sans en-tete et
    // le scroll doit toujours afficher sa barre verticale, pour que les colonnes restent alignees.
    // Memes marges que l'en-tete d'une ReorderableList.
    public static void DrawFixedListHeader(UnityEditorInternal.ReorderableList list)
    {
        Rect rect = GUILayoutUtility.GetRect(0f, list.headerHeight, GUILayout.ExpandWidth(true));
        rect.xMax -= GUI.skin.verticalScrollbar.fixedWidth;
        if (Event.current.type == EventType.Repaint)
        {
            // defaultBehaviours n'existe qu'apres le premier dessin d'une liste
            UnityEditorInternal.ReorderableList.Defaults defaults = UnityEditorInternal.ReorderableList.defaultBehaviours;
            if (defaults == null)
                defaults = headerDefaults ?? (headerDefaults = new UnityEditorInternal.ReorderableList.Defaults());
            defaults.DrawHeaderBackground(rect);
        }
        rect.xMin += 6f;
        rect.xMax -= 6f;
        rect.y += 1f;
        rect.height -= 2f;
        list.drawHeaderCallback(rect);
    }

    public static void DrawHeaderCell(Rect column, CatalogCheck check, GUIStyle style)
    {
        using (new EditorGUI.DisabledScope(true))
            EditorGUI.LabelField(column, new GUIContent(check.Label, "Observe dans la scene (bouton Analyser les scenes)"), style);
    }

    // Case grise : cochee = present, tiret orange = a completer, vide = absent ; bulle = objet trouve ou probleme
    public static void DrawCell(Rect column, LevelCatalogEntry entry, CatalogCheck check)
    {
        ObservedCheck result = entry != null && entry.observed != null ? entry.observed.FirstOrDefault(o => o.id == check.Id) : null;
        CheckStatus status = result != null ? (CheckStatus)result.status : CheckStatus.Absent;

        const float toggleSize = 16f;
        Rect box = new Rect(column.x + (column.width - toggleSize) * 0.5f, column.y, toggleSize, column.height);
        Color previousColor = GUI.color;
        if (status == CheckStatus.Warning) GUI.color = new Color(1f, 0.55f, 0.1f);
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUI.showMixedValue = status == CheckStatus.Warning;
            EditorGUI.Toggle(box, status != CheckStatus.Absent);
            EditorGUI.showMixedValue = false;
        }
        GUI.color = previousColor;

        string tooltip = result == null ? "Pas encore analyse" : result.detail;
        if (!string.IsNullOrEmpty(tooltip))
            GUI.Label(column, new GUIContent("", tooltip));
    }
}
