using CyberpunkCity;
using UnityEngine;

namespace Vehicles;

public sealed class CarPaint
{
	public string id;

	public string name;

	public Color color;

	public float metallic = 0.45f;

	public float smoothness = 0.88f;

	public Material Material => CityRuntimeMaterials.CustomPaint(id, color, metallic, smoothness);

	public Color Swatch => new Color(Mathf.Pow(color.r, 0.6f), Mathf.Pow(color.g, 0.6f), Mathf.Pow(color.b, 0.6f), 1f);
}
