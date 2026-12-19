using System;
using System.Collections.Generic;
using Bounties;
using Characters;
using Devices;
using Districts;
using GameHUD;
using GameMenu;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Story;

public static class CineKit
{
	public class Flicker : MonoBehaviour
	{
		public Light light;

		public float baseIntensity = 3f;

		public float amount = 0.4f;

		public float speed = 7f;

		public Transform[] flames;

		private Vector3[] _rest;

		private Quaternion[] _tilt;

		private float _seed;

		private void Start()
		{
			_seed = UnityEngine.Random.value * 100f;
			if (flames == null)
			{
				return;
			}
			_rest = new Vector3[flames.Length];
			_tilt = new Quaternion[flames.Length];
			for (int i = 0; i < flames.Length; i++)
			{
				if (flames[i] != null)
				{
					_rest[i] = flames[i].localScale;
					_tilt[i] = flames[i].localRotation;
				}
			}
		}

		private void Update()
		{
			float num = Time.unscaledTime * speed + _seed;
			float num2 = Mathf.PerlinNoise(num, _seed) * 0.7f + Mathf.PerlinNoise(num * 2.3f, _seed + 7f) * 0.3f;
			if (light != null)
			{
				light.intensity = baseIntensity * (1f - amount + amount * 2f * num2);
			}
			if (flames == null || _rest == null)
			{
				return;
			}
			for (int i = 0; i < flames.Length; i++)
			{
				if (!(flames[i] == null))
				{
					float num3 = Mathf.PerlinNoise(num * 1.4f + (float)i * 3.1f, _seed + (float)i);
					float num4 = (Mathf.PerlinNoise(num * 0.8f + (float)i, _seed - (float)i) - 0.5f) * 16f;
					flames[i].localScale = Vector3.Scale(_rest[i], new Vector3(1.1f - 0.2f * num3, 0.65f + 0.7f * num3, 1.1f - 0.2f * num3));
					flames[i].localRotation = _tilt[i] * Quaternion.Euler(num4, 0f, num4 * 0.6f);
				}
			}
		}
	}

	private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();

	private static uint _noise = 22222u;

	private static float _roadLp;

	public static AudioClip Drone => Make("Drone", 12f, delegate(float t)
	{
		float num = 0.75f + 0.25f * Mathf.Sin(t * MathF.PI * 2f / 6f);
		float num2 = 0f;
		float[] array = new float[5] { 55f, 65.4f, 82.4f, 110f, 130.8f };
		for (int i = 0; i < array.Length; i++)
		{
			float num3 = 1f + 0.003f * Mathf.Sin(t * (0.3f + (float)i * 0.11f));
			num2 += Mathf.Sin(t * array[i] * num3 * MathF.PI * 2f) * ((i == 0) ? 0.32f : 0.16f);
			num2 += Mathf.Sin(t * array[i] * 2.003f * MathF.PI * 2f) * 0.04f;
		}
		return num2 * num * 0.32f;
	}, loop: true);

	public static AudioClip Boom => Make("Boom", 3.2f, delegate(float t)
	{
		float num = Mathf.Exp((0f - t) * 1.6f);
		float num2 = 46f * Mathf.Exp((0f - t) * 0.8f) + 28f;
		float num3 = Mathf.Sin(t * num2 * MathF.PI * 2f) * num;
		float num4 = Noise() * Mathf.Exp((0f - t) * 6f) * 0.25f;
		return Mathf.Clamp((num3 * 0.9f + num4) * 0.8f, -1f, 1f);
	});

	public static AudioClip Crash => Make("Crash", 2.6f, delegate(float t)
	{
		float num = Mathf.Exp((0f - t) * 2.2f);
		float num2 = Noise() * num;
		float num3 = (Mathf.Sin(t * 410f * MathF.PI * 2f) + Mathf.Sin(t * 677f * MathF.PI * 2f) * 0.7f + Mathf.Sin(t * 1130f * MathF.PI * 2f) * 0.4f) * Mathf.Exp((0f - t) * 3.5f) * 0.35f;
		float num4 = Mathf.Sin(t * 50f * MathF.PI * 2f) * Mathf.Exp((0f - t) * 5f);
		float num5 = ((t > 0.15f) ? (Noise() * Mathf.Exp((0f - (t - 0.15f)) * 5f) * 0.3f * ((Mathf.Sin(t * 5300f) > 0.6f) ? 1f : 0.2f)) : 0f);
		return Mathf.Clamp(num2 * 0.6f + num3 + num4 * 0.8f + num5, -1f, 1f) * 0.85f;
	});

