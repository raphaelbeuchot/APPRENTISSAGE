using UnityEngine;
using UnityEditor;
using UnityEditorInternal;
using System.Collections.Generic;
using System.Linq;

// Fenetre "Game Catalog" : vue campagne du LevelCatalog, une ligne par niveau, dans l'ordre de jeu.
// Colonne Niveau = l'appellation (scene, nom affiche, texte de lancement) ; detail depliable pour le reste.
// Glisser-deposer pour reordonner (Ctrl+Z), alertes partagees avec l'Inspector du catalogue.
// Colonnes pilotees (Balai, Spray : le catalogue decide) puis observees en gris (Caisse, Ennemis, BrightEyes,
// Bombes : lues dans les scenes par "Analyser les scenes", voir CatalogChecks.cs).
public class GameCatalogWindow : EditorWindow
{
    private const float CollectiblesWidth = 80f;
    private const float ToggleColumnWidth = 55f;
    private const float ObservedColumnWidth = 75f;
    private static readonly List<CatalogCheck> ObservedChecks = CatalogChecks.For(CatalogChecks.GameCatalog);
    // Colonnes a droite de la colonne Niveau : Balai, Spray, observees, Collectibles
    private static float ColumnsWidth => 5f * ToggleColumnWidth + ObservedChecks.Count * ObservedColumnWidth + CollectiblesWidth;
    private const float FieldLabelWidth = 125f;

    private LevelCatalog catalog;
    private SerializedObject serializedCatalog;
    private ReorderableList list;
    private Vector2 scroll;
    private GUIStyle boldFoldout;
    private GUIStyle centeredLabel;

    private static float Line => EditorGUIUtility.singleLineHeight;
    private static float Gap => EditorGUIUtility.standardVerticalSpacing;

    [MenuItem("Game Catalog/Ouvrir le catalogue")]
    public static void Open()
    {
        GameCatalogWindow window = GetWindow<GameCatalogWindow>("Game Catalog");
        window.minSize = new Vector2(480f, 300f);
        window.Show();
    }

    void OnEnable()
    {
        Undo.undoRedoPerformed += OnUndoRedo;
        Load();
    }

    void OnDisable()
    {
        Undo.undoRedoPerformed -= OnUndoRedo;
    }

    void OnUndoRedo()
    {
        if (serializedCatalog != null) serializedCatalog.Update();
        Repaint();
    }

    // Reflete les modifications faites ailleurs (Inspector, renommage de scene)
    void OnInspectorUpdate()
    {
        Repaint();
    }

    private void Load()
    {
        string guid = AssetDatabase.FindAssets("t:LevelCatalog").FirstOrDefault();
        catalog = guid != null ? AssetDatabase.LoadAssetAtPath<LevelCatalog>(AssetDatabase.GUIDToAssetPath(guid)) : null;
        if (catalog == null) return;

        serializedCatalog = new SerializedObject(catalog);
        list = new ReorderableList(serializedCatalog, serializedCatalog.FindProperty("levels"), true, false, true, true);
        list.drawHeaderCallback = DrawHeader;
        list.drawElementCallback = DrawElement;
        list.elementHeightCallback = ElementHeight;
    }

    void OnGUI()
    {
        if (catalog == null || serializedCatalog == null || serializedCatalog.targetObject == null)
        {
            Load();
            if (catalog == null)
            {
                EditorGUILayout.HelpBox("Aucun LevelCatalog trouve dans le projet.", MessageType.Error);
                return;
            }
        }

        InitStyles();
        serializedCatalog.Update();

        DrawToolbar();

        List<string> warnings = LevelCatalogEditor.CollectWarnings(catalog);
        if (warnings.Count == 0)
            EditorGUILayout.HelpBox(catalog.levels.Count + " niveaux, aucun probleme.", MessageType.Info);
        else
            foreach (string w in warnings)
                EditorGUILayout.HelpBox(w, MessageType.Warning);

        EditorGUILayout.Space(4);

        // En-tete hors du scroll : reste visible quand on fait defiler les niveaux
        CatalogChecks.DrawFixedListHeader(list);
        scroll = EditorGUILayout.BeginScrollView(scroll, false, true);

        EditorGUI.BeginChangeCheck();
        list.DoLayoutList();
        bool changed = EditorGUI.EndChangeCheck();
        serializedCatalog.ApplyModifiedProperties();
        if (changed)
        {
            // Chemins de scene derives des references (si une scene a ete changee dans une ligne)
            catalog.RefreshScenePaths();
            EditorUtility.SetDirty(catalog);
            serializedCatalog.Update();
        }

        EditorGUILayout.EndScrollView();
    }

