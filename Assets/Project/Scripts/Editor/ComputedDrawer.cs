using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(ComputedAttribute))]
public class ComputedDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        string value;
        switch (property.propertyType)
        {
            case SerializedPropertyType.Float: value = property.floatValue.ToString("0.###"); break;
            case SerializedPropertyType.Integer: value = property.intValue.ToString(); break;
            case SerializedPropertyType.Boolean: value = property.boolValue ? "oui" : "non"; break;
            case SerializedPropertyType.String: value = property.stringValue; break;
            default: value = "(calcule)"; break;
        }

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUI.LabelField(position, label, new GUIContent(value));
        }
    }
}
