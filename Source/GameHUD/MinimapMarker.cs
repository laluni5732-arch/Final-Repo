using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameHUD;

[DisallowMultipleComponent]
public class MinimapMarker : MonoBehaviour
{
	public MinimapIcon icon;

	public Color color = new Color(1f, 0.74f, 0.22f);

	[Tooltip("Optional letter or symbol drawn on the icon, e.g. \"$\" for a shop.")]
	public string glyph = "";

	[Tooltip("What this is (for your own reference / future map screens).")]
	public string label = "";

	[Range(8f, 48f)]
	[Tooltip("Icon size on the minimap, in pixels at 1080p.")]
	public float size = 20f;

	[Tooltip("Keep showing on the rim of the minimap when it is out of range (objectives, tracked targets).")]
	public bool clampToEdge;

	[Tooltip("Turn the icon with this object's heading (vehicles, NPCs).")]
	public bool rotateWithObject;

	[Min(0f)]
	[Tooltip("Hide when farther than this from the player, in metres (0 = no limit).")]
	public float maxDistance;

	[Tooltip("Higher draws on top.")]
	public int priority;

	[Tooltip("Which group of the city map's legend it belongs to.")]
	public MapCategory category;

	[Tooltip("Hide it on the small minimap (the full city map still shows it).")]
	public bool mapOnly;

	[NonSerialized]
	public int colorRoleIndex = -1;

	private static readonly List<MinimapMarker> _all = new List<MinimapMarker>();

	public static IReadOnlyList<MinimapMarker> All => _all;

	public MinimapMarker WithRole(HudColor role)
	{
		colorRoleIndex = (int)role;
		color = GameColors.Get(role);
		return this;
	}

	public void RefreshRoleColor()
	{
		if (colorRoleIndex >= 0)
		{
			color = GameColors.Get((HudColor)colorRoleIndex);
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_all.Clear();
	}

	private void OnEnable()
	{
		if (!_all.Contains(this))
		{
			_all.Add(this);
		}
	}

	private void OnDisable()
	{
		_all.Remove(this);
	}

	public static MinimapMarker Add(GameObject go, MinimapIcon icon, Color color, string glyph = "", string label = "", bool clampToEdge = false, float size = 20f, int priority = 0)
	{
		MinimapMarker minimapMarker = go.GetComponent<MinimapMarker>();
		if (minimapMarker == null)
		{
			minimapMarker = go.AddComponent<MinimapMarker>();
		}
		minimapMarker.icon = icon;
		minimapMarker.color = color;
		minimapMarker.glyph = glyph ?? "";
		minimapMarker.label = label ?? "";
		minimapMarker.clampToEdge = clampToEdge;
		minimapMarker.size = size;
		minimapMarker.priority = priority;
		return minimapMarker;
	}
}
