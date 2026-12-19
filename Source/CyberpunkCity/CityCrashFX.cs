using System;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity;

public static class CityCrashFX
{
	private sealed class FadeOut : MonoBehaviour
	{
		private float _t;

		private float _stopAt;

		private ParticleSystem _ps;

		private AudioSource _a;

		public void Begin(float seconds, ParticleSystem ps)
		{
			_stopAt = seconds;
			_ps = ps;
			_a = GetComponent<AudioSource>();
		}

		private void Update()
		{
			_t += Time.deltaTime;
			if (_a != null && _t > _stopAt - 1.5f)
			{
				_a.volume = Mathf.MoveTowards(_a.volume, 0f, Time.deltaTime * 0.4f);
			}
			if (_t >= _stopAt && _ps != null && _ps.isEmitting)
			{
				_ps.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmitting);
			}
			if (_t >= _stopAt + 2.5f)
			{
				UnityEngine.Object.Destroy(base.gameObject);
			}
		}
	}

	private static ParticleSystem _sparks;

	private static ParticleSystem _debris;

	private static Material _sparkMat;

	private static Material _debrisMat;

	private static Material _smokeMat;

	private static Material _waterMat;

	private static Transform _root;

	private static AudioClip _crunch;

	private static AudioClip _clang;

	private static AudioClip _thump;

	private static AudioClip _hiss;

	private static AudioClip _shatter;

	private static AudioClip _scrape;

	public static AudioClip ScrapeLoop
	{
		get
		{
			if (!(_scrape != null))
			{
				return _scrape = MakeScrape();
			}
			return _scrape;
		}
	}

	public static Material SmokeMaterial
	{
		get
		{
			Ensure();
			return _smokeMat;
		}
	}

	private static AudioClip Crunch
	{
		get
		{
			if (!(_crunch != null))
			{
				return _crunch = MakeHit(0);
			}
			return _crunch;
		}
	}

	private static AudioClip Clang
	{
		get
		{
			if (!(_clang != null))
			{
				return _clang = MakeHit(1);
			}
			return _clang;
		}
	}

	private static AudioClip Thump
	{
		get
		{
			if (!(_thump != null))
			{
				return _thump = MakeHit(2);
			}
			return _thump;
		}
	}

	private static AudioClip Hiss
	{
		get
		{
			if (!(_hiss != null))
			{
				return _hiss = MakeHiss();
			}
			return _hiss;
		}
	}

	private static AudioClip Shatter
	{
		get
		{
			if (!(_shatter != null))
			{
				return _shatter = MakeShatter();
			}
			return _shatter;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_sparks = (_debris = null);
		_sparkMat = (_debrisMat = (_smokeMat = (_waterMat = null)));
		_root = null;
		_crunch = (_clang = (_thump = (_hiss = (_shatter = (_scrape = null)))));
	}

	public static void Sparks(Vector3 at, Vector3 dir, int count = 24)
	{
		if (Ensure())
		{
			if (dir.sqrMagnitude < 0.0001f)
			{
				dir = Vector3.up;
			}
			dir.Normalize();
			for (int i = 0; i < count; i++)
			{
				Vector3 velocity = dir * UnityEngine.Random.Range(2f, 7f) + UnityEngine.Random.insideUnitSphere * 4f + Vector3.up * UnityEngine.Random.Range(1f, 4f);
				_sparks.Emit(new ParticleSystem.EmitParams
				{
					position = at + UnityEngine.Random.insideUnitSphere * 0.08f,
					velocity = velocity,
					startSize = UnityEngine.Random.Range(0.025f, 0.05f),
					startLifetime = UnityEngine.Random.Range(0.25f, 0.7f),
					startColor = Color.Lerp(new Color(1f, 0.55f, 0.15f), new Color(1f, 0.92f, 0.6f), UnityEngine.Random.value)
				}, 1);
			}
		}
	}

	public static void Debris(Vector3 at, Vector3 vel, int count, Color tint)
	{
		if (!Ensure())
		{
			return;
		}
		for (int i = 0; i < count; i++)
		{
			Color color = Color.Lerp(tint, new Color(0.08f, 0.08f, 0.09f), UnityEngine.Random.value * 0.6f);
			if (UnityEngine.Random.value < 0.25f)
			{
				color = new Color(0.65f, 0.75f, 0.8f, 0.9f);
			}
			_debris.Emit(new ParticleSystem.EmitParams
			{
				position = at + UnityEngine.Random.insideUnitSphere * 0.25f,
				velocity = vel * UnityEngine.Random.Range(0.3f, 0.8f) + UnityEngine.Random.insideUnitSphere * 3f + Vector3.up * UnityEngine.Random.Range(1f, 3.5f),
				startSize = UnityEngine.Random.Range(0.04f, 0.12f),
				startLifetime = UnityEngine.Random.Range(0.8f, 1.6f),
				rotation = UnityEngine.Random.Range(0f, 360f),
				angularVelocity = UnityEngine.Random.Range(-720f, 720f),
				startColor = color
			}, 1);
		}
	}

	public static void Glass(Vector3 at, Vector3 vel)
	{
		if (Ensure())
		{
			for (int i = 0; i < 46; i++)
			{
				_debris.Emit(new ParticleSystem.EmitParams
				{
					position = at + UnityEngine.Random.insideUnitSphere * 0.45f,
					velocity = vel * UnityEngine.Random.Range(0.4f, 0.9f) + UnityEngine.Random.insideUnitSphere * 3.5f + Vector3.up * UnityEngine.Random.Range(0.5f, 3f),
					startSize = UnityEngine.Random.Range(0.025f, 0.07f),
					startLifetime = UnityEngine.Random.Range(0.9f, 2f),
					rotation = UnityEngine.Random.Range(0f, 360f),
					angularVelocity = UnityEngine.Random.Range(-900f, 900f),
					startColor = Color.Lerp(new Color(0.72f, 0.82f, 0.86f, 0.95f), new Color(0.9f, 0.95f, 1f, 0.8f), UnityEngine.Random.value)
				}, 1);
			}
		}
		Sound(3, at, 1f);
	}

	public static void Sound(int kind, Vector3 at, float strength)
	{
		AudioClip audioClip = kind switch
		{
			3 => Shatter, 
			1 => Clang, 
			0 => Crunch, 
			_ => Thump, 
		};
		if (!(audioClip == null))
		{
			float num = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(strength)) * HUDAudio.Volume;
			if (!(num <= 0.001f))
			{
				AudioSource.PlayClipAtPoint(audioClip, at, num);
			}
		}
	}

	public static ParticleSystem MakeSmoke(Transform parent, Vector3 localPos)
	{
		if (!Ensure())
		{
			return null;
		}
		GameObject gameObject = new GameObject("Engine Smoke");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.localPosition = localPos;
		gameObject.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
		ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
		particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
		ParticleSystem.MainModule main = particleSystem.main;
		main.loop = true;
		main.playOnAwake = false;
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.maxParticles = 220;
		main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
		main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
		main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
		main.startRotation = new ParticleSystem.MinMaxCurve(0f, MathF.PI * 2f);
		main.gravityModifier = -0.06f;
		main.startColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
		ParticleSystem.EmissionModule emission = particleSystem.emission;
		emission.rateOverTime = 0f;
		ParticleSystem.ShapeModule shape = particleSystem.shape;
		shape.shapeType = ParticleSystemShapeType.Cone;
		shape.angle = 18f;
		shape.radius = 0.25f;
		ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particleSystem.sizeOverLifetime;
		sizeOverLifetime.enabled = true;
		sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 2.6f));
		ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particleSystem.colorOverLifetime;
		colorOverLifetime.enabled = true;
		Gradient gradient = new Gradient();
		gradient.SetKeys(new GradientColorKey[2]
		{
			new GradientColorKey(Color.white, 0f),
			new GradientColorKey(Color.white, 1f)
		}, new GradientAlphaKey[4]
		{
			new GradientAlphaKey(0f, 0f),
			new GradientAlphaKey(1f, 0.12f),
			new GradientAlphaKey(0.55f, 0.55f),
			new GradientAlphaKey(0f, 1f)
		});
		colorOverLifetime.color = gradient;
		ParticleSystem.RotationOverLifetimeModule rotationOverLifetime = particleSystem.rotationOverLifetime;
		rotationOverLifetime.enabled = true;
		rotationOverLifetime.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
		ParticleSystemRenderer component = gameObject.GetComponent<ParticleSystemRenderer>();
		component.sharedMaterial = _smokeMat;
		component.shadowCastingMode = ShadowCastingMode.Off;
		component.receiveShadows = false;
		component.sortingFudge = 10f;
		particleSystem.Play();
		return particleSystem;
	}

	public static void WaterJet(Vector3 at, float seconds)
	{
		if (Ensure())
		{
			GameObject gameObject = new GameObject("Hydrant Jet");
			gameObject.transform.SetParent(_root, worldPositionStays: false);
			gameObject.transform.SetPositionAndRotation(at, Quaternion.Euler(-90f, 0f, 0f));
			ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
			particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = particleSystem.main;
			main.loop = true;
			main.duration = 1f;
			main.playOnAwake = false;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.maxParticles = 600;
			main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.7f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(8f, 11f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
			main.gravityModifier = 1f;
			main.startColor = new Color(0.75f, 0.85f, 0.95f, 0.55f);
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.rateOverTime = 160f;
			ParticleSystem.ShapeModule shape = particleSystem.shape;
			shape.shapeType = ParticleSystemShapeType.Cone;
			shape.angle = 6f;
			shape.radius = 0.06f;
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particleSystem.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
			ParticleSystemRenderer component = gameObject.GetComponent<ParticleSystemRenderer>();
			component.sharedMaterial = _waterMat;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			particleSystem.Play();
			if (Hiss != null)
			{
				AudioSource audioSource = gameObject.AddComponent<AudioSource>();
				audioSource.clip = Hiss;
				audioSource.loop = true;
				audioSource.spatialBlend = 1f;
				audioSource.minDistance = 3f;
				audioSource.maxDistance = 45f;
				audioSource.volume = 0.5f * HUDAudio.Volume;
				audioSource.Play();
			}
			gameObject.AddComponent<FadeOut>().Begin(seconds, particleSystem);
		}
	}

	private static bool Ensure()
	{
		if (_root != null && _sparks != null)
		{
			return true;
		}
		Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
		if (shader == null)
		{
			return false;
		}
		_root = new GameObject("Crash FX").transform;
		_sparkMat = new Material(shader)
		{
			name = "Sparks",
			hideFlags = HideFlags.DontSave
		};
		_sparkMat.SetTexture("_BaseMap", Dot(32, 3f));
		_sparkMat.SetColor("_BaseColor", new Color(3f, 2.2f, 1.2f, 1f));
		CityMaterialLibrary.Transparent(_sparkMat, additive: true, twoSided: true);
		_debrisMat = new Material(shader)
		{
			name = "Debris",
			hideFlags = HideFlags.DontSave
		};
		_debrisMat.SetTexture("_BaseMap", Chip(32));
		_debrisMat.SetColor("_BaseColor", Color.white);
		CityMaterialLibrary.Transparent(_debrisMat, additive: false, twoSided: true);
		_smokeMat = new Material(shader)
		{
			name = "Engine Smoke",
			hideFlags = HideFlags.DontSave
		};
		_smokeMat.SetTexture("_BaseMap", Puff(64));
		_smokeMat.SetColor("_BaseColor", Color.white);
		CityMaterialLibrary.Transparent(_smokeMat, additive: false, twoSided: true);
		_waterMat = new Material(shader)
		{
			name = "Hydrant Water",
			hideFlags = HideFlags.DontSave
		};
		_waterMat.SetTexture("_BaseMap", Dot(32, 1.4f));
		_waterMat.SetColor("_BaseColor", Color.white);
		CityMaterialLibrary.Transparent(_waterMat, additive: false, twoSided: true);
		_sparks = MakeBurst("Sparks", _sparkMat, 600, 1f, stretch: true);
		_debris = MakeBurst("Debris", _debrisMat, 400, 1.6f, stretch: false);
		return true;
	}

	private static ParticleSystem MakeBurst(string name, Material mat, int max, float gravity, bool stretch)
	{
		GameObject gameObject = new GameObject(name);
		gameObject.transform.SetParent(_root, worldPositionStays: false);
		ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
		particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
		ParticleSystem.MainModule main = particleSystem.main;
		main.loop = false;
		main.playOnAwake = false;
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.maxParticles = max;
		main.gravityModifier = gravity;
		main.startSpeed = 0f;
		ParticleSystem.EmissionModule emission = particleSystem.emission;
		emission.enabled = false;
		ParticleSystem.ShapeModule shape = particleSystem.shape;
		shape.enabled = false;
		ParticleSystem.CollisionModule collision = particleSystem.collision;
		collision.enabled = true;
		collision.type = ParticleSystemCollisionType.World;
		collision.mode = ParticleSystemCollisionMode.Collision3D;
		collision.bounce = (stretch ? 0.3f : 0.15f);
		collision.dampen = 0.5f;
		collision.lifetimeLoss = (stretch ? 0.4f : 0f);
		collision.quality = ParticleSystemCollisionQuality.Low;
		collision.collidesWith = -517;
		ParticleSystemRenderer component = gameObject.GetComponent<ParticleSystemRenderer>();
		component.sharedMaterial = mat;
		component.shadowCastingMode = ShadowCastingMode.Off;
		component.receiveShadows = false;
		if (stretch)
		{
			component.renderMode = ParticleSystemRenderMode.Stretch;
			component.velocityScale = 0.04f;
			component.lengthScale = 1.5f;
		}
		particleSystem.Play();
		return particleSystem;
	}

	private static Texture2D Dot(int size, float power)
	{
		Texture2D texture2D = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
		{
			name = "FX Dot",
			hideFlags = HideFlags.DontSave,
			wrapMode = TextureWrapMode.Clamp
		};
		Color32[] array = new Color32[size * size];
		for (int i = 0; i < size; i++)
		{
			for (int j = 0; j < size; j++)
			{
				float num = ((float)j + 0.5f) / (float)size * 2f - 1f;
				float num2 = ((float)i + 0.5f) / (float)size * 2f - 1f;
				float num3 = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(num * num + num2 * num2)), 1f / power);
				array[i * size + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(Mathf.Clamp01(num3 * 1.3f) * 255f));
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		return texture2D;
	}

	private static Texture2D Chip(int size)
	{
		Texture2D texture2D = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
		{
			name = "FX Chip",
			hideFlags = HideFlags.DontSave,
			wrapMode = TextureWrapMode.Clamp
		};
		Color32[] array = new Color32[size * size];
		for (int i = 0; i < size; i++)
		{
			for (int j = 0; j < size; j++)
			{
				float num = ((float)j + 0.5f) / (float)size * 2f - 1f;
				float num2 = ((float)i + 0.5f) / (float)size * 2f - 1f;
				float num3 = Mathf.Atan2(num2, num);
				float num4 = 0.7f + 0.22f * Mathf.Sin(num3 * 3f + 0.7f) + 0.1f * Mathf.Sin(num3 * 7f);
				byte a = (byte)((Mathf.Sqrt(num * num + num2 * num2) < num4) ? 255u : 0u);
				array[i * size + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, a);
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		return texture2D;
	}

	private static Texture2D Puff(int size)
	{
		Texture2D texture2D = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
		{
			name = "FX Puff",
			hideFlags = HideFlags.DontSave,
			wrapMode = TextureWrapMode.Clamp
		};
		Color32[] array = new Color32[size * size];
		for (int i = 0; i < size; i++)
		{
			for (int j = 0; j < size; j++)
			{
				float num = ((float)j + 0.5f) / (float)size * 2f - 1f;
				float num2 = ((float)i + 0.5f) / (float)size * 2f - 1f;
				float num3 = Mathf.Sqrt(num * num + num2 * num2);
				float t = Mathf.PerlinNoise((float)j * 0.13f + 3.1f, (float)i * 0.13f + 7.7f) * 0.55f + Mathf.PerlinNoise((float)j * 0.31f, (float)i * 0.31f) * 0.45f;
				float t2 = Mathf.Clamp01(1f - num3) * Mathf.Lerp(0.45f, 1f, t);
				t2 = Mathf.SmoothStep(0f, 1f, t2);
				array[i * size + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(t2 * 200f));
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		return texture2D;
	}

	private static AudioClip MakeShatter()
	{
		int num = 57329;
		float[] array = new float[num];
		System.Random random = new System.Random(977);
		float num2 = 0f;
		float num3 = 0f;
		for (int i = 0; i < num; i++)
		{
			float num4 = (float)i / 44100f;
			float num5 = (float)random.NextDouble() * 2f - 1f;
			num2 = 0.82f * (num2 + num5 - num3);
			num3 = num5;
			array[i] = num2 * Mathf.Exp((0f - num4) * 16f) * 0.9f + num2 * Mathf.Exp((0f - num4) * 3.5f) * 0.12f;
		}
		int num6 = 3969;
		for (int j = 0; j < 70; j++)
		{
			float num7 = (float)random.NextDouble();
			int num8 = (int)((0.02f + num7 * num7 * 1.05f) * 44100f);
			float num9 = 2600f + (float)random.NextDouble() * 5200f;
			float num10 = 0.12f + (float)random.NextDouble() * 0.2f;
			for (int k = 0; k < num6 && num8 + k < num; k++)
			{
				float num11 = (float)k / 44100f;
				array[num8 + k] += Mathf.Sin(MathF.PI * 2f * num9 * num11) * Mathf.Exp((0f - num11) * 55f) * num10;
			}
		}
		for (int l = 0; l < num; l++)
		{
			array[l] = Mathf.Clamp(array[l] * Mathf.Clamp01((float)(num - l) / 1323f), -1f, 1f);
		}
		AudioClip audioClip = AudioClip.Create("Glass Shatter", num, 1, 44100, stream: false);
		audioClip.SetData(array, 0);
		audioClip.hideFlags = HideFlags.DontSave;
		return audioClip;
	}

	private static AudioClip MakeScrape()
	{
		int num = 22050;
		float[] array = new float[num];
		System.Random random = new System.Random(4242);
		float num2 = 0f;
		float num3 = 0f;
		for (int i = 0; i < num; i++)
		{
			float num4 = (float)i / 22050f;
			float b = (float)random.NextDouble() * 2f - 1f;
			num2 = Mathf.Lerp(num2, b, 0.35f);
			num3 = Mathf.Lerp(num3, b, 0.06f);
			float num5 = Mathf.Sin(MathF.PI * 186f * num4) + 0.5f * Mathf.Sin(MathF.PI * 374f * num4);
			float num6 = num2 * (0.55f + 0.45f * num5) + num3 * 0.9f;
			float num7 = 0.75f + 0.15f * Mathf.Sin(MathF.PI * 4f * num4) + 0.1f * Mathf.Sin(MathF.PI * 6f * num4 + 1f);
			array[i] = Mathf.Clamp(num6 * num7 * 0.8f, -1f, 1f);
		}
		AudioClip audioClip = AudioClip.Create("Metal Scrape", num, 1, 22050, stream: false);
		audioClip.SetData(array, 0);
		audioClip.hideFlags = HideFlags.DontSave;
		return audioClip;
	}

	private static AudioClip MakeHit(int kind)
	{
		int num = (int)(44100f * kind switch
		{
			1 => 1.4f, 
			0 => 0.9f, 
			_ => 0.35f, 
		});
		float[] array = new float[num];
		System.Random random = new System.Random(311 + kind * 17);
		float num2 = 0f;
		float num3 = 0f;
		for (int i = 0; i < num; i++)
		{
			float num4 = (float)i / 44100f;
			float num5 = (float)random.NextDouble() * 2f - 1f;
			num2 = Mathf.Lerp(num2, num5, 0.25f);
			num3 = Mathf.Lerp(num3, num5, 0.04f);
			float num6;
			switch (kind)
			{
			case 0:
			{
				float num10 = Mathf.Sin(MathF.PI * 2f * (60f - num4 * 25f) * num4) * Mathf.Exp((0f - num4) * 9f) * 0.9f;
				float num11 = num2 * Mathf.Exp((0f - num4) * 6f) * (0.6f + 0.4f * Mathf.Sin(num4 * 90f));
				float num12 = ((num4 > 0.05f) ? (num5 * Mathf.Exp((0f - (num4 - 0.05f)) * 11f) * 0.35f * ((random.NextDouble() < 0.08) ? 1f : 0.25f)) : 0f);
				num6 = num10 + num11 + num12 + num3 * Mathf.Exp((0f - num4) * 4f) * 0.8f;
				break;
			}
			case 1:
			{
				float num7 = num2 * Mathf.Exp((0f - num4) * 40f) * 0.9f;
				float num8 = (Mathf.Sin(MathF.PI * 1046f * num4) * 0.5f + Mathf.Sin(MathF.PI * 2374f * num4) * 0.3f + Mathf.Sin(MathF.PI * 4622f * num4) * 0.15f) * Mathf.Exp((0f - num4) * 3.2f) * 0.45f;
				float num9 = Mathf.Sin(MathF.PI * 140f * num4) * Mathf.Exp((0f - num4) * 12f) * 0.8f;
				num6 = num7 + num8 + num9;
				break;
			}
			default:
				num6 = Mathf.Sin(MathF.PI * 2f * (110f - num4 * 120f) * num4) * Mathf.Exp((0f - num4) * 18f) + num3 * Mathf.Exp((0f - num4) * 20f) * 1.4f;
				break;
			}
			array[i] = Mathf.Clamp(num6 * Mathf.Clamp01((float)(num - i) / 882f), -1f, 1f);
		}
		AudioClip audioClip = AudioClip.Create(kind switch
		{
			1 => "Pole Clang", 
			0 => "Car Crunch", 
			_ => "Thump", 
		}, num, 1, 44100, stream: false);
		audioClip.SetData(array, 0);
		audioClip.hideFlags = HideFlags.DontSave;
		return audioClip;
	}

	private static AudioClip MakeHiss()
	{
		int num = 22050;
		float[] array = new float[num];
		System.Random random = new System.Random(5);
		float num2 = 0f;
		for (int i = 0; i < num; i++)
		{
			float num3 = (float)random.NextDouble() * 2f - 1f;
			num2 = Mathf.Lerp(num2, num3, 0.6f);
			array[i] = (num3 - num2) * 0.5f;
		}
		AudioClip audioClip = AudioClip.Create("Water Hiss", num, 1, 22050, stream: false);
		audioClip.SetData(array, 0);
		audioClip.hideFlags = HideFlags.DontSave;
		return audioClip;
	}
}
