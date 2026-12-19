using System;
using System.IO;
using System.Reflection;
using Devices;
using GameHUD;
using UnityEditor;
using UnityEngine;

namespace Bounties.EditorTools
{
    /// <summary>Tools ▸ HSC Bounties and Tools ▸ Devices menu items.</summary>
    public static class BountyMenu
    {
        const string Root = "Assets/Bounties";
        const string AbilitiesFolder = Root + "/Abilities";
        const string DataFolder = Root + "/Resources/Bounties";
        const string WarrokModel = Root + "/Characters/Warrok W Kurniawan/Warrok W Kurniawan.fbx";
        const string MutantModel = Root + "/Characters/Mutant/Mutant.fbx";
        const string LoadoutPath = "Assets/GameHUD/Resources/GameHUD/DefaultLoadout.asset";

        // ================================================================== default content

        /// <summary>
        /// Creates (or completes) the default content: the ability assets and the Warrok and Mutant bounties. Existing
        /// assets are kept, never overwritten. (The HSC app runs on the holo armband every hunter wears, so there's no
        /// device item any more; an old tablet entry left in the GameHUD default loadout is taken out.)
        /// </summary>
        [MenuItem("Tools/HSC Bounties/Create Default Bounties", priority = 0)]
        public static void CreateDefaults()
        {
            EnsureFolder(AbilitiesFolder);
            EnsureFolder(DataFolder);
            BountyCharacterImporter.Prepare(WarrokModel);
            BountyCharacterImporter.Prepare(MutantModel);

            // ---------- Warrok: armoured brute
            var slam = Ability<GroundSlamAbility>("Warrok_GroundSlam", a => a.damage = 29f);   // hits scaled to Bounties.CombatCurve (level 20)
            var charge = Ability<ChargeAbility>("Warrok_BullCharge", a => a.damage = 30.5f);
            var hide = Ability<ArmorPlatingAbility>("Warrok_IronHide", null);
            var berserk = Ability<EnrageAbility>("Warrok_Berserk", null);

            // ---------- Mutant: fast, regenerating, ranged acid
            var pounce = Ability<LeapStrikeAbility>("Mutant_Pounce", null);
            var spit = Ability<AcidSpitAbility>("Mutant_AcidSpit", null);
            var regen = Ability<RegenerationAbility>("Mutant_Regeneration", null);
            var frenzy = Ability<EnrageAbility>("Mutant_Frenzy", a =>
            {
                a.abilityName = "Frenzy";
                a.description = "Below 40% health it goes into a frenzy: much faster, and it never stops coming.";
                a.healthThreshold = 0.4f;
                a.speedMultiplier = 1.5f;
                a.damageMultiplier = 1.2f;
                a.roarTime = 0.8f;
                a.color = new Color(0.8f, 0.35f, 1f);
            });

            Bounty("Warrok", d =>
            {
                d.bountyId = "warrok";
                d.caseNumber = "4471-W";
                d.subjectName = "Warrok Kurniawan";
                d.alias = "The Iron Bear";
                d.threat = ThreatLevel.Critical;
                d.reward = 1000000;
                d.classification = "Augmented Beast-Hybrid";
                d.status = "At Large";
                d.lastSeen = "Neo Harbor / Sector 7";
                d.boardOrder = 0;
                d.summary = "Former HSC containment subject from the URSA program. Gene-spliced, armour-plated, and linked to three security convoy ambushes and a hospital breakout.";
                d.caseStory =
                    "Warrok Kurniawan was a dock enforcer in the Neo Harbor freight yards before he volunteered for URSA, a classified HSC program that grafted ursine genetics and reactive armour plating onto human test subjects. Of the eleven volunteers, Warrok is the only one who survived the final stage.\n\n" +
                    "Eight months ago he broke out of the Sector 7 containment block, killing two orderlies and disabling the facility's neural dampeners on his way out. Since then he has hit three HSC security convoys, each time taking only the dampener cartridges that keep his augmentations stable.\n\n" +
                    "He is enormous, patient and smarter than he looks. When cornered he digs in, hardens his plating and waits for his attackers to make a mistake. Do not engage him at close range without cover. Do not let him build up a charge.\n\n" +
                    "HSC requires biometric confirmation. Recover the URSA tag implanted at the base of his skull.";
                d.model = AssetDatabase.LoadAssetAtPath<GameObject>(WarrokModel);
                d.height = 2.55f;
                d.hunch = 10f;
                d.maxHealth = CombatCurve.BossHealth(20);   // the Slums, recommended level 20
                d.walkSpeed = 1.5f;
                d.runSpeed = 5.2f;
                d.meleeDamage = CombatCurve.BossHit(20);
                d.meleeRange = 2.6f;
                d.attackInterval = 1.6f;
                d.aggroRange = 42f;
                d.proofName = "URSA Bio-Tag";
                d.abilities = new System.Collections.Generic.List<BountyAbility> { berserk, hide, charge, slam };
            });

            Bounty("Mutant", d =>
            {
                d.bountyId = "mutant";
                d.caseNumber = "0913-M";
                d.subjectName = "Subject M-13";
                d.alias = "The Mutant";
                d.threat = ThreatLevel.High;
                d.reward = 750000;
                d.classification = "Bio-Engineered Mutant";
                d.status = "Wanted";
                d.lastSeen = "Neon Market / District 4";
                d.boardOrder = 1;
                d.summary = "Escaped product of a black-market gene lab. Fast, regenerating and extremely aggressive. Its saliva is a corrosive acid.";
                d.caseStory =
                    "M-13 was grown, not born. It came out of an unlicensed gene lab under the Neon Market that was selling 'enhancement' treatments to street gangs. When HSC raided the lab the vats were open and M-13 was gone, along with the lead geneticist, whose remains were found three blocks away.\n\n" +
                    "The subject regenerates tissue at an extraordinary rate. Wounds that aren't finished quickly close within seconds, so sustained fire is essential. It closes distance with long, powerful leaps and spits a corrosive compound that pools on the ground and keeps burning.\n\n" +
                    "Sightings cluster around District 4 after dark. Witnesses describe a hunched figure moving fast between the market stalls and a smell like burnt copper.\n\n" +
                    "HSC requires biometric confirmation. Recover the gene-lab tag fused into the subject's collarbone.";
                d.model = AssetDatabase.LoadAssetAtPath<GameObject>(MutantModel);
                d.height = 2.2f;
                d.hunch = 14f;
                d.maxHealth = CombatCurve.BossHealth(14);   // the Slums, recommended level 14
                d.walkSpeed = 1.8f;
                d.runSpeed = 6.4f;
                d.meleeDamage = CombatCurve.BossHit(14);
                d.meleeRange = 2.2f;
                d.attackInterval = 1.05f;
                d.aggroRange = 38f;
                d.proofName = "Gene-Lab Tag";
                d.abilities = new System.Collections.Generic.List<BountyAbility> { frenzy, pounce, spit, regen };
            });

            // ---------- The old tablet item is gone (the armband replaced it): no empty slot for it in the loadout.
            var loadout = AssetDatabase.LoadAssetAtPath<InventoryLoadout>(LoadoutPath);
            if (loadout != null && loadout.hotbar.RemoveAll(e => e.item == null || e.item.name == "Tablet") > 0)
                EditorUtility.SetDirty(loadout);
            AssetDatabase.SaveAssets();
            Debug.Log("[HSC] Default bounties and abilities are ready.");
        }

