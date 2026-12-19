using UnityEngine;

namespace CyberpunkCity;

public static class CityGraphics
{
	public static int MaxLights = 96;

	public static float LightDistance = 160f;

	public static int Reflections = 1;

	public static float RainDensity = 0.75f;

	public static float WindowDetailDistance = 220f;

	public static float CrowdDensity = 1f;

	public static float BaseFogDensity;

	private static readonly int FacadeLodId = Shader.PropertyToID("_CityFacadeLod");

	public static int Version { get; private set; } = 1;

	public static void NotifyChanged()
	{
		Version++;
		Shader.SetGlobalFloat(FacadeLodId, (WindowDetailDistance <= 0f) ? 0f : Mathf.Max(0.01f, WindowDetailDistance));
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Version++;
	}
}
