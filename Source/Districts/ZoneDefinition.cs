using UnityEngine;

namespace Districts;

[CreateAssetMenu(menuName = "Districts/Zone", fileName = "New Zone", order = 0)]
public class ZoneDefinition : ScriptableObject
{
	public ZoneId id = ZoneId.Subs;

	[Tooltip("Shown on the map, the zone banner and the HSC board.")]
	public string displayName = "Subs";

	[Tooltip("One line under the name when you enter.")]
	public string tagline = "";

	[TextArea(2, 5)]
	public string description = "";

	[Header("Levels")]
	[Tooltip("Hunters below this level can't get in: a barrier blocks every way in, and its bounties are hidden on the HSC board.")]
	[Min(0f)]
	public int requiredLevel = 1;

	[Tooltip("The level HSC recommends for the bounties here (a warning only).")]
	[Min(0f)]
	public int recommendedLevel = 3;

	[Header("Rules")]
	[Tooltip("No bounties spawn here (the starting area).")]
	public bool neutral;

	[Header("Look")]
	public Color color = new Color(0.4f, 0.9f, 0.6f);

	[Header("Prices in this area")]
	[Tooltip("Hospital bill after the EMTs bring you in.")]
	[Min(0f)]
	public long hospitalBill = 6000L;

	[Tooltip("Hotel room, per stay.")]
	[Min(0f)]
	public long hotelPrice = 2500L;

	[Tooltip("Price of a house here (each house adds a little on top).")]
	[Min(0f)]
	public long housePrice = 450000L;

	public string UpperName
	{
		get
		{
			if (!string.IsNullOrEmpty(displayName))
			{
				return displayName.ToUpperInvariant();
			}
			return id.ToString().ToUpperInvariant();
		}
	}

	private void OnValidate()
	{
		requiredLevel = Mathf.Max(0, requiredLevel);
		recommendedLevel = Mathf.Max(requiredLevel, recommendedLevel);
	}

	public static ZoneDefinition CreateDefault(ZoneId id)
	{
		ZoneDefinition zoneDefinition = ScriptableObject.CreateInstance<ZoneDefinition>();
		zoneDefinition.hideFlags = HideFlags.DontSave;
		zoneDefinition.name = id.ToString();
		zoneDefinition.id = id;
		Defaults(zoneDefinition);
		return zoneDefinition;
	}

	public static void Defaults(ZoneDefinition z)
	{
		switch (z.id)
		{
		case ZoneId.Downtown:
			z.displayName = "Downtown";
			z.tagline = "Neutral zone // no warrants are served here";
			z.description = "The towers around your apartment. HSC keeps the core neutral: no bounties spawn downtown.";
			z.requiredLevel = 0;
			z.recommendedLevel = 0;
			z.neutral = true;
			z.color = new Color(0.35f, 0.85f, 1f);
			z.hospitalBill = 6000L;
			z.hotelPrice = 2500L;
			z.housePrice = 0L;
			break;
		case ZoneId.Subs:
			z.displayName = "Subs";
			z.tagline = "Quiet streets. Something is landing in the back yards.";
			z.description = "The suburbs south of downtown: lawns, picket fences and cul-de-sacs, and a string of abductions nobody can explain. Low-threat warrants.";
			z.requiredLevel = 1;
			z.recommendedLevel = 3;
			z.color = new Color(0.45f, 0.95f, 0.55f);
			z.hospitalBill = 4000L;
			z.hotelPrice = 1500L;
			z.housePrice = 450000L;
			break;
		case ZoneId.Slums:
			z.displayName = "Slums";
			z.tagline = "Rust, fire barrels and things that used to be people.";
			z.description = "The west side: crumbling tenements, scrap shacks and gene-lab runoff. Beasts and mutants hunt here. Mid-threat warrants.";
			z.requiredLevel = 12;
			z.recommendedLevel = 15;
			z.color = new Color(1f, 0.6f, 0.2f);
			z.hospitalBill = 12000L;
			z.hotelPrice = 900L;
			z.housePrice = 350000L;
			break;
		case ZoneId.Rich:
			z.displayName = "Rich";
			z.tagline = "Glass, gold and private armies.";
			z.description = "The east side: corporate towers, villas, the casino. The most dangerous people in the city live here. High-threat warrants.";
			z.requiredLevel = 22;
			z.recommendedLevel = 25;
			z.color = new Color(1f, 0.82f, 0.3f);
			z.hospitalBill = 30000L;
			z.hotelPrice = 12000L;
			z.housePrice = 4500000L;
			break;
		}
	}
}
