using System;
using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;

namespace GameHUD;

public static class ItemModels
{
	private static readonly Dictionary<ItemIconShape, ItemModel> Cache = new Dictionary<ItemIconShape, ItemModel>();

	private static readonly Dictionary<GameObject, Bounds> CustomBounds = new Dictionary<GameObject, Bounds>();

	private static Material[] _base;

	private static readonly Dictionary<Color, Material[]> Tinted = new Dictionary<Color, Material[]>();

	private static Material _clearLens;

	private static readonly Dictionary<Color, Material> Reticles = new Dictionary<Color, Material>();

	private const int Polymer = 0;

	private const int Metal = 1;

	private const int Steel = 2;

	private const int Rubber = 3;

	private const int Bore = 4;

	private const int Panel = 5;

	private const int Glow = 6;

	private const int Lens = 7;

	private const int White = 8;

	private const int Brass = 9;

	private const int Shell = 10;

	private const int Screen = 11;

	private const int Cloth = 12;

	private const int Strap = 13;

	private static Material ClearLens
	{
		get
		{
			if (_clearLens != null)
			{
				return _clearLens;
			}
			Material material = ItemPickup.MakeMat(new Color(0.22f, 0.3f, 0.32f, 0.045f), Color.black, 0.35f, 0f);
			CityMaterialLibrary.Transparent(material, additive: false, twoSided: true);
			material.SetFloat("_Blend", 1f);
			material.SetFloat("_SrcBlend", 1f);
			material.SetFloat("_DstBlend", 10f);
			material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
			material.SetFloat("_EnvironmentReflections", 0f);
			material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
			material.SetFloat("_SpecularHighlights", 0f);
			material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
			material.name = "Optic Lens";
			_clearLens = material;
			return material;
		}
	}

