using System.IO;
using UnityEditor;
using UnityEngine;

namespace Characters.EditorTools
{
    /// <summary>Tools ▸ Characters: set up models, make a character from a model, (re)create the default characters.</summary>
    public static class CharacterMenu
    {
        const string DefinitionsFolder = "Assets/Characters/Resources/Characters";
        const string AbilitiesFolder = "Assets/Characters/Abilities";

        // ================================================================== menu

        [MenuItem("Tools/Characters/Set Up Character Models", priority = 1)]
        public static void SetUpModels()
        {
            var models = CharacterModelImporter.AllModels();
            foreach (var path in models) CharacterModelImporter.Prepare(path, true);
            AssetDatabase.Refresh();
            Debug.Log($"[Characters] Set up {models.Count} character model(s) in {CharacterModelImporter.Folder}.");
        }

        [MenuItem("Tools/Characters/New Character From Selected Model", priority = 2)]
        public static void NewFromSelection()
        {
            var model = Selection.activeObject as GameObject;
            string path = model != null ? AssetDatabase.GetAssetPath(model) : null;
            if (string.IsNullOrEmpty(path) || !(AssetImporter.GetAtPath(path) is ModelImporter))
            {
                EditorUtility.DisplayDialog("New Character", "Select a character model (FBX) in the Project window first.\n\n" +
                    "Tip: put it in " + CharacterModelImporter.Folder + "<Name>/ so it's set up as a Humanoid automatically.", "OK");
                return;
            }
            if (path.Replace('\\', '/').StartsWith(CharacterModelImporter.Folder)) CharacterModelImporter.Prepare(path, true);
            EnsureFolder(DefinitionsFolder);
            var def = ScriptableObject.CreateInstance<CharacterDefinition>();
            def.displayName = model.name;
            def.title = "A new hunter";
            def.role = "ALL-ROUNDER";
            def.bio = "Write this character's story here.";
            def.model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            def.order = CharacterRoster_Count() * 10;
            string assetPath = AssetDatabase.GenerateUniqueAssetPath(DefinitionsFolder + "/" + model.name + ".asset");
            AssetDatabase.CreateAsset(def, assetPath);
            AssetDatabase.SaveAssets();
            Selection.activeObject = def;
            EditorGUIUtility.PingObject(def);
            Debug.Log($"[Characters] Created {assetPath}. Fill in its bio, stats and abilities; it's on the select screen already.");
        }

        [MenuItem("Tools/Characters/New Character From Selected Model", true)]
        static bool NewFromSelectionValid() => Selection.activeObject is GameObject;

        [MenuItem("Tools/Characters/Create Default Characters (Doozey, Vampier A Lush, Mousey)", priority = 20)]
        public static void CreateDefaultsMenu()
        {
            int made = CreateDefaults(false);
            EditorUtility.DisplayDialog("Characters", made > 0 ? $"Created {made} character(s)." : "The default characters already exist (nothing was overwritten).", "OK");
        }

        /// <summary>Batch mode: set up models and create the default characters.</summary>
        public static void SetUpAllBatch()
        {
            SetUpModels();
            CreateDefaults(false);
            AssetDatabase.SaveAssets();
            EditorApplication.Exit(0);
        }

        static int CharacterRoster_Count() => AssetDatabase.FindAssets("t:CharacterDefinition", new[] { DefinitionsFolder }).Length;

        // ================================================================== the default roster