    private void InitStyles()
    {
        if (boldFoldout == null)
            boldFoldout = new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };
        if (centeredLabel == null)
            centeredLabel = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleCenter };
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("Selectionner l'asset", EditorStyles.toolbarButton, GUILayout.Width(130f)))
        {
            Selection.activeObject = catalog;
            EditorGUIUtility.PingObject(catalog);
        }
        CatalogChecks.DrawAnalysisToolbar(catalog);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Sauvegarder", EditorStyles.toolbarButton, GUILayout.Width(90f)))
            AssetDatabase.SaveAssetIfDirty(catalog);
        EditorGUILayout.EndHorizontal();
    }

    private void DrawHeader(Rect rect)
    {
        float levelWidth = rect.width - ColumnsWidth;
        float x = rect.x + levelWidth;
        EditorGUI.LabelField(new Rect(rect.x + 14f, rect.y, levelWidth - 14f, rect.height), "Niveau", EditorStyles.boldLabel);
        EditorGUI.LabelField(new Rect(x, rect.y, ToggleColumnWidth, rect.height), "Balai", centeredLabel);
        EditorGUI.LabelField(new Rect(x + ToggleColumnWidth, rect.y, ToggleColumnWidth, rect.height), "Spray", centeredLabel);
        EditorGUI.LabelField(new Rect(x + 2f * ToggleColumnWidth, rect.y, ToggleColumnWidth, rect.height), "Demo", centeredLabel);
        EditorGUI.LabelField(new Rect(x + 3f * ToggleColumnWidth, rect.y, ToggleColumnWidth, rect.height), new GUIContent("1 cycle", "Niveau faisable en un seul cycle de sentinelle (bilan : niveaux reussis en un cycle ; decoche + fini en un cycle = ecran Pionnier)"), centeredLabel);
        EditorGUI.LabelField(new Rect(x + 4f * ToggleColumnWidth, rect.y, ToggleColumnWidth, rect.height), new GUIContent("Passer", "Apres la victoire : bouton Maintenir X pour passer (saute la sequence jusqu au fondu au noir)"), centeredLabel);
        x += 5f * ToggleColumnWidth;
        for (int i = 0; i < ObservedChecks.Count; i++)
            CatalogChecks.DrawHeaderCell(new Rect(x + i * ObservedColumnWidth, rect.y, ObservedColumnWidth, rect.height), ObservedChecks[i], centeredLabel);
        x += ObservedChecks.Count * ObservedColumnWidth;
        EditorGUI.LabelField(new Rect(x, rect.y, CollectiblesWidth, rect.height), "Collectibles", centeredLabel);
    }

    private float ElementHeight(int index)
    {
        SerializedProperty entry = list.serializedProperty.GetArrayElementAtIndex(index);
        float height = 4f * (Line + Gap) + 6f;
        if (entry.isExpanded)
        {
            height += 2f * (Line + Gap);
            height += EditorGUI.GetPropertyHeight(entry.FindPropertyRelative("collectibleIDs"), true) + Gap;
        }
        return height;
    }

    private void DrawElement(Rect rect, int index, bool isActive, bool isFocused)
    {
        SerializedProperty entry = list.serializedProperty.GetArrayElementAtIndex(index);
        SerializedProperty scene = entry.FindPropertyRelative("scene");
        SerializedProperty collectibles = entry.FindPropertyRelative("collectibleIDs");

        float levelWidth = rect.width - ColumnsWidth;
        float y = rect.y + 3f;

        // Ligne 1 : numero + scene (titre depliable)
        string sceneName = scene.objectReferenceValue != null ? scene.objectReferenceValue.name : "(aucune scene)";
        entry.isExpanded = EditorGUI.Foldout(new Rect(rect.x + 12f, y, levelWidth - 12f, Line), entry.isExpanded, (index + 1) + ".  " + sceneName, true, boldFoldout);

        // Colonnes centrees verticalement sur les 3 lignes du resume (= hauteur de la ligne 2)
        float columnsY = y + Line + Gap;
        float x = rect.x + levelWidth;
        LevelCatalogEntry catalogEntry = index < catalog.levels.Count ? catalog.levels[index] : null;
        DrawBroomToggle(new Rect(x, columnsY, ToggleColumnWidth, Line), entry.FindPropertyRelative("hasBroom"), catalogEntry);
        DrawCenteredToggle(new Rect(x + ToggleColumnWidth, columnsY, ToggleColumnWidth, Line), entry.FindPropertyRelative("hasSpray"));
        DrawCenteredToggle(new Rect(x + 2f * ToggleColumnWidth, columnsY, ToggleColumnWidth, Line), entry.FindPropertyRelative("inDemo"));
        DrawCenteredToggle(new Rect(x + 3f * ToggleColumnWidth, columnsY, ToggleColumnWidth, Line), entry.FindPropertyRelative("singleCyclePossible"));
        DrawCenteredToggle(new Rect(x + 4f * ToggleColumnWidth, columnsY, ToggleColumnWidth, Line), entry.FindPropertyRelative("allowSkip"));
        x += 5f * ToggleColumnWidth;
        for (int i = 0; i < ObservedChecks.Count; i++)
            CatalogChecks.DrawCell(new Rect(x + i * ObservedColumnWidth, columnsY, ObservedColumnWidth, Line), catalogEntry, ObservedChecks[i]);
        x += ObservedChecks.Count * ObservedColumnWidth;
        EditorGUI.LabelField(new Rect(x, columnsY, CollectiblesWidth, Line), collectibles.arraySize > 0 ? collectibles.arraySize.ToString() : "-", centeredLabel);

        // Lignes 2-4 : appellation
        y += Line + Gap;
        DrawField(new Rect(rect.x + 26f, y, levelWidth - 30f, Line), "Nom affiche", entry.FindPropertyRelative("levelName"));
        y += Line + Gap;
        DrawField(new Rect(rect.x + 26f, y, levelWidth - 30f, Line), "Texte de lancement", entry.FindPropertyRelative("launchText"));
        y += Line + Gap;
        // Case a droite du texte de sortie : affiche ou non a la porte
        DrawField(new Rect(rect.x + 26f, y, levelWidth - 52f, Line), "Texte de sortie", entry.FindPropertyRelative("exitText"));
        SerializedProperty showExit = entry.FindPropertyRelative("showExitText");
        showExit.boolValue = EditorGUI.Toggle(new Rect(rect.x + levelWidth - 22f, y, 18f, Line), showExit.boolValue);

        if (!entry.isExpanded) return;

        // Detail
        y += Line + Gap;
        DrawField(new Rect(rect.x + 26f, y, levelWidth - 30f, Line), "Scene", scene);
        y += Line + Gap;
        using (new EditorGUI.DisabledScope(true))
            DrawField(new Rect(rect.x + 26f, y, levelWidth - 30f, Line), "Chemin", entry.FindPropertyRelative("scenePath"));
        y += Line + Gap;
        float h = EditorGUI.GetPropertyHeight(collectibles, true);
        EditorGUI.PropertyField(new Rect(rect.x + 26f, y, levelWidth - 30f, h), collectibles, new GUIContent("Collectibles"), true);
    }

    // Case Balai = loadout de depart. Avec un socle de Prise dans la scene (derniere analyse) :
    // decochee -> jaune (le niveau repose sur le balai, pris en cours de route) ; cochee -> orange (socle inutile).
    private void DrawBroomToggle(Rect column, SerializedProperty property, LevelCatalogEntry catalogEntry)
    {
        if (!CatalogChecks.HasBroomPickup(catalogEntry))
        {
            DrawCenteredToggle(column, property);
            return;
        }

        // Voile de couleur transparent par-dessus la case, comme un surlignage (une teinte GUI.color ne se voit pas
        // sur une case decochee) ; la coche reste visible au travers
        bool startsWithBroom = property.boolValue;
        DrawCenteredToggle(column, property);
        Color highlight = startsWithBroom ? new Color(1f, 0.55f, 0.1f, 0.35f) : new Color(1f, 0.85f, 0.1f, 0.35f);
        const float boxSize = 14f;
        Rect boxRect = new Rect(column.x + (column.width - boxSize) * 0.5f, column.y + (column.height - boxSize) * 0.5f, boxSize, boxSize);
        EditorGUI.DrawRect(boxRect, highlight);

        string tooltip = startsWithBroom
            ? "Arrive avec le balai alors que la scene a un socle de Prise : le socle ne sert a rien"
            : "Arrive sans balai, le prend sur un socle de Prise";
        GUI.Label(column, new GUIContent("", tooltip));
    }

    private void DrawCenteredToggle(Rect column, SerializedProperty property)
    {
        const float toggleSize = 16f;
        Rect r = new Rect(column.x + (column.width - toggleSize) * 0.5f, column.y, toggleSize, column.height);
        EditorGUI.PropertyField(r, property, GUIContent.none);
    }

    private void DrawField(Rect rect, string label, SerializedProperty property)
    {
        EditorGUI.LabelField(new Rect(rect.x, rect.y, FieldLabelWidth, rect.height), label, EditorStyles.miniLabel);
        EditorGUI.PropertyField(new Rect(rect.x + FieldLabelWidth, rect.y, rect.width - FieldLabelWidth, rect.height), property, GUIContent.none);
    }
}
