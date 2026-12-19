using UnityEditor;
using UnityEngine;

namespace CyberpunkCity.EditorTools
{
    [CustomEditor(typeof(CyberpunkCityGenerator))]
    public class CyberpunkCityGeneratorEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var gen = (CyberpunkCityGenerator)target;

            EditorGUILayout.HelpBox(
                "Procedural cyberpunk city. Change settings, then press Generate.\n" +
                "The same seed always builds the same city.", MessageType.None);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Generate", GUILayout.Height(28))) Regenerate(gen);
                if (GUILayout.Button("New Seed", GUILayout.Height(28)))
                {
                    Undo.RecordObject(gen, "New City Seed");
                    gen.seed = Random.Range(1, 99999);
                    Regenerate(gen);
                }
                if (GUILayout.Button("Clear", GUILayout.Height(28))) gen.Clear();
            }

            EditorGUILayout.Space();
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "m_Script");
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Apply Fog / Sky"))
                {
                    gen.ApplyEnvironment();
                    DynamicGI.UpdateEnvironment();
                }
                if (GUILayout.Button("Bake To Prefab"))
                {
                    if (EditorUtility.DisplayDialog("Bake City To Prefab",
                            "Saves the current city (all meshes and objects) as an editable prefab under " +
                            CyberpunkCityMenu.PrefabFolder + ".\n\nThe mesh file can be tens of MB for large cities.",
                            "Bake", "Cancel"))
                    {
                        var path = CyberpunkCityMenu.BakeToPrefab(gen);
                        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                    }
                }
            }

            var root = gen.GeneratedRoot;
            if (root != null)
            {
                int buildings = root.Find("Buildings") != null ? root.Find("Buildings").childCount : 0;
                int lights = root.Find("Lights") != null ? root.Find("Lights").childCount : 0;
                int vehicles = root.Find("Traffic") != null ? root.Find("Traffic").childCount : 0;
                EditorGUILayout.HelpBox($"{buildings} buildings · {vehicles} vehicles · {lights} lights", MessageType.Info);
            }
        }

        static void Regenerate(CyberpunkCityGenerator gen)
        {
            if (gen.library == null || !gen.library.IsValid)
                gen.library = CyberpunkCityMenu.EnsureLibrary(2077);
            var t = System.Diagnostics.Stopwatch.StartNew();
            gen.Generate();
            Debug.Log($"Cyberpunk City generated in {t.ElapsedMilliseconds} ms (seed {gen.seed}).");
            if (gen.saveGeneratedObjects)
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gen.gameObject.scene);
        }
    }
}