        /// <summary>Creates Doozey, Vampier A Lush and Mousey with their abilities (skips any that already exist).</summary>
        public static int CreateDefaults(bool overwrite)
        {
            EnsureFolder(DefinitionsFolder);
            EnsureFolder(AbilitiesFolder);
            int made = 0;

            // ---------------------------------------------------------------- Doozey: demolition
            if (overwrite || !Exists("Doozey"))
            {
                var bomb = Ability<BombAbility>("Doozey_BoomBag", a =>
                {
                    a.abilityName = "Boom Bag";
                    a.description = "Lobs a sack of junk-shop explosives where you're aiming. The blast hurts everything nearby and leaves bounties stunned and staggering.";
                    a.color = new Color(1f, 0.62f, 0.2f);
                    a.cooldown = 20f;
                    a.duration = 0f;
                    a.throwSpeed = 22f;
                    a.radius = 6.5f;
                    a.damage = 140f;
                    a.stunSeconds = 3f;
                });
                var quick = Ability<StatBoostAbility>("Doozey_QuickHands", a =>
                {
                    a.abilityName = "Quick Hands";
                    a.description = "Tinkers with guns for fun. Reloads every weapon 40% faster.";
                    a.color = new Color(0.35f, 0.8f, 1f);
                    a.reloadSpeed = 1.4f;
                });
                var fee = Ability<StatBoostAbility>("Doozey_FindersFee", a =>
                {
                    a.abilityName = "Finder's Fee";
                    a.description = "Always haggles for a cut. Every bounty pays out 25% more (in co-op, on top of the crew payout).";
                    a.color = new Color(0.45f, 1f, 0.55f);
                    a.payout = 1.25f;
                });
                Character("Doozey", "Doozey", d =>
                {
                    d.title = "Back-Alley Tinkerer";
                    d.role = "DEMOLITION";
                    d.bio = "A goblin tinkerer from the gutter markets who builds bombs out of junk and haggles over every credit. " +
                            "Doozey is small and scrappy and always has a plan B, which usually explodes.";
                    d.accent = new Color(0.3f, 0.72f, 1f);
                    d.order = 0;
                    d.model = Model("Doozey");
                    d.height = 1.4f;
                    d.eyeHeight = 1.42f;
                    d.maxHealth = 100f;
                    d.moveSpeed = 1.05f;
                    d.jumpHeight = 1.15f;
                    d.damage = 1f;
                    d.damageTaken = 1f;
                    d.activeAbility = bomb;
                    d.passiveAbilities.Clear();
                    d.passiveAbilities.Add(quick);
                    d.passiveAbilities.Add(fee);
                });
                made++;
            }

            // ---------------------------------------------------------------- Vampier A Lush: bruiser
            if (overwrite || !Exists("Vampier A Lush"))
            {
                var frenzy = Ability<StatBoostAbility>("Vampier_BloodFrenzy", a =>
                {
                    a.abilityName = "Blood Frenzy";
                    a.description = "Gives in to the hunger: 40% more damage, 20% faster, and Bloodthirst heals three times as much while it lasts.";
                    a.color = new Color(1f, 0.18f, 0.25f);
                    a.useWithKey = true;
                    a.cooldown = 28f;
                    a.duration = 8f;
                    a.damage = 1.4f;
                    a.moveSpeed = 1.2f;
                    a.statusText = "Frenzy";
                });
                var thirst = Ability<LifestealAbility>("Vampier_Bloodthirst", a =>
                {
                    a.abilityName = "Bloodthirst";
                    a.description = "Every hit feeds you. Heals 10% of the damage you deal (30% during Blood Frenzy).";
                    a.color = new Color(0.9f, 0.15f, 0.3f);
                    a.share = 0.1f;
                    a.shareWhileActive = 0.3f;
                });
                var undying = Ability<StatBoostAbility>("Vampier_Undying", a =>
                {
                    a.abilityName = "Undying";
                    a.description = "Wounds close all the way: health regenerates back to full (not just the current quarter) and 50% faster. Knockback only moves you half as far.";
                    a.color = new Color(0.65f, 0.75f, 1f);
                    a.healthRegen = 1.5f;
                    a.regenToFull = true;
                    a.knockback = 0.5f;
                });
                Character("Vampier A Lush", "Vampier A Lush", d =>
                {
                    d.title = "The Pale Enforcer";
                    d.role = "BRUISER";
                    d.bio = "Nobody knows how old Vampier A Lush is, only that the old district's enforcer never stays down. " +
                            "Blades strapped to both arms, paid in credits, and fed by whoever the contract names.";
                    d.accent = new Color(0.95f, 0.2f, 0.27f);
                    d.order = 10;
                    d.model = Model("Vampier A Lush");
                    d.height = 2.0f;
                    d.eyeHeight = 1.74f;
                    d.maxHealth = 150f;
                    d.moveSpeed = 0.95f;
                    d.jumpHeight = 0.95f;
                    d.damage = 1.1f;
                    d.damageTaken = 0.85f;
                    d.activeAbility = frenzy;
                    d.passiveAbilities.Clear();
                    d.passiveAbilities.Add(thirst);
                    d.passiveAbilities.Add(undying);
                });
                made++;
            }

            // ---------------------------------------------------------------- Mousey: scout
            if (overwrite || !Exists("Mousey"))
            {
                var vanish = Ability<VanishAbility>("Mousey_Vanish", a =>
                {
                    a.abilityName = "Vanish";
                    a.description = "Slips out of sight for 6 seconds. Bounties lose track of you and can't hit you, and you move 30% faster. " +
                                    "Your first hit from hiding deals 2.5x damage and ends it.";
                    a.color = new Color(0.6f, 0.78f, 1f);
                    a.cooldown = 30f;
                    a.duration = 6f;
                    a.moveSpeed = 1.3f;
                    a.ambushDamage = 2.5f;
                });
                var quiet = Ability<StatBoostAbility>("Mousey_SmallAndQuiet", a =>
                {
                    a.abilityName = "Small & Quiet";
                    a.description = "Easy to miss. Bounties only notice you from half as far away, so you can pick your fights.";
                    a.color = new Color(1f, 0.75f, 0.35f);
                    a.noticeDistance = 0.5f;
                });
                var feet = Ability<StatBoostAbility>("Mousey_LightFeet", a =>
                {
                    a.abilityName = "Light Feet";
                    a.description = "Lands like a cat. You never take fall damage, so jump off anything.";
                    a.color = new Color(0.5f, 1f, 0.75f);
                    a.noFallDamage = true;
                });
                Character("Mousey", "Mousey", d =>
                {
                    d.title = "The Little Shadow";
                    d.role = "SCOUT";
                    d.bio = "Quick, quiet and easy to underestimate. Mousey slips through the city's cracks, gets the jump on targets " +
                            "that never saw the attack coming, and is gone before they turn around.";
                    d.accent = new Color(1f, 0.58f, 0.2f);
                    d.order = 20;
                    d.model = Model("Mousey");
                    d.height = 1.3f;
                    d.eyeHeight = 1.32f;
                    d.maxHealth = 80f;
                    d.moveSpeed = 1.2f;
                    d.jumpHeight = 1.45f;
                    d.damage = 0.95f;
                    d.damageTaken = 1f;
                    d.activeAbility = vanish;
                    d.passiveAbilities.Clear();
                    d.passiveAbilities.Add(quiet);
                    d.passiveAbilities.Add(feet);
                });
                made++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return made;
        }

        // ================================================================== helpers

        static bool Exists(string assetName) => AssetDatabase.LoadAssetAtPath<CharacterDefinition>(DefinitionsFolder + "/" + assetName + ".asset") != null;

        static GameObject Model(string name)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModelImporter.Folder + name + "/" + name + ".fbx");
            if (go == null) Debug.LogWarning($"[Characters] Model {CharacterModelImporter.Folder}{name}/{name}.fbx not found; the character uses a placeholder until you assign one.");
            return go;
        }

        static T Ability<T>(string assetName, System.Action<T> setup) where T : CharacterAbility
        {
            string path = AbilitiesFolder + "/" + assetName + ".asset";
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            bool fresh = a == null;
            if (fresh) a = ScriptableObject.CreateInstance<T>();
            setup(a);
            if (fresh) AssetDatabase.CreateAsset(a, path);
            else EditorUtility.SetDirty(a);
            return a;
        }

        static void Character(string assetName, string displayName, System.Action<CharacterDefinition> setup)
        {
            string path = DefinitionsFolder + "/" + assetName + ".asset";
            var d = AssetDatabase.LoadAssetAtPath<CharacterDefinition>(path);
            bool fresh = d == null;
            if (fresh) d = ScriptableObject.CreateInstance<CharacterDefinition>();
            d.displayName = displayName;
            d.characterId = assetName.ToLowerInvariant().Replace(' ', '-');
            setup(d);
            if (fresh) AssetDatabase.CreateAsset(d, path);
            else EditorUtility.SetDirty(d);
        }

        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
