using System;
using System.Collections.Generic;
using System.IO;
using GameHUD;
using UnityEditor;
using UnityEngine;

namespace Story.EditorTools
{
    /// <summary>
    /// Makes the story's items: the six memory chips (their model is Assets/ComputerChip.fbx, turned upright and
    /// scaled to a real chip) and the daughter's route trinket, the Burnt Tie. Runs by itself when they're missing;
    /// Tools ▸ Story ▸ Build Story Items makes them again (chips are updated in place, keeping their GUIDs).
    /// </summary>
    public static class StoryAssetsBuilder
    {
        const string ChipFbx = "Assets/ComputerChip.fbx";
        const string ModelFolder = "Assets/Story/Models";
        const string ChipPrefab = ModelFolder + "/Memory Chip.prefab";
        const string ItemFolder = "Assets/GameHUD/Items";
        const string TiePath = ItemFolder + "/Trinket_BurntTie.asset";
        /// <summary>Chips are a little under 5 cm long.</summary>
        const float ChipLength = 0.046f;

        [InitializeOnLoadMethod]
        static void AutoBuild()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (Missing())
                {
                    try { Build(); }
                    catch (Exception e) { Debug.LogException(e); }
                }
            };
        }

        static bool Missing()
        {
            if (!File.Exists(TiePath)) return true;
            if (File.Exists(ChipFbx) && !File.Exists(ChipPrefab)) return true;
            // A chip prefab from before the FBX's lamp was stripped: make it again.
            var chip = AssetDatabase.LoadAssetAtPath<GameObject>(ChipPrefab);
            if (chip != null && chip.GetComponentsInChildren<Light>(true).Length > 0) return true;
            foreach (var r in MemoryLibrary.All)
                if (!File.Exists(ItemFolder + "/" + r.itemKey + ".asset")) return true;
            return false;
        }

        [MenuItem("Tools/Story/Build Story Items")]
        public static void Build()
        {
            Directory.CreateDirectory(ItemFolder);
            var model = BuildChipPrefab();
            foreach (var r in MemoryLibrary.All) MakeChip(r, model);
            MakeTie();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            // Saves find items through the save catalog: list the new ones now (it would otherwise wait for the next editor tick).
            GameMenu.EditorTools.SaveItemCatalogBuilder.Refresh();
            Debug.Log("[Story] Story items built (memory chips" + (model != null ? " with the ComputerChip model" : "") + ", Burnt Tie).");
        }

        /// <summary>A plain URP Lit material saved next to the chip prefab (made once, then updated).</summary>
        static Material ChipMaterial(string name, Color color, float metallic, float smoothness)
        {
            string path = ModelFolder + "/Chip " + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool fresh = m == null;
            if (fresh) m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Chip " + name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
            if (fresh) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        static void MakeChip(MemoryRecord r, GameObject model)
        {
            string path = ItemFolder + "/" + r.itemKey + ".asset";
            var chip = AssetDatabase.LoadAssetAtPath<MemoryChipDefinition>(path);
            bool fresh = chip == null;
            if (fresh) chip = ScriptableObject.CreateInstance<MemoryChipDefinition>();
            chip.displayName = "Memory Chip: " + r.title;
            chip.description = r.label + ". " + r.blurb + " Use it (left click) to slot it into your wristband.";
            chip.category = ItemCategory.Tool;
            chip.rarity = ItemRarity.Legendary;
            chip.maxStack = 1;
            chip.iconShape = ItemIconShape.Chip;
            chip.iconTint = r.accent;
            chip.memoryId = r.id;
            if (model != null) chip.model = model;
            if (fresh) AssetDatabase.CreateAsset(chip, path);
            else EditorUtility.SetDirty(chip);
        }

        static void MakeTie()
        {
            if (File.Exists(TiePath)) return;
            var tie = ScriptableObject.CreateInstance<TrinketDefinition>();
            tie.displayName = "Burnt Tie";
            tie.description = "A charred tie, half of it gone, still a little blue. It feels strangely familiar, and wearing it calms you.";
            tie.category = ItemCategory.Trinket;
            tie.rarity = ItemRarity.Epic;
            tie.maxStack = 1;
            tie.iconShape = ItemIconShape.Tie;
            tie.iconTint = new Color(0.25f, 0.42f, 0.78f);
            tie.maxHealth = 10f;
            tie.healthPerSecond = 1f;
            AssetDatabase.CreateAsset(tie, TiePath);
        }

        /// <summary>
        /// The FBX, stood up: its longest side along Y (the end that goes into the wristband at the top), its
        /// thinnest along Z, centred, <see cref="ChipLength"/> long. No colliders.
        /// </summary>
        static GameObject BuildChipPrefab()
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(ChipFbx);
            if (src == null) { Debug.LogWarning("[Story] " + ChipFbx + " not found: the chips use the built-in chip model."); return null; }
            if (!AssetDatabase.IsValidFolder(ModelFolder)) AssetDatabase.CreateFolder("Assets/Story", "Models");
            var root = new GameObject("Memory Chip");
            try
            {
                var inst = (GameObject)UnityEngine.Object.Instantiate(src);
                inst.name = "Chip";
                inst.transform.SetParent(root.transform, false);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                // The FBX carries its modelling scene's lamp (a 1000-intensity white point light) and maybe a camera:
                // held up to the face that lamp whites out the whole screen. Only the mesh is wanted.
                var extras = new List<Component>();
                extras.AddRange(inst.GetComponentsInChildren<Light>(true));
                extras.AddRange(inst.GetComponentsInChildren<Camera>(true));
                foreach (var x in extras)
                {
                    if (x == null) continue;
                    var go = x.gameObject;
                    if (go != inst && go.GetComponentsInChildren<Renderer>(true).Length == 0) UnityEngine.Object.DestroyImmediate(go);
                    else UnityEngine.Object.DestroyImmediate(x);
                }

                var b = LocalBounds(root.transform);
                if (b.size.sqrMagnitude < 1e-10f) { Debug.LogWarning("[Story] The chip model has no mesh."); return null; }
                // Axes by size.
                var axes = new[] { Vector3.right, Vector3.up, Vector3.forward };
                var size = b.size;
                int longest = 0, thinnest = 0;
                for (int i = 1; i < 3; i++)
                {
                    if (size[i] > size[longest]) longest = i;
                    if (size[i] < size[thinnest]) thinnest = i;
                }
                if (longest == thinnest) thinnest = (longest + 1) % 3;
                var turn = Quaternion.Inverse(Quaternion.LookRotation(axes[thinnest], axes[longest]));
                inst.transform.localRotation = turn;
                b = LocalBounds(root.transform);
                float scale = ChipLength / Mathf.Max(1e-6f, b.size.y);
                inst.transform.localScale = Vector3.one * scale;
                b = LocalBounds(root.transform);
                inst.transform.localPosition -= b.center;
                // Our own materials, from the FBX's colours: its imported ones carry a white emissive and odd
                // transparency values that bloom the whole screen when the chip is held up to the camera.
                var board = ChipMaterial("Board", new Color(0.02f, 0.16f, 0.17f), 0.2f, 0.62f);
                var gold = ChipMaterial("Gold", new Color(0.8f, 0.54f, 0.05f), 1f, 0.78f);
                var rubber = ChipMaterial("Rubber", new Color(0.035f, 0.035f, 0.04f), 0f, 0.3f);
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // tiny: no shadow
                    var ms = r.sharedMaterials;
                    for (int i = 0; i < ms.Length; i++)
                    {
                        string n = ms[i] != null ? ms[i].name.ToLowerInvariant() : "";
                        ms[i] = n.Contains("gold") ? gold : n.Contains("rubber") ? rubber : board;
                    }
                    r.sharedMaterials = ms;
                }
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, ChipPrefab);
                return prefab;
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        /// <summary>Bounds of every mesh under <paramref name="root"/>, in its local space (exact: from the vertices).</summary>
        static Bounds LocalBounds(Transform root)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null) continue;
                var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices)
                {
                    var p = m.MultiplyPoint3x4(v);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = smr.sharedMesh;
                if (mesh == null) continue;
                var m = root.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices)
                {
                    var p = m.MultiplyPoint3x4(v);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return b;
        }
    }
}
