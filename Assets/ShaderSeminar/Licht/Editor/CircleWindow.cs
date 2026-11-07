using UnityEditor;
using UnityEngine;

public class CircleWindow : EditorWindow
{
    GameObject prefab;
    Transform center;
    float radius = 10f;
    int count = 8;
    bool faceCenter;

    [MenuItem("Tools/Kreis-Anordnung")]
    static void Open()
    {
        GetWindow<CircleWindow>("Kreis");
    }

    void OnGUI()
    {
        prefab = (GameObject)EditorGUILayout.ObjectField("Prefab", prefab, typeof(GameObject), false);
        center = (Transform)EditorGUILayout.ObjectField("Mittelpunkt", center, typeof(Transform), true);
        radius = EditorGUILayout.FloatField("Radius", radius);
        count = EditorGUILayout.IntField("Anzahl", count);
        faceCenter = EditorGUILayout.Toggle("Zur Mitte schauen", faceCenter);

        if (GUILayout.Button("Im Kreis anordnen"))
            Arrange();
    }

    void Arrange()
    {
        if (prefab == null || center == null) return;

        Vector3 middle = center.position;

        for (int i = 0; i < count; i++)
        {
            float angle = i * 2f * Mathf.PI / count;
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;

            var copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(copy, "Im Kreis anordnen");
            copy.transform.position = middle + offset;

            if (faceCenter)
                copy.transform.LookAt(new Vector3(middle.x, copy.transform.position.y, middle.z));
        }
    }
}
