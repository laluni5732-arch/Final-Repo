using System.Collections.Generic;
using UnityEngine;

namespace GameHUD;

public static class ItemOptics
{
	private static readonly Dictionary<SightType, OpticModel> Cache = new Dictionary<SightType, OpticModel>();

	private const int Polymer = 0;

	private const int Metal = 1;

	private const int Steel = 2;

	private const int Rubber = 3;

	private const int Glow = 6;

	private const int Lens = 7;

	private const int Clear = 14;

	private const int Reticle = 15;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Cache.Clear();
	}

	public static OpticModel Get(SightType sight)
	{
		if (Cache.TryGetValue(sight, out var value) && value != null && value.mesh != null)
		{
			return value;
		}
		value = new OpticModel();
		ItemMeshBuilder itemMeshBuilder = new ItemMeshBuilder();
		switch (sight)
		{
		case SightType.Holographic:
			Holo(value, itemMeshBuilder);
			break;
		case SightType.Scope:
			Scope(value, itemMeshBuilder);
			break;
		default:
			RedDot(value, itemMeshBuilder);
			break;
		}
		value.mesh = itemMeshBuilder.ToMesh("Optic_" + sight, out value.slots);
		Cache[sight] = value;
		return value;
	}

	private static Vector2 P(float along, float r)
	{
		return new Vector2(along, r);
	}

	private static void RedDot(OpticModel o, ItemMeshBuilder b)
	{
		b.Box(1, new Vector3(0f, 0.004f, 0f), new Vector3(0.026f, 0.008f, 0.044f), 0.0015f);
		b.Box(1, new Vector3(0.0135f, 0.003f, 0.002f), new Vector3(0.004f, 0.008f, 0.026f), 0.001f);
		b.Box(0, new Vector3(0f, 0.0135f, -0.004f), new Vector3(0.029f, 0.012f, 0.034f), 0.003f);
		b.Box(0, new Vector3(0f, 0.0414f, 0.012f), new Vector3(0.030000001f, 0.0032f, 0.012f), 0.001f);
		for (int i = -1; i <= 1; i += 2)
		{
			b.Box(0, new Vector3((float)i * 0.0134000005f, 0.029599998f, 0.012f), new Vector3(0.0032f, 0.0268f, 0.012f), 0.001f);
		}
		b.Box(14, new Vector3(0f, 0.03f, 0.016f), new Vector3(0.0236f, 0.0196f, 0.0008f));
		b.Cyl(15, new Vector3(0f, 0.03f, 0.015000001f), new Vector3(0f, 0.03f, 0.0154f), 0.00078f, 12);
		b.Torus(15, new Vector3(0f, 0.03f, 0.0152f), Vector3.forward, 0.0016f, 0.00018f, 20, 3);
		b.Cyl(1, new Vector3(0.0145f, 0.016f, -0.012f), new Vector3(0.0185f, 0.016f, -0.012f), 0.0042f, 14, capA: false, capB: true, 0.0008f);
		b.Cyl(1, new Vector3(0f, 0.0195f, -0.014f), new Vector3(0f, 0.0225f, -0.014f), 0.004f, 14, capA: false, capB: true, 0.0008f);
		for (int j = -1; j <= 1; j += 2)
		{
			b.Box(6, new Vector3((float)j * 0.0146f, 0.012f, -0.004f), new Vector3(0.0006f, 0.0018f, 0.022f));
		}
		o.eyePoint = new Vector3(0f, 0.03f, 0.0152f);
		o.relief = 0.2f;
	}

	private static void Holo(OpticModel o, ItemMeshBuilder b)
	{
		b.Box(1, new Vector3(0f, 0.004f, 0.006f), new Vector3(0.03f, 0.008f, 0.07f), 0.002f);
		b.Box(1, new Vector3(0.0158f, 0.0035f, 0.006f), new Vector3(0.004f, 0.007f, 0.03f), 0.001f);
		b.Box(0, new Vector3(0f, 0.0145f, 0.022f), new Vector3(0.033f, 0.014f, 0.046f), 0.003f);
		float num = 0.051f;
		float z = 0.0074999994f;
		b.Box(0, new Vector3(0f, 0.048800003f, z), new Vector3(0.035f, 0.0035f, num), 0.0012f);
		for (int i = -1; i <= 1; i += 2)
		{
			b.Box(0, new Vector3((float)i * 0.0158f, 0.033000004f, z), new Vector3(0.0034f, 0.033f, num), 0.0012f);
		}
		b.Box(0, new Vector3(0f, 0.0205f, -0.010000001f), new Vector3(0.028f, 0.003f, 0.014f), 0.001f);
		b.Box(14, new Vector3(0f, 0.034f, 0.031f), new Vector3(0.0285f, 0.027f, 0.0008f));
		b.Box(14, new Vector3(0f, 0.034f, -0.016f), new Vector3(0.0285f, 0.027f, 0.0008f));
		float z2 = 0.027999999f;
		b.Torus(15, new Vector3(0f, 0.034f, z2), Vector3.forward, 0.0046f, 0.00042f, 36, 4);
		b.Box(15, new Vector3(0f, 0.034f, z2), new Vector3(0.0009f, 0.0009f, 0.0004f));
		for (int j = 0; j < 4; j++)
		{
			Vector3 vector = Quaternion.Euler(0f, 0f, (float)j * 90f) * Vector3.up;
			b.Box(15, new Vector3(0f, 0.034f, z2) + vector * 0.0046f, new Vector3(0.0007f, 0.0007f, 0.0004f) + new Vector3(Mathf.Abs(vector.x), Mathf.Abs(vector.y), 0f) * 0.0012f);
		}
		for (int k = -1; k <= 1; k += 2)
		{
			b.Box(6, new Vector3((float)k * 0.007f, 0.0145f, -0.0012f), new Vector3(0.006f, 0.004f, 0.0016f), 0.0006f);
		}
		b.Cyl(0, new Vector3(0.0165f, 0.0145f, 0.03f), new Vector3(0.0215f, 0.0145f, 0.03f), 0.0048f, 14, capA: false, capB: true, 0.001f);
		for (int l = -1; l <= 1; l += 2)
		{
			b.Box(6, new Vector3((float)l * 0.0176f, 0.042000003f, z), new Vector3(0.0006f, 0.0016f, num * 0.7f));
		}
		o.eyePoint = new Vector3(0f, 0.034f, z2);
		o.relief = 0.2f;
	}

	private static void Scope(OpticModel o, ItemMeshBuilder b)
	{
		for (int i = -1; i <= 1; i += 2)
		{
			float num = (float)i * 0.045f;
			b.Box(1, new Vector3(0f, 0.005f, num), new Vector3(0.026f, 0.01f, 0.02f), 0.0015f);
			b.Box(1, new Vector3(0f, 0.018f, num), new Vector3(0.014f, 0.02f, 0.014f), 0.0015f);
			b.Cyl(1, new Vector3(0f, 0.042f, num - 0.008f), new Vector3(0f, 0.042f, num + 0.008f), 0.0157f, 24, capA: true, capB: true, 0.0012f);
			b.Box(2, new Vector3(0.0165f, 0.038f, num), new Vector3(0.004f, 0.006f, 0.01f), 0.0008f);
		}
		b.Cyl(1, new Vector3(0f, 0.042f, -0.078f), new Vector3(0f, 0.042f, 0.09f), 0.0127f, 24, capA: false, capB: false);
		b.Box(1, new Vector3(0f, 0.042f, 0f), new Vector3(0.03f, 0.03f, 0.036f), 0.005f);
		b.Cyl(1, new Vector3(0f, 0.056f, 0f), new Vector3(0f, 0.068f, 0f), 0.0105f, 20, capA: false, capB: false);
		b.Cyl(0, new Vector3(0f, 0.068f, 0f), new Vector3(0f, 0.076000005f, 0f), 0.0118f, 20, capA: false, capB: true, 0.0012f);
		b.Torus(6, new Vector3(0f, 0.0682f, 0f), Vector3.up, 0.0119f, 0.0006f, 24, 4);
		b.Cyl(1, new Vector3(0.014f, 0.042f, 0f), new Vector3(0.026f, 0.042f, 0f), 0.0105f, 20, capA: false, capB: false);
		b.Cyl(0, new Vector3(0.026f, 0.042f, 0f), new Vector3(0.033f, 0.042f, 0f), 0.0115f, 20, capA: false, capB: true, 0.0012f);
		b.Cyl(0, new Vector3(-0.014f, 0.042f, 0.004f), new Vector3(-0.024f, 0.042f, 0.004f), 0.0075f, 16, capA: false, capB: true, 0.001f);
		b.Lathe(1, new Vector3(0f, 0.042f, 0.09f), new Vector3(0f, 0.042f, 0.2f), new Vector2[4]
		{
			P(0f, 0.0127f),
			P(0.026f, 0.0212f),
			P(0.066f, 0.0212f),
			P(0.07f, 0.0198f)
		}, 28, capStart: false, capEnd: false);
		b.Cyl(7, new Vector3(0f, 0.042f, 0.155f), new Vector3(0f, 0.042f, 0.157f), 0.0198f, 28);
		b.Torus(6, new Vector3(0f, 0.042f, 0.1598f), Vector3.forward, 0.0205f, 0.0007f, 28, 4);
		b.Lathe(0, new Vector3(0f, 0.042f, -0.078f), new Vector3(0f, 0.042f, -0.2f), new Vector2[3]
		{
			P(0f, 0.0127f),
			P(0.016f, 0.0182f),
			P(0.052f, 0.0182f)
		}, 28, capStart: false, capEnd: false);
		b.Cyl(3, new Vector3(0f, 0.042f, -0.13f), new Vector3(0f, 0.042f, -0.142f), 0.0188f, 28, capA: false, capB: false);
		b.Cyl(7, new Vector3(0f, 0.042f, -0.137f), new Vector3(0f, 0.042f, -0.135f), 0.016f, 28);
		b.Torus(6, new Vector3(0f, 0.042f, -0.09f), Vector3.forward, 0.0168f, 0.0007f, 28, 4);
		o.eyePoint = new Vector3(0f, 0.042f, -0.142f);
		o.relief = 0.09f;
	}
}
