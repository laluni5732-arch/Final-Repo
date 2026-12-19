using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity;

public class CityAmbientAnimator : MonoBehaviour
{
	private class Anim
	{
		public Material mat;

		public int prop;

		public Color baseColor;

		public Vector4 baseST;

		public int kind;

		public int index;

		public float seed;
	}

	public CityMaterialLibrary library;

	[Tooltip("Renderers under this root get the animated material clones. Defaults to this transform.")]
	public Transform cityRoot;

	[Range(0f, 3f)]
	public float tickerSpeed = 0.25f;

	[Range(0f, 1f)]
	public float flickerAmount = 1f;

	[Tooltip("Billboards shine steadily (real LED screens) instead of pulsing and glitching.")]
	public bool steadyScreens;

	private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

	private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

	private static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");

	private readonly List<Anim> _anims = new List<Anim>();

	private void Start()
	{
		if (library == null)
		{
			return;
		}
		Dictionary<Material, Material> map = new Dictionary<Material, Material>();
		Register(library.blinkRed, 0, BaseColor);
		Register(library.neonFlicker, 1, BaseColor);
		Register(library.billboards, 2, EmissionColor);
		Register(library.tickers, 3, BaseColor);
		Register(library.holograms, 4, BaseColor);
		Renderer[] componentsInChildren = ((cityRoot != null) ? cityRoot : base.transform).GetComponentsInChildren<Renderer>(includeInactive: true);
		foreach (Renderer renderer in componentsInChildren)
		{
			Material[] sharedMaterials = renderer.sharedMaterials;
			bool flag = false;
			for (int j = 0; j < sharedMaterials.Length; j++)
			{
				if (sharedMaterials[j] != null && map.TryGetValue(sharedMaterials[j], out var value))
				{
					sharedMaterials[j] = value;
					flag = true;
				}
			}
			if (flag)
			{
				renderer.sharedMaterials = sharedMaterials;
			}
		}
		void Register(Material[] mats, int kind, int prop)
		{
			if (mats != null)
			{
				for (int k = 0; k < mats.Length; k++)
				{
					Material material = mats[k];
					if (!(material == null) && !map.ContainsKey(material))
					{
						Material material2 = new Material(material)
						{
							name = material.name + " (Animated)"
						};
						map[material] = material2;
						_anims.Add(new Anim
						{
							mat = material2,
							prop = prop,
							baseColor = material2.GetColor(prop),
							baseST = (material2.HasProperty(BaseMapST) ? material2.GetVector(BaseMapST) : new Vector4(1f, 1f, 0f, 0f)),
							kind = kind,
							index = k,
							seed = Random.value * 100f
						});
					}
				}
			}
		}
	}

	private void OnDestroy()
	{
		foreach (Anim anim in _anims)
		{
			if (anim.mat != null)
			{
				Object.Destroy(anim.mat);
			}
		}
		_anims.Clear();
	}

	private void Update()
	{
		float time = Time.time;
		foreach (Anim anim in _anims)
		{
			switch (anim.kind)
			{
			case 0:
			{
				float num3 = ((Mathf.Repeat(time / 1.5f + (float)anim.index / 3f, 1f) < 0.12f) ? 1f : 0.03f);
				anim.mat.SetColor(anim.prop, anim.baseColor * num3);
				break;
			}
			case 1:
			{
				float num4 = Mathf.PerlinNoise(anim.seed, time * 0.35f);
				float b2 = 1f;
				if (num4 > 0.62f)
				{
					b2 = ((Mathf.PerlinNoise(anim.seed + 10f, time * 25f) > 0.45f) ? 1f : 0.08f);
				}
				b2 = Mathf.Lerp(1f, b2, flickerAmount);
				anim.mat.SetColor(anim.prop, anim.baseColor * b2);
				break;
			}
			case 2:
			{
				if (steadyScreens)
				{
					break;
				}
				float b;
				if (anim.index == 0)
				{
					b = 0.85f + 0.15f * Mathf.Sin(time * 2.1f);
				}
				else if (anim.index == 1)
				{
					float num2 = Mathf.PerlinNoise(anim.seed, time * 3f);
					b = ((num2 > 0.7f) ? Random.Range(0.2f, 1.4f) : 1f);
					Vector4 baseST2 = anim.baseST;
					if (num2 > 0.72f)
					{
						baseST2.z += Random.Range(-0.004f, 0.004f);
					}
					anim.mat.SetVector(BaseMapST, baseST2);
				}
				else
				{
					b = 0.6f + 0.4f * Mathf.Sin(time * 0.7f + anim.seed);
				}
				anim.mat.SetColor(anim.prop, anim.baseColor * Mathf.Lerp(1f, b, flickerAmount));
				break;
			}
			case 3:
			{
				Vector4 baseST3 = anim.baseST;
				baseST3.z = Mathf.Repeat(baseST3.z + time * tickerSpeed * ((anim.index % 2 == 0) ? 1f : (-0.7f)), 1f);
				anim.mat.SetVector(BaseMapST, baseST3);
				break;
			}
			case 4:
			{
				Vector4 baseST = anim.baseST;
				baseST.w = Mathf.Repeat(time * 0.15f, 1f);
				anim.mat.SetVector(BaseMapST, baseST);
				float num = 0.8f + 0.2f * Mathf.PerlinNoise(anim.seed, time * 6f);
				if (Mathf.PerlinNoise(anim.seed + 3f, time * 0.5f) > 0.75f)
				{
					num *= Random.Range(0.3f, 1f);
				}
				Color value = anim.baseColor * num;
				value.a = anim.baseColor.a;
				anim.mat.SetColor(anim.prop, value);
				break;
			}
			}
		}
	}
}
