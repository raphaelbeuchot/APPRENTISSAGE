using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// A chaque sauvegarde de scene : donne un identifiant unique a chaque Collectible qui n'en a pas,
// qui partage celui d'un autre (copie Ctrl+D : le premier dans la hierarchie garde le sien, la copie est placee juste apres)
// ou qui garde celui de son prefab (une instance doit avoir le sien propre).
[InitializeOnLoad]
public static class CollectibleIdAssigner
{
    static CollectibleIdAssigner()
    {
        EditorSceneManager.sceneSaving += OnSceneSaving;
    }

    private static void OnSceneSaving(Scene scene, string path)
    {
        var seen = new HashSet<string>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Collectible c in root.GetComponentsInChildren<Collectible>(true))
            {
                string id = c.collectibleID;
                Collectible source = PrefabUtility.GetCorrespondingObjectFromSource(c);
                bool sameAsPrefab = source != null && source.collectibleID == id;

                if (string.IsNullOrEmpty(id) || seen.Contains(id) || sameAsPrefab)
                {
                    string newId = System.Guid.NewGuid().ToString("N");
                    Undo.RecordObject(c, "Collectible ID");
                    c.collectibleID = newId;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(c);
                    EditorUtility.SetDirty(c);
                    Debug.Log("[Collectible] ID genere pour " + c.gameObject.name + " (" + scene.name + ") : " + newId
                              + (string.IsNullOrEmpty(id) ? "" : " (avant : " + id + ")"), c);
                    id = newId;
                }
                seen.Add(id);
            }
        }
    }
}