	public static AudioClip Beep => Make("Beep", 0.16f, (float t) => Mathf.Sin(t * 1000f * MathF.PI * 2f) * Mathf.Clamp01(t / 0.005f) * Mathf.Clamp01((0.16f - t) / 0.03f) * 0.35f);

	public static AudioClip Horn => Make("Horn", 1.6f, delegate(float t)
	{
		float num = Mathf.Clamp01(t / 1.2f);
		num *= num;
		return (Mathf.Sign(Mathf.Sin(t * 311f * MathF.PI * 2f)) * 0.5f + Mathf.Sign(Mathf.Sin(t * 370f * MathF.PI * 2f)) * 0.5f) * num * 0.32f;
	});

	public static AudioClip Chime => Make("Chime", 0.9f, delegate(float t)
	{
		float num = Mathf.Sin(t * 880f * MathF.PI * 2f) * Mathf.Exp((0f - t) * 6f);
		float num2 = ((t > 0.12f) ? (Mathf.Sin(t * 1318.5f * MathF.PI * 2f) * Mathf.Exp((0f - (t - 0.12f)) * 5f)) : 0f);
		return (num + num2) * 0.25f;
	});

	public static AudioClip Road => Make("Road", 4f, delegate(float t)
	{
		float num = Noise();
		_roadLp += (num - _roadLp) * 0.02f;
		return _roadLp * 1.4f + Mathf.Sin(t * 38f * MathF.PI * 2f) * 0.05f;
	}, loop: true);

