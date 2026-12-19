using System.Collections.Generic;
using UnityEngine;

namespace Bounties
{
    public enum ThreatLevel { Low, Moderate, High, Critical }

    /// <summary>State of a contract on the logged-in account (stored as an int in <see cref="Devices.ContractRecord"/>).</summary>
    public enum ContractState { None = 0, Active = 1, TargetDown = 2, Paid = 3, Abandoned = 4 }

    /// <summary>
    /// One wanted subject on the HSC bounty board: case-file text, the character model, combat stats and special
    /// abilities. Every BountyDefinition inside a <c>Resources/Bounties</c> folder appears on the board automatically.
    ///
    /// To add a bounty with a new character: drop the character FBX into <c>Assets/Bounties/Characters/&lt;Name&gt;/</c>
    /// (it is imported as a Humanoid automatically), select it and use Tools ▸ HSC Bounties ▸ New Bounty From Selected Model.
    /// </summary>
    [CreateAssetMenu(menuName = "Bounties/Bounty", fileName = "New Bounty", order = 0)]
    public class BountyDefinition : ScriptableObject
    {
        [Header("Case file (HSC wanted board)")]
        [Tooltip("Unique id used in save data. Leave empty to use the asset name. Don't change it once players have contracts.")]
        public string bountyId = "";
        public string caseNumber = "0000-X";
        public string subjectName = "Unknown Subject";
        public string alias = "";
        public ThreatLevel threat = ThreatLevel.High;
        [Tooltip("Paid into the hunter's bank account when proof is uploaded.")]
        public long reward = 500000;
        public string classification = "Augmented Human";
        public string status = "At Large";
        public string lastSeen = "Neo Harbor / Sector 7";
        [TextArea(2, 4)] public string summary = "";
        [TextArea(6, 20)] public string caseStory = "";
        [Tooltip("Lower numbers are listed first on the board.")]
        public int boardOrder = 0;

        [Header("Character")]
        [Tooltip("The character model (FBX or prefab). Humanoid rigs such as Mixamo characters are animated automatically.")]
        public GameObject model;
        [Tooltip("The model is scaled to this height, in metres.")]
        public float height = 2.2f;
        [Tooltip("Optional board portrait. Empty = sketched automatically from the model.")]
        public Texture2D portrait;
        [Tooltip("Optional Animator Controller (parameters: Speed float, Attack / Hit / Ability triggers, AbilityIndex int, Dead bool). " +
                 "Empty = built-in procedural animation (works with any humanoid, no animation clips needed).")]
        public RuntimeAnimatorController animatorController;
        [Tooltip("Extra rotation (degrees) if the model doesn't face forward (+Z).")]
        public float modelYaw = 0f;
        [Tooltip("Forward hunch of the procedural animation, degrees (big brutes look better hunched).")]
        public float hunch = 6f;

        [Header("Combat")]
        public float maxHealth = 1500f;
        public float walkSpeed = 1.6f;
        public float runSpeed = 5.5f;
        public float meleeDamage = 20f;
        public float meleeRange = 2.3f;
        [Tooltip("Seconds between melee attacks.")]
        public float attackInterval = 1.4f;
        [Tooltip("Starts fighting when the player is this close and in sight (or as soon as it is shot).")]
        public float aggroRange = 40f;
        [Tooltip("Gives up the fight when the player gets this far away.")]
        public float leashRange = 110f;
        public float headshotMultiplier = 2f;

        [Header("Special abilities")]
        [Tooltip("Ability assets (Assets ▸ Create ▸ Bounties ▸ Abilities). Used in list order when several are ready.")]
        public List<BountyAbility> abilities = new List<BountyAbility>();

        [Header("District")]
        [Tooltip("The zone the subject hides in: it only ever spawns there (never in neutral Downtown), and the HSC board only " +
                 "shows it to hunters who meet the zone's required level.")]
        public Districts.ZoneId zone = Districts.ZoneId.Subs;
        [Tooltip("Level needed to see and take this contract. 0 = the zone's required level. Can only raise it, never lower it below the zone's.")]
        public int minLevel = 0;
        [Tooltip("Level HSC suggests for this fight. 0 = the zone's recommended level.")]
        public int recommendedLevel = 0;

        [Header("Voice")]
        [Tooltip("Speaks with a woman's voice. Named bounties have their own voices (Voices.VoiceCast.Boss); this picks one for the rest.")]
        public bool female;
        [Tooltip("Which of the shared enemy voices a faceless enemy uses (so a room of them doesn't sound like one person).")]
        public int voiceVariant;

        [Header("Contract")]
        [Tooltip("The warrant can be taken again after it has been paid out.")]
        public bool repeatable = true;
        [Tooltip("Proof-of-kill item the target drops.")]
        public string proofName = "Biometric Tag";