        static T Ability<T>(string file, Action<T> setup) where T : BountyAbility
        {
            string path = $"{AbilitiesFolder}/{file}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var a = ScriptableObject.CreateInstance<T>();
            // Same defaults as Assets ▸ Create (Unity only calls Reset() for menu-created assets).
            typeof(T).GetMethod("Reset", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(a, null);
            setup?.Invoke(a);
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static void Bounty(string file, Action<BountyDefinition> setup)
        {
            string path = $"{DataFolder}/{file}.asset";
            if (AssetDatabase.LoadAssetAtPath<BountyDefinition>(path) != null) return;
            var d = ScriptableObject.CreateInstance<BountyDefinition>();
            setup(d);
            if (d.model == null) Debug.LogWarning($"[HSC] {file}: character model not found - the bounty will use a placeholder body until you assign one.");
            AssetDatabase.CreateAsset(d, path);
        }

        // ================================================================== new bounty from a model

        [MenuItem("Tools/HSC Bounties/New Bounty From Selected Model", priority = 1)]
        static void NewFromModel()
        {
            var model = Selection.activeObject as GameObject;
            EnsureFolder(DataFolder);
            var d = ScriptableObject.CreateInstance<BountyDefinition>();
            d.model = model;
            d.subjectName = ObjectNames.NicifyVariableName(model.name);
            d.bountyId = model.name.ToLowerInvariant().Replace(' ', '_');
            d.caseNumber = $"{UnityEngine.Random.Range(1000, 9999)}-{(char)('A' + UnityEngine.Random.Range(0, 26))}";
            d.alias = "Unknown";
            d.summary = "Describe the subject in one or two sentences for the wanted board.";
            d.caseStory = "Write the case story shown when the player opens the case file.";
            d.boardOrder = 10;
            // Measure the model so it keeps its natural size.
            var tmp = (GameObject)PrefabUtility.InstantiatePrefab(model);
            var rs = tmp.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                if (b.size.y > 0.5f && b.size.y < 6f) d.height = (float)Math.Round(b.size.y, 2);
            }
            UnityEngine.Object.DestroyImmediate(tmp);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{DataFolder}/{model.name}.asset");
            AssetDatabase.CreateAsset(d, path);
            AssetDatabase.SaveAssets();
            Selection.activeObject = d;
            EditorGUIUtility.PingObject(d);
            Debug.Log($"[HSC] Created {path}. Fill in the case file, reward and abilities - it is already on the wanted board.");
        }

        [MenuItem("Tools/HSC Bounties/New Bounty From Selected Model", true)]
        static bool CanNewFromModel() => Selection.activeObject is GameObject go && EditorUtility.IsPersistent(go);

        // ================================================================== play-mode testing helpers

        [MenuItem("Tools/HSC Bounties/Debug - Spawn Bounties In Front Of Player", priority = 30)]
        static void SpawnNearPlayer()
        {
            int i = 0;
            foreach (var d in BountyManager.Catalog) BountyManager.Instance.SpawnNearPlayer(d, 14f + 6f * i++);
        }

        [MenuItem("Tools/HSC Bounties/Debug - Give Proof Items", priority = 31)]
        static void GiveProofs()
        {
            var inv = PlayerInventory.Local;
            if (inv == null) return;
            foreach (var d in BountyManager.Catalog) inv.TryAdd(BountyManager.ProofItem(d), 1);
        }

        [MenuItem("Tools/HSC Bounties/Debug - Spawn Bounties In Front Of Player", true)]
        [MenuItem("Tools/HSC Bounties/Debug - Give Proof Items", true)]
        [MenuItem("Tools/Devices/Open Laptop", true)]
        [MenuItem("Tools/Devices/Open Armband", true)]
        static bool PlayMode() => Application.isPlaying;

        [MenuItem("Tools/Devices/Open Laptop", priority = 0)]
        static void OpenLaptop() => DeviceScreen.Open(DeviceKind.Laptop);

        [MenuItem("Tools/Devices/Open Armband", priority = 1)]
        static void OpenArmband() => Armband.Open();

        [MenuItem("Tools/Devices/Delete Saved Accounts", priority = 20)]
        static void DeleteAccounts()
        {
            if (!EditorUtility.DisplayDialog("Delete saved accounts",
                    "Delete every saved City Network account (logins, bank balances, contracts)?\n\n" + NetAccounts.SavePath, "Delete", "Cancel")) return;
            NetAccounts.DeleteAll();
            Debug.Log("[Devices] Saved accounts deleted.");
        }

        [MenuItem("Tools/Devices/Show Accounts File", priority = 21)]
        static void ShowAccounts()
        {
            if (File.Exists(NetAccounts.SavePath)) EditorUtility.RevealInFinder(NetAccounts.SavePath);
            else EditorUtility.RevealInFinder(Path.GetDirectoryName(NetAccounts.SavePath));
        }

        // ================================================================== helpers

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