	private static GameObject Prim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 size, Material m, Quaternion? rot, bool shadows)
	{
		GameObject gameObject = GameObject.CreatePrimitive(type);
		Collider component = gameObject.GetComponent<Collider>();
		if (component != null)
		{
			component.enabled = false;
			UnityEngine.Object.Destroy(component);
		}
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.localPosition = localPos;
		gameObject.transform.localRotation = rot ?? Quaternion.identity;
		gameObject.transform.localScale = size;
		MeshRenderer component2 = gameObject.GetComponent<MeshRenderer>();
		component2.sharedMaterial = m;
		component2.shadowCastingMode = (shadows ? ShadowCastingMode.On : ShadowCastingMode.Off);
		return gameObject;
	}

	public static GameObject Box(Transform parent, Vector3 localPos, Vector3 size, Material m, Quaternion? rot = null, bool shadows = true)
	{
		return Prim(PrimitiveType.Cube, parent, localPos, size, m, rot, shadows);
	}

	public static GameObject Ball(Transform parent, Vector3 localPos, float diameter, Material m, bool shadows = false)
	{
		return Prim(PrimitiveType.Sphere, parent, localPos, Vector3.one * diameter, m, null, shadows);
	}

	public static GameObject Pillar(Transform parent, Vector3 localPos, float diameter, float height, Material m, bool shadows = true)
	{
		return Prim(PrimitiveType.Cylinder, parent, localPos + Vector3.up * (height * 0.5f), new Vector3(diameter, height * 0.5f, diameter), m, null, shadows);
	}

	public static GameObject Panel(Transform parent, Vector3 localPos, Vector2 size, Vector3 facing, Material m)
	{
		return Prim(PrimitiveType.Quad, parent, localPos, new Vector3(size.x, size.y, 1f), m, Quaternion.LookRotation(-facing, Vector3.up), shadows: false);
	}

	public static Material Lit(Color c, float metallic = 0f, float smooth = 0.35f)
	{
		return DistrictMaterials.Lit(c, metallic, smooth);
	}

	public static Material Glow(Color c, float intensity = 4f)
	{
		return DistrictMaterials.Glow(c, intensity);
	}

	public static Material Holo(Color c, float intensity = 1.6f)
	{
		return DistrictMaterials.Hologram(c, intensity);
	}

	public static Light Point(Transform parent, Vector3 localPos, Color c, float intensity, float range, bool shadows = false)
	{
		GameObject gameObject = new GameObject("Light");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.localPosition = localPos;
		Light light = gameObject.AddComponent<Light>();
		light.type = LightType.Point;
		light.color = c;
		light.intensity = intensity;
		light.range = range;
		light.shadows = (shadows ? LightShadows.Soft : LightShadows.None);
		return light;
	}

	public static Light Spot(Transform parent, Vector3 localPos, Vector3 localDir, Color c, float intensity, float range, float angle, bool shadows = true)
	{
		GameObject gameObject = new GameObject("Spot");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.localPosition = localPos;
		gameObject.transform.localRotation = Quaternion.LookRotation(localDir.normalized, (Mathf.Abs(localDir.normalized.y) > 0.95f) ? Vector3.forward : Vector3.up);
		Light light = gameObject.AddComponent<Light>();
		light.type = LightType.Spot;
		light.color = c;
		light.intensity = intensity;
		light.range = range;
		light.spotAngle = angle;
		light.innerSpotAngle = angle * 0.55f;
		light.shadows = (shadows ? LightShadows.Soft : LightShadows.None);
		return light;
	}

	public static Light SpotAt(Transform parent, Vector3 localPos, Vector3 localTarget, Color c, float lux, float angle, bool shadows = false)
	{
		float num = Mathf.Max(0.5f, Vector3.Distance(localPos, localTarget));
		return Spot(parent, localPos, localTarget - localPos, c, lux * num * num, num * 2f, angle, shadows);
	}

	public static Light PointAt(Transform parent, Vector3 localPos, Color c, float lux, float distance, bool shadows = false)
	{
		float num = Mathf.Max(0.3f, distance);
		return Point(parent, localPos, c, lux * num * num, num * 2.2f, shadows);
	}

	public static Flicker Fire(Transform parent, Vector3 localPos, float size, float power = 3f)
	{
		GameObject gameObject = new GameObject("Fire");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.localPosition = localPos;
		Material m = Glow(new Color(1f, 0.26f, 0.04f), 2.2f);
		Material m2 = Glow(new Color(1f, 0.6f, 0.16f), 2.6f);
		List<Transform> list = new List<Transform>();
		int num = ((size < 0.4f) ? 3 : 6);
		for (int i = 0; i < num; i++)
		{
			float f = ((float)i / (float)num + UnityEngine.Random.value * 0.15f) * MathF.PI * 2f;
			float num2 = ((i == 0) ? 0f : (size * (0.14f + UnityEngine.Random.value * 0.14f)));
			float num3 = size * ((i == 0) ? 1f : (0.45f + UnityEngine.Random.value * 0.45f));
			float num4 = size * (0.15f + UnityEngine.Random.value * 0.1f);
			Transform transform = Ball(gameObject.transform, new Vector3(Mathf.Cos(f) * num2, num3 * 0.45f, Mathf.Sin(f) * num2), 1f, m).transform;
			transform.localScale = new Vector3(num4, num3, num4);
			transform.localRotation = Quaternion.Euler((UnityEngine.Random.value - 0.5f) * 22f, 0f, (UnityEngine.Random.value - 0.5f) * 22f);
			list.Add(transform);
		}
		for (int j = 0; j < 2; j++)
		{
			float num5 = size * (0.42f - (float)j * 0.12f);
			Transform transform2 = Ball(gameObject.transform, new Vector3((UnityEngine.Random.value - 0.5f) * size * 0.1f, num5 * 0.45f, (UnityEngine.Random.value - 0.5f) * size * 0.1f), 1f, m2).transform;
			transform2.localScale = new Vector3(size * 0.11f, num5, size * 0.11f);
			list.Add(transform2);
		}
		Ball(gameObject.transform, Vector3.up * size * 0.02f, 1f, Glow(new Color(1f, 0.2f, 0.04f), 1.4f)).transform.localScale = new Vector3(size * 0.85f, size * 0.07f, size * 0.85f);
		Light light = PointAt(gameObject.transform, Vector3.up * Mathf.Max(size * 0.6f, 0.35f), new Color(1f, 0.5f, 0.18f), power * 0.8f, 2f);
		light.range = Mathf.Max(light.range, 4f + size * 8f);
		Flicker flicker = gameObject.AddComponent<Flicker>();
		flicker.light = light;
		flicker.baseIntensity = light.intensity;
		flicker.flames = list.ToArray();
		return flicker;
	}

	public static Text Text3D(Transform parent, Vector3 localPos, Vector3 facing, string text, float height, Color color, Font font = null, float width = 4f, TextAnchor align = TextAnchor.MiddleCenter, int lines = 1)
	{
		GameObject gameObject = new GameObject("Text");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.localPosition = localPos;
		gameObject.transform.localRotation = Quaternion.LookRotation(facing, Vector3.up);
		gameObject.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
		RectTransform obj = (RectTransform)gameObject.transform;
		obj.sizeDelta = new Vector2(width * 100f, height * 100f * 1.3f * (float)Mathf.Max(1, lines));
		obj.localScale = Vector3.one / 100f;
		int num = Mathf.Max(1, Mathf.RoundToInt(height * 100f));
		gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = Mathf.Clamp(Mathf.Ceil(64f / (float)num), 1f, 64f);
		Text text2 = DeviceUI.Text(obj, text, (font != null) ? font : DeviceFonts.Display, num, color, align, wrap: true, "Label");
		text2.rectTransform.FillParent();
		text2.verticalOverflow = VerticalWrapMode.Overflow;
		return text2;
	}

	public static GameObject TeddyBear(Transform parent, Vector3 localPos, Quaternion localRot, float height = 0.24f)
	{
		GameObject gameObject = new GameObject("Teddy Bear");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.localPosition = localPos;
		gameObject.transform.localRotation = localRot;
		ItemDefinition item = SaveSystem.FindItem("Trinket_TeddyBear");
		ItemModel itemModel = ItemModels.Get(ItemIconShape.TeddyBear);
		if (itemModel == null || itemModel.body == null)
		{
			return gameObject;
		}
		GameObject gameObject2 = new GameObject("Model");
		gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
		gameObject2.transform.localScale = Vector3.one * (height / Mathf.Max(0.05f, itemModel.bounds.max.y));
		gameObject2.AddComponent<MeshFilter>().sharedMesh = itemModel.body;
		MeshRenderer meshRenderer = gameObject2.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterials = ItemModels.Materials(item, itemModel.bodySlots);
		meshRenderer.shadowCastingMode = ShadowCastingMode.On;
		return gameObject;
	}

	public static BountyRig Person(Transform parent, Vector3 localPos, float yaw, HumanLook look, string name = "Person", float scale = 1f)
	{
		Transform transform = new GameObject(name).transform;
		transform.SetParent(parent, worldPositionStays: false);
		transform.localPosition = localPos;
		transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
		transform.localScale = Vector3.one * scale;
		BountyRig bountyRig = HumanFactory.Create(look, transform);
		if (bountyRig != null)
		{
			bountyRig.AlwaysPose = true;
		}
		return bountyRig;
	}

	public static BountyRig Hero(Transform parent, Vector3 localPos, float yaw, CharacterDefinition def, string name = "You")
	{
		Transform transform = new GameObject(name).transform;
		transform.SetParent(parent, worldPositionStays: false);
		transform.localPosition = localPos;
		transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
		BountyRig bountyRig = CharacterModels.Spawn(def, transform);
		if (bountyRig != null)
		{
			bountyRig.AlwaysPose = true;
		}
		return bountyRig;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Clips.Clear();
	}

	private static AudioClip Make(string name, float seconds, Func<float, float> f, bool loop = false)
	{
		if (Clips.TryGetValue(name, out var value) && value != null)
		{
			return value;
		}
		int num = Mathf.CeilToInt(seconds * 44100f);
		float[] array = new float[num];
		for (int i = 0; i < num; i++)
		{
			array[i] = f((float)i / 44100f);
		}
		if (loop)
		{
			int num2 = Mathf.Min(num / 8, 11025);
			for (int j = 0; j < num2; j++)
			{
				float num3 = (float)j / (float)num2;
				array[j] = array[j] * num3 + array[num - num2 + j] * (1f - num3);
			}
			Array.Resize(ref array, num - num2);
			num -= num2;
		}
		value = AudioClip.Create("Cine " + name, num, 1, 44100, stream: false);
		value.SetData(array, 0);
		Clips[name] = value;
		return value;
	}

	private static float Noise()
	{
		_noise ^= _noise << 13;
		_noise ^= _noise >> 17;
		_noise ^= _noise << 5;
		return (float)(_noise & 0xFFFFFF) / 16777215f * 2f - 1f;
	}
}
