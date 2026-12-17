using Pathfinding;
using UnityEditor;
using UnityEngine;

public class GridGeneratorTool : EditorWindow
{
    private float levelWidth = 20f;
    private float levelLength = 30f;

    [MenuItem("Tools/Generate Grid")]
    public static void ShowWindow()
    {
        GetWindow<GridGeneratorTool>("Generate Grid");
    }

    private void OnGUI()
    {
        GUILayout.Label("Grid Generator", EditorStyles.boldLabel);
        GUILayout.Space(10);

        levelWidth = EditorGUILayout.FloatField("Width (m)", levelWidth);
        levelLength = EditorGUILayout.FloatField("Length (m)", levelLength);

        GUILayout.Space(20);

        if (GUILayout.Button("GENERATE GRID", GUILayout.Height(40)))
        {
            GenerateGrid();
        }

        GUILayout.Space(20);
        GUILayout.Label("Caler sur le niveau", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Englobe tous les colliders du layer Ground de la scene (+ marge), garde les autres " +
                                "reglages du Grid Graph (masques, pente, taille de case) et rescanne.", MessageType.None);
        fitMargin = EditorGUILayout.FloatField("Marge (m)", fitMargin);
        if (GUILayout.Button("CALER SUR LE NIVEAU", GUILayout.Height(40)))
        {
            FitGridToLevel();
        }
    }

    private float fitMargin = 2f;

    // Centre, taille et hauteur de la grille calcules sur les colliders Ground (sol, RoundedBlock, Ramp...).
    // Le plan de la grille passe sous le point le plus bas, les rayons de hauteur partent au-dessus du plus haut.
    private void FitGridToLevel()
    {
        AstarPath astarPath = FindObjectOfType<AstarPath>();
        if (astarPath == null)
        {
            EditorUtility.DisplayDialog("Erreur", "Aucun A* Pathfinding dans la scene.", "OK");
            return;
        }

        int groundLayer = LayerMask.NameToLayer("Ground");
        bool found = false;
        Bounds b = new Bounds();
        int count = 0;
        Physics.SyncTransforms();
        foreach (Collider c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (c.gameObject.layer != groundLayer || c.isTrigger || !c.enabled) continue;
            if (c is MeshCollider mc && mc.sharedMesh == null) continue;
            if (!found) { b = c.bounds; found = true; }
            else b.Encapsulate(c.bounds);
            count++;
        }
        if (!found)
        {
            EditorUtility.DisplayDialog("Erreur", "Aucun collider sur le layer Ground dans la scene.", "OK");
            return;
        }

        Undo.RegisterCompleteObjectUndo(astarPath, "Caler la grille A*");

        GridGraph grid = astarPath.data.gridGraph;
        if (grid == null)
        {
            grid = astarPath.data.AddGraph(typeof(GridGraph)) as GridGraph;
            grid.nodeSize = 0.25f;
            grid.erodeIterations = 0;
            grid.collision.collisionCheck = true;
            grid.collision.diameter = 0.5f;
            grid.collision.height = 2f;
            grid.collision.mask = LayerMask.GetMask("Obstacle");
            grid.collision.heightCheck = true;
            grid.collision.unwalkableWhenNoGround = true; // pas de sol = pas de case (sinon le vide est marchable)
            grid.collision.heightMask = LayerMask.GetMask("Ground");
            grid.neighbours = NumNeighbours.Four;
        }

        float nodeSize = grid.nodeSize > 0f ? grid.nodeSize : 0.25f;
        float sizeX = b.size.x + 2f * fitMargin;
        float sizeZ = b.size.z + 2f * fitMargin;
        int w = Mathf.CeilToInt(sizeX / nodeSize);
        int d = Mathf.CeilToInt(sizeZ / nodeSize);

        grid.rotation = Vector3.zero; // grille alignee sur les axes du monde, comme la boite calculee
        grid.center = new Vector3(b.center.x, b.min.y - 0.5f, b.center.z);
        grid.SetDimensions(w, d, nodeSize);
        grid.collision.fromHeight = b.size.y + 1.5f; // du plan (0.5 sous le plus bas) jusqu'a 1 au-dessus du plus haut

        astarPath.Scan();

        // Comme l'inspecteur A* : reglages serialises dans le composant, sinon perdus a la sauvegarde
        astarPath.data.SetData(astarPath.data.SerializeGraphs());
        EditorUtility.SetDirty(astarPath);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(astarPath.gameObject.scene);

        Debug.Log($"[GridGenerator] Grille calee sur {count} colliders Ground : centre {grid.center}, " +
                  $"{sizeX:0.#} x {sizeZ:0.#} m, {w} x {d} cases de {nodeSize} m ({w * d} noeuds), rayon {grid.collision.fromHeight:0.#} m");
    }

    private void GenerateGrid()
    {
        if (levelWidth <= 0 || levelLength <= 0)
        {
            EditorUtility.DisplayDialog("Erreur", "Les dimensions doivent etre > 0", "OK");
            return;
        }

        // Trouver le A* Pathfinding dans la scene
        AstarPath astarPath = FindObjectOfType<AstarPath>();

        if (astarPath == null)
        {
            EditorUtility.DisplayDialog("Erreur", "Aucun A* Pathfinding trouve dans la scene !", "OK");
            return;
        }

        // Supprimer tous les graphs existants
        if (astarPath.data.graphs != null && astarPath.data.graphs.Length > 0)
        {
            foreach (var graph in astarPath.data.graphs)
            {
                astarPath.data.RemoveGraph(graph);
            }
            Debug.Log("<color=yellow>Anciens graphs supprimes</color>");
        }

        // Creer nouveau Grid Graph
        GridGraph gridGraph = astarPath.data.AddGraph(typeof(GridGraph)) as GridGraph;

        if (gridGraph != null)
        {
            gridGraph.center = new Vector3(0, 0, levelLength / 2f);
            gridGraph.SetDimensions((int)(levelWidth / 0.25f), (int)(levelLength / 0.25f), 0.25f);
            gridGraph.erodeIterations = 0;

            gridGraph.collision.collisionCheck = true;
            gridGraph.collision.diameter = 0.5f;
            gridGraph.collision.height = 2f;
            gridGraph.collision.mask = LayerMask.GetMask("Obstacle");

            gridGraph.collision.use2D = false;
            gridGraph.collision.heightCheck = true;
            gridGraph.collision.fromHeight = 100f;
            gridGraph.collision.unwalkableWhenNoGround = true; // pas de sol = pas de case (sinon le vide est marchable)
            gridGraph.collision.heightMask = LayerMask.GetMask("Ground");

            gridGraph.neighbours = NumNeighbours.Four;

            // Scan automatique
            astarPath.Scan();

            Debug.Log($"<color=green>Grid genere avec succes !</color>");
            Debug.Log($"Dimensions : {levelWidth}m x {levelLength}m");
        }
    }
}