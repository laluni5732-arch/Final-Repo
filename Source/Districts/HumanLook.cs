using UnityEngine;

namespace Districts;

public sealed class HumanLook
{
	public HumanBuild build;

	public Outfit outfit;

	public float scale = 1f;

	public int hairStyle;

	public Color skin = new Color(0.8f, 0.6f, 0.47f);

	public Color hair = new Color(0.12f, 0.08f, 0.05f);

	public Color top = new Color(0.3f, 0.35f, 0.45f);

	public Color bottom = new Color(0.15f, 0.17f, 0.22f);

	public Color shoes = new Color(0.08f, 0.08f, 0.09f);

	public Color accent = new Color(0.9f, 0.75f, 0.2f);

	public Color glow = Color.black;
}
