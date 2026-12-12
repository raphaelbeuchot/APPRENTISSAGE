using UnityEditor;
using UnityEngine;

// Inspector de TrackGenerator : seulement les reglages de la forme choisie, avec des libelles parlants.
[CustomEditor(typeof(TrackGenerator))]
public class TrackGeneratorEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        SerializedProperty shape = serializedObject.FindProperty("shape");

        EditorGUILayout.PropertyField(shape, new GUIContent("Forme"));
        TrackGenerator.Shape s = (TrackGenerator.Shape)shape.enumValueIndex;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Section", EditorStyles.boldLabel);
        Field("width", "Largeur");
        Field("thickness", "Epaisseur");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Trace", EditorStyles.boldLabel);
        switch (s)
        {
            case TrackGenerator.Shape.LigneDroite:
                Field("length", "Longueur");
                break;
            case TrackGenerator.Shape.AngleDroit:
                Field("length1", "Longueur 1");
                Field("length2", "Longueur 2");
                Field("turn", "Virage");
                Field("radius", "Rayon");
                Field("turnSegments", "Segments du virage");
                break;
            case TrackGenerator.Shape.U:
                Field("length1", "Branche de depart");
                Field("length2", "Branche d'arrivee");
                Field("spacing", "Ecartement");
                Field("turn", "Virage");
                Field("radius", "Rayon du fond");
                Field("turnSegments", "Segments par virage");
                break;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Denivele", EditorStyles.boldLabel);
        Field("startHeight", "Hauteur du depart (monde)");
        Field("endHeight", "Hauteur de l'arrivee (monde)");
        Field("smoothing", "Adoucissement");

        EditorGUILayout.Space();
        Field("generateCollider", "Collider");
        Field("separateMaterials", "Materiaux separes");

        serializedObject.ApplyModifiedProperties();
    }

    void Field(string name, string label)
    {
        SerializedProperty p = serializedObject.FindProperty(name);
        EditorGUILayout.PropertyField(p, new GUIContent(label, p.tooltip));
    }
}