	private static bool BuildGun(ItemIconShape shape, ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
	{
		switch (shape)
		{
		case ItemIconShape.HandCannon:
			HandCannon(m, b, s, g);
			return true;
		case ItemIconShape.MachinePistol:
			MachinePistol(m, b, s, g, ir);
			return true;
		case ItemIconShape.AssaultRifle:
			AssaultRifle(m, b, s, g, ir);
			return true;
		case ItemIconShape.BattleRifle:
			BattleRifle(m, b, s, g, ir);
			return true;
		case ItemIconShape.AutoShotgun:
			AutoShotgun(m, b, s, g, ir);
			return true;
		case ItemIconShape.LMG:
			Lmg(m, b, s, g, ir);
			return true;
		case ItemIconShape.Railgun:
			Railgun(m, b, s, g, ir);
			return true;
		case ItemIconShape.PlasmaRifle:
			PlasmaRifle(m, b, s, g, ir);
			return true;
		case ItemIconShape.Knife:
			Knife(m, b);
			return true;
		default:
			return false;
		}
	}

	private static HandGrip PistolSupport(float dz = 0f, float dy = 0f)
	{
		return HandGrip.Rod(new Vector3(-0.022f, -0.05f + dy, -0.017f + dz), new Vector3(0f, 0.85f, 0.53f), new Vector3(-1f, -0.25f, 0.35f), 0.86f, -1f, 0.55f);
	}

	private static void RailTeeth(ItemMeshBuilder b, float top, float z0, float z1, float width = 0.022f)
	{
		b.Box(1, new Vector3(0f, top - 0.0055f, (z0 + z1) * 0.5f), new Vector3(width, 0.005f, z1 - z0), 0.001f);
		int num = Mathf.FloorToInt((z1 - z0) / 0.02f);
		for (int i = 0; i < num; i++)
		{
			b.Box(1, new Vector3(0f, top - 0.002f, z0 + 0.01f + (float)i * 0.02f), new Vector3(width, 0.004f, 0.007f), 0.0008f);
		}
	}

	private static void HandCannon(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g)
	{
		m.style = HoldStyle.Pistol;
		s.Extrude(1, new Vector2[7]
		{
			P(-0.05f, 0.037f),
			P(0.19f, 0.037f),
			P(0.194f, 0.05f),
			P(0.19f, 0.074f),
			P(0.182f, 0.08f),
			P(-0.044f, 0.08f),
			P(-0.05f, 0.072f)
		}, -0.0165f, 0.0165f, 0.003f);
		for (int i = -1; i <= 1; i += 2)
		{
			for (int j = 0; j < 7; j++)
			{
				s.Box(0, new Vector3((float)i * 0.0168f, 0.058f, -0.043f + (float)j * 0.0055f), new Vector3(0.0008f, 0.026f, 0.0022f));
			}
			s.Box(4, new Vector3((float)i * 0.0167f, 0.065f, 0.11f), new Vector3(0.0008f, 0.008f, 0.07f));
			s.Box(6, new Vector3((float)i * 0.0168f, 0.0475f, 0.09f), new Vector3(0.0008f, 0.0025f, 0.14f));
		}
		s.Box(1, new Vector3(0f, 0.083f, 0.08f), new Vector3(0.012f, 0.006f, 0.2f), 0.001f);
		for (int k = 0; k < 8; k++)
		{
			s.Box(4, new Vector3(0f, 0.0861f, 0.005f + (float)k * 0.022f), new Vector3(0.0124f, 0.0012f, 0.008f));
		}
		s.Box(0, new Vector3(0f, 0.084f, -0.038f), new Vector3(0.024f, 0.008f, 0.009f), 0.001f);
		for (int l = -1; l <= 1; l += 2)
		{
			s.Box(0, new Vector3((float)l * 0.0075f, 0.091f, -0.038f), new Vector3(0.008f, 0.008f, 0.009f), 0.001f);
		}
		s.Box(0, new Vector3(0f, 0.089499995f, 0.176f), new Vector3(0.004f, 0.011f, 0.007f), 0.0008f);
		s.Box(6, new Vector3(0f, 0.0928f, 0.1724f), new Vector3(0.0026f, 0.0026f, 0.0012f));
		m.slideTravel = new Vector3(0f, 0f, -0.04f);
		b.Extrude(1, new Vector2[5]
		{
			P(0.194f, 0.04f),
			P(0.24f, 0.04f),
			P(0.244f, 0.05f),
			P(0.24f, 0.074f),
			P(0.194f, 0.074f)
		}, -0.0155f, 0.0155f, 0.003f);
		for (int n = 0; n < 2; n++)
		{
			b.Box(4, new Vector3(0f, 0.0742f, 0.206f + (float)n * 0.018f), new Vector3(0.012f, 0.0012f, 0.01f));
			for (int num = -1; num <= 1; num += 2)
			{
				b.Box(4, new Vector3((float)num * 0.0156f, 0.062f, 0.206f + (float)n * 0.018f), new Vector3(0.001f, 0.012f, 0.008f));
			}
		}
		b.Tube(2, 4, new Vector3(0f, 0.057f, 0.236f), new Vector3(0f, 0.057f, 0.2445f), 0.0085f, 0.0062f, 16);
		b.Extrude(0, new Vector2[5]
		{
			P(-0.046f, 0.012f),
			P(0.185f, 0.012f),
			P(0.19f, 0.02f),
			P(0.185f, 0.0375f),
			P(-0.046f, 0.0375f)
		}, -0.0145f, 0.0145f, 0.002f);
		for (int num2 = 0; num2 < 4; num2++)
		{
			b.Box(1, new Vector3(0f, 0.0105f, 0.13f + (float)num2 * 0.014f), new Vector3(0.02f, 0.003f, 0.006f), 0.0005f);
		}
		Grip(b, 0f, 0f);
		TriggerGuard(b, 0f, 0f);
		b.Box(0, new Vector3(0f, 0.03f, -0.054f), new Vector3(0.026f, 0.01f, 0.016f), 0.003f);
		b.Box(2, new Vector3(0f, 0.068f, -0.056f), new Vector3(0.008f, 0.016f, 0.01f), 0.0015f, Quaternion.Euler(-20f, 0f, 0f));
		b.Box(1, new Vector3(-0.0153f, 0.03f, 0.012f), new Vector3(0.0016f, 0.004f, 0.026f), 0.0005f);
		for (int num3 = -1; num3 <= 1; num3 += 2)
		{
			b.Box(6, new Vector3((float)num3 * 0.0146f, 0.024f, 0.12f), new Vector3(0.0008f, 0.0022f, 0.08f));
		}
		g.Extrude(1, new Vector2[4]
		{
			P(-0.0745f, -0.1015f),
			P(-0.027f, -0.1045f),
			P(-0.0258f, -0.115f),
			P(-0.076f, -0.112f)
		}, -0.015f, 0.015f, 0.0015f);
		g.Extrude(1, new Vector2[4]
		{
			P(-0.069f, -0.102f),
			P(-0.031f, -0.104f),
			P(-0.008f, -0.002f),
			P(-0.044f, 0.004f)
		}, -0.011f, 0.011f, 0.001f);
		m.magEject = new Vector3(0f, -0.974f, -0.227f);
		m.magGrip = HandGrip.Palm(new Vector3(0f, -0.125f, -0.05f), new Vector3(0f, 0.15f, 1f), new Vector3(0f, -1f, 0.1f), 0.35f, 0.4f);
		m.muzzle = new Vector3(0f, 0.057f, 0.246f);
		m.stock = new Vector3(0f, -0.01f, -0.06f);
		m.hasIrons = true;
		m.ironSight = new Vector3(0f, 0.095f, -0.038f);
		m.ironRelief = 0.28f;
		m.hasRail = true;
		m.opticOnSlide = true;
		m.opticMount = new Vector3(0f, 0.085999995f, 0.03f);
		m.right = RightOnGrip(0f, 0f);
		m.left = PistolSupport();
	}

	private static void MachinePistol(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
	{
		m.style = HoldStyle.Pistol;
		b.Extrude(1, new Vector2[6]
		{
			P(-0.05f, 0.036f),
			P(0.135f, 0.036f),
			P(0.14f, 0.046f),
			P(0.135f, 0.072f),
			P(-0.045f, 0.073f),
			P(-0.05f, 0.066f)
		}, -0.0155f, 0.0155f, 0.0025f);
		RailTeeth(b, 0.0805f, -0.04f, 0.125f, 0.018f);
		for (int i = -1; i <= 1; i += 2)
		{
			for (int j = 0; j < 3; j++)
			{
				b.Box(4, new Vector3((float)i * 0.0156f, 0.055f, 0.075f + (float)j * 0.02f), new Vector3(0.0012f, 0.012f, 0.012f));
				b.Box(6, new Vector3((float)i * 0.0158f, 0.055f, 0.075f + (float)j * 0.02f), new Vector3(0.0006f, 0.008f, 0.003f));
			}
			b.Box(6, new Vector3((float)i * 0.0157f, 0.043f, 0f), new Vector3(0.0008f, 0.0025f, 0.08f));
		}
		b.Box(4, new Vector3(0.0157f, 0.055f, 0.01f), new Vector3(0.001f, 0.013f, 0.04f));
		b.Cyl(2, new Vector3(0f, 0.052f, 0.135f), new Vector3(0f, 0.052f, 0.17f), 0.0075f, 16, capA: false, capB: false);
		b.Tube(1, 4, new Vector3(0f, 0.052f, 0.165f), new Vector3(0f, 0.052f, 0.193f), 0.0105f, 0.0058f, 16);
		for (int k = 0; k < 3; k++)
		{
			for (int l = -1; l <= 1; l += 2)
			{
				b.Box(4, new Vector3((float)l * 0.0102f, 0.052f, 0.172f + (float)k * 0.007f), new Vector3(0.0016f, 0.007f, 0.0035f));
			}
		}
		b.Extrude(0, new Vector2[5]
		{
			P(-0.048f, 0.012f),
			P(0.13f, 0.012f),
			P(0.134f, 0.02f),
			P(0.13f, 0.0365f),
			P(-0.048f, 0.0365f)
		}, -0.0135f, 0.0135f, 0.002f);
		Grip(b, 0f, 0f);
		TriggerGuard(b, 0f, 0f);
		b.Box(1, new Vector3(0f, 0.052f, -0.054f), new Vector3(0.022f, 0.026f, 0.008f), 0.002f);
		b.Box(1, new Vector3(-0.0143f, 0.026f, -0.02f), new Vector3(0.002f, 0.006f, 0.012f), 0.0006f);
		s.Box(0, new Vector3(0f, 0.076f, -0.044f), new Vector3(0.026f, 0.007f, 0.01f), 0.0015f);
		s.Box(2, new Vector3(0.0145f, 0.055f, 0.01f), new Vector3(0.003f, 0.01f, 0.036f), 0.0008f);
		m.slideTravel = new Vector3(0f, 0f, -0.028f);
		g.Extrude(1, new Vector2[4]
		{
			P(-0.069f, -0.1f),
			P(-0.031f, -0.102f),
			P(-0.008f, -0.002f),
			P(-0.044f, 0.004f)
		}, -0.0105f, 0.0105f, 0.001f);
		g.Extrude(1, new Vector2[4]
		{
			P(-0.0705f, -0.098f),
			P(-0.0305f, -0.1f),
			P(-0.044f, -0.172f),
			P(-0.083f, -0.169f)
		}, -0.0115f, 0.0115f, 0.0015f);
		g.Extrude(0, new Vector2[4]
		{
			P(-0.0845f, -0.167f),
			P(-0.0425f, -0.17f),
			P(-0.0435f, -0.181f),
			P(-0.0855f, -0.178f)
		}, -0.0128f, 0.0128f, 0.0015f);
		for (int n = -1; n <= 1; n += 2)
		{
			g.Box(6, new Vector3((float)n * 0.0117f, -0.135f, -0.058f), new Vector3(0.0008f, 0.045f, 0.005f), 0f, Quaternion.Euler(-12f, 0f, 0f));
		}
		m.magEject = new Vector3(0f, -0.974f, -0.227f);
		m.magGrip = HandGrip.Palm(new Vector3(0f, -0.19f, -0.064f), new Vector3(0f, 0.2f, 1f), new Vector3(0f, -1f, 0.1f), 0.35f, 0.4f);
		float num = 0.0965f;
		IronSights(ir, 0.0805f, num, -0.032f, 0.112f);
		m.hasIrons = true;
		m.ironSight = new Vector3(0f, num, -0.032f);
		m.ironRelief = 0.27f;
		m.hasRail = true;
		m.opticMount = new Vector3(0f, 0.0805f, 0.03f);
		m.muzzle = new Vector3(0f, 0.052f, 0.194f);
		m.stock = new Vector3(0f, -0.01f, -0.06f);
		m.right = RightOnGrip(0f, 0f);
		m.left = PistolSupport();
	}

	private static void AssaultRifle(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
	{
		m.style = HoldStyle.Rifle;
		b.Extrude(1, new Vector2[5]
		{
			P(-0.14f, 0.024f),
			P(0.14f, 0.024f),
			P(0.14f, 0.082f),
			P(-0.13f, 0.082f),
			P(-0.14f, 0.074f)
		}, -0.021f, 0.021f, 0.003f);
		b.Box(4, new Vector3(0.0212f, 0.052f, 0.02f), new Vector3(0.0012f, 0.018f, 0.06f));
		b.Box(1, new Vector3(0.022f, 0.052f, -0.035f), new Vector3(0.003f, 0.012f, 0.03f), 0.001f);
		for (int i = -1; i <= 1; i += 2)
		{
			b.Box(6, new Vector3((float)i * 0.0212f, 0.072f, 0f), new Vector3(0.0008f, 0.0025f, 0.24f));
		}
		b.Extrude(5, new Vector2[6]
		{
			P(0.13f, 0f),
			P(0.38f, 0f),
			P(0.405f, 0.02f),
			P(0.405f, 0.07f),
			P(0.385f, 0.083f),
			P(0.13f, 0.083f)
		}, -0.025f, 0.025f, 0.007f);
		for (int j = 0; j < 4; j++)
		{
			for (int k = -1; k <= 1; k += 2)
			{
				b.Box(4, new Vector3((float)k * 0.0252f, 0.042f, 0.17f + (float)j * 0.055f), new Vector3(0.0012f, 0.026f, 0.036f));
				b.Box(6, new Vector3((float)k * 0.0254f, 0.042f, 0.17f + (float)j * 0.055f + 0.0185f), new Vector3(0.0006f, 0.02f, 0.0015f));
			}
		}
		b.Extrude(0, new Vector2[9]
		{
			P(-0.125f, -0.004f),
			P(-0.035f, -0.012f),
			P(0.03f, -0.012f),
			P(0.03f, -0.05f),
			P(0.095f, -0.05f),
			P(0.1f, -0.012f),
			P(0.11f, 0f),
			P(0.11f, 0.025f),
			P(-0.13f, 0.025f)
		}, -0.0195f, 0.0195f, 0.003f);
		b.Box(1, new Vector3(-0.02f, 0.012f, -0.055f), new Vector3(0.002f, 0.008f, 0.016f), 0.0008f);
		Grip(b, -0.045f, -0.022f);
		TriggerGuard(b, -0.045f, -0.023f);
		RailTeeth(b, 0.0925f, -0.14f, 0.395f);
		b.Cyl(2, new Vector3(0f, 0.046f, 0.405f), new Vector3(0f, 0.046f, 0.47f), 0.0095f, 18, capA: false, capB: false);
		b.Box(1, new Vector3(0f, 0.046f, 0.48f), new Vector3(0.03f, 0.026f, 0.04f), 0.004f);
		for (int l = 0; l < 3; l++)
		{
			for (int n = -1; n <= 1; n += 2)
			{
				b.Box(4, new Vector3((float)n * 0.0152f, 0.046f, 0.468f + (float)l * 0.012f), new Vector3(0.0012f, 0.016f, 0.006f));
			}
		}
		b.Tube(1, 4, new Vector3(0f, 0.046f, 0.497f), new Vector3(0f, 0.046f, 0.501f), 0.011f, 0.006f, 16);
		b.Cyl(1, new Vector3(0f, 0.05f, -0.13f), new Vector3(0f, 0.05f, -0.25f), 0.0145f, 16, capA: false, capB: true, 0.002f);
		b.Extrude(0, new Vector2[6]
		{
			P(-0.2f, 0.078f),
			P(-0.2f, 0.03f),
			P(-0.32f, -0.04f),
			P(-0.358f, -0.05f),
			P(-0.36f, 0.082f),
			P(-0.22f, 0.084f)
		}, -0.019f, 0.019f, 0.004f);
		b.Box(5, new Vector3(0f, 0.091f, -0.29f), new Vector3(0.032f, 0.016f, 0.11f), 0.004f);
		b.Box(3, new Vector3(0f, 0.016f, -0.366f), new Vector3(0.038f, 0.134f, 0.014f), 0.004f);
		for (int num = -1; num <= 1; num += 2)
		{
			b.Box(6, new Vector3((float)num * 0.0192f, 0.045f, -0.29f), new Vector3(0.0008f, 0.003f, 0.1f));
		}
		s.Box(2, new Vector3(0.019f, 0.052f, 0.02f), new Vector3(0.0035f, 0.014f, 0.054f), 0.001f);
		s.Box(0, new Vector3(0f, 0.079f, -0.142f), new Vector3(0.034f, 0.007f, 0.012f), 0.0015f);
		m.slideTravel = new Vector3(0f, 0f, -0.03f);
		g.Extrude(1, new Vector2[4]
		{
			P(0.035f, -0.008f),
			P(0.09f, -0.008f),
			P(0.112f, -0.19f),
			P(0.062f, -0.197f)
		}, -0.012f, 0.012f, 0.0018f);
		g.Extrude(0, new Vector2[4]
		{
			P(0.058f, -0.194f),
			P(0.117f, -0.187f),
			P(0.119f, -0.199f),
			P(0.057f, -0.207f)
		}, -0.0135f, 0.0135f, 0.002f);
		for (int num2 = -1; num2 <= 1; num2 += 2)
		{
			g.Box(6, new Vector3((float)num2 * 0.0122f, -0.1f, 0.078f), new Vector3(0.0008f, 0.06f, 0.006f));
		}
		m.magEject = new Vector3(0f, -1f, 0.1f).normalized;
		m.magGrip = HandGrip.Rod(new Vector3(-0.004f, -0.14f, 0.085f), new Vector3(0f, 1f, 0.11f), new Vector3(-1f, 0f, -0.2f), 0.85f, -1f, 0.7f);
		float num3 = 0.1135f;
		float num4 = -0.11f;
		float frontZ = 0.375f;
		IronSights(ir, 0.0925f, num3, num4, frontZ);
		m.hasIrons = true;
		m.ironSight = new Vector3(0f, num3, num4);
		m.ironRelief = 0.12f;
		m.hasRail = true;
		m.opticMount = new Vector3(0f, 0.0925f, 0f);
		m.muzzle = new Vector3(0f, 0.046f, 0.503f);
		m.stock = new Vector3(0f, 0.016f, -0.373f);
		m.right = RightOnGrip(-0.045f, -0.022f);
		m.left = HandGrip.Rod(new Vector3(0f, 0.012f, 0.3f), Vector3.forward, new Vector3(-0.4f, -1f, 0f), 0.86f, -1f, 0.72f);
	}

	private static void BattleRifle(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
	{
		m.style = HoldStyle.Rifle;
		b.Extrude(1, new Vector2[5]
		{
			P(-0.15f, 0.026f),
			P(0.16f, 0.026f),
			P(0.16f, 0.084f),
			P(-0.14f, 0.084f),
			P(-0.15f, 0.076f)
		}, -0.022f, 0.022f, 0.003f);
		b.Box(4, new Vector3(0.0222f, 0.054f, 0.03f), new Vector3(0.0012f, 0.02f, 0.07f));
		for (int i = -1; i <= 1; i += 2)
		{
			b.Box(6, new Vector3((float)i * 0.0222f, 0.074f, 0f), new Vector3(0.0008f, 0.0025f, 0.26f));
		}
		b.Extrude(0, new Vector2[9]
		{
			P(-0.13f, -0.004f),
			P(-0.035f, -0.014f),
			P(0.02f, -0.014f),
			P(0.02f, -0.05f),
			P(0.1f, -0.05f),
			P(0.104f, -0.014f),
			P(0.115f, 0f),
			P(0.115f, 0.027f),
			P(-0.136f, 0.027f)
		}, -0.0205f, 0.0205f, 0.003f);
		Grip(b, -0.05f, -0.024f);
		TriggerGuard(b, -0.05f, -0.025f);
		b.Extrude(5, new Vector2[6]
		{
			P(0.16f, 0.006f),
			P(0.46f, 0.006f),
			P(0.47f, 0.018f),
			P(0.47f, 0.074f),
			P(0.46f, 0.084f),
			P(0.16f, 0.084f)
		}, -0.024f, 0.024f, 0.006f);
		for (int j = 0; j < 5; j++)
		{
			for (int k = -1; k <= 1; k += 2)
			{
				b.Box(4, new Vector3((float)k * 0.0242f, 0.045f, 0.2f + (float)j * 0.052f), new Vector3(0.0012f, 0.012f, 0.04f));
				b.Box(6, new Vector3((float)k * 0.0244f, 0.045f, 0.2f + (float)j * 0.052f), new Vector3(0.0006f, 0.003f, 0.034f));
			}
		}
		RailTeeth(b, 0.094f, -0.14f, 0.46f);
		b.Cyl(2, new Vector3(0f, 0.048f, 0.46f), new Vector3(0f, 0.048f, 0.56f), 0.011f, 18, capA: false, capB: false);
		b.Box(1, new Vector3(0f, 0.054f, 0.49f), new Vector3(0.024f, 0.034f, 0.024f), 0.002f);
		b.Cyl(1, new Vector3(0f, 0.048f, 0.56f), new Vector3(0f, 0.048f, 0.63f), 0.019f, 8, capA: true, capB: true, 0.003f);
		for (int l = 0; l < 3; l++)
		{
			for (int n = -1; n <= 1; n += 2)
			{
				b.Box(4, new Vector3((float)n * 0.0172f, 0.048f, 0.574f + (float)l * 0.019f), new Vector3(0.003f, 0.02f, 0.008f));
			}
		}
		b.Cyl(4, new Vector3(0f, 0.048f, 0.629f), new Vector3(0f, 0.048f, 0.6305f), 0.0068f, 12);
		b.Box(1, new Vector3(0f, -0.002f, 0.44500002f), new Vector3(0.036f, 0.012f, 0.022f), 0.002f);
		for (int num = -1; num <= 1; num += 2)
		{
			b.Cyl(1, new Vector3((float)num * 0.013f, -0.004f, 0.44f), new Vector3((float)num * 0.013f, -0.004f, 0.26f), 0.0042f, 8);
			b.Box(3, new Vector3((float)num * 0.013f, -0.004f, 0.255f), new Vector3(0.012f, 0.012f, 0.014f), 0.003f);
		}
		b.Extrude(0, new Vector2[4]
		{
			P(-0.136f, 0.08f),
			P(-0.36f, 0.083f),
			P(-0.36f, 0.062f),
			P(-0.136f, 0.058f)
		}, -0.017f, 0.017f, 0.004f);
		b.Extrude(0, new Vector2[5]
		{
			P(-0.136f, 0.024f),
			P(-0.15f, 0f),
			P(-0.345f, -0.042f),
			P(-0.36f, -0.022f),
			P(-0.16f, 0.026f)
		}, -0.017f, 0.017f, 0.004f);
		b.Box(0, new Vector3(0f, 0.018f, -0.36f), new Vector3(0.036f, 0.138f, 0.024f), 0.004f);
		b.Box(3, new Vector3(0f, 0.018f, -0.376f), new Vector3(0.04f, 0.142f, 0.01f), 0.003f);
		b.Box(5, new Vector3(0f, 0.092f, -0.27f), new Vector3(0.03f, 0.016f, 0.1f), 0.004f);
		b.Box(6, new Vector3(0f, 0.0845f, -0.2f), new Vector3(0.012f, 0.0008f, 0.1f));
		s.Box(2, new Vector3(0.0198f, 0.054f, 0.03f), new Vector3(0.0035f, 0.016f, 0.062f), 0.001f);
		s.Box(0, new Vector3(-0.026f, 0.062f, 0.09f), new Vector3(0.012f, 0.009f, 0.009f), 0.002f);
		m.slideTravel = new Vector3(0f, 0f, -0.036f);
		g.Extrude(1, new Vector2[4]
		{
			P(0.03f, -0.01f),
			P(0.094f, -0.01f),
			P(0.1f, -0.15f),
			P(0.036f, -0.154f)
		}, -0.013f, 0.013f, 0.002f);
		g.Extrude(0, new Vector2[4]
		{
			P(0.033f, -0.152f),
			P(0.104f, -0.148f),
			P(0.105f, -0.161f),
			P(0.032f, -0.165f)
		}, -0.0145f, 0.0145f, 0.002f);
		for (int num2 = -1; num2 <= 1; num2 += 2)
		{
			g.Box(6, new Vector3((float)num2 * 0.0132f, -0.08f, 0.066f), new Vector3(0.0008f, 0.08f, 0.006f));
		}
		m.magEject = new Vector3(0f, -1f, 0.05f).normalized;
		m.magGrip = HandGrip.Rod(new Vector3(-0.004f, -0.12f, 0.066f), new Vector3(0f, 1f, 0.05f), new Vector3(-1f, 0f, -0.2f), 0.85f, -1f, 0.7f);
		float num3 = 0.114999995f;
		float num4 = -0.12f;
		float frontZ = 0.448f;
		IronSights(ir, 0.094f, num3, num4, frontZ);
		m.hasIrons = true;
		m.ironSight = new Vector3(0f, num3, num4);
		m.ironRelief = 0.12f;
		m.hasRail = true;
		m.opticMount = new Vector3(0f, 0.094f, -0.01f);
		m.muzzle = new Vector3(0f, 0.048f, 0.63199997f);
		m.stock = new Vector3(0f, 0.018f, -0.382f);
		m.right = RightOnGrip(-0.05f, -0.024f);
		m.left = HandGrip.Rod(new Vector3(0f, 0.016f, 0.31f), Vector3.forward, new Vector3(-0.4f, -1f, 0f), 0.86f, -1f, 0.72f);
	}

	private static void AutoShotgun(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
	{
		m.style = HoldStyle.Rifle;
		b.Extrude(1, new Vector2[7]
		{
			P(-0.15f, 0f),
			P(0.17f, 0f),
			P(0.18f, 0.012f),
			P(0.18f, 0.085f),
			P(0.17f, 0.09f),
			P(-0.14f, 0.09f),
			P(-0.15f, 0.08f)
		}, -0.026f, 0.026f, 0.004f);
		for (int i = -1; i <= 1; i += 2)
		{
			b.Box(5, new Vector3((float)i * 0.0262f, 0.05f, 0f), new Vector3(0.002f, 0.05f, 0.22f), 0.001f);
			b.Box(6, new Vector3((float)i * 0.0272f, 0.05f, 0f), new Vector3(0.0006f, 0.003f, 0.2f));
		}
		b.Box(4, new Vector3(0.0275f, 0.068f, 0.06f), new Vector3(0.001f, 0.016f, 0.06f));
		Grip(b, -0.06f, -0.01f);
		TriggerGuard(b, -0.06f, -0.011f);
		RailTeeth(b, 0.098f, -0.13f, 0.17f);
		b.Extrude(5, new Vector2[6]
		{
			P(0.18f, 0.02f),
			P(0.33f, 0.02f),
			P(0.34f, 0.03f),
			P(0.34f, 0.075f),
			P(0.33f, 0.085f),
			P(0.18f, 0.085f)
		}, -0.024f, 0.024f, 0.006f);
		b.Extrude(0, new Vector2[6]
		{
			P(0.25f, 0.022f),
			P(0.29f, 0.022f),
			P(0.287f, -0.07f),
			P(0.28f, -0.08f),
			P(0.262f, -0.08f),
			P(0.255f, -0.07f)
		}, -0.014f, 0.014f, 0.004f);
		for (int j = 0; j < 3; j++)
		{
			b.Box(3, new Vector3(0f, -0.005f - (float)j * 0.022f, 0.271f), new Vector3(0.03f, 0.006f, 0.036f), 0.002f);
		}
		b.Cyl(2, new Vector3(0f, 0.055f, 0.34f), new Vector3(0f, 0.055f, 0.46f), 0.0145f, 18, capA: false, capB: false);
		b.Box(0, new Vector3(0f, 0.073f, 0.4f), new Vector3(0.026f, 0.006f, 0.11f), 0.002f);
		for (int k = 0; k < 4; k++)
		{
			b.Box(6, new Vector3(0f, 0.0762f, 0.36f + (float)k * 0.026f), new Vector3(0.014f, 0.0008f, 0.01f));
		}
		b.Tube(1, 4, new Vector3(0f, 0.055f, 0.455f), new Vector3(0f, 0.055f, 0.495f), 0.02f, 0.0125f, 18, 0.03f);
		for (int l = 0; l < 4; l++)
		{
			float f = (45f + (float)l * 90f) * (MathF.PI / 180f);
			b.Box(1, new Vector3(Mathf.Cos(f) * 0.016f, 0.055f + Mathf.Sin(f) * 0.016f, 0.499f), new Vector3(0.007f, 0.007f, 0.01f), 0.001f);
		}
		b.Extrude(0, new Vector2[7]
		{
			P(-0.15f, 0.088f),
			P(-0.37f, 0.084f),
			P(-0.385f, 0.07f),
			P(-0.385f, -0.05f),
			P(-0.36f, -0.055f),
			P(-0.24f, -0.02f),
			P(-0.15f, 0f)
		}, -0.02f, 0.02f, 0.004f);
		b.Box(3, new Vector3(0f, 0.016f, -0.391f), new Vector3(0.042f, 0.146f, 0.012f), 0.004f);
		for (int n = -1; n <= 1; n += 2)
		{
			b.Box(6, new Vector3((float)n * 0.0202f, 0.05f, -0.29f), new Vector3(0.0008f, 0.003f, 0.12f));
		}
		s.Box(0, new Vector3(-0.031f, 0.068f, 0.1f), new Vector3(0.012f, 0.01f, 0.012f), 0.002f);
		s.Box(2, new Vector3(0.0262f, 0.068f, 0.06f), new Vector3(0.003f, 0.014f, 0.05f), 0.001f);
		m.slideTravel = new Vector3(0f, 0f, -0.04f);
		g.Box(1, new Vector3(0f, -0.012f, 0.085f), new Vector3(0.032f, 0.03f, 0.05f), 0.002f);
		g.Cyl(1, new Vector3(-0.032f, -0.075f, 0.085f), new Vector3(0.032f, -0.075f, 0.085f), 0.058f, 28, capA: true, capB: true, 0.006f);
		for (int num = -1; num <= 1; num += 2)
		{
			g.Torus(6, new Vector3((float)num * 0.0322f, -0.075f, 0.085f), Vector3.right, 0.04f, 0.0016f, 28, 4);
			g.Cyl(0, new Vector3((float)num * 0.031f, -0.075f, 0.085f), new Vector3((float)num * 0.036f, -0.075f, 0.085f), 0.014f, 16, capA: true, capB: true, 0.001f);
		}
		m.magEject = new Vector3(0f, -1f, 0.05f).normalized;
		m.magGrip = HandGrip.Palm(new Vector3(0f, -0.138f, 0.085f), Vector3.forward, Vector3.down, 0.45f, 0.4f);
		float num2 = 0.118f;
		IronSights(ir, 0.098f, num2, -0.1f, 0.16f);
		m.hasIrons = true;
		m.ironSight = new Vector3(0f, num2, -0.1f);
		m.ironRelief = 0.13f;
		m.hasRail = true;
		m.opticMount = new Vector3(0f, 0.098f, 0.02f);
		m.muzzle = new Vector3(0f, 0.055f, 0.5f);
		m.loadPort = new Vector3(0f, -0.004f, 0.085f);
		m.stock = new Vector3(0f, 0.016f, -0.397f);
		m.right = RightOnGrip(-0.06f, -0.01f);
		m.left = HandGrip.Rod(new Vector3(0f, -0.032f, 0.271f), Vector3.up, new Vector3(-1f, 0f, 0.15f), 0.9f);
	}

	private static void Lmg(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
	{
		m.style = HoldStyle.Rifle;
		b.Extrude(1, new Vector2[5]
		{
			P(-0.16f, 0f),
			P(0.16f, 0f),
			P(0.16f, 0.09f),
			P(-0.15f, 0.09f),
			P(-0.16f, 0.08f)
		}, -0.028f, 0.028f, 0.004f);
		b.Extrude(5, new Vector2[5]
		{
			P(-0.1f, 0.088f),
			P(0.12f, 0.088f),
			P(0.12f, 0.106f),
			P(-0.08f, 0.106f),
			P(-0.1f, 0.1f)
		}, -0.026f, 0.026f, 0.004f);
		RailTeeth(b, 0.112f, -0.08f, 0.115f);
		for (int i = -1; i <= 1; i += 2)
		{
			b.Box(6, new Vector3((float)i * 0.0282f, 0.07f, 0f), new Vector3(0.0008f, 0.003f, 0.28f));
		}
		b.Box(4, new Vector3(0.0283f, 0.045f, 0.05f), new Vector3(0.001f, 0.02f, 0.07f));
		b.Cyl(1, new Vector3(0f, 0.05f, 0.16f), new Vector3(0f, 0.05f, 0.5f), 0.025f, 20, capA: false, capB: true, 0.003f);
		for (int j = 0; j < 8; j++)
		{
			float z = 0.19f + (float)j * 0.04f;
			for (int k = -1; k <= 1; k += 2)
			{
				b.Box(4, new Vector3((float)k * 0.0252f, 0.05f, z), new Vector3(0.002f, 0.01f, 0.022f));
				b.Box(6, new Vector3((float)k * 0.0254f, 0.05f, z), new Vector3(0.0006f, 0.004f, 0.018f));
			}
			b.Box(4, new Vector3(0f, 0.0752f, z), new Vector3(0.01f, 0.002f, 0.022f));
		}
		b.Box(0, new Vector3(0f, 0.122f, 0.2f), new Vector3(0.018f, 0.012f, 0.11f), 0.004f);
		b.Box(0, new Vector3(0f, 0.098f, 0.16f), new Vector3(0.014f, 0.05f, 0.014f), 0.003f);
		b.Box(0, new Vector3(0f, 0.098f, 0.245f), new Vector3(0.014f, 0.05f, 0.014f), 0.003f);
		b.Cyl(2, new Vector3(0f, 0.05f, 0.5f), new Vector3(0f, 0.05f, 0.56f), 0.011f, 16, capA: false, capB: false);
		b.Tube(1, 4, new Vector3(0f, 0.05f, 0.555f), new Vector3(0f, 0.05f, 0.6f), 0.0145f, 0.007f, 16, 0.03f);
		for (int l = 0; l < 3; l++)
		{
			for (int n = -1; n <= 1; n += 2)
			{
				b.Box(4, new Vector3((float)n * 0.0142f, 0.05f, 0.565f + (float)l * 0.012f), new Vector3(0.002f, 0.009f, 0.005f));
			}
		}
		b.Box(1, new Vector3(0f, 0.020000001f, 0.5f), new Vector3(0.04f, 0.012f, 0.022f), 0.002f);
		for (int num = -1; num <= 1; num += 2)
		{
			b.Cyl(1, new Vector3((float)num * 0.02f, 0.018f, 0.495f), new Vector3((float)num * 0.02f, 0.018f, 0.345f), 0.0045f, 8);
			b.Box(3, new Vector3((float)num * 0.02f, 0.018f, 0.34f), new Vector3(0.013f, 0.013f, 0.015f), 0.003f);
		}
		b.Extrude(0, new Vector2[6]
		{
			P(0.28f, 0.030000001f),
			P(0.32f, 0.030000001f),
			P(0.317f, -0.06f),
			P(0.31f, -0.07f),
			P(0.292f, -0.07f),
			P(0.285f, -0.06f)
		}, -0.014f, 0.014f, 0.004f);
		for (int num2 = 0; num2 < 3; num2++)
		{
			b.Box(3, new Vector3(0f, 0.004f - (float)num2 * 0.022f, 0.301f), new Vector3(0.03f, 0.006f, 0.036f), 0.002f);
		}
		Grip(b, -0.07f, -0.01f);
		TriggerGuard(b, -0.07f, -0.011f);
		b.Extrude(0, new Vector2[7]
		{
			P(-0.16f, 0.088f),
			P(-0.38f, 0.085f),
			P(-0.395f, 0.07f),
			P(-0.395f, -0.055f),
			P(-0.37f, -0.06f),
			P(-0.26f, -0.03f),
			P(-0.16f, 0f)
		}, -0.022f, 0.022f, 0.005f);
		b.Box(3, new Vector3(0f, 0.013f, -0.401f), new Vector3(0.046f, 0.152f, 0.012f), 0.004f);
		for (int num3 = -1; num3 <= 1; num3 += 2)
		{
			b.Box(6, new Vector3((float)num3 * 0.0222f, 0.05f, -0.3f), new Vector3(0.0008f, 0.003f, 0.12f));
		}
		s.Box(0, new Vector3(0.033f, 0.05f, 0.07f), new Vector3(0.012f, 0.01f, 0.012f), 0.002f);
		s.Box(2, new Vector3(0.0285f, 0.05f, 0.04f), new Vector3(0.003f, 0.012f, 0.05f), 0.001f);
		m.slideTravel = new Vector3(0f, 0f, -0.03f);
		g.Box(1, new Vector3(0f, -0.006f, 0.075f), new Vector3(0.04f, 0.014f, 0.06f), 0.002f);
		g.Box(5, new Vector3(0f, -0.07f, 0.075f), new Vector3(0.07f, 0.12f, 0.11f), 0.006f);
		for (int num4 = -1; num4 <= 1; num4 += 2)
		{
			g.Box(6, new Vector3((float)num4 * 0.0352f, -0.07f, 0.075f), new Vector3(0.0008f, 0.08f, 0.006f));
		}
		g.Box(0, new Vector3(0f, -0.132f, 0.075f), new Vector3(0.05f, 0.006f, 0.03f), 0.002f);
		m.magEject = Vector3.down;
		m.magGrip = HandGrip.Palm(new Vector3(0f, -0.138f, 0.075f), Vector3.forward, Vector3.down, 0.45f, 0.4f);
		float num5 = 0.133f;
		IronSights(ir, 0.112f, num5, -0.07f, 0.105f);
		m.hasIrons = true;
		m.ironSight = new Vector3(0f, num5, -0.07f);
		m.ironRelief = 0.15f;
		m.hasRail = true;
		m.opticMount = new Vector3(0f, 0.112f, 0f);
		m.muzzle = new Vector3(0f, 0.05f, 0.602f);
		m.stock = new Vector3(0f, 0.013f, -0.407f);
		m.right = RightOnGrip(-0.07f, -0.01f);
		m.left = HandGrip.Rod(new Vector3(0f, -0.022f, 0.301f), Vector3.up, new Vector3(-1f, 0f, 0.15f), 0.9f);
	}

	private static void Railgun(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
	{
		m.style = HoldStyle.Rifle;
		b.Extrude(1, new Vector2[7]
		{
			P(-0.33f, 0f),
			P(0.12f, 0f),
			P(0.14f, 0.02f),
			P(0.14f, 0.095f),
			P(0.12f, 0.106f),
			P(-0.3f, 0.106f),
			P(-0.33f, 0.09f)
		}, -0.03f, 0.03f, 0.006f);
		for (int i = -1; i <= 1; i += 2)
		{
			b.Box(5, new Vector3((float)i * 0.0302f, 0.05f, -0.12f), new Vector3(0.002f, 0.062f, 0.3f), 0.001f);
			b.Box(4, new Vector3((float)i * 0.0314f, 0.05f, -0.2f), new Vector3(0.001f, 0.034f, 0.104f));
			for (int j = 0; j < 4; j++)
			{
				b.Box(6, new Vector3((float)i * 0.0318f, 0.05f, -0.24f + (float)j * 0.026f), new Vector3(0.0008f, 0.028f, 0.016f));
			}
			b.Box(6, new Vector3((float)i * 0.0312f, 0.09f, 0f), new Vector3(0.0008f, 0.003f, 0.2f));
		}
		Grip(b, 0.04f, 0f);
		TriggerGuard(b, 0.04f, -0.001f);
		b.Box(3, new Vector3(0f, 0.05f, -0.336f), new Vector3(0.056f, 0.112f, 0.012f), 0.004f);
		b.Box(5, new Vector3(0f, 0.113f, -0.22f), new Vector3(0.034f, 0.014f, 0.14f), 0.005f);
		RailTeeth(b, 0.112f, -0.14f, 0.1f);
		b.Box(1, new Vector3(0f, 0.055f, 0.155f), new Vector3(0.05f, 0.062f, 0.03f), 0.004f);
		b.Box(1, new Vector3(0f, 0.055f, 0.61f), new Vector3(0.05f, 0.058f, 0.03f), 0.004f);
		b.Box(4, new Vector3(0f, 0.055f, 0.6255f), new Vector3(0.014f, 0.014f, 0.002f));
		for (int k = -1; k <= 1; k += 2)
		{
			b.Box(1, new Vector3(0f, 0.055f + (float)k * 0.018f, 0.385f), new Vector3(0.02f, 0.012f, 0.44f), 0.002f);
			b.Box(6, new Vector3(0f, 0.055f + (float)k * 0.0116f, 0.385f), new Vector3(0.009f, 0.0012f, 0.43f));
		}
		for (int l = 0; l < 5; l++)
		{
			float num = 0.22f + (float)l * 0.08f;
			b.Torus(9, new Vector3(0f, 0.055f, num), Vector3.forward, 0.027f, 0.0048f, 24);
			b.Torus(9, new Vector3(0f, 0.055f, num + 0.012f), Vector3.forward, 0.027f, 0.0048f, 24);
			b.Torus(6, new Vector3(0f, 0.055f, num + 0.024f), Vector3.forward, 0.027f, 0.0016f, 24, 4);
		}
		b.Extrude(0, new Vector2[5]
		{
			P(0.14f, -0.005f),
			P(0.32f, 0.012f),
			P(0.325f, 0.024f),
			P(0.32f, 0.03f),
			P(0.14f, 0.03f)
		}, -0.022f, 0.022f, 0.005f);
		s.Box(2, new Vector3(0.031f, 0.076f, -0.02f), new Vector3(0.004f, 0.012f, 0.04f), 0.001f);
		s.Box(6, new Vector3(0.0332f, 0.076f, -0.02f), new Vector3(0.0006f, 0.004f, 0.03f));
		m.slideTravel = new Vector3(0f, 0f, -0.02f);
		g.Box(5, new Vector3(0f, -0.028f, -0.1f), new Vector3(0.042f, 0.07f, 0.064f), 0.004f);
		for (int n = -1; n <= 1; n += 2)
		{
			g.Box(6, new Vector3((float)n * 0.0212f, -0.032f, -0.1f), new Vector3(0.0008f, 0.046f, 0.04f));
		}
		g.Box(1, new Vector3(0f, -0.065f, -0.1f), new Vector3(0.046f, 0.006f, 0.068f), 0.002f);
		m.magEject = Vector3.down;
		m.magGrip = HandGrip.Palm(new Vector3(0f, -0.072f, -0.1f), Vector3.forward, Vector3.down, 0.45f, 0.4f);
		float num2 = 0.133f;
		IronSights(ir, 0.112f, num2, -0.13f, 0.09f);
		m.hasIrons = true;
		m.ironSight = new Vector3(0f, num2, -0.13f);
		m.ironRelief = 0.12f;
		m.hasRail = true;
		m.opticMount = new Vector3(0f, 0.112f, -0.06f);
		m.muzzle = new Vector3(0f, 0.055f, 0.628f);
		m.stock = new Vector3(0f, 0.05f, -0.342f);
		m.right = RightOnGrip(0.04f, 0f);
		m.left = HandGrip.Rod(new Vector3(0f, 0.012f, 0.26f), Vector3.forward, new Vector3(-0.4f, -1f, 0f), 0.86f, -1f, 0.72f);
	}

	private static void PlasmaRifle(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir)
	{
		m.style = HoldStyle.Rifle;
		b.Extrude(5, new Vector2[13]
		{
			P(-0.36f, 0.02f),
			P(-0.345f, -0.042f),
			P(-0.32f, -0.046f),
			P(-0.22f, -0.018f),
			P(-0.12f, 0f),
			P(0.2f, 0f),
			P(0.3f, 0.02f),
			P(0.345f, 0.045f),
			P(0.3f, 0.085f),
			P(0.12f, 0.095f),
			P(-0.15f, 0.095f),
			P(-0.3f, 0.086f),
			P(-0.36f, 0.07f)
		}, -0.024f, 0.024f, 0.008f);
		for (int i = -1; i <= 1; i += 2)
		{
			b.Box(4, new Vector3((float)i * 0.0242f, 0.05f, 0.06f), new Vector3(0.0012f, 0.032f, 0.15f));
			b.Cyl(6, new Vector3((float)i * 0.0236f, 0.05f, -0f), new Vector3((float)i * 0.0236f, 0.05f, 0.125f), 0.0105f, 14, capA: true, capB: true, 0.002f);
			b.Box(6, new Vector3((float)i * 0.0243f, 0.08f, -0.06f), new Vector3(0.0008f, 0.0025f, 0.3f));
			b.Box(1, new Vector3((float)i * 0.0245f, 0.03f, -0.25f), new Vector3(0.002f, 0.03f, 0.08f), 0.001f);
		}
		RailTeeth(b, 0.101f, -0.12f, 0.15f);
		b.Cyl(1, new Vector3(0f, 0.05f, 0.3f), new Vector3(0f, 0.05f, 0.45f), 0.012f, 16, capA: false, capB: false);
		for (int j = 0; j < 6; j++)
		{
			b.Cyl(1, new Vector3(0f, 0.05f, 0.352f + (float)j * 0.018f), new Vector3(0f, 0.05f, 0.358f + (float)j * 0.018f), 0.022f, 18, capA: true, capB: true, 0.001f);
		}
		b.Tube(2, 6, new Vector3(0f, 0.05f, 0.45f), new Vector3(0f, 0.05f, 0.47f), 0.016f, 0.009f, 18, 0.01f);
		Grip(b, -0.05f, -0.01f);
		TriggerGuard(b, -0.05f, -0.011f);
		b.Box(3, new Vector3(0f, 0.014f, -0.366f), new Vector3(0.044f, 0.11f, 0.012f), 0.004f);
		s.Box(0, new Vector3(0f, 0.098f, -0.135f), new Vector3(0.03f, 0.006f, 0.012f), 0.0015f);
		m.slideTravel = new Vector3(0f, 0f, -0.025f);
		g.Extrude(1, new Vector2[4]
		{
			P(0.04f, 0.002f),
			P(0.09f, 0.002f),
			P(0.095f, -0.08f),
			P(0.045f, -0.085f)
		}, -0.013f, 0.013f, 0.002f);
		g.Extrude(0, new Vector2[4]
		{
			P(0.043f, -0.083f),
			P(0.099f, -0.078f),
			P(0.1f, -0.09f),
			P(0.042f, -0.095f)
		}, -0.0145f, 0.0145f, 0.002f);
		for (int k = -1; k <= 1; k += 2)
		{
			g.Box(6, new Vector3((float)k * 0.0132f, -0.04f, 0.067f), new Vector3(0.0008f, 0.05f, 0.02f));
		}
		m.magEject = new Vector3(0f, -1f, 0.06f).normalized;
		m.magGrip = HandGrip.Rod(new Vector3(-0.004f, -0.07f, 0.068f), new Vector3(0f, 1f, 0.06f), new Vector3(-1f, 0f, -0.2f), 0.85f, -1f, 0.7f);
		float num = 0.122f;
		IronSights(ir, 0.101f, num, -0.11f, 0.14f);
		m.hasIrons = true;
		m.ironSight = new Vector3(0f, num, -0.11f);
		m.ironRelief = 0.12f;
		m.hasRail = true;
		m.opticMount = new Vector3(0f, 0.101f, 0f);
		m.muzzle = new Vector3(0f, 0.05f, 0.472f);
		m.stock = new Vector3(0f, 0.014f, -0.372f);
		m.right = RightOnGrip(-0.05f, -0.01f);
		m.left = HandGrip.Rod(new Vector3(0f, 0.02f, 0.24f), Vector3.forward, new Vector3(-0.4f, -1f, 0f), 0.86f, -1f, 0.72f);
	}

	private static void Knife(ItemModel m, ItemMeshBuilder b)
	{
		m.style = HoldStyle.Blade;
		b.Push(Vector3.zero, Quaternion.identity, new Vector3(1f, 1.25f, 1f));
		b.Cyl(3, new Vector3(0f, 0f, -0.1f), new Vector3(0f, 0f, 0f), 0.0125f, 14, capA: false, capB: false);
		for (int i = 0; i < 5; i++)
		{
			b.Cyl(0, new Vector3(0f, 0f, -0.088f + (float)i * 0.019f), new Vector3(0f, 0f, -0.083f + (float)i * 0.019f), 0.0132f, 14, capA: false, capB: false);
		}
		b.Cyl(1, new Vector3(0f, 0f, -0.114f), new Vector3(0f, 0f, -0.1f), 0.0138f, 14, capA: true, capB: false, 0.003f);
		b.Pop();
		b.Box(1, new Vector3(0f, 0f, 0.004f), new Vector3(0.012f, 0.046f, 0.008f), 0.002f);
		b.Box(6, new Vector3(0f, 0f, -0.1155f), new Vector3(0.006f, 0.006f, 0.001f));
		b.Extrude(2, new Vector2[7]
		{
			P(0.008f, 0.012f),
			P(0.105f, 0.012f),
			P(0.13f, 0.006f),
			P(0.172f, -0.002f),
			P(0.155f, -0.009f),
			P(0.11f, -0.016f),
			P(0.008f, -0.016f)
		}, -0.0019f, 0.0019f, 0.0012f);
		b.Box(6, new Vector3(0f, -0.0158f, 0.06f), new Vector3(0.0009f, 0.0012f, 0.1f));
		b.Box(4, new Vector3(0f, 0.004f, 0.05f), new Vector3(0.0042f, 0.0016f, 0.07f));
		m.muzzle = new Vector3(0f, -0.002f, 0.172f);
		m.stock = new Vector3(0f, 0f, -0.115f);
		m.right = HandGrip.Rod(new Vector3(0f, 0f, -0.05f), Vector3.forward, new Vector3(1f, 0.35f, 0f), 0.95f, -1f, 0.85f);
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Cache.Clear();
		Tinted.Clear();
		Reticles.Clear();
		CustomBounds.Clear();
		_base = null;
		_clearLens = null;
	}

	public static ItemModel Get(ItemIconShape shape)
	{
		if (Cache.TryGetValue(shape, out var value) && value != null && value.body != null)
		{
			return value;
		}
		value = Build(shape);
		Cache[shape] = value;
		return value;
	}

	public static HoldStyle StyleOf(ItemDefinition item)
	{
		if (!(item == null))
		{
			return Get(item.iconShape).style;
		}
		return HoldStyle.Small;
	}

	public static Bounds BoundsOf(ItemDefinition item)
	{
		if (item == null)
		{
			return Get(ItemIconShape.Crate).bounds;
		}
		if (item.model == null)
		{
			return Get(item.iconShape).bounds;
		}
		if (CustomBounds.TryGetValue(item.model, out var value))
		{
			return value;
		}
		Transform transform = item.model.transform;
		bool flag = false;
		value = default(Bounds);
		MeshFilter[] componentsInChildren = item.model.GetComponentsInChildren<MeshFilter>(includeInactive: true);
		foreach (MeshFilter meshFilter in componentsInChildren)
		{
			if (meshFilter.sharedMesh == null)
			{
				continue;
			}
			Bounds bounds = meshFilter.sharedMesh.bounds;
			Matrix4x4 matrix4x = transform.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
			for (int j = 0; j < 8; j++)
			{
				Vector3 point = bounds.center + Vector3.Scale(bounds.extents, new Vector3(((j & 1) == 0) ? (-1f) : 1f, ((j & 2) == 0) ? (-1f) : 1f, ((j & 4) == 0) ? (-1f) : 1f));
				Vector3 vector = matrix4x.MultiplyPoint3x4(point);
				if (!flag)
				{
					value = new Bounds(vector, Vector3.zero);
					flag = true;
				}
				else
				{
					value.Encapsulate(vector);
				}
			}
		}
		if (!flag)
		{
			value = Get(item.iconShape).bounds;
		}
		CustomBounds[item.model] = value;
		return value;
	}

	private static void EnsureBase()
	{
		if (_base == null || !(_base[0] != null))
		{
			_base = new Material[Enum.GetValues(typeof(ItemSlot)).Length];
			_base[0] = ItemPickup.MakeMat(new Color(0.05f, 0.052f, 0.058f), Color.black, 0.34f, 0f);
			_base[1] = ItemPickup.MakeMat(new Color(0.13f, 0.135f, 0.145f), Color.black, 0.6f, 0.85f);
			_base[2] = ItemPickup.MakeMat(new Color(0.55f, 0.57f, 0.6f), Color.black, 0.8f, 1f);
			_base[3] = ItemPickup.MakeMat(new Color(0.022f, 0.022f, 0.025f), Color.black, 0.12f, 0f);
			_base[4] = ItemPickup.MakeMat(new Color(0.006f, 0.006f, 0.007f), Color.black, 0.25f, 0f);
			_base[7] = ItemPickup.MakeMat(new Color(0.02f, 0.045f, 0.055f), new Color(0.01f, 0.03f, 0.04f), 0.96f, 0.3f);
			_base[8] = ItemPickup.MakeMat(new Color(0.8f, 0.82f, 0.84f), Color.black, 0.55f, 0f);
			_base[9] = ItemPickup.MakeMat(new Color(0.66f, 0.48f, 0.2f), Color.black, 0.72f, 1f);
			_base[10] = ItemPickup.MakeMat(new Color(0.5f, 0.06f, 0.05f), Color.black, 0.45f, 0f);
			_base[12] = ItemPickup.MakeMat(new Color(0.075f, 0.08f, 0.085f), Color.black, 0.18f, 0f);
			_base[13] = ItemPickup.MakeMat(new Color(0.03f, 0.03f, 0.032f), Color.black, 0.25f, 0f);
		}
	}

	public static Material[] Materials(ItemDefinition item, int[] slots)
	{
		EnsureBase();
		Color color = ((item != null) ? item.iconTint : new Color(0.2f, 0.9f, 1f));
		if (item is WeaponDefinition weaponDefinition)
		{
			color = Color.Lerp(item.iconTint, weaponDefinition.muzzleColor, 0.3f);
		}
		if (!Tinted.TryGetValue(color, out var value) || value[0] == null)
		{
			Color.RGBToHSV(color, out float H, out float S, out float _);
			Color baseColor = Color.HSVToRGB(H, Mathf.Min(S, 0.55f), 0.3f);
			Dictionary<Color, Material[]> tinted = Tinted;
			Color key = color;
			Material[] obj = new Material[3]
			{
				ItemPickup.MakeMat(baseColor, Color.black, 0.5f, 0.35f),
				ItemPickup.MakeMat(color * 0.35f, color * 2.4f, 0.6f, 0f),
				ItemPickup.MakeMat(new Color(0.01f, 0.012f, 0.016f), color * 0.55f, 0.92f, 0f)
			};
			value = obj;
			tinted[key] = obj;
		}
		Material[] array = new Material[slots.Length];
		for (int i = 0; i < slots.Length; i++)
		{
			ItemSlot itemSlot = (ItemSlot)slots[i];
			Material[] array2 = array;
			int num = i;
			array2[num] = itemSlot switch
			{
				ItemSlot.Panel => value[0], 
				ItemSlot.Glow => value[1], 
				ItemSlot.Screen => value[2], 
				ItemSlot.LensClear => ClearLens, 
				ItemSlot.Reticle => ReticleMat(GameColors.Reticle((item is WeaponDefinition weaponDefinition2) ? weaponDefinition2.reticleColor : new Color(1f, 0.12f, 0.08f))), 
				_ => _base[slots[i]], 
			};
		}
		return array;
	}

	private static Material ReticleMat(Color c)
	{
		c.a = 1f;
		if (Reticles.TryGetValue(c, out var value) && value != null)
		{
			return value;
		}
		value = ItemPickup.MakeMat(c * 0.3f, c * 9f, 0.4f, 0f);
		value.name = "Reticle";
		Reticles[c] = value;
		return value;
	}

	private static Vector2 P(float z, float y)
	{
		return new Vector2(z, y);
	}

	private static ItemModel Build(ItemIconShape shape)
	{
		ItemModel itemModel = new ItemModel();
		ItemMeshBuilder itemMeshBuilder = new ItemMeshBuilder();
		ItemMeshBuilder itemMeshBuilder2 = new ItemMeshBuilder();
		ItemMeshBuilder itemMeshBuilder3 = new ItemMeshBuilder();
		ItemMeshBuilder itemMeshBuilder4 = new ItemMeshBuilder();
		switch (shape)
		{
		case ItemIconShape.Pistol:
			Pistol(itemModel, itemMeshBuilder, itemMeshBuilder2, itemMeshBuilder3);
			break;
		case ItemIconShape.SMG:
			Smg(itemModel, itemMeshBuilder, itemMeshBuilder3, itemMeshBuilder4);
			break;
		case ItemIconShape.Shotgun:
			Shotgun(itemModel, itemMeshBuilder, itemMeshBuilder2, itemMeshBuilder4);
			break;
		case ItemIconShape.Rifle:
			Rifle(itemModel, itemMeshBuilder, itemMeshBuilder2, itemMeshBuilder3, itemMeshBuilder4, marksman: false);
			break;
		case ItemIconShape.Marksman:
			Rifle(itemModel, itemMeshBuilder, itemMeshBuilder2, itemMeshBuilder3, itemMeshBuilder4, marksman: true);
			break;
		case ItemIconShape.Blade:
			Blade(itemModel, itemMeshBuilder);
			break;
		case ItemIconShape.Stim:
			Stim(itemModel, itemMeshBuilder);
			break;
		case ItemIconShape.Medkit:
			Medkit(itemModel, itemMeshBuilder);
			break;
		case ItemIconShape.Tablet:
			Tablet(itemModel, itemMeshBuilder);
			break;
		case ItemIconShape.Backpack:
			Bag(itemModel, itemMeshBuilder);
			break;
		case ItemIconShape.Rounds:
			AmmoBox(itemModel, itemMeshBuilder, shells: false);
			break;
		case ItemIconShape.Shells:
			AmmoBox(itemModel, itemMeshBuilder, shells: true);
			break;
		case ItemIconShape.Shard:
			Shard(itemModel, itemMeshBuilder);
			break;
		case ItemIconShape.Gear:
			Scrap(itemModel, itemMeshBuilder);
			break;
		case ItemIconShape.Tag:
			Tag(itemModel, itemMeshBuilder);
			break;
		case ItemIconShape.Chip:
			Chip(itemModel, itemMeshBuilder);
			break;
		case ItemIconShape.Tie:
			Tie(itemModel, itemMeshBuilder);
			break;
		case ItemIconShape.TeddyBear:
			TeddyBear(itemModel, itemMeshBuilder);
			break;
		default:
			if (!BuildGun(shape, itemModel, itemMeshBuilder, itemMeshBuilder2, itemMeshBuilder3, itemMeshBuilder4))
			{
				Crate(itemModel, itemMeshBuilder);
			}
			break;
		}
		itemModel.body = itemMeshBuilder.ToMesh("Item_" + shape, out itemModel.bodySlots);
		if (!itemMeshBuilder2.IsEmpty)
		{
			itemModel.slide = itemMeshBuilder2.ToMesh("Item_" + shape.ToString() + "_Slide", out itemModel.slideSlots);
		}
		if (!itemMeshBuilder3.IsEmpty)
		{
			itemModel.mag = itemMeshBuilder3.ToMesh("Item_" + shape.ToString() + "_Mag", out itemModel.magSlots);
		}
		if (!itemMeshBuilder4.IsEmpty)
		{
			itemModel.irons = itemMeshBuilder4.ToMesh("Item_" + shape.ToString() + "_Irons", out itemModel.ironSlots);
		}
		Bounds bounds = itemModel.body.bounds;
		if (itemModel.slide != null)
		{
			bounds.Encapsulate(itemModel.slide.bounds);
		}
		if (itemModel.mag != null)
		{
			bounds.Encapsulate(itemModel.mag.bounds);
		}
		if (itemModel.irons != null)
		{
			bounds.Encapsulate(itemModel.irons.bounds);
		}
		itemModel.bounds = bounds;
		return itemModel;
	}

	private static void Grip(ItemMeshBuilder b, float dz, float dy)
	{
		b.Extrude(0, new Vector2[11]
		{
			O(0.002f, 0.014f),
			O(-0.046f, 0.014f),
			O(-0.06f, 0.006f),
			O(-0.054f, -0.006f),
			O(-0.074f, -0.092f),
			O(-0.07f, -0.101f),
			O(-0.03f, -0.104f),
			O(-0.025f, -0.098f),
			O(-0.008f, -0.03f),
			O(-0.003f, -0.012f),
			O(0.002f, 0f)
		}, -0.0148f, 0.0148f, 0.004f);
		b.Extrude(3, new Vector2[5]
		{
			O(-0.012f, -0.008f),
			O(-0.046f, -0.008f),
			O(-0.066f, -0.088f),
			O(-0.035f, -0.094f),
			O(-0.017f, -0.03f)
		}, -0.0154f, 0.0154f, 0.0015f);
		Vector2 O(float z, float y)
		{
			return new Vector2(z + dz, y + dy);
		}
	}

	private static void TriggerGuard(ItemMeshBuilder b, float dz, float dy)
	{
		b.Extrude(0, new Vector2[10]
		{
			O(-0.001f, -0.008f),
			O(0.012f, -0.024f),
			O(0.052f, -0.026f),
			O(0.071f, -0.002f),
			O(0.073f, 0.0135f),
			O(0.064f, 0.0135f),
			O(0.062f, 0f),
			O(0.048f, -0.0185f),
			O(0.016f, -0.017f),
			O(0.006f, -0.004f)
		}, -0.0062f, 0.0062f, 0.0015f);
		b.Extrude(1, new Vector2[6]
		{
			O(0.024f, 0.0125f),
			O(0.031f, 0.0125f),
			O(0.0325f, 0f),
			O(0.0285f, -0.0115f),
			O(0.0245f, -0.0125f),
			O(0.0265f, -0.002f)
		}, -0.0032f, 0.0032f, 0.0008f);
		Vector2 O(float z, float y)
		{
			return new Vector2(z + dz, y + dy);
		}
	}

	private static HandGrip RightOnGrip(float dz, float dy)
	{
		return HandGrip.Rod(thumbAxis: new Vector3(0f, 0.974f, 0.227f), point: new Vector3(0f, -0.036f + dy, -0.034f + dz), back: new Vector3(1f, 0.2f, 0f), fingers: 0.92f, index: 0.4f, thumb: 0.78f);
	}

	private static void IronSights(ItemMeshBuilder ir, float railTop, float line, float rearZ, float frontZ)
	{
		ir.Box(1, new Vector3(0f, railTop + 0.0035f, rearZ), new Vector3(0.022f, 0.007f, 0.016f), 0.001f);
		float num = line + 0.0055f;
		for (int i = -1; i <= 1; i += 2)
		{
			ir.Box(1, new Vector3((float)i * 0.0088f, (railTop + num) * 0.5f, rearZ), new Vector3(0.0036f, num - railTop, 0.011f), 0.0008f);
		}
		float num2 = 0.0036f;
		float num3 = 0.0013f;
		float num4 = line - num2 - num3 * 0.6f;
		ir.Box(1, new Vector3(0f, (railTop + 0.006f + num4) * 0.5f, rearZ), new Vector3(0.006f, num4 - railTop - 0.006f, 0.006f));
		ir.Torus(1, new Vector3(0f, line, rearZ), Vector3.forward, num2, num3, 22, 6);
		ir.Torus(6, new Vector3(0f, line, rearZ - 0.0035f), Vector3.forward, num2 + num3 + 0.0004f, 0.00035f, 22, 4);
		ir.Box(1, new Vector3(0f, railTop + 0.0035f, frontZ), new Vector3(0.02f, 0.007f, 0.014f), 0.001f);
		for (int j = -1; j <= 1; j += 2)
		{
			ir.Box(1, new Vector3((float)j * 0.0078f, (railTop + num) * 0.5f, frontZ), new Vector3(0.003f, num - railTop, 0.008f), 0.0006f);
		}
		float num5 = railTop + 0.007f;
		ir.Box(1, new Vector3(0f, (num5 + line) * 0.5f, frontZ), new Vector3(0.0026f, line - num5, 0.003f));
		ir.Box(6, new Vector3(0f, line - 0.0011f, frontZ - 0.0017f), new Vector3(0.0018f, 0.0018f, 0.0008f));
	}

	private static void Pistol(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g)
	{
		m.style = HoldStyle.Pistol;
		s.Extrude(1, new Vector2[7]
		{
			P(-0.046f, 0.036f),
			P(0.156f, 0.036f),
			P(0.159f, 0.046f),
			P(0.156f, 0.061f),
			P(0.15f, 0.067f),
			P(-0.04f, 0.068f),
			P(-0.046f, 0.062f)
		}, -0.0135f, 0.0135f, 0.0025f);
		for (int i = -1; i <= 1; i += 2)
		{
			for (int j = 0; j < 6; j++)
			{
				s.Box(0, new Vector3((float)i * 0.0138f, 0.051f, -0.039f + (float)j * 0.0052f), new Vector3(0.0008f, 0.021f, 0.0021f));
			}
			for (int k = 0; k < 3; k++)
			{
				s.Box(0, new Vector3((float)i * 0.0138f, 0.051f, 0.112f + (float)k * 0.0052f), new Vector3(0.0008f, 0.021f, 0.0021f));
			}
			s.Box(6, new Vector3((float)i * 0.0139f, 0.0445f, 0.085f), new Vector3(0.0008f, 0.0028f, 0.11f));
			s.Box(6, new Vector3((float)i * 0.0055f, 0.0735f, -0.0392f), new Vector3(0.0022f, 0.0022f, 0.0012f));
		}
		s.Box(4, new Vector3(0.006f, 0.0683f, 0.045f), new Vector3(0.012f, 0.0012f, 0.038f));
		s.Box(0, new Vector3(0f, 0.06925f, -0.035f), new Vector3(0.02f, 0.0025f, 0.008f), 0.0006f);
		for (int l = -1; l <= 1; l += 2)
		{
			s.Box(0, new Vector3((float)l * 0.0066f, 0.0717f, -0.035f), new Vector3(0.0068f, 0.0076f, 0.008f), 0.001f);
		}
		s.Box(0, new Vector3(0f, 0.0712f, 0.146f), new Vector3(0.0042f, 0.0075f, 0.0065f), 0.0008f);
		s.Box(6, new Vector3(0f, 0.0728f, 0.1424f), new Vector3(0.0024f, 0.0024f, 0.0012f));
		s.Tube(2, 4, new Vector3(0f, 0.05f, 0.15f), new Vector3(0f, 0.05f, 0.1598f), 0.0068f, 0.0046f, 16, 0.01f);
		m.slideTravel = new Vector3(0f, 0f, -0.032f);
		b.Extrude(0, new Vector2[5]
		{
			P(-0.044f, 0.013f),
			P(0.15f, 0.013f),
			P(0.153f, 0.02f),
			P(0.15f, 0.0358f),
			P(-0.044f, 0.0358f)
		}, -0.0125f, 0.0125f, 0.002f);
		for (int n = 0; n < 3; n++)
		{
			b.Box(4, new Vector3(0f, 0.0126f, 0.092f + (float)n * 0.016f), new Vector3(0.02f, 0.0009f, 0.0045f));
		}
		Grip(b, 0f, 0f);
		TriggerGuard(b, 0f, 0f);
		b.Box(1, new Vector3(-0.0133f, 0.03f, 0.01f), new Vector3(0.0016f, 0.004f, 0.025f), 0.0005f);
		for (int num = -1; num <= 1; num += 2)
		{
			b.Box(6, new Vector3((float)num * 0.0127f, 0.024f, 0.11f), new Vector3(0.0008f, 0.0022f, 0.06f));
		}
		g.Extrude(1, new Vector2[4]
		{
			P(-0.0725f, -0.1015f),
			P(-0.029f, -0.1045f),
			P(-0.0278f, -0.1115f),
			P(-0.0738f, -0.1085f)
		}, -0.0142f, 0.0142f, 0.0015f);
		g.Extrude(1, new Vector2[4]
		{
			P(-0.069f, -0.102f),
			P(-0.031f, -0.104f),
			P(-0.008f, -0.002f),
			P(-0.044f, 0.004f)
		}, -0.0105f, 0.0105f, 0.001f);
		for (int num2 = -1; num2 <= 1; num2 += 2)
		{
			g.Box(6, new Vector3((float)num2 * 0.0108f, -0.05f, -0.04f), new Vector3(0.0006f, 0.004f, 0.004f));
		}
		m.magEject = new Vector3(0f, -0.974f, -0.227f);
		m.magGrip = HandGrip.Palm(new Vector3(0f, -0.121f, -0.05f), new Vector3(0f, 0.15f, 1f), new Vector3(0f, -1f, 0.1f), 0.35f, 0.4f);
		m.muzzle = new Vector3(0f, 0.05f, 0.161f);
		m.stock = new Vector3(0f, -0.01f, -0.06f);
		m.hasIrons = true;
		m.ironSight = new Vector3(0f, 0.075f, -0.035f);
		m.ironRelief = 0.27f;
		m.hasRail = true;
		m.opticOnSlide = true;
		m.opticMount = new Vector3(0f, 0.068f, 0.012f);
		m.right = RightOnGrip(0f, 0f);
		m.left = HandGrip.Rod(new Vector3(-0.022f, -0.05f, -0.017f), new Vector3(0f, 0.85f, 0.53f), new Vector3(-1f, -0.25f, 0.35f), 0.86f, -1f, 0.55f);
	}

	private static void Smg(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder g, ItemMeshBuilder ir)
	{
		m.style = HoldStyle.Rifle;
		b.Extrude(1, new Vector2[7]
		{
			P(-0.13f, 0.03f),
			P(0.17f, 0.03f),
			P(0.19f, 0.045f),
			P(0.19f, 0.072f),
			P(0.175f, 0.078f),
			P(-0.12f, 0.078f),
			P(-0.13f, 0.07f)
		}, -0.021f, 0.021f, 0.003f);
		b.Extrude(5, new Vector2[6]
		{
			P(-0.11f, -0.006f),
			P(0.13f, -0.006f),
			P(0.15f, 0.01f),
			P(0.15f, 0.0305f),
			P(-0.13f, 0.0305f),
			P(-0.13f, 0.012f)
		}, -0.0195f, 0.0195f, 0.003f);
		b.Box(1, new Vector3(0f, 0.081f, 0.025f), new Vector3(0.022f, 0.006f, 0.25f), 0.001f);
		for (int i = 0; i < 12; i++)
		{
			b.Box(1, new Vector3(0f, 0.0855f, -0.085f + (float)i * 0.02f), new Vector3(0.022f, 0.004f, 0.007f), 0.0008f);
		}
		IronSights(ir, 0.0875f, 0.1075f, -0.093f, 0.14f);
		m.hasIrons = true;
		m.ironSight = new Vector3(0f, 0.1075f, -0.093f);
		m.ironRelief = 0.125f;
		m.hasRail = true;
		m.opticMount = new Vector3(0f, 0.0875f, 0.03f);
		b.Cyl(1, new Vector3(0f, 0.052f, 0.19f), new Vector3(0f, 0.052f, 0.3f), 0.0185f, 20, capA: false, capB: true, 0.003f);
		for (int j = 0; j < 3; j++)
		{
			for (int k = -1; k <= 1; k += 2)
			{
				b.Box(4, new Vector3((float)k * 0.0182f, 0.052f, 0.215f + (float)j * 0.03f), new Vector3(0.0018f, 0.008f, 0.018f));
			}
		}
		b.Cyl(6, new Vector3(0f, 0.052f, 0.2f), new Vector3(0f, 0.052f, 0.204f), 0.0189f, 20, capA: false, capB: false);
		b.Cyl(6, new Vector3(0f, 0.052f, 0.284f), new Vector3(0f, 0.052f, 0.288f), 0.0189f, 20, capA: false, capB: false);
		b.Tube(2, 4, new Vector3(0f, 0.052f, 0.296f), new Vector3(0f, 0.052f, 0.335f), 0.0135f, 0.0058f, 16);
		b.Box(4, new Vector3(0f, 0.0648f, 0.322f), new Vector3(0.006f, 0.0012f, 0.012f));
		Grip(b, 0f, -0.018f);
		TriggerGuard(b, 0f, -0.019f);
		b.Box(0, new Vector3(0f, -0.022f, 0.106f), new Vector3(0.032f, 0.034f, 0.052f), 0.003f);
		b.Box(0, new Vector3(0f, 0.012f, 0.168f), new Vector3(0.03f, 0.04f, 0.05f), 0.003f);
		b.Extrude(0, new Vector2[6]
		{
			P(0.148f, -0.006f),
			P(0.186f, -0.006f),
			P(0.183f, -0.094f),
			P(0.176f, -0.104f),
			P(0.155f, -0.104f),
			P(0.149f, -0.094f)
		}, -0.0135f, 0.0135f, 0.0045f);
		for (int l = 0; l < 3; l++)
		{
			b.Box(3, new Vector3(0f, -0.03f - (float)l * 0.022f, 0.166f), new Vector3(0.028f, 0.006f, 0.04f), 0.002f);
		}
		b.Extrude(0, new Vector2[9]
		{
			P(-0.126f, 0.076f),
			P(-0.205f, 0.073f),
			P(-0.236f, 0.07f),
			P(-0.25f, 0.06f),
			P(-0.253f, -0.006f),
			P(-0.246f, -0.02f),
			P(-0.214f, -0.02f),
			P(-0.17f, 0.002f),
			P(-0.126f, 0.012f)
		}, -0.0135f, 0.0135f, 0.004f);
		b.Box(3, new Vector3(0f, 0.027f, -0.2565f), new Vector3(0.029f, 0.092f, 0.009f), 0.003f);
		b.Box(1, new Vector3(0f, 0.004f, -0.226f), new Vector3(0.03f, 0.006f, 0.02f), 0.001f);
		for (int n = -1; n <= 1; n += 2)
		{
			b.Box(4, new Vector3((float)n * 0.0136f, 0.034f, -0.19f), new Vector3(0.0008f, 0.03f, 0.07f));
			b.Box(6, new Vector3((float)n * 0.0137f, 0.06f, -0.18f), new Vector3(0.0008f, 0.0025f, 0.09f));
		}
		b.Box(2, new Vector3(-0.0235f, 0.066f, -0.085f), new Vector3(0.007f, 0.01f, 0.02f), 0.0015f);
		b.Box(4, new Vector3(0.0213f, 0.054f, 0.04f), new Vector3(0.001f, 0.016f, 0.05f));
		for (int num = -1; num <= 1; num += 2)
		{
			b.Box(6, new Vector3((float)num * 0.0213f, 0.039f, 0.02f), new Vector3(0.0008f, 0.0035f, 0.22f));
		}
		g.Extrude(1, new Vector2[4]
		{
			P(0.088f, -0.002f),
			P(0.124f, -0.002f),
			P(0.136f, -0.168f),
			P(0.1f, -0.172f)
		}, -0.0115f, 0.0115f, 0.0018f);
		g.Extrude(0, new Vector2[4]
		{
			P(0.097f, -0.171f),
			P(0.139f, -0.167f),
			P(0.141f, -0.178f),
			P(0.096f, -0.182f)
		}, -0.013f, 0.013f, 0.002f);
		for (int num2 = -1; num2 <= 1; num2 += 2)
		{
			g.Box(6, new Vector3((float)num2 * 0.0117f, -0.09f, 0.115f), new Vector3(0.0008f, 0.05f, 0.006f));
		}
		m.magEject = new Vector3(0f, -1f, 0.07f).normalized;
		m.magGrip = HandGrip.Rod(new Vector3(-0.004f, -0.13f, 0.117f), new Vector3(0f, 1f, 0.07f), new Vector3(-1f, 0f, -0.2f), 0.85f, -1f, 0.7f);
		m.muzzle = new Vector3(0f, 0.052f, 0.336f);
		m.stock = new Vector3(0f, 0.03f, -0.261f);
		m.right = RightOnGrip(0f, -0.018f);
		m.left = HandGrip.Rod(new Vector3(0f, -0.058f, 0.167f), Vector3.up, new Vector3(-1f, 0f, 0.15f), 0.9f);
	}

	private static void Shotgun(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder pump, ItemMeshBuilder ir)
	{
		IronSights(ir, 0.077f, 0.094f, -0.06f, 0.43f);
		m.hasIrons = true;
		m.ironSight = new Vector3(0f, 0.094f, -0.06f);
		m.ironRelief = 0.15f;
		m.hasRail = true;
		m.opticMount = new Vector3(0f, 0.078f, 0.02f);
		m.style = HoldStyle.Shotgun;
		b.Extrude(1, new Vector2[7]
		{
			P(-0.1f, 0f),
			P(0.12f, 0f),
			P(0.13f, 0.014f),
			P(0.13f, 0.072f),
			P(0.12f, 0.078f),
			P(-0.09f, 0.078f),
			P(-0.1f, 0.07f)
		}, -0.0215f, 0.0215f, 0.003f);
		b.Box(4, new Vector3(0.0212f, 0.052f, 0.035f), new Vector3(0.001f, 0.02f, 0.055f));
		b.Box(6, new Vector3(-0.0212f, 0.026f, 0.04f), new Vector3(0.001f, 0.012f, 0.05f));
		b.Box(4, new Vector3(0f, -0.0005f, 0.06f), new Vector3(0.024f, 0.001f, 0.06f));
		b.Cyl(2, new Vector3(0f, 0.055f, 0.125f), new Vector3(0f, 0.055f, 0.455f), 0.0125f, 18, capA: false, capB: false);
		b.Tube(1, 4, new Vector3(0f, 0.055f, 0.448f), new Vector3(0f, 0.055f, 0.485f), 0.0165f, 0.0108f, 18, 0.03f);
		for (int i = 0; i < 4; i++)
		{
			float f = (45f + (float)i * 90f) * (MathF.PI / 180f);
			b.Box(1, new Vector3(Mathf.Cos(f) * 0.0137f, 0.055f + Mathf.Sin(f) * 0.0137f, 0.4885f), new Vector3(0.006f, 0.006f, 0.008f), 0.001f);
		}
		b.Box(0, new Vector3(0f, 0.0715f, 0.3f), new Vector3(0.026f, 0.01f, 0.29f), 0.003f);
		for (int j = 0; j < 5; j++)
		{
			b.Box(6, new Vector3(0f, 0.0768f, 0.19f + (float)j * 0.055f), new Vector3(0.012f, 0.0008f, 0.026f));
		}
		b.Cyl(2, new Vector3(0f, 0.0765f, 0.442f), new Vector3(0f, 0.081f, 0.442f), 0.0022f, 8);
		b.Cyl(1, new Vector3(0f, 0.021f, 0.125f), new Vector3(0f, 0.021f, 0.43f), 0.0115f, 16, capA: false, capB: false);
		b.Cyl(2, new Vector3(0f, 0.021f, 0.43f), new Vector3(0f, 0.021f, 0.442f), 0.0122f, 16, capA: false, capB: true, 0.002f);
		b.Box(1, new Vector3(0f, 0.038f, 0.415f), new Vector3(0.024f, 0.05f, 0.014f), 0.002f);
		Grip(b, -0.02f, -0.012f);
		TriggerGuard(b, -0.02f, -0.013f);
		b.Extrude(5, new Vector2[8]
		{
			P(-0.098f, 0.072f),
			P(-0.098f, 0.006f),
			P(-0.16f, -0.004f),
			P(-0.355f, -0.046f),
			P(-0.375f, -0.046f),
			P(-0.375f, 0.074f),
			P(-0.355f, 0.074f),
			P(-0.2f, 0.068f)
		}, -0.017f, 0.017f, 0.004f);
		b.Box(3, new Vector3(0f, 0.014f, -0.383f), new Vector3(0.036f, 0.124f, 0.016f), 0.004f);
		b.Box(0, new Vector3(-0.0228f, 0.042f, -0.04f), new Vector3(0.003f, 0.05f, 0.1f), 0.001f);
		for (int k = 0; k < 4; k++)
		{
			float z = -0.077f + (float)k * 0.025f;
			b.Cyl(10, new Vector3(-0.0335f, 0.022f, z), new Vector3(-0.0335f, 0.058f, z), 0.0098f, 12, capA: true, capB: false);
			b.Cyl(9, new Vector3(-0.0335f, 0.058f, z), new Vector3(-0.0335f, 0.066f, z), 0.0102f, 12, capA: false, capB: true, 0.001f);
		}
		pump.Extrude(0, new Vector2[8]
		{
			P(0.2f, 0f),
			P(0.34f, 0f),
			P(0.345f, 0.008f),
			P(0.345f, 0.04f),
			P(0.335f, 0.046f),
			P(0.205f, 0.046f),
			P(0.198f, 0.039f),
			P(0.198f, 0.006f)
		}, -0.024f, 0.024f, 0.007f);
		for (int l = 0; l < 6; l++)
		{
			for (int n = -1; n <= 1; n += 2)
			{
				pump.Box(3, new Vector3((float)n * 0.0242f, 0.023f, 0.216f + (float)l * 0.022f), new Vector3(0.0012f, 0.026f, 0.008f));
			}
		}
		m.slideTravel = new Vector3(0f, 0f, -0.07f);
		m.pumpAction = true;
		m.muzzle = new Vector3(0f, 0.055f, 0.49f);
		m.stock = new Vector3(0f, 0.014f, -0.391f);
		m.loadPort = new Vector3(0f, -0.004f, 0.06f);
		m.right = RightOnGrip(-0.02f, -0.012f);
		m.left = HandGrip.Rod(new Vector3(0f, 0.01f, 0.272f), Vector3.forward, new Vector3(-0.4f, -1f, 0f), 0.86f, -1f, 0.7f);
	}

	private static void Rifle(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir, bool marksman)
	{
		m.style = HoldStyle.Rifle;
		float num = (marksman ? 0.45f : 0.36f);
		float num2 = (marksman ? 0.6f : 0.47f);
		b.Extrude(1, new Vector2[5]
		{
			P(-0.13f, 0.024f),
			P(0.15f, 0.024f),
			P(0.15f, 0.078f),
			P(-0.12f, 0.078f),
			P(-0.13f, 0.07f)
		}, -0.0205f, 0.0205f, 0.003f);
		b.Box(4, new Vector3(0.0207f, 0.05f, 0.025f), new Vector3(0.0012f, 0.018f, 0.062f));
		b.Box(1, new Vector3(0.0215f, 0.05f, -0.03f), new Vector3(0.003f, 0.012f, 0.03f), 0.001f);
		for (int i = -1; i <= 1; i += 2)
		{
			b.Box(6, new Vector3((float)i * 0.0208f, 0.066f, 0.02f), new Vector3(0.0008f, 0.0025f, 0.22f));
		}
		b.Extrude(0, new Vector2[9]
		{
			P(-0.122f, -0.004f),
			P(-0.035f, -0.012f),
			P(0.035f, -0.012f),
			P(0.035f, -0.046f),
			P(0.096f, -0.046f),
			P(0.1f, -0.012f),
			P(0.108f, 0f),
			P(0.108f, 0.025f),
			P(-0.128f, 0.025f)
		}, -0.019f, 0.019f, 0.003f);
		b.Box(1, new Vector3(-0.0195f, 0.012f, -0.055f), new Vector3(0.002f, 0.008f, 0.016f), 0.0008f);
		Grip(b, -0.045f, -0.022f);
		TriggerGuard(b, -0.045f, -0.023f);
		b.Extrude(5, new Vector2[6]
		{
			P(0.15f, 0.004f),
			P(num, 0.004f),
			P(num + 0.008f, 0.014f),
			P(num + 0.008f, 0.068f),
			P(num, 0.078f),
			P(0.15f, 0.078f)
		}, -0.0225f, 0.0225f, 0.006f);
		int num3 = Mathf.FloorToInt((num - 0.19f) / 0.042f);
		for (int j = 0; j < num3; j++)
		{
			for (int k = -1; k <= 1; k += 2)
			{
				b.Box(4, new Vector3((float)k * 0.0226f, 0.04f, 0.19f + (float)j * 0.042f), new Vector3(0.0012f, 0.022f, 0.026f));
				b.Box(6, new Vector3((float)k * 0.0229f, 0.04f, 0.19f + (float)j * 0.042f), new Vector3(0.0006f, 0.016f, 0.004f));
			}
		}
		float num4 = num + 0.125f;
		b.Box(1, new Vector3(0f, 0.081f, (num - 0.125f) * 0.5f), new Vector3(0.022f, 0.006f, num4), 0.001f);
		int num5 = Mathf.FloorToInt(num4 / 0.02f);
		for (int l = 0; l < num5; l++)
		{
			b.Box(1, new Vector3(0f, 0.0855f, -0.115f + (float)l * 0.02f), new Vector3(0.022f, 0.004f, 0.007f), 0.0008f);
		}
		b.Cyl(2, new Vector3(0f, 0.044f, num), new Vector3(0f, 0.044f, num2), marksman ? 0.0105f : 0.0095f, 18, capA: false, capB: false);
		b.Box(1, new Vector3(0f, 0.05f, num + 0.03f), new Vector3(0.022f, 0.032f, 0.022f), 0.002f);
		if (marksman)
		{
			b.Cyl(1, new Vector3(0f, 0.044f, num2), new Vector3(0f, 0.044f, num2 + 0.17f), 0.0185f, 24, capA: true, capB: false, 0.003f);
			for (int n = 0; n < 3; n++)
			{
				b.Cyl(6, new Vector3(0f, 0.044f, num2 + 0.03f + (float)n * 0.05f), new Vector3(0f, 0.044f, num2 + 0.034f + (float)n * 0.05f), 0.0189f, 24, capA: false, capB: false);
			}
			b.Tube(1, 4, new Vector3(0f, 0.044f, num2 + 0.17f), new Vector3(0f, 0.044f, num2 + 0.178f), 0.0185f, 0.006f, 24);
			m.muzzle = new Vector3(0f, 0.044f, num2 + 0.18f);
		}
		else
		{
			b.Tube(1, 4, new Vector3(0f, 0.044f, num2), new Vector3(0f, 0.044f, num2 + 0.05f), 0.0145f, 0.0065f);
			for (int num6 = 0; num6 < 3; num6++)
			{
				for (int num7 = -1; num7 <= 1; num7 += 2)
				{
					b.Box(4, new Vector3((float)num7 * 0.0142f, 0.044f, num2 + 0.012f + (float)num6 * 0.013f), new Vector3(0.002f, 0.008f, 0.006f));
				}
			}
			m.muzzle = new Vector3(0f, 0.044f, num2 + 0.052f);
		}
		b.Cyl(1, new Vector3(0f, 0.05f, -0.128f), new Vector3(0f, 0.05f, -0.29f), 0.0145f, 16, capA: false, capB: true, 0.002f);
		b.Extrude(0, new Vector2[6]
		{
			P(-0.2f, 0.07f),
			P(-0.2f, 0.036f),
			P(-0.3f, -0.036f),
			P(-0.334f, -0.046f),
			P(-0.334f, 0.076f),
			P(-0.215f, 0.076f)
		}, -0.018f, 0.018f, 0.004f);
		b.Box(3, new Vector3(0f, 0.015f, -0.341f), new Vector3(0.037f, 0.126f, 0.014f), 0.004f);
		b.Box(6, new Vector3(0f, 0.0765f, -0.27f), new Vector3(0.012f, 0.0008f, 0.09f));
		if (marksman)
		{
			b.Box(5, new Vector3(0f, 0.088f, -0.27f), new Vector3(0.03f, 0.022f, 0.1f), 0.004f);
		}
		s.Box(2, new Vector3(0.0188f, 0.05f, 0.025f), new Vector3(0.0035f, 0.014f, 0.056f), 0.001f);
		s.Box(0, new Vector3(0f, 0.074f, -0.136f), new Vector3(0.032f, 0.007f, 0.012f), 0.0015f);
		m.slideTravel = new Vector3(0f, 0f, -0.032f);
		if (marksman)
		{
			g.Extrude(1, new Vector2[4]
			{
				P(0.04f, -0.008f),
				P(0.09f, -0.008f),
				P(0.096f, -0.118f),
				P(0.046f, -0.122f)
			}, -0.0115f, 0.0115f, 0.0018f);
			g.Extrude(0, new Vector2[4]
			{
				P(0.042f, -0.12f),
				P(0.1f, -0.116f),
				P(0.101f, -0.128f),
				P(0.041f, -0.132f)
			}, -0.013f, 0.013f, 0.002f);
			for (int num8 = -1; num8 <= 1; num8 += 2)
			{
				g.Box(6, new Vector3((float)num8 * 0.0117f, -0.07f, 0.068f), new Vector3(0.0008f, 0.04f, 0.005f));
			}
			m.magGrip = HandGrip.Rod(new Vector3(-0.004f, -0.1f, 0.07f), new Vector3(0f, 1f, 0.05f), new Vector3(-1f, 0f, -0.2f), 0.85f, -1f, 0.7f);
		}
		else
		{
			g.Extrude(1, new Vector2[4]
			{
				P(0.04f, -0.008f),
				P(0.09f, -0.008f),
				P(0.112f, -0.186f),
				P(0.064f, -0.193f)
			}, -0.0115f, 0.0115f, 0.0018f);
			g.Extrude(0, new Vector2[4]
			{
				P(0.06f, -0.19f),
				P(0.117f, -0.183f),
				P(0.119f, -0.195f),
				P(0.059f, -0.203f)
			}, -0.013f, 0.013f, 0.002f);
			for (int num9 = -1; num9 <= 1; num9 += 2)
			{
				g.Box(6, new Vector3((float)num9 * 0.0117f, -0.1f, 0.08f), new Vector3(0.0008f, 0.06f, 0.006f));
			}
			m.magGrip = HandGrip.Rod(new Vector3(-0.004f, -0.14f, 0.088f), new Vector3(0f, 1f, 0.11f), new Vector3(-1f, 0f, -0.2f), 0.85f, -1f, 0.7f);
		}
		m.magEject = new Vector3(0f, -1f, 0.1f).normalized;
		float num10 = 0.1085f;
		float num11 = -0.105f;
		float frontZ = num - 0.012f;
		IronSights(ir, 0.0875f, num10, num11, frontZ);
		m.hasIrons = true;
		m.ironSight = new Vector3(0f, num10, num11);
		m.ironRelief = 0.12f;
		m.hasRail = true;
		m.opticMount = new Vector3(0f, 0.0875f, marksman ? (-0.005f) : 0.01f);
		m.stock = new Vector3(0f, 0.015f, -0.348f);
		m.right = RightOnGrip(-0.045f, -0.022f);
		m.left = HandGrip.Rod(new Vector3(0f, 0.014f, num - (marksman ? 0.16f : 0.11f)), Vector3.forward, new Vector3(-0.4f, -1f, 0f), 0.86f, -1f, 0.72f);
	}

	private static void Blade(ItemModel m, ItemMeshBuilder b)
	{
		m.style = HoldStyle.Blade;
		b.Push(Vector3.zero, Quaternion.identity, new Vector3(1f, 1.18f, 1f));
		b.Cyl(3, new Vector3(0f, 0f, -0.118f), new Vector3(0f, 0f, 0.108f), 0.0145f, 14, capA: false, capB: false);
		for (int i = 0; i < 7; i++)
		{
			b.Cyl(1, new Vector3(0f, 0f, -0.1f + (float)i * 0.032f), new Vector3(0f, 0f, -0.094f + (float)i * 0.032f), 0.0152f, 14, capA: false, capB: false);
		}
		b.Cyl(1, new Vector3(0f, 0f, -0.134f), new Vector3(0f, 0f, -0.116f), 0.0165f, 14, capA: true, capB: false, 0.003f);
		b.Pop();
		b.Push(new Vector3(0f, 0f, 0.112f), Quaternion.identity, new Vector3(1f, 1.25f, 1f));
		b.Cyl(1, Vector3.zero, new Vector3(0f, 0f, 0.009f), 0.034f, 28, capA: true, capB: true, 0.002f);
		b.Torus(6, new Vector3(0f, 0f, 0.0045f), Vector3.forward, 0.0345f, 0.0016f, 28, 6);
		b.Pop();
		b.Box(2, new Vector3(0f, 0.001f, 0.132f), new Vector3(0.011f, 0.03f, 0.026f), 0.002f);
		float a = 0.14f;
		float num = 0.84f;
		Vector3[] array = new Vector3[19];
		Vector3[] array2 = new Vector3[19];
		Vector3[] array3 = new Vector3[19];
		Vector3[] array4 = new Vector3[19];
		Vector3[] array5 = new Vector3[19];
		Vector3[] array6 = new Vector3[19];
		Vector3[] array7 = new Vector3[19];
		for (int j = 0; j <= 18; j++)
		{
			float num2 = (float)j / 18f;
			float z = Mathf.Lerp(a, num, num2);
			float num3 = 0.022f * num2 * num2;
			float num4 = 0.0135f + num3 - 0.003f * num2;
			float num5 = -0.0155f + num3 + 0.004f * num2;
			float y = num4 - 0.32f * (num4 - num5);
			float y2 = num5 + 0.28f * (num4 - num5);
			float num6 = 0.0032f - 0.0014f * num2;
			float num7 = 0.0038f - 0.0016f * num2;
			float num8 = 0.0018f - 0.0008f * num2;
			array[j] = new Vector3(0f - num6, num4, z);
			array2[j] = new Vector3(num6, num4, z);
			array3[j] = new Vector3(0f - num7, y, z);
			array4[j] = new Vector3(num7, y, z);
			array5[j] = new Vector3(0f - num8, y2, z);
			array6[j] = new Vector3(num8, y2, z);
			array7[j] = new Vector3(0f, num5, z);
		}
		Strip(2, array, array2, Vector3.up);
		Strip(2, array, array3, new Vector3(-1f, 0.3f, 0f));
		Strip(2, array2, array4, new Vector3(1f, 0.3f, 0f));
		Strip(2, array3, array5, new Vector3(-1f, -0.2f, 0f));
		Strip(2, array4, array6, new Vector3(1f, -0.2f, 0f));
		Strip(6, array5, array7, new Vector3(-1f, -0.6f, 0f));
		Strip(6, array6, array7, new Vector3(1f, -0.6f, 0f));
		Vector3 vector = new Vector3(0f, array[18].y - 0.006f, num + 0.045f);
		Vector3[] array8 = new Vector3[7]
		{
			array[18],
			array3[18],
			array5[18],
			array7[18],
			array6[18],
			array4[18],
			array2[18]
		};
		for (int k = 0; k < array8.Length; k++)
		{
			Vector3 vector2 = array8[k];
			Vector3 vector3 = array8[(k + 1) % array8.Length];
			Vector3 vector4 = Vector3.Cross(vector3 - vector2, vector - vector2).normalized;
			Vector3 vector5 = (vector2 + vector3) * 0.5f;
			if (Vector3.Dot(vector4, new Vector3(vector5.x * 50f, vector5.y - (array[18].y + array7[18].y) * 0.5f, 0.3f)) < 0f)
			{
				vector4 = -vector4;
			}
			b.Face((k == 2 || k == 3) ? 6 : 2, new Vector3[3] { vector2, vector3, vector }, vector4);
		}
		m.muzzle = vector;
		m.stock = new Vector3(0f, 0f, -0.13f);
		m.right = HandGrip.Rod(new Vector3(0f, 0f, 0.074f), Vector3.forward, new Vector3(1f, 0.35f, 0f), 0.95f, -1f, 0.85f);
		m.left = HandGrip.Rod(new Vector3(0f, 0f, -0.074f), Vector3.forward, new Vector3(-1f, 0.35f, 0f), 0.95f, -1f, 0.85f);
		void Strip(int slot, Vector3[] array10, Vector3[] c, Vector3 hint)
		{
			for (int l = 0; l < 18; l++)
			{
				Vector3[] array9 = new Vector3[4]
				{
					array10[l],
					array10[l + 1],
					c[l + 1],
					c[l]
				};
				Vector3 vector6 = Vector3.Cross(array9[1] - array9[0], array9[3] - array9[0]).normalized;
				if (Vector3.Dot(vector6, hint) < 0f)
				{
					vector6 = -vector6;
				}
				b.Face(slot, array9, vector6);
			}
		}
	}

	private static void Stim(ItemModel m, ItemMeshBuilder b)
	{
		m.style = HoldStyle.Injector;
		b.Cyl(5, new Vector3(0f, 0f, -0.078f), new Vector3(0f, 0f, -0.066f), 0.0068f, 14, capA: true, capB: false, 0.0015f);
		b.Cyl(8, new Vector3(0f, 0f, -0.066f), new Vector3(0f, 0f, -0.03f), 0.0118f, 18, capA: true, capB: false, 0.002f);
		b.Cyl(3, new Vector3(0f, 0f, -0.03f), new Vector3(0f, 0f, 0.002f), 0.0121f, 18, capA: false, capB: false);
		for (int i = 0; i < 4; i++)
		{
			b.Cyl(3, new Vector3(0f, 0f, -0.026f + (float)i * 0.008f), new Vector3(0f, 0f, -0.023f + (float)i * 0.008f), 0.0128f, 18, capA: false, capB: false);
		}
		b.Cyl(6, new Vector3(0f, 0f, 0.002f), new Vector3(0f, 0f, 0.04f), 0.0116f, 18, capA: false, capB: false);
		b.Cyl(4, new Vector3(0f, 0f, 0.002f), new Vector3(0f, 0f, 0.0045f), 0.0119f, 18, capA: false, capB: false);
		b.Cyl(4, new Vector3(0f, 0f, 0.0375f), new Vector3(0f, 0f, 0.04f), 0.0119f, 18, capA: false, capB: false);
		b.Cyl(8, new Vector3(0f, 0f, 0.04f), new Vector3(0f, 0f, 0.062f), 0.0118f, 18, capA: false, capB: false);
		b.Lathe(5, new Vector3(0f, 0f, 0.062f), new Vector3(0f, 0f, 0.09f), new Vector2[4]
		{
			P(0f, 0.0118f),
			P(0.012f, 0.0095f),
			P(0.02f, 0.006f),
			P(0.024f, 0.0042f)
		}, 16, capStart: false);
		b.Cyl(4, new Vector3(0f, 0f, 0.0858f), new Vector3(0f, 0f, 0.0864f), 0.0021f, 10);
		m.muzzle = new Vector3(0f, 0f, 0.087f);
		m.right = HandGrip.Rod(new Vector3(0f, 0f, -0.014f), Vector3.back, new Vector3(1f, 0.3f, 0f), 0.95f, -1f, 0.95f);
	}

	private static void Medkit(ItemModel m, ItemMeshBuilder b)
	{
		m.style = HoldStyle.Case;
		b.Box(8, Vector3.zero, new Vector3(0.17f, 0.12f, 0.055f), 0.008f);
		b.Box(4, Vector3.zero, new Vector3(0.1712f, 0.1212f, 0.002f));
		for (int i = -1; i <= 1; i += 2)
		{
			for (int j = -1; j <= 1; j += 2)
			{
				b.Box(3, new Vector3((float)i * 0.08f, (float)j * 0.055f, 0f), new Vector3(0.016f, 0.016f, 0.058f), 0.004f);
			}
		}
		for (int k = -1; k <= 1; k += 2)
		{
			b.Box(6, new Vector3(0f, 0f, (float)k * 0.0282f), new Vector3(0.016f, 0.05f, 0.0015f));
			b.Box(6, new Vector3(0f, 0f, (float)k * 0.0282f), new Vector3(0.05f, 0.016f, 0.0015f));
		}
		for (int l = -1; l <= 1; l += 2)
		{
			b.Box(1, new Vector3((float)l * 0.05f, 0.0605f, 0f), new Vector3(0.016f, 0.004f, 0.02f), 0.001f);
		}
		for (int n = -1; n <= 1; n += 2)
		{
			b.Box(0, new Vector3((float)n * 0.035f, 0.067f, 0f), new Vector3(0.008f, 0.014f, 0.014f), 0.002f);
		}
		b.Cyl(3, new Vector3(-0.04f, 0.077f, 0f), new Vector3(0.04f, 0.077f, 0f), 0.0065f, 10, capA: true, capB: true, 0.002f);
		m.muzzle = new Vector3(0f, 0f, 0.03f);
		m.right = HandGrip.Palm(new Vector3(0.097f, -0.01f, 0.005f), new Vector3(0f, -0.25f, 1f), Vector3.right, 0.35f, 0.25f);
		m.left = HandGrip.Palm(new Vector3(-0.097f, -0.01f, 0.005f), new Vector3(0f, -0.25f, 1f), Vector3.left, 0.35f, 0.25f);
	}

	private static void Tablet(ItemModel m, ItemMeshBuilder b)
	{
		m.style = HoldStyle.Tablet;
		b.Box(0, Vector3.zero, new Vector3(0.25f, 0.17f, 0.011f), 0.003f);
		b.Box(11, new Vector3(0f, 0f, -0.0056f), new Vector3(0.232f, 0.152f, 0.0008f));
		b.Box(6, new Vector3(0f, 0.0815f, 0f), new Vector3(0.18f, 0.0012f, 0.006f));
		b.Box(4, new Vector3(0f, 0.079f, -0.0058f), new Vector3(0.004f, 0.004f, 0.0006f));
		m.muzzle = new Vector3(0f, 0f, -0.01f);
		m.right = HandGrip.Palm(new Vector3(0.108f, -0.02f, 0.03f), new Vector3(-0.25f, 1f, 0f), Vector3.forward, 0.3f, 0.75f);
		m.left = HandGrip.Palm(new Vector3(-0.108f, -0.02f, 0.03f), new Vector3(0.25f, 1f, 0f), Vector3.forward, 0.3f, 0.75f);
	}

	private static void Bag(ItemModel m, ItemMeshBuilder b)
	{
		m.style = HoldStyle.Bag;
		b.Box(12, Vector3.zero, new Vector3(0.28f, 0.36f, 0.14f), 0.04f);
		b.Box(12, new Vector3(0f, -0.08f, -0.075f), new Vector3(0.2f, 0.14f, 0.03f), 0.012f);
		b.Box(13, new Vector3(0f, -0.012f, -0.0905f), new Vector3(0.16f, 0.006f, 0.002f));
		for (int i = -1; i <= 1; i += 2)
		{
			b.Box(13, new Vector3((float)i * 0.07f, 0f, 0.0735f), new Vector3(0.04f, 0.3f, 0.01f), 0.003f);
		}
		b.Torus(13, new Vector3(0f, 0.18f, 0f), Vector3.forward, 0.032f, 0.0065f, 16, 6, 180f);
		b.Box(6, new Vector3(0f, 0.05f, -0.0705f), new Vector3(0.18f, 0.006f, 0.002f));
		m.muzzle = new Vector3(0f, 0f, 0.08f);
		m.right = HandGrip.Rod(new Vector3(0f, 0.212f, 0f), Vector3.left, new Vector3(0f, 0.6f, -1f), 0.95f, -1f, 0.85f);
	}

	private static void AmmoBox(ItemModel m, ItemMeshBuilder b, bool shells)
	{
		m.style = HoldStyle.Small;
		if (shells)
		{
			b.Box(10, new Vector3(0f, 0f, 0f), new Vector3(0.075f, 0.05f, 0.1f), 0.004f);
			b.Box(5, new Vector3(0f, 0f, -0.0505f), new Vector3(0.05f, 0.03f, 0.002f));
			for (int i = 0; i < 4; i++)
			{
				float x = -0.025f + (float)i * 0.0167f;
				b.Cyl(10, new Vector3(x, 0.025f, 0.02f), new Vector3(x, 0.045f, 0.02f), 0.0085f, 10, capA: false, capB: false);
				b.Cyl(9, new Vector3(x, 0.045f, 0.02f), new Vector3(x, 0.052f, 0.02f), 0.0088f, 10, capA: false, capB: true, 0.001f);
			}
		}
		else
		{
			b.Box(0, Vector3.zero, new Vector3(0.06f, 0.042f, 0.09f), 0.004f);
			b.Box(5, new Vector3(0f, 0f, -0.0455f), new Vector3(0.045f, 0.026f, 0.002f));
			for (int j = 0; j < 5; j++)
			{
				float x2 = -0.02f + (float)j * 0.01f;
				b.Cyl(9, new Vector3(x2, 0.021f, 0.022f), new Vector3(x2, 0.036f, 0.022f), 0.0042f, 8, capA: false, capB: false);
				b.Lathe(1, new Vector3(x2, 0.036f, 0.022f), new Vector3(x2, 0.046f, 0.022f), new Vector2[3]
				{
					P(0f, 0.0042f),
					P(0.006f, 0.0032f),
					P(0.01f, 0.0008f)
				}, 8, capStart: false);
			}
		}
		b.Box(6, new Vector3(0f, -0.016f, -0.0452f), new Vector3(0.04f, 0.0025f, 0.0012f));
		m.muzzle = new Vector3(0f, 0f, 0.05f);
		m.right = HandGrip.Rod(new Vector3(0f, -0.012f, 0f), Vector3.left, new Vector3(0.3f, 0.5f, -1f), 0.7f, -1f, 0.6f);
	}

	private static void Shard(ItemModel m, ItemMeshBuilder b)
	{
		m.style = HoldStyle.Small;
		b.Box(1, new Vector3(0f, -0.012f, 0f), new Vector3(0.024f, 0.03f, 0.012f), 0.002f);
		b.Lathe(6, new Vector3(0f, 0.003f, 0f), new Vector3(0f, 0.07f, 0f), new Vector2[3]
		{
			P(0f, 0.008f),
			P(0.035f, 0.011f),
			P(0.067f, 0.0005f)
		}, 6, capStart: true, capEnd: false);
		m.muzzle = new Vector3(0f, 0.07f, 0f);
		m.right = HandGrip.Rod(new Vector3(0f, -0.018f, 0f), Vector3.up, new Vector3(1f, 0f, -0.3f), 0.85f, -1f, 0.75f);
	}

	private static void Scrap(ItemModel m, ItemMeshBuilder b)
	{
		m.style = HoldStyle.Small;
		b.Cyl(1, new Vector3(0f, 0f, -0.006f), new Vector3(0f, 0f, 0.006f), 0.026f, 20, capA: true, capB: true, 0.0015f);
		for (int i = 0; i < 10; i++)
		{
			float z = (float)i * 36f;
			Vector3 vector = Quaternion.Euler(0f, 0f, z) * Vector3.up;
			b.Box(1, vector * 0.03f, new Vector3(0.01f, 0.01f, 0.012f), 0.001f, Quaternion.Euler(0f, 0f, z));
		}
		b.Cyl(4, new Vector3(0f, 0f, -0.0062f), new Vector3(0f, 0f, 0.0062f), 0.008f, 12);
		b.Cyl(6, new Vector3(0f, 0f, -0.0064f), new Vector3(0f, 0f, -0.0062f), 0.018f, 20, capA: true, capB: false);
		m.muzzle = new Vector3(0f, 0f, 0.02f);
		m.right = HandGrip.Rod(new Vector3(0f, -0.03f, 0f), Vector3.up, new Vector3(1f, 0f, -0.3f), 0.7f, -1f, 0.7f);
	}

	private static void Tag(ItemModel m, ItemMeshBuilder b)
	{
		m.style = HoldStyle.Small;
		b.Box(1, Vector3.zero, new Vector3(0.036f, 0.056f, 0.004f), 0.0018f);
		b.Box(6, new Vector3(0f, -0.006f, -0.0022f), new Vector3(0.02f, 0.02f, 0.0008f));
		b.Box(4, new Vector3(0f, 0.021f, -0.0021f), new Vector3(0.006f, 0.006f, 0.0006f));
		b.Torus(2, new Vector3(0f, 0.033f, 0f), Vector3.forward, 0.006f, 0.0011f, 12, 5);
		m.muzzle = new Vector3(0f, 0f, 0.01f);
		m.right = HandGrip.Rod(new Vector3(0f, -0.03f, 0f), Vector3.up, new Vector3(1f, 0f, -0.4f), 0.8f, -1f, 0.75f);
	}

	private static void Chip(ItemModel m, ItemMeshBuilder b)
	{
		m.style = HoldStyle.Small;
		b.Box(0, Vector3.zero, new Vector3(0.03f, 0.046f, 0.0035f), 0.0012f);
		b.Box(1, new Vector3(0f, -0.004f, -0.0022f), new Vector3(0.016f, 0.016f, 0.0014f), 0.0006f);
		b.Box(6, new Vector3(0f, -0.004f, -0.003f), new Vector3(0.009f, 0.009f, 0.0006f));
		for (int i = 0; i < 6; i++)
		{
			b.Box(9, new Vector3(-0.0115f + (float)i * 0.0046f, 0.0195f, 0f), new Vector3(0.0028f, 0.006f, 0.0042f));
		}
		b.Box(6, new Vector3(0f, -0.019f, -0.0019f), new Vector3(0.022f, 0.0012f, 0.0006f));
		m.muzzle = new Vector3(0f, 0.023f, 0f);
		m.right = HandGrip.Rod(new Vector3(0f, -0.026f, 0f), Vector3.up, new Vector3(1f, 0f, -0.4f), 0.8f, -1f, 0.75f);
	}

	private static void Tie(ItemModel m, ItemMeshBuilder b)
	{
		m.style = HoldStyle.Small;
		b.Box(5, new Vector3(0f, -0.012f, 0f), new Vector3(0.026f, 0.022f, 0.012f), 0.004f);
		b.Box(5, new Vector3(0f, -0.034f, -0.001f), new Vector3(0.03f, 0.026f, 0.004f), 0.002f);
		b.Box(5, new Vector3(0f, -0.07f, -0.001f), new Vector3(0.042f, 0.05f, 0.004f), 0.002f);
		b.Box(5, new Vector3(0.004f, -0.106f, -0.001f), new Vector3(0.046f, 0.026f, 0.004f), 0.002f, Quaternion.Euler(0f, 0f, 6f));
		b.Box(3, new Vector3(0.006f, -0.124f, -0.0005f), new Vector3(0.05f, 0.018f, 0.005f), 0.002f, Quaternion.Euler(0f, 0f, 14f));
		b.Box(3, new Vector3(-0.012f, -0.118f, 0f), new Vector3(0.022f, 0.012f, 0.0052f), 0.002f, Quaternion.Euler(0f, 0f, -24f));
		b.Box(3, new Vector3(0.016f, -0.094f, 0.0005f), new Vector3(0.012f, 0.02f, 0.0048f), 0.002f, Quaternion.Euler(0f, 0f, 30f));
		b.Box(6, new Vector3(0.01f, -0.131f, 0f), new Vector3(0.022f, 0.0016f, 0.0052f), 0f, Quaternion.Euler(0f, 0f, 14f));
		for (int i = -1; i <= 1; i += 2)
		{
			b.Box(12, new Vector3((float)i * 0.02f, -0.002f, -0.006f), new Vector3(0.022f, 0.008f, 0.004f), 0.002f, Quaternion.Euler(0f, 0f, (float)i * 28f));
		}
		m.muzzle = new Vector3(0f, 0.004f, 0f);
		m.right = HandGrip.Rod(new Vector3(0f, -0.06f, -0.01f), Vector3.up, new Vector3(1f, 0f, -0.4f), 0.8f, -1f, 0.75f);
	}

	private static void TeddyBear(ItemModel m, ItemMeshBuilder b)
	{
		m.style = HoldStyle.Small;
		Blob(5, new Vector3(0f, 0.078f, 0f), new Vector3(0.058f, 0.07f, 0.05f));
		Blob(5, new Vector3(0f, 0.172f, 0.006f), new Vector3(0.05f, 0.047f, 0.046f));
		for (int i = -1; i <= 1; i += 2)
		{
			Blob(5, new Vector3((float)i * 0.037f, 0.212f, 0f), new Vector3(0.019f, 0.019f, 0.011f));
			Blob(12, new Vector3((float)i * 0.037f, 0.212f, 0.007f), new Vector3(0.011f, 0.011f, 0.005f));
			Blob(5, new Vector3((float)i * 0.062f, 0.094f, 0.012f), new Vector3(0.019f, 0.046f, 0.019f), Quaternion.Euler(-12f, 0f, (float)i * 28f));
			Blob(5, new Vector3((float)i * 0.034f, 0.024f, 0.038f), new Vector3(0.024f, 0.022f, 0.045f));
			Blob(12, new Vector3((float)i * 0.034f, 0.024f, 0.082f), new Vector3(0.018f, 0.018f, 0.004f));
			b.Cyl(4, new Vector3((float)i * 0.018f, 0.184f, 0.041f), new Vector3((float)i * 0.019f, 0.185f, 0.046f), 0.0075f, 12);
		}
		Blob(8, new Vector3(0f, 0.16f, 0.042f), new Vector3(0.024f, 0.019f, 0.016f));
		Blob(4, new Vector3(0f, 0.167f, 0.057f), new Vector3(0.008f, 0.0055f, 0.004f));
		b.Box(10, new Vector3(0.022f, 0.09f, 0.049f), new Vector3(0.028f, 0.026f, 0.003f), 0.001f, Quaternion.Euler(-8f, 10f, 14f));
		b.Box(12, new Vector3(0.041f, 0.186f, 0.03f), new Vector3(0.018f, 0.02f, 0.003f), 0.001f, Quaternion.Euler(0f, 52f, -10f));
		b.Box(8, new Vector3(-0.02f, 0.045f, 0.047f), new Vector3(0.02f, 0.016f, 0.003f), 0.001f, Quaternion.Euler(10f, -8f, -20f));
		Blob(3, new Vector3(-0.03f, 0.1f, 0.026f), new Vector3(0.033f, 0.04f, 0.028f));
		Blob(3, new Vector3(-0.026f, 0.19f, 0.022f), new Vector3(0.025f, 0.02f, 0.026f));
		Blob(3, new Vector3(-0.066f, 0.075f, 0.018f), new Vector3(0.013f, 0.03f, 0.016f), Quaternion.Euler(-12f, 0f, -28f));
		m.muzzle = new Vector3(0f, 0.1f, 0.06f);
		m.right = HandGrip.Rod(new Vector3(0f, 0.08f, -0.02f), Vector3.up, new Vector3(1f, 0f, -0.4f), 0.8f, -1f, 0.75f);
		void Blob(int slot, Vector3 c, Vector3 r, Quaternion? rot = null)
		{
			b.Push(c, rot ?? Quaternion.identity, r);
			Vector2[] array = new Vector2[9];
			for (int j = 0; j <= 8; j++)
			{
				float f = (float)j / 8f * MathF.PI;
				array[j] = new Vector2(1f - Mathf.Cos(f), Mathf.Max(0.0001f, Mathf.Sin(f)));
			}
			b.Lathe(slot, Vector3.down, Vector3.up, array, 14, capStart: false, capEnd: false);
			b.Pop();
		}
	}

	private static void Crate(ItemModel m, ItemMeshBuilder b)
	{
		m.style = HoldStyle.Small;
		b.Box(0, Vector3.zero, new Vector3(0.07f, 0.06f, 0.07f), 0.005f);
		b.Box(6, Vector3.zero, new Vector3(0.0715f, 0.008f, 0.0715f), 0.001f);
		m.muzzle = new Vector3(0f, 0f, 0.04f);
		m.right = HandGrip.Rod(new Vector3(0f, -0.03f, 0f), Vector3.up, new Vector3(1f, 0f, -0.4f), 0.75f, -1f, 0.7f);
	}
}
