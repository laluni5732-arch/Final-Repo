using CyberpunkCity;
using UnityEngine;

namespace Vehicles;

public sealed class RimStyle
{
	public string id;

	public string name;

	public Color color;

	public float metallic = 0.9f;

	public float smoothness = 0.75f;

	public long price;

	public Material Material
	{
		get
		{
			if (!string.IsNullOrEmpty(id) && !(id == "stock"))
			{
				return CityRuntimeMaterials.CustomPaint("rim-" + id, color, metallic, smoothness);
			}
			return CityRuntimeMaterials.Rim;
		}
	}

	public Color Swatch => new Color(Mathf.Pow(color.r, 0.6f), Mathf.Pow(color.g, 0.6f), Mathf.Pow(color.b, 0.6f), 1f);
}
