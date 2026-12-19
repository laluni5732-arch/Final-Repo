using System;
using System.Collections.Generic;
using Bounties;
using UnityEngine;
using UnityEngine.Rendering;

namespace Districts;

public static class HumanFactory
{
	private sealed class Kit
	{
		public readonly List<Vector3> v = new List<Vector3>();

		public readonly List<BoneWeight> w = new List<BoneWeight>();

		public readonly List<int>[] sub = new List<int>[7];

		public Kit()
		{
			for (int i = 0; i < 7; i++)
			{
				sub[i] = new List<int>();
			}
		}

		public int Add(Vector3 p, BoneWeight bw)
		{
			v.Add(p);
			w.Add(bw);
			return v.Count - 1;
		}

		public void Tri(int s, int a, int b, int c)
		{
			sub[s].Add(a);
			sub[s].Add(b);
			sub[s].Add(c);
		}

		public void Quad(int s, int a, int b, int c, int d)
		{
			Tri(s, a, b, c);
			Tri(s, a, c, d);
		}
	}

	private const int SSkin = 0;

	private const int STop = 1;

	private const int SBottom = 2;

	private const int SShoes = 3;

	private const int SHair = 4;

	private const int SAccent = 5;

	private const int SEyes = 6;

	private const int SubCount = 7;

	private const int BHips = 0;

	private const int BSpine = 1;

	private const int BChest = 2;

	private const int BNeck = 3;

	private const int BHead = 4;

	private const int BLArm = 5;

	private const int BLFore = 6;

	private const int BLHand = 7;

	private const int BRArm = 8;

	private const int BRFore = 9;

	private const int BRHand = 10;

	private const int BLThigh = 11;

	private const int BLShin = 12;

	private const int BLFoot = 13;

	private const int BRThigh = 14;

	private const int BRShin = 15;

	private const int BRFoot = 16;

	private const int BoneCount = 17;

	private static readonly string[] BoneNames = new string[17]
	{
		"Hips", "Spine", "Spine2", "Neck", "Head", "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm",
		"RightHand", "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot"
	};

	private static readonly int[] Parent = new int[17]
	{
		-1, 0, 1, 2, 3, 2, 5, 6, 2, 8,
		9, 0, 11, 12, 0, 14, 15
	};

	private static readonly Dictionary<long, (Mesh mesh, Vector3[] joints)> Meshes = new Dictionary<long, (Mesh, Vector3[])>();

	private static readonly Dictionary<int, Material> Mats = new Dictionary<int, Material>();

	private static Shader _lit;

	private static readonly Color[] Skins = new Color[7]
	{
		new Color(0.96f, 0.8f, 0.69f),
		new Color(0.89f, 0.69f, 0.55f),
		new Color(0.78f, 0.57f, 0.42f),
		new Color(0.63f, 0.43f, 0.3f),
		new Color(0.47f, 0.31f, 0.2f),
		new Color(0.33f, 0.21f, 0.14f),
		new Color(0.92f, 0.75f, 0.6f)
	};

	private static readonly Color[] Hairs = new Color[8]
	{
		new Color(0.06f, 0.05f, 0.04f),
		new Color(0.18f, 0.11f, 0.06f),
		new Color(0.35f, 0.22f, 0.12f),
		new Color(0.62f, 0.48f, 0.28f),
		new Color(0.5f, 0.2f, 0.08f),
		new Color(0.7f, 0.7f, 0.72f),
		new Color(0.75f, 0.2f, 0.6f),
		new Color(0.2f, 0.55f, 0.8f)
	};

	private static readonly Color[] BrightTops = new Color[8]
	{
		new Color(0.85f, 0.25f, 0.2f),
		new Color(0.2f, 0.5f, 0.85f),
		new Color(0.95f, 0.8f, 0.3f),
		new Color(0.3f, 0.7f, 0.4f),
		new Color(0.95f, 0.95f, 0.95f),
		new Color(0.6f, 0.35f, 0.75f),
		new Color(0.95f, 0.55f, 0.6f),
		new Color(0.4f, 0.75f, 0.8f)
	};

	private static readonly Color[] DrabTops = new Color[6]
	{
		new Color(0.25f, 0.24f, 0.2f),
		new Color(0.32f, 0.27f, 0.2f),
		new Color(0.2f, 0.24f, 0.22f),
		new Color(0.38f, 0.18f, 0.12f),
		new Color(0.18f, 0.18f, 0.2f),
		new Color(0.42f, 0.36f, 0.26f)
	};

	private static readonly Color[] RichTops = new Color[6]
	{
		new Color(0.06f, 0.06f, 0.08f),
		new Color(0.12f, 0.14f, 0.22f),
		new Color(0.75f, 0.72f, 0.66f),
		new Color(0.35f, 0.08f, 0.12f),
		new Color(0.92f, 0.9f, 0.86f),
		new Color(0.2f, 0.2f, 0.22f)
	};

	private static readonly Color[] CityTops = new Color[7]
	{
		new Color(0.08f, 0.08f, 0.1f),
		new Color(0.14f, 0.12f, 0.2f),
		new Color(0.35f, 0.1f, 0.3f),
		new Color(0.1f, 0.25f, 0.3f),
		new Color(0.55f, 0.55f, 0.58f),
		new Color(0.6f, 0.15f, 0.15f),
		new Color(0.2f, 0.2f, 0.22f)
	};

