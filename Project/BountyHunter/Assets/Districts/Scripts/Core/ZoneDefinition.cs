using UnityEngine;

namespace Districts
{
    /// <summary>The city's areas. Downtown (around the starting apartment) is neutral: no bounties there.</summary>
    public enum ZoneId { Downtown = 0, Subs = 1, Slums = 2, Rich = 3 }

    /// <summary>
    /// One area of the city: its name on the map, the level a hunter needs to get in (a barrier keeps everyone
    /// below it out) and the level HSC recommends for its bounties. Edit the assets in
    /// <c>Assets/Districts/Resources/Districts</c> to change the requirements; the barrier, the HSC board and the
    /// map follow them.
    /// </summary>
    [CreateAssetMenu(menuName = "Districts/Zone", fileName = "New Zone", order = 0)]
    public class ZoneDefinition : ScriptableObject
    {
        public ZoneId id = ZoneId.Subs;
        [Tooltip("Shown on the map, the zone banner and the HSC board.")]
        public string displayName = "Subs";
        [Tooltip("One line under the name when you enter.")]
        public string tagline = "";
        [TextArea(2, 5)] public string description = "";

        [Header("Levels")]
        [Tooltip("Hunters below this level can't get in: a barrier blocks every way in, and its bounties are hidden on the HSC board.")]
        [Min(0)] public int requiredLevel = 1;
        [Tooltip("The level HSC recommends for the bounties here (a warning only).")]
        [Min(0)] public int recommendedLevel = 3;

        [Header("Rules")]
        [Tooltip("No bounties spawn here (the starting area).")]
        public bool neutral;

        [Header("Look")]
        public Color color = new Color(0.4f, 0.9f, 0.6f);

        [Header("Prices in this area")]
        [Tooltip("Hospital bill after the EMTs bring you in.")]
        [Min(0)] public long hospitalBill = 6000;
        [Tooltip("Hotel room, per stay.")]
        [Min(0)] public long hotelPrice = 2500;
        [Tooltip("Price of a house here (each house adds a little on top).")]
        [Min(0)] public long housePrice = 450000;

        public string UpperName => string.IsNullOrEmpty(displayName) ? id.ToString().ToUpperInvariant() : displayName.ToUpperInvariant();

        void OnValidate()
        {
            requiredLevel = Mathf.Max(0, requiredLevel);
            recommendedLevel = Mathf.Max(requiredLevel, recommendedLevel);
        }

        /// <summary>Built-in values, used when there is no asset for a zone.</summary>
        public static ZoneDefinition CreateDefault(ZoneId id)
        {
            var z = CreateInstance<ZoneDefinition>();
            z.hideFlags = HideFlags.DontSave;
            z.name = id.ToString();
            z.id = id;
            Defaults(z);
            return z;
        }

        public static void Defaults(ZoneDefinition z)
        {
            switch (z.id)
            {
                case ZoneId.Downtown:
                    z.displayName = "Downtown";
                    z.tagline = "Neutral zone // no warrants are served here";
                    z.description = "The towers around your apartment. HSC keeps the core neutral: no bounties spawn downtown.";
                    z.requiredLevel = 0; z.recommendedLevel = 0;
                    z.neutral = true;
                    z.color = new Color(0.35f, 0.85f, 1f);
                    z.hospitalBill = 6000; z.hotelPrice = 2500; z.housePrice = 0;
                    break;
                case ZoneId.Subs:
                    z.displayName = "Subs";
                    z.tagline = "Quiet streets. Something is landing in the back yards.";
                    z.description = "The suburbs south of downtown: lawns, picket fences and cul-de-sacs, and a string of abductions nobody can explain. Low-threat warrants.";
                    z.requiredLevel = 1; z.recommendedLevel = 3;
                    z.color = new Color(0.45f, 0.95f, 0.55f);
                    z.hospitalBill = 4000; z.hotelPrice = 1500; z.housePrice = 450000;
                    break;
                case ZoneId.Slums:
                    z.displayName = "Slums";
                    z.tagline = "Rust, fire barrels and things that used to be people.";
                    z.description = "The west side: crumbling tenements, scrap shacks and gene-lab runoff. Beasts and mutants hunt here. Mid-threat warrants.";
                    z.requiredLevel = 12; z.recommendedLevel = 15;
                    z.color = new Color(1f, 0.6f, 0.2f);
                    z.hospitalBill = 12000; z.hotelPrice = 900; z.housePrice = 350000;
                    break;
                case ZoneId.Rich:
                    z.displayName = "Rich";
                    z.tagline = "Glass, gold and private armies.";
                    z.description = "The east side: corporate towers, villas, the casino. The most dangerous people in the city live here. High-threat warrants.";
                    z.requiredLevel = 22; z.recommendedLevel = 25;
                    z.color = new Color(1f, 0.82f, 0.3f);
                    z.hospitalBill = 30000; z.hotelPrice = 12000; z.housePrice = 4500000;
                    break;
            }
        }
    }
}