        [Header("Spawning")]
        [Tooltip("Horizontal distance from the player where the target appears when a contract is accepted.")]
        public float minSpawnDistance = 70f;
        public float maxSpawnDistance = 240f;

        [Header("Co-op scaling (for every hunter in the world after the first)")]
        [Tooltip("Extra max health per extra hunter. 0.75 = +75% each: 2 hunters 1.75x, 3 hunters 2.5x, 4 hunters 3.25x. Solo is always normal.")]
        public float coopHealthPerHunter = 0.75f;
        [Tooltip("Extra damage per extra hunter (melee, abilities, acid). 0.2 = +20% each.")]
        public float coopDamagePerHunter = 0.2f;
        [Tooltip("Attacks and abilities come this much more often per extra hunter. 0.15 = cooldowns about 13% shorter with 2 hunters, 31% shorter with 4.")]
        public float coopAggressionPerHunter = 0.15f;
        [Tooltip("Extra movement speed per extra hunter. 0.05 = +5% each.")]
        public float coopSpeedPerHunter = 0.05f;

        public string Id => string.IsNullOrEmpty(bountyId) ? name : bountyId;

        /// <summary>
        /// Made at runtime for a story mission or gig (not on the HSC board): no proof drops, no contract. In co-op
        /// only the hunters in the same arena see it (see <see cref="netRecipe"/>). Not saved.
        /// </summary>
        [System.NonSerialized] public bool storyEncounter;
        /// <summary>Story enemies: how to make the same definition in a crewmate's game ("g|faction|level|i", "b|id|level").</summary>
        [System.NonSerialized] public string netRecipe;
        /// <summary>Story enemies built in code: makes the model under the given parent (instead of <see cref="model"/>).</summary>
        [System.NonSerialized] public System.Func<Transform, GameObject> buildModel;
        /// <summary>The level a hunter needs to see and take this contract (at least the zone's required level).</summary>
        public int RequiredLevel => Mathf.Max(minLevel, Districts.CityZones.Get(zone).requiredLevel);
        /// <summary>The level HSC recommends for this fight.</summary>
        public int RecommendedLevel => Mathf.Max(RequiredLevel, recommendedLevel > 0 ? recommendedLevel : Districts.CityZones.Get(zone).recommendedLevel);
        public string ZoneName => Districts.CityZones.Get(zone).displayName;
        public string DisplayAlias => string.IsNullOrEmpty(alias) ? "Unknown" : alias;

        static int Extra(int hunters) => Mathf.Max(0, hunters - 1);
        /// <summary>Max health multiplier with this many hunters in the world (1 when solo).</summary>
        public float CoopHealthScale(int hunters) => 1f + Mathf.Max(0f, coopHealthPerHunter) * Extra(hunters);
        /// <summary>Damage multiplier with this many hunters in the world.</summary>
        public float CoopDamageScale(int hunters) => 1f + Mathf.Max(0f, coopDamagePerHunter) * Extra(hunters);
        /// <summary>Multiplies attack intervals and ability cooldowns (below 1 = attacks more often).</summary>
        public float CoopCooldownScale(int hunters) => 1f / (1f + Mathf.Max(0f, coopAggressionPerHunter) * Extra(hunters));
        /// <summary>Movement speed multiplier with this many hunters in the world.</summary>
        public float CoopSpeedScale(int hunters) => 1f + Mathf.Max(0f, coopSpeedPerHunter) * Extra(hunters);

        public static Color ThreatColor(ThreatLevel t) => t switch
        {
            ThreatLevel.Low => new Color(0.45f, 0.95f, 0.6f),
            ThreatLevel.Moderate => new Color(1f, 0.75f, 0.3f),
            _ => new Color(1f, 0.25f, 0.33f),
        };

        void OnValidate()
        {
            height = Mathf.Max(0.5f, height);
            maxHealth = Mathf.Max(1f, maxHealth);
            reward = System.Math.Max(0, reward);
            maxSpawnDistance = Mathf.Max(minSpawnDistance + 5f, maxSpawnDistance);
            if (zone == Districts.ZoneId.Downtown) zone = Districts.ZoneId.Subs;   // nothing spawns in the neutral zone
            minLevel = Mathf.Max(0, minLevel);
            recommendedLevel = Mathf.Max(0, recommendedLevel);
            coopHealthPerHunter = Mathf.Max(0f, coopHealthPerHunter);
            coopDamagePerHunter = Mathf.Max(0f, coopDamagePerHunter);
            coopAggressionPerHunter = Mathf.Max(0f, coopAggressionPerHunter);
            coopSpeedPerHunter = Mathf.Max(0f, coopSpeedPerHunter);
        }
    }
}