	private static readonly Outfit[] StreetOutfits = new Outfit[7]
	{
		Outfit.Casual,
		Outfit.Jacket,
		Outfit.Coat,
		Outfit.Dress,
		Outfit.Suit,
		Outfit.Hoodie,
		Outfit.Worker
	};

	private static int _warmed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Meshes.Clear();
		Mats.Clear();
		_lit = null;
		_warmed = 0;
	}

	public static BountyRig Create(HumanLook look, Transform parent, string name = "Body")
	{
		(Mesh, Vector3[]) mesh = GetMesh(look);
		Mesh item = mesh.Item1;
		Vector3[] item2 = mesh.Item2;
		GameObject gameObject = new GameObject(name);
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.localScale = Vector3.one * look.scale;
		Transform[] array = new Transform[17];
		for (int i = 0; i < 17; i++)
		{
			Transform transform = new GameObject(BoneNames[i]).transform;
			transform.SetParent((Parent[i] < 0) ? gameObject.transform : array[Parent[i]], worldPositionStays: false);
			transform.localPosition = item2[i] - ((Parent[i] < 0) ? Vector3.zero : item2[Parent[i]]);
			array[i] = transform;
		}
		GameObject gameObject2 = new GameObject("Mesh");
		gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
		SkinnedMeshRenderer skinnedMeshRenderer = gameObject2.AddComponent<SkinnedMeshRenderer>();
		skinnedMeshRenderer.sharedMesh = item;
		skinnedMeshRenderer.bones = array;
		skinnedMeshRenderer.rootBone = array[0];
		skinnedMeshRenderer.localBounds = new Bounds(new Vector3(0f, -0.05f, 0f), new Vector3(1.6f, 2.2f, 1.6f));
		skinnedMeshRenderer.shadowCastingMode = ShadowCastingMode.On;
		skinnedMeshRenderer.sharedMaterials = new Material[7]
		{
			Mat(look.skin, 0f, 0.38f),
			Mat(look.top, 0f, 0.22f),
			Mat(look.bottom, 0f, 0.18f),
			Mat(look.shoes, 0.1f, 0.5f),
			Mat(look.hair, 0f, 0.3f),
			(look.glow.maxColorComponent > 0.01f) ? Glow(look.glow) : Mat(look.accent, 0.6f, 0.6f),
			Mat(new Color(0.03f, 0.03f, 0.035f), 0f, 0.85f)
		};
		BountyRig bountyRig = gameObject.AddComponent<BountyRig>();
		bountyRig.Hunch = 2f;
		bountyRig.Stride = 0.72f * look.scale;
		bountyRig.Init(parent, null);
		return bountyRig;
	}

	public static HumanLook RandomLook(System.Random rng, ZoneId zone)
	{
		HumanLook humanLook = new HumanLook();
		float num = R();
		humanLook.build = ((!(num < 0.47f)) ? ((num < 0.9f) ? HumanBuild.Female : HumanBuild.Heavy) : HumanBuild.Male);
		humanLook.scale = 0.94f + R() * 0.12f;
		humanLook.skin = Skins[rng.Next(Skins.Length)];
		humanLook.hair = Hairs[rng.Next(Hairs.Length)];
		humanLook.hairStyle = ((humanLook.build != HumanBuild.Female) ? ((R() < 0.3f) ? 2 : 0) : ((R() < 0.55f) ? 1 : ((R() < 0.5f) ? 3 : 0)));
		humanLook.shoes = Pick(rng, new Color[4]
		{
			new Color(0.06f, 0.06f, 0.07f),
			new Color(0.3f, 0.2f, 0.12f),
			new Color(0.85f, 0.85f, 0.86f),
			new Color(0.15f, 0.15f, 0.2f)
		});
		switch (zone)
		{
		case ZoneId.Subs:
			humanLook.outfit = Pick(rng, (humanLook.build != HumanBuild.Female) ? new Outfit[4]
			{
				Outfit.Casual,
				Outfit.Casual,
				Outfit.Jacket,
				Outfit.Hoodie
			} : new Outfit[4]
			{
				Outfit.Casual,
				Outfit.Dress,
				Outfit.Casual,
				Outfit.Jacket
			});
			humanLook.top = Pick(rng, BrightTops);
			humanLook.bottom = Pick(rng, new Color[4]
			{
				new Color(0.22f, 0.3f, 0.48f),
				new Color(0.6f, 0.55f, 0.45f),
				new Color(0.2f, 0.22f, 0.26f),
				new Color(0.35f, 0.4f, 0.3f)
			});
			break;
		case ZoneId.Slums:
			humanLook.outfit = Pick(rng, new Outfit[5]
			{
				Outfit.Hoodie,
				Outfit.Jacket,
				Outfit.Coat,
				Outfit.Worker,
				Outfit.Casual
			});
			humanLook.top = Pick(rng, DrabTops);
			humanLook.bottom = Pick(rng, new Color[3]
			{
				new Color(0.16f, 0.15f, 0.13f),
				new Color(0.25f, 0.22f, 0.18f),
				new Color(0.12f, 0.14f, 0.18f)
			});
			humanLook.accent = new Color(0.9f, 0.55f, 0.1f);
			break;
		case ZoneId.Rich:
			humanLook.outfit = Pick(rng, (humanLook.build != HumanBuild.Female) ? new Outfit[3]
			{
				Outfit.Suit,
				Outfit.Suit,
				Outfit.Coat
			} : new Outfit[3]
			{
				Outfit.Dress,
				Outfit.Coat,
				Outfit.Suit
			});
			humanLook.top = Pick(rng, RichTops);
			humanLook.bottom = ((humanLook.outfit == Outfit.Suit) ? (humanLook.top * 0.9f) : Pick(rng, new Color[3]
			{
				new Color(0.08f, 0.08f, 0.1f),
				new Color(0.75f, 0.72f, 0.66f),
				new Color(0.12f, 0.1f, 0.1f)
			}));
			humanLook.accent = Pick(rng, new Color[3]
			{
				new Color(0.95f, 0.78f, 0.3f),
				new Color(0.55f, 0.08f, 0.12f),
				new Color(0.85f, 0.85f, 0.9f)
			});
			humanLook.shoes = new Color(0.04f, 0.035f, 0.035f);
			break;
		default:
			humanLook.outfit = Pick(rng, new Outfit[5]
			{
				Outfit.Jacket,
				Outfit.Hoodie,
				Outfit.Coat,
				Outfit.Casual,
				Outfit.Suit
			});
			humanLook.top = Pick(rng, CityTops);
			humanLook.bottom = Pick(rng, new Color[3]
			{
				new Color(0.07f, 0.07f, 0.09f),
				new Color(0.14f, 0.16f, 0.22f),
				new Color(0.2f, 0.2f, 0.22f)
			});
			if (R() < 0.4f)
			{
				humanLook.glow = Pick(rng, new Color[3]
				{
					new Color(0f, 2.2f, 2.6f),
					new Color(2.6f, 0.3f, 1.8f),
					new Color(2.4f, 1.6f, 0.2f)
				});
			}
			break;
		}
		humanLook.top.a = (humanLook.bottom.a = 1f);
		return humanLook;
		float R()
		{
			return (float)rng.NextDouble();
		}
	}

	public static HumanLook Staff(Outfit outfit, int seed)
	{
		HumanLook humanLook = RandomLook(new System.Random(seed * 7919 + (int)outfit * 31), ZoneId.Subs);
		humanLook.outfit = outfit;
		humanLook.glow = Color.black;
		if (humanLook.build == HumanBuild.Female && outfit != Outfit.Receptionist && outfit != Outfit.Nurse && humanLook.hairStyle == 1)
		{
			humanLook.hairStyle = 3;
		}
		switch (outfit)
		{
		case Outfit.Police:
			humanLook.top = new Color(0.08f, 0.12f, 0.24f);
			humanLook.bottom = new Color(0.05f, 0.07f, 0.14f);
			humanLook.accent = new Color(0.95f, 0.8f, 0.3f);
			humanLook.shoes = new Color(0.03f, 0.03f, 0.03f);
			break;
		case Outfit.Emt:
			humanLook.top = new Color(0.82f, 0.84f, 0.86f);
			humanLook.bottom = new Color(0.08f, 0.12f, 0.22f);
			humanLook.accent = new Color(0.85f, 0.08f, 0.1f);
			humanLook.shoes = new Color(0.03f, 0.03f, 0.03f);
			break;
		case Outfit.Doctor:
			humanLook.top = new Color(0.92f, 0.93f, 0.95f);
			humanLook.bottom = new Color(0.45f, 0.62f, 0.72f);
			humanLook.accent = new Color(0.2f, 0.6f, 0.85f);
			break;
		case Outfit.Nurse:
			humanLook.top = new Color(0.35f, 0.68f, 0.7f);
			humanLook.bottom = humanLook.top;
			humanLook.accent = Color.white;
			break;
		case Outfit.Croupier:
			humanLook.top = new Color(0.94f, 0.94f, 0.92f);
			humanLook.bottom = new Color(0.04f, 0.04f, 0.05f);
			humanLook.accent = new Color(0.08f, 0.06f, 0.07f);
			humanLook.shoes = new Color(0.02f, 0.02f, 0.02f);
			break;
		case Outfit.Guard:
			humanLook.top = new Color(0.3f, 0.32f, 0.34f);
			humanLook.bottom = new Color(0.08f, 0.08f, 0.09f);
			humanLook.accent = new Color(0.85f, 0.85f, 0.88f);
			break;
		case Outfit.Prisoner:
			humanLook.top = (humanLook.bottom = new Color(0.95f, 0.42f, 0.08f));
			humanLook.accent = humanLook.top;
			break;
		case Outfit.Receptionist:
			humanLook.top = new Color(0.1f, 0.1f, 0.13f);
			humanLook.bottom = humanLook.top;
			humanLook.accent = new Color(0.92f, 0.78f, 0.35f);
			break;
		case Outfit.Worker:
			humanLook.accent = new Color(0.85f, 1f, 0.1f);
			break;
		}
		return humanLook;
	}

	private static T Pick<T>(System.Random rng, T[] a)
	{
		return a[rng.Next(a.Length)];
	}

	private static Material Mat(Color c, float metallic, float smooth)
	{
		int key = Quant(c) * 37 + Mathf.RoundToInt(metallic * 10f) * 7 + Mathf.RoundToInt(smooth * 10f);
		if (Mats.TryGetValue(key, out var value) && value != null)
		{
			return value;
		}
		if ((object)_lit == null)
		{
			_lit = Shader.Find("Universal Render Pipeline/Lit");
		}
		value = new Material(_lit)
		{
			name = "Human " + ColorUtility.ToHtmlStringRGB(c),
			hideFlags = HideFlags.DontSave
		};
		value.SetColor("_BaseColor", c);
		value.SetFloat("_Metallic", metallic);
		value.SetFloat("_Smoothness", smooth);
		Mats[key] = value;
		return value;
	}

	private static Material Glow(Color hdr)
	{
		int key = -1 - Quant(hdr / Mathf.Max(1f, hdr.maxColorComponent));
		if (Mats.TryGetValue(key, out var value) && value != null)
		{
			return value;
		}
		value = Mat(new Color(0.05f, 0.05f, 0.06f), 0f, 0.6f);
		value = new Material(value)
		{
			name = "Human Glow",
			hideFlags = HideFlags.DontSave
		};
		value.EnableKeyword("_EMISSION");
		value.SetColor("_EmissionColor", hdr);
		value.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
		Mats[key] = value;
		return value;
	}

	private static int Quant(Color c)
	{
		return (Mathf.RoundToInt(Mathf.Clamp01(c.r) * 31f) << 10) | (Mathf.RoundToInt(Mathf.Clamp01(c.g) * 31f) << 5) | Mathf.RoundToInt(Mathf.Clamp01(c.b) * 31f);
	}

	private static long MeshKey(HumanBuild build, Outfit outfit, int hairStyle)
	{
		return ((long)build * 64L + (long)outfit) * 8 + hairStyle;
	}

	public static bool WarmStep()
	{
		int num = StreetOutfits.Length * 4;
		while (_warmed < 3 * num)
		{
			int num2 = _warmed++;
			HumanBuild humanBuild = (HumanBuild)(num2 / num);
			Outfit outfit = StreetOutfits[num2 / 4 % StreetOutfits.Length];
			int num3 = num2 % 4;
			bool num4;
			if (humanBuild != HumanBuild.Female)
			{
				if (num3 == 1 || num3 == 3)
				{
					continue;
				}
				num4 = outfit == Outfit.Dress;
			}
			else
			{
				num4 = num3 == 2;
			}
			if (!num4 && (!Meshes.TryGetValue(MeshKey(humanBuild, outfit, num3), out (Mesh, Vector3[]) value) || !(value.Item1 != null)))
			{
				GetMesh(new HumanLook
				{
					build = humanBuild,
					outfit = outfit,
					hairStyle = num3
				});
				return true;
			}
		}
		return false;
	}

	private static (Mesh, Vector3[]) GetMesh(HumanLook look)
	{
		bool flag = look.outfit == Outfit.Police || look.outfit == Outfit.Guard || look.outfit == Outfit.Emt;
		long key = MeshKey(look.build, look.outfit, look.hairStyle);
		if (Meshes.TryGetValue(key, out (Mesh, Vector3[]) value) && value.Item1 != null)
		{
			return value;
		}
		(Mesh, Vector3[]) tuple = Build(look.build, look.outfit, flag ? 2 : look.hairStyle, flag);
		Meshes[key] = tuple;
		return tuple;
	}

	private static BoneWeight W(int a)
	{
		return new BoneWeight
		{
			boneIndex0 = a,
			weight0 = 1f
		};
	}

	private static BoneWeight W(int a, int b, float wb)
	{
		if (wb <= 0.001f)
		{
			return W(a);
		}
		if (wb >= 0.999f)
		{
			return W(b);
		}
		return new BoneWeight
		{
			boneIndex0 = a,
			weight0 = 1f - wb,
			boneIndex1 = b,
			weight1 = wb
		};
	}

	private static void Loft(Kit k, List<(float y, float rx, float rz, float zOff, BoneWeight bw, int sub)> rings, int n, float x0, bool capBottom, bool capTop)
	{
		int[] array = null;
		for (int i = 0; i < rings.Count; i++)
		{
			(float, float, float, float, BoneWeight, int) tuple = rings[i];
			int[] array2 = new int[n];
			for (int j = 0; j < n; j++)
			{
				float f = (float)j * MathF.PI * 2f / (float)n;
				array2[j] = k.Add(new Vector3(x0 + Mathf.Cos(f) * tuple.Item2, tuple.Item1, tuple.Item4 + Mathf.Sin(f) * tuple.Item3), tuple.Item5);
			}
			if (array != null)
			{
				for (int l = 0; l < n; l++)
				{
					int num = (l + 1) % n;
					k.Quad(rings[i - 1].sub, array[l], array2[l], array2[num], array[num]);
				}
			}
			if (i == 0 && capBottom)
			{
				int a = k.Add(new Vector3(x0, tuple.Item1 - 0.02f, tuple.Item4), tuple.Item5);
				for (int m = 0; m < n; m++)
				{
					k.Tri(tuple.Item6, a, array2[m], array2[(m + 1) % n]);
				}
			}
			if (i == rings.Count - 1 && capTop)
			{
				int a2 = k.Add(new Vector3(x0, tuple.Item1 + 0.01f, tuple.Item4), tuple.Item5);
				for (int num2 = 0; num2 < n; num2++)
				{
					k.Tri(rings[Mathf.Max(0, i - 1)].sub, a2, array2[(num2 + 1) % n], array2[num2]);
				}
			}
			array = array2;
		}
	}

	private static void Tube(Kit k, Vector3 a, Vector3 b, float ra, float rb, int bone, int parentBone, int childBone, int s, int sEnd = -1, int n = 8, int segs = 4, float blendIn = 0.35f, float blendOut = 0.25f)
	{
		Vector3 normalized = (b - a).normalized;
		Vector3 normalized2 = Vector3.Cross(normalized, (Mathf.Abs(normalized.z) > 0.9f) ? Vector3.right : Vector3.forward).normalized;
		Vector3 normalized3 = Vector3.Cross(normalized2, normalized).normalized;
		int[] array = null;
		for (int i = 0; i <= segs; i++)
		{
			float num = (float)i / (float)segs;
			Vector3 vector = Vector3.Lerp(a, b, num);
			float num2 = Mathf.Lerp(ra, rb, num);
			BoneWeight bw = ((num <= 0.001f && parentBone >= 0) ? W(bone, parentBone, blendIn) : ((!(num >= 0.999f) || childBone < 0) ? W(bone) : W(bone, childBone, blendOut)));
			int[] array2 = new int[n];
			for (int j = 0; j < n; j++)
			{
				float f = (float)j * MathF.PI * 2f / (float)n;
				array2[j] = k.Add(vector + (normalized2 * Mathf.Cos(f) + normalized3 * Mathf.Sin(f)) * num2, bw);
			}
			if (array != null)
			{
				int s2 = ((sEnd >= 0 && num > 0.5f) ? sEnd : s);
				for (int l = 0; l < n; l++)
				{
					int num3 = (l + 1) % n;
					k.Quad(s2, array[l], array2[l], array2[num3], array[num3]);
				}
			}
			array = array2;
		}
		int a2 = k.Add(a, W(bone));
		int a3 = k.Add(b, (childBone >= 0) ? W(bone, childBone, blendOut) : W(bone));
		int num4 = k.v.Count - 2 - (segs + 1) * n;
		for (int m = 0; m < n; m++)
		{
			int num5 = (m + 1) % n;
			k.Tri(s, a2, num4 + m, num4 + num5);
			int num6 = num4 + segs * n;
			k.Tri((sEnd >= 0) ? sEnd : s, a3, num6 + num5, num6 + m);
		}
	}

	private static void Ellipsoid(Kit k, Vector3 c, Vector3 r, BoneWeight bw, int s, int lat = 9, int lon = 14, Func<Vector3, bool> keep = null)
	{
		int[,] array = new int[lat + 1, lon];
		for (int i = 0; i <= lat; i++)
		{
			float f = MathF.PI * (float)i / (float)lat;
			for (int j = 0; j < lon; j++)
			{
				float f2 = MathF.PI * 2f * (float)j / (float)lon;
				Vector3 p = c + new Vector3(Mathf.Sin(f) * Mathf.Cos(f2) * r.x, Mathf.Cos(f) * r.y, Mathf.Sin(f) * Mathf.Sin(f2) * r.z);
				array[i, j] = k.Add(p, bw);
			}
		}
		for (int l = 0; l < lat; l++)
		{
			for (int m = 0; m < lon; m++)
			{
				int num = (m + 1) % lon;
				int num2 = array[l, m];
				int num3 = array[l, num];
				int num4 = array[l + 1, num];
				int num5 = array[l + 1, m];
				if (keep == null || (keep(k.v[num2]) && keep(k.v[num3]) && keep(k.v[num4]) && keep(k.v[num5])))
				{
					k.Quad(s, num2, num3, num4, num5);
				}
			}
		}
	}

	private static void Box(Kit k, Vector3 c, Vector3 size, BoneWeight bw, int s, Quaternion? rot = null)
	{
		Quaternion q = rot ?? Quaternion.identity;
		Vector3 h = size * 0.5f;
		F(P(-1f, -1f, 1f), P(1f, -1f, 1f), P(1f, 1f, 1f), P(-1f, 1f, 1f));
		F(P(1f, -1f, -1f), P(-1f, -1f, -1f), P(-1f, 1f, -1f), P(1f, 1f, -1f));
		F(P(1f, -1f, 1f), P(1f, -1f, -1f), P(1f, 1f, -1f), P(1f, 1f, 1f));
		F(P(-1f, -1f, -1f), P(-1f, -1f, 1f), P(-1f, 1f, 1f), P(-1f, 1f, -1f));
		F(P(-1f, 1f, 1f), P(1f, 1f, 1f), P(1f, 1f, -1f), P(-1f, 1f, -1f));
		F(P(-1f, -1f, -1f), P(1f, -1f, -1f), P(1f, -1f, 1f), P(-1f, -1f, 1f));
		void F(Vector3 a, Vector3 b, Vector3 cc, Vector3 d)
		{
			int a2 = k.Add(a, bw);
			int b2 = k.Add(b, bw);
			int c2 = k.Add(cc, bw);
			int d2 = k.Add(d, bw);
			k.Quad(s, a2, b2, c2, d2);
		}
		Vector3 P(float x, float y, float z)
		{
			return c + q * new Vector3(x * h.x, y * h.y, z * h.z);
		}
	}

	private static (Mesh, Vector3[]) Build(HumanBuild build, Outfit outfit, int hairStyle, bool hat)
	{
		bool flag = build == HumanBuild.Female;
		bool flag2 = build == HumanBuild.Heavy;
		float num = (flag ? 1.66f : (flag2 ? 1.78f : 1.77f)) / 1.77f;
		float num2 = (flag ? 0.86f : (flag2 ? 1.12f : 1f));
		float num3 = (flag ? 1.07f : (flag2 ? 1.18f : 1f));
		float num4 = (flag2 ? 1.32f : (flag ? 0.9f : 1f));
		Vector3[] array = new Vector3[17]
		{
			new Vector3(0f, 0.95f * num, 0f),
			new Vector3(0f, 1.08f * num, 0f),
			new Vector3(0f, 1.27f * num, 0f),
			new Vector3(0f, 1.47f * num, -0.005f),
			new Vector3(0f, 1.56f * num, 0.005f),
			default(Vector3),
			default(Vector3),
			default(Vector3),
			default(Vector3),
			default(Vector3),
			default(Vector3),
			default(Vector3),
			default(Vector3),
			default(Vector3),
			default(Vector3),
			default(Vector3),
			default(Vector3)
		};
		float num5 = 0.185f * num2;
		array[5] = new Vector3(0f - num5, 1.42f * num, -0.01f);
		array[6] = new Vector3(0f - num5 - 0.035f, 1.14f * num, -0.025f);
		array[7] = new Vector3(0f - num5 - 0.05f, 0.885f * num, 0f);
		float num6 = 0.092f * num3;
		array[11] = new Vector3(0f - num6, 0.925f * num, 0f);
		array[12] = new Vector3(0f - num6 - 0.005f, 0.51f * num, 0.012f);
		array[13] = new Vector3(0f - num6 - 0.01f, 0.085f * num, -0.012f);
		for (int i = 0; i < 3; i++)
		{
			Vector3 vector = array[5 + i];
			array[8 + i] = new Vector3(0f - vector.x, vector.y, vector.z);
			Vector3 vector2 = array[11 + i];
			array[14 + i] = new Vector3(0f - vector2.x, vector2.y, vector2.z);
		}
		bool num7 = outfit != Outfit.Casual && outfit != Outfit.Dress && outfit != Outfit.Nurse && outfit != Outfit.Prisoner;
		bool flag3 = outfit == Outfit.Dress;
		bool flag4 = outfit == Outfit.Coat || outfit == Outfit.Doctor;
		int s = (num7 ? 1 : 0);
		Kit kit = new Kit();
		int item = (flag3 ? 1 : 2);
		List<(float, float, float, float, BoneWeight, int)> rings = new List<(float, float, float, float, BoneWeight, int)>
		{
			(0.8f * num, 0.13f * num3, 0.095f, 0f, W(0), item),
			(0.88f * num, 0.165f * num3, 0.11f * num4, 0.005f, W(0), item),
			(0.97f * num, 0.16f * num3, 0.11f * num4, 0.008f, W(0), item),
			(1.02f * num, 0.152f * Mathf.Lerp(1f, num3, 0.5f) * Mathf.Lerp(1f, num4, 0.4f), 0.105f * num4, 0.012f, W(0, 1, 0.5f), 1),
			(1.12f * num, 0.148f * num2 * Mathf.Lerp(1f, num4, 0.6f), 0.1f * num4, 0.015f * num4, W(1), 1),
			(1.22f * num, 0.165f * num2, 0.112f * Mathf.Lerp(1f, num4, 0.5f), 0.012f, W(1, 2, 0.5f), 1),
			(1.32f * num, (flag ? 0.165f : 0.18f) * num2, flag ? 0.125f : 0.118f, flag ? 0.02f : 0.01f, W(2), 1),
			(1.41f * num, 0.195f * num2, 0.1f, -0.005f, W(2), 1),
			(1.465f * num, 0.11f * num2, 0.07f, -0.01f, W(2, 3, 0.3f), 1)
		};
		Loft(kit, rings, 14, 0f, capBottom: true, capTop: true);
		Tube(kit, array[3] - new Vector3(0f, 0.03f, 0f), array[4] + new Vector3(0f, 0.05f, 0f), 0.052f * (flag2 ? 1.2f : 1f), 0.048f, 3, 2, 4, 0, -1, 10, 2, 0.4f, 0.5f);
		Vector3 hc = new Vector3(0f, array[4].y + 0.095f * num, 0.018f);
		Vector3 hr = new Vector3(0.081f, 0.112f * num, 0.098f) * (flag ? 0.96f : 1f);
		Ellipsoid(kit, hc, hr, W(4), 0, 10, 16);
		Box(kit, hc + new Vector3(0f, -0.012f, hr.z - 0.002f), new Vector3(0.024f, 0.045f, 0.03f), W(4), 0, Quaternion.Euler(12f, 0f, 0f));
		for (int j = -1; j <= 1; j += 2)
		{
			Box(kit, hc + new Vector3((float)j * 0.031f, 0.018f, hr.z - 0.014f), new Vector3(0.022f, 0.011f, 0.012f), W(4), 6);
			Box(kit, hc + new Vector3((float)j * 0.032f, 0.037f, hr.z - 0.01f), new Vector3(0.03f, 0.007f, 0.012f), W(4), 4);
			Box(kit, hc + new Vector3((float)j * (hr.x - 0.004f), 0f, 0f), new Vector3(0.018f, 0.05f, 0.032f), W(4), 0);
		}
		if (hairStyle != 2 || hat)
		{
			Vector3 r = hr * 1.07f;
			float fy = hc.y + hr.y * 0.42f;
			float by = hc.y - hr.y * 0.3f;
			Ellipsoid(kit, hc + new Vector3(0f, 0.008f, -0.006f), r, W(4), 4, 10, 16, (Vector3 vector9) => vector9.y >= Mathf.Lerp(by, fy, Mathf.InverseLerp(-0.06f, 0.06f, vector9.z - hc.z)));
		}
		else
		{
			Vector3 r2 = hr * 1.02f;
			Ellipsoid(kit, hc, r2, W(4), 4, 10, 16, (Vector3 vector9) => vector9.y >= hc.y + hr.y * 0.35f || (vector9.z < hc.z - 0.02f && vector9.y > hc.y - hr.y * 0.1f));
		}
		if (hairStyle == 1 && !hat)
		{
			Box(kit, new Vector3(0f, hc.y - 0.07f, hc.z - hr.z * 0.62f), new Vector3(hr.x * 1.9f, 0.24f, 0.07f), W(4), 4);
			for (int num8 = -1; num8 <= 1; num8 += 2)
			{
				Box(kit, new Vector3((float)num8 * hr.x * 0.95f, hc.y - 0.04f, hc.z - 0.02f), new Vector3(0.03f, 0.17f, 0.11f), W(4), 4);
			}
		}
		if (hairStyle == 3 && !hat)
		{
			Ellipsoid(kit, hc + new Vector3(0f, hr.y * 0.55f, (0f - hr.z) * 0.75f), Vector3.one * 0.045f, W(4), 4, 6, 10);
		}
		if (hat)
		{
			float num9 = hc.y + hr.y * 0.55f;
			List<(float, float, float, float, BoneWeight, int)> rings2 = new List<(float, float, float, float, BoneWeight, int)>
			{
				(num9, hr.x * 1.12f, hr.z * 1.1f, -0.004f, W(4), 1),
				(num9 + 0.07f, hr.x * 1.18f, hr.z * 1.2f, 0.004f, W(4), 1)
			};
			Loft(kit, rings2, 14, 0f, capBottom: false, capTop: true);
			Box(kit, new Vector3(0f, num9 + 0.005f, hc.z + hr.z + 0.035f), new Vector3(hr.x * 2.1f, 0.012f, 0.09f), W(4), (outfit == Outfit.Emt) ? 5 : 3, Quaternion.Euler(-8f, 0f, 0f));
			Box(kit, new Vector3(0f, num9 + 0.04f, hc.z + hr.z * 1.12f), new Vector3(0.035f, 0.035f, 0.01f), W(4), 5);
		}
		float num10 = (flag ? 0.046f : (flag2 ? 0.062f : 0.052f));
		float num11 = num10 * 0.8f;
		for (int num12 = 0; num12 < 2; num12++)
		{
			int num13 = ((num12 == 0) ? 5 : 8);
			Vector3 vector3 = array[num13];
			Vector3 vector4 = array[num13 + 1];
			Vector3 vector5 = array[num13 + 2];
			Tube(kit, vector3 + new Vector3(0f, 0.035f, 0f), vector4, num10, num10 * 0.84f, num13, 2, num13 + 1, 1, -1, 9, 4, 0.45f, 0.3f);
			Tube(kit, vector4, vector5, num11, num11 * 0.78f, num13 + 1, num13, num13 + 2, s, -1, 8, 3, 0.3f, 0.3f);
			float num14 = ((num12 == 0) ? (-1f) : 1f);
			Vector3 c = vector5 + new Vector3(num14 * 0.006f, -0.075f * num, 0.008f);
			Box(kit, c, new Vector3(0.032f, 0.105f * num, 0.082f), W(num13 + 2), 0, Quaternion.Euler(0f, 0f, num14 * -4f));
			Box(kit, vector5 + new Vector3(num14 * 0.01f, -0.035f, 0.045f), new Vector3(0.025f, 0.06f, 0.025f), W(num13 + 2), 0, Quaternion.Euler(-25f, 0f, 0f));
		}
		float num15 = (flag ? 0.085f : (flag2 ? 0.1f : 0.084f)) * num3;
		float num16 = num15 * 0.62f;
		for (int num17 = 0; num17 < 2; num17++)
		{
			int num18 = ((num17 == 0) ? 11 : 14);
			Vector3 vector6 = array[num18];
			Vector3 vector7 = array[num18 + 1];
			Vector3 vector8 = array[num18 + 2];
			int s2 = ((!flag3) ? 2 : 0);
			int s3 = ((!flag3) ? 2 : 0);
			Tube(kit, vector6 + new Vector3(0f, 0.04f, 0f), vector7, num15, num15 * 0.66f, num18, 0, num18 + 1, s2, -1, 10, 4, 0.35f, 0.3f);
			Tube(kit, vector7, vector8 + new Vector3(0f, 0.02f, 0f), num16, num16 * 0.7f, num18 + 1, num18, num18 + 2, s3, -1, 9, 4, 0.3f);
			Box(kit, new Vector3(vector8.x, 0.045f, vector8.z + 0.045f), new Vector3(0.095f, 0.09f, 0.26f), W(num18 + 2), 3);
			Box(kit, new Vector3(vector8.x, 0.004f, vector8.z + 0.045f), new Vector3(0.1f, 0.012f, 0.27f), W(num18 + 2), 3);
		}
		if (flag3 || flag4)
		{
			float a = (flag3 ? 1f : 1.02f) * num;
			float b = (flag3 ? 0.56f : 0.52f) * num;
			int num19 = 16;
			int[] array2 = null;
			for (int num20 = 0; num20 <= 3; num20++)
			{
				float num21 = (float)num20 / 3f;
				float y = Mathf.Lerp(a, b, num21);
				float num22 = Mathf.Lerp(0.16f * num3 + 0.01f, (flag3 ? 0.24f : 0.2f) * num3, num21);
				float num23 = Mathf.Lerp(0.115f, flag3 ? 0.2f : 0.16f, num21);
				int[] array3 = new int[num19];
				for (int num24 = 0; num24 < num19; num24++)
				{
					float f = (float)num24 * MathF.PI * 2f / (float)num19;
					Vector3 p = new Vector3(Mathf.Cos(f) * num22, y, 0.01f + Mathf.Sin(f) * num23);
					int b2 = ((p.x < 0f) ? 11 : 14);
					float wb = num21 * 0.55f * Mathf.Clamp01(Mathf.Abs(p.x) / num22 * 1.4f);
					array3[num24] = kit.Add(p, W(0, b2, wb));
				}
				if (array2 != null)
				{
					for (int num25 = 0; num25 < num19; num25++)
					{
						int num26 = (num25 + 1) % num19;
						kit.Quad(1, array2[num25], array2[num26], array3[num26], array3[num25]);
						kit.Quad(1, array2[num25], array3[num25], array3[num26], array2[num26]);
					}
				}
				array2 = array3;
			}
		}
		if (outfit == Outfit.Hoodie)
		{
			Ellipsoid(kit, new Vector3(0f, 1.47f * num, -0.075f), new Vector3(0.11f, 0.07f, 0.06f), W(2), 1, 6, 12);
		}
		if (outfit == Outfit.Suit || outfit == Outfit.Receptionist)
		{
			Box(kit, new Vector3(0f, 1.27f * num, 0.118f * Mathf.Lerp(1f, num4, 0.5f)), new Vector3(0.028f, 0.2f, 0.012f), W(2), 5, Quaternion.Euler(-6f, 0f, 0f));
		}
		if (outfit == Outfit.Croupier)
		{
			Box(kit, new Vector3(0f, 1.2f * num, 0.1f), new Vector3(0.24f * num2, 0.28f, 0.03f), W(1, 2, 0.5f), 5);
			Box(kit, new Vector3(0f, 1.445f * num, 0.075f), new Vector3(0.07f, 0.025f, 0.02f), W(2), 5);
		}
		if (outfit == Outfit.Police || outfit == Outfit.Guard)
		{
			Box(kit, new Vector3(-0.08f * num2, 1.33f * num, 0.12f), new Vector3(0.045f, 0.055f, 0.012f), W(2), 5);
			List<(float, float, float, float, BoneWeight, int)> rings3 = new List<(float, float, float, float, BoneWeight, int)>
			{
				(0.97f * num, 0.168f * num3, 0.118f * num4, 0.008f, W(0), 3),
				(1.02f * num, 0.16f * num3, 0.112f * num4, 0.012f, W(0), 3)
			};
			Loft(kit, rings3, 14, 0f, capBottom: false, capTop: false);
			for (int num27 = -1; num27 <= 1; num27 += 2)
			{
				Box(kit, new Vector3((float)num27 * 0.33f * num2 * 0.5f, 1.4f * num, 0f), new Vector3(0.07f, 0.02f, 0.14f), W(2), 5);
			}
		}
		if (outfit == Outfit.Emt || outfit == Outfit.Worker)
		{
			List<(float, float, float, float, BoneWeight, int)> rings4 = new List<(float, float, float, float, BoneWeight, int)>
			{
				(1.18f * num, 0.168f * num2 * Mathf.Lerp(1f, num4, 0.6f) + 0.004f, 0.118f * Mathf.Lerp(1f, num4, 0.5f), 0.014f, W(1, 2, 0.3f), 5),
				(1.23f * num, 0.17f * num2 + 0.004f, 0.12f * Mathf.Lerp(1f, num4, 0.5f), 0.012f, W(1, 2, 0.5f), 5)
			};
			Loft(kit, rings4, 14, 0f, capBottom: false, capTop: false);
			if (outfit == Outfit.Emt)
			{
				Box(kit, new Vector3(0f, 1.32f * num, -0.125f), new Vector3(0.12f, 0.12f, 0.01f), W(2), 5);
			}
		}
		if (outfit == Outfit.Doctor)
		{
			Box(kit, new Vector3(0.09f * num2, 1.34f * num, 0.122f), new Vector3(0.05f, 0.03f, 0.01f), W(2), 5);
		}
		if (outfit == Outfit.Jacket)
		{
			List<(float, float, float, float, BoneWeight, int)> rings5 = new List<(float, float, float, float, BoneWeight, int)>
			{
				(1.43f * num, 0.14f * num2, 0.095f, -0.01f, W(2), 1),
				(1.5f * num, 0.085f, 0.07f, -0.015f, W(2, 3, 0.4f), 1)
			};
			Loft(kit, rings5, 12, 0f, capBottom: false, capTop: false);
		}
		Mesh mesh = new Mesh
		{
			name = $"Human {build} {outfit} h{hairStyle}",
			hideFlags = HideFlags.DontSave
		};
		mesh.SetVertices(kit.v);
		mesh.subMeshCount = 7;
		for (int num28 = 0; num28 < 7; num28++)
		{
			mesh.SetTriangles(kit.sub[num28], num28, calculateBounds: false);
		}
		mesh.boneWeights = kit.w.ToArray();
		Matrix4x4[] array4 = new Matrix4x4[17];
		for (int num29 = 0; num29 < 17; num29++)
		{
			array4[num29] = Matrix4x4.Translate(-array[num29]);
		}
		mesh.bindposes = array4;
		mesh.RecalculateNormals();
		mesh.RecalculateBounds();
		mesh.UploadMeshData(markNoLongerReadable: false);
		return (mesh, array);
	}
}
