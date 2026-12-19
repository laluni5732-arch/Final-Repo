using System;
using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;

namespace Districts;

public static class BloodFX
{
	private sealed class Splat
	{
		public Transform t;

		public MeshRenderer r;

		public float delay;

		public float grow;

		public float size;

		public float age;

		public Vector2 stretch = Vector2.one;

		public bool active;
	}

	internal sealed class GrowingPool
	{
		public Transform t;

		public PoolHandle handle;
	}

	public sealed class PoolHandle
	{
		private GrowingPool _p;

		private float _size;

		public bool Alive
		{
			get
			{
				if (_p != null)
				{
					return _p.t != null;
				}
				return false;
			}
		}

		public float Size
		{
			get
			{
				return _size;
			}
			set
			{
				_size = value;
				if (Alive)
				{
					_p.t.localScale = Vector3.one * Mathf.Max(0.001f, value);
				}
			}
		}

		internal PoolHandle(GrowingPool p)
		{
			_p = p;
		}

		internal void Detach()
		{
			_p = null;
		}
	}

	private sealed class BloodRunner : MonoBehaviour
	{
		private void Update()
		{
			float deltaTime = Time.deltaTime;
			foreach (Splat splat in Splats)
			{
				if (splat.active && !(splat.t == null))
				{
					splat.age += deltaTime;
					float num = Mathf.Clamp01((splat.age - splat.delay) / splat.grow);
					num = 1f - (1f - num) * (1f - num);
					float num2 = Mathf.Max(0.001f, splat.size * num);
					splat.t.localScale = new Vector3(num2 * splat.stretch.x, num2 * splat.stretch.y, 1f);
					if (num >= 1f)
					{
						splat.active = false;
					}
				}
			}
		}
	}

	private const int MaxSplats = 240;

	private const int MaxPools = 16;

	private static ParticleSystem _drops;

	private static ParticleSystem _mist;

	private static Material _dropMat;

	private static Material _mistMat;

	private static Material _splatMat;

	private static Material _poolMat;

	private static Mesh _quad;

	private static Transform _root;

	private static readonly List<Splat> Splats = new List<Splat>();

	private static readonly List<GrowingPool> Pools = new List<GrowingPool>();

	private static int _next;

	private static int _nextPool;

	private static BloodRunner _runner;

	private static readonly Color Dark = new Color(0.26f, 0.008f, 0.01f);

	private static readonly Color Bright = new Color(0.6f, 0.025f, 0.03f);

	private static AudioClip _thud;

	public static int GroundMask => -517;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_drops = (_mist = null);
		_dropMat = (_mistMat = (_splatMat = (_poolMat = null)));
		_quad = null;
		_root = null;
		Splats.Clear();
		Pools.Clear();
		_next = (_nextPool = 0);
		_runner = null;
	}

	public static void Spray(Vector3 point, Vector3 dir, float strength = 1f)
	{
		if (Application.isPlaying)
		{
			Ensure();
			dir = ((dir.sqrMagnitude > 0.0001f) ? dir.normalized : Vector3.forward);
			int num = Mathf.RoundToInt(Mathf.Lerp(18f, 46f, Mathf.Clamp01(strength)));
			for (int i = 0; i < num; i++)
			{
				bool flag = i % 5 == 0;
				EmitDrop(point, ((flag ? (-dir * 0.6f) : dir) + UnityEngine.Random.insideUnitSphere * (flag ? 0.6f : 0.42f) + Vector3.up * UnityEngine.Random.Range(0.05f, 0.45f)).normalized * UnityEngine.Random.Range(1.6f, 5.2f) * Mathf.Lerp(0.8f, 1.2f, strength), UnityEngine.Random.Range(0.018f, 0.055f));
			}
			for (int j = 0; j < 3; j++)
			{
				EmitMist(point + dir * 0.1f * j, dir * UnityEngine.Random.Range(0.4f, 1.1f) + UnityEngine.Random.insideUnitSphere * 0.3f, UnityEngine.Random.Range(0.18f, 0.32f) * (0.8f + strength * 0.4f));
			}
			Vector3 vector = Vector3.ProjectOnPlane(dir, Vector3.up);
			if (vector.sqrMagnitude < 0.01f)
			{
				vector = UnityEngine.Random.insideUnitCircle.normalized.X0Y();
			}
			vector.Normalize();
			SplatAt(point + vector * UnityEngine.Random.Range(0.6f, 1.6f), UnityEngine.Random.Range(0.35f, 0.65f) * (0.7f + strength * 0.5f), UnityEngine.Random.Range(0.18f, 0.35f));
			if (strength > 0.5f)
			{
				SplatAt(point + vector * UnityEngine.Random.Range(1.4f, 2.6f) + UnityEngine.Random.insideUnitCircle.X0Y() * 0.4f, UnityEngine.Random.Range(0.2f, 0.4f), UnityEngine.Random.Range(0.3f, 0.5f));
			}
			SplatAt(point + UnityEngine.Random.insideUnitCircle.X0Y() * 0.3f, UnityEngine.Random.Range(0.25f, 0.45f), 0.12f);
		}
	}

	public static void Impact(Vector3 point, Vector3 velocity, float strength = 1f)
	{
		if (Application.isPlaying)
		{
			Ensure();
			float magnitude = velocity.magnitude;
			Vector3 vector = ((magnitude > 0.01f) ? (velocity / magnitude) : Vector3.forward);
			int num = Mathf.RoundToInt(Mathf.Lerp(30f, 80f, Mathf.Clamp01(strength)));
			for (int i = 0; i < num; i++)
			{
				Vector3 vector2 = vector * UnityEngine.Random.Range(0.3f, 1f) + UnityEngine.Random.insideUnitSphere * 0.8f + Vector3.up * UnityEngine.Random.Range(0.2f, 1f);
				EmitDrop(point + UnityEngine.Random.insideUnitSphere * 0.25f, vector2.normalized * UnityEngine.Random.Range(2f, 4f + magnitude * 0.45f), UnityEngine.Random.Range(0.025f, 0.07f));
			}
			for (int j = 0; j < 5; j++)
			{
				EmitMist(point + UnityEngine.Random.insideUnitSphere * 0.3f, vector * magnitude * 0.25f + UnityEngine.Random.insideUnitSphere, UnityEngine.Random.Range(0.3f, 0.55f));
			}
			Vector3 vector3 = Vector3.ProjectOnPlane(vector, Vector3.up);
			if (vector3.sqrMagnitude < 0.01f)
			{
				vector3 = Vector3.forward;
			}
			vector3.Normalize();
			int num2 = 3 + Mathf.Min(5, Mathf.RoundToInt(magnitude * 0.25f));
			for (int k = 0; k < num2; k++)
			{
				SplatAt(point + vector3 * (0.5f + (float)k * UnityEngine.Random.Range(0.8f, 1.4f) * Mathf.Max(1f, magnitude * 0.12f)) + UnityEngine.Random.insideUnitCircle.X0Y() * 0.5f, UnityEngine.Random.Range(0.4f, 0.9f), 0.15f + (float)k * 0.08f);
			}
		}
	}

	public static bool Pool(Vector3 at, float size, float seconds = 9f)
	{
		return SplatAt(at, size, 0f, seconds, pool: true);
	}

	public static void Spurt(Vector3 at, Vector3 dir, float speed, int count, float spread = 0.25f, bool splat = true)
	{
		if (Application.isPlaying && count > 0)
		{
			Ensure();
			dir = ((dir.sqrMagnitude > 0.0001f) ? dir.normalized : Vector3.down);
			for (int i = 0; i < count; i++)
			{
				Vector3 normalized = (dir + UnityEngine.Random.insideUnitSphere * spread).normalized;
				EmitDrop(at + UnityEngine.Random.insideUnitSphere * 0.015f, normalized * speed * UnityEngine.Random.Range(0.7f, 1.15f), UnityEngine.Random.Range(0.02f, 0.048f) * Mathf.Lerp(0.8f, 1.3f, Mathf.Clamp01(speed / 3f)));
			}
			if (speed > 1.6f && UnityEngine.Random.value < 0.5f)
			{
				EmitMist(at, dir * speed * 0.2f, UnityEngine.Random.Range(0.08f, 0.16f));
			}
			if (splat && Physics.Raycast(at + Vector3.up * 0.3f, Vector3.down, out var hitInfo, 4f, GroundMask, QueryTriggerInteraction.Ignore))
			{
				Vector3 vector = dir * speed;
				float num = Mathf.Max(0f, at.y - hitInfo.point.y);
				float y = vector.y;
				float num2 = 9.81f;
				float num3 = (y + Mathf.Sqrt(Mathf.Max(0f, y * y + 2f * num2 * num))) / num2;
				SplatAt(at + new Vector3(vector.x, 0f, vector.z) * num3 + UnityEngine.Random.insideUnitCircle.X0Y() * 0.06f, UnityEngine.Random.Range(0.1f, 0.2f) * Mathf.Lerp(0.8f, 1.6f, Mathf.Clamp01((float)count / 14f)), num3, 0.1f);
			}
		}
	}

	public static void Smear(Vector3 at, Vector3 along, float width, float length)
	{
		if (Application.isPlaying)
		{
			Ensure();
			along = Vector3.ProjectOnPlane(along, Vector3.up);
			if (along.sqrMagnitude < 0.0001f)
			{
				along = Vector3.forward;
			}
			Splat splat = Place(at, width, 0f, 0.08f, pool: false);
			if (splat != null)
			{
				Vector3 vector = -splat.t.forward;
				splat.t.rotation = Quaternion.LookRotation(-vector, Vector3.ProjectOnPlane(along, vector).normalized);
				splat.stretch = new Vector2(1f, Mathf.Max(1f, length / Mathf.Max(0.05f, width)));
			}
		}
	}

	public static PoolHandle StartPool(Vector3 near)
	{
		if (!Application.isPlaying)
		{
			return null;
		}
		Ensure();
		if (!Physics.Raycast(near + Vector3.up * 1.2f, Vector3.down, out var hitInfo, 4f, GroundMask, QueryTriggerInteraction.Ignore) || hitInfo.normal.y < 0.6f)
		{
			return null;
		}
		GrowingPool growingPool;
		if (Pools.Count < 16)
		{
			GameObject gameObject = new GameObject("Blood Pool")
			{
				hideFlags = HideFlags.DontSave
			};
			gameObject.transform.SetParent(_root, worldPositionStays: false);
			gameObject.AddComponent<MeshFilter>().sharedMesh = _quad;
			MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			meshRenderer.sharedMaterial = _poolMat;
			growingPool = new GrowingPool
			{
				t = gameObject.transform
			};
			Pools.Add(growingPool);
		}
		else
		{
			growingPool = Pools[_nextPool];
			_nextPool = (_nextPool + 1) % 16;
			growingPool.handle?.Detach();
		}
		growingPool.t.gameObject.SetActive(value: true);
		growingPool.t.position = hitInfo.point + hitInfo.normal * (0.017f + UnityEngine.Random.Range(0f, 0.002f));
		growingPool.t.rotation = Quaternion.LookRotation(-hitInfo.normal, UnityEngine.Random.insideUnitCircle.X0Y().normalized + Vector3.forward * 0.01f);
		growingPool.t.localScale = Vector3.one * 0.001f;
		growingPool.handle = new PoolHandle(growingPool);
		return growingPool.handle;
	}

	public static void Thud(Vector3 at, float strength)
	{
		if (!Application.isPlaying)
		{
			return;
		}
		if (_thud == null)
		{
			int num = 18522;
			float[] array = new float[num];
			System.Random random = new System.Random(77);
			float num2 = 0f;
			for (int i = 0; i < num; i++)
			{
				float num3 = (float)i / 44100f;
				num2 = Mathf.Lerp(num2, (float)random.NextDouble() * 2f - 1f, 0.18f);
				float num4 = Mathf.Sin(MathF.PI * 2f * (62f - num3 * 40f) * num3) * Mathf.Exp((0f - num3) * 11f);
				float num5 = num2 * Mathf.Exp((0f - num3) * 32f) * 0.8f;
				float num6 = Mathf.Sin(MathF.PI * 3800f * num3) * Mathf.Exp((0f - num3) * 26f) * 0.06f;
				array[i] = Mathf.Clamp((num4 * 0.9f + num5 + num6) * Mathf.Clamp01((float)(num - i) / 441f), -1f, 1f);
			}
			_thud = AudioClip.Create("Body Thud", num, 1, 44100, stream: false);
			_thud.SetData(array, 0);
			_thud.hideFlags = HideFlags.DontSave;
		}
		AudioSource.PlayClipAtPoint(_thud, at, Mathf.Lerp(0.5f, 1f, strength) * HUDAudio.Volume);
	}

	private static void EmitDrop(Vector3 pos, Vector3 vel, float size)
	{
		ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams
		{
			position = pos,
			velocity = vel,
			startSize = size,
			startLifetime = UnityEngine.Random.Range(0.7f, 1.4f),
			startColor = Color.Lerp(Dark, Bright, UnityEngine.Random.value),
			applyShapeToPosition = false
		};
		_drops.Emit(emitParams, 1);
	}

	private static void EmitMist(Vector3 pos, Vector3 vel, float size)
	{
		Color color = Color.Lerp(Dark, Bright, 0.6f);
		color.a = 0.55f;
		ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams
		{
			position = pos,
			velocity = vel,
			startSize = size,
			startLifetime = UnityEngine.Random.Range(0.25f, 0.45f),
			startColor = color,
			rotation = UnityEngine.Random.Range(0f, 360f)
		};
		_mist.Emit(emitParams, 1);
	}

	private static bool SplatAt(Vector3 near, float size, float delay, float grow = 0.12f, bool pool = false)
	{
		return Place(near, size, delay, grow, pool) != null;
	}

	private static Splat Place(Vector3 near, float size, float delay, float grow, bool pool)
	{
		if (!Physics.Raycast(near + Vector3.up * 1.2f, Vector3.down, out var hitInfo, 4f, GroundMask, QueryTriggerInteraction.Ignore))
		{
			return null;
		}
		if (hitInfo.normal.y < 0.6f)
		{
			return null;
		}
		Splat splat = NextSplat();
		splat.t.position = hitInfo.point + hitInfo.normal * (pool ? 0.016f : (0.012f + UnityEngine.Random.Range(0f, 0.004f)));
		splat.t.rotation = Quaternion.LookRotation(-hitInfo.normal, UnityEngine.Random.insideUnitCircle.X0Y().normalized + Vector3.forward * 0.01f);
		splat.t.Rotate(0f, 0f, UnityEngine.Random.Range(0f, 360f), Space.Self);
		splat.t.localScale = Vector3.one * 0.001f;
		splat.r.sharedMaterial = (pool ? _poolMat : _splatMat);
		splat.size = size;
		splat.stretch = Vector2.one;
		splat.delay = delay;
		splat.grow = Mathf.Max(0.05f, grow);
		splat.age = 0f;
		splat.active = true;
		splat.t.gameObject.SetActive(value: true);
		return splat;
	}

	private static Splat NextSplat()
	{
		if (Splats.Count < 240)
		{
			GameObject gameObject = new GameObject("Blood Splat")
			{
				hideFlags = HideFlags.DontSave
			};
			gameObject.transform.SetParent(_root, worldPositionStays: false);
			gameObject.AddComponent<MeshFilter>().sharedMesh = _quad;
			MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			meshRenderer.receiveShadows = true;
			Splat splat = new Splat
			{
				t = gameObject.transform,
				r = meshRenderer
			};
			Splats.Add(splat);
			return splat;
		}
		Splat result = Splats[_next];
		_next = (_next + 1) % 240;
		return result;
	}

	private static void Ensure()
	{
		if (!(_root != null) || !(_drops != null))
		{
			GameObject obj = new GameObject("Blood FX")
			{
				hideFlags = HideFlags.DontSave
			};
			_root = obj.transform;
			_runner = obj.AddComponent<BloodRunner>();
			Splats.Clear();
			Pools.Clear();
			_next = (_nextPool = 0);
			Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
			_dropMat = new Material(shader)
			{
				name = "Blood Drop",
				hideFlags = HideFlags.DontSave
			};
			_dropMat.SetTexture("_BaseMap", Dot(32, 2.2f));
			_dropMat.SetColor("_BaseColor", Color.white);
			CityMaterialLibrary.Transparent(_dropMat, additive: false, twoSided: true);
			_mistMat = new Material(shader)
			{
				name = "Blood Mist",
				hideFlags = HideFlags.DontSave
			};
			_mistMat.SetTexture("_BaseMap", Dot(64, 1.1f));
			_mistMat.SetColor("_BaseColor", Color.white);
			CityMaterialLibrary.Transparent(_mistMat, additive: false, twoSided: true);
			_drops = MakeSystem("Blood Drops", _dropMat, drops: true);
			_mist = MakeSystem("Blood Mist", _mistMat, drops: false);
			_splatMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
			{
				name = "Blood Splat",
				hideFlags = HideFlags.DontSave
			};
			_splatMat.SetTexture("_BaseMap", SplatTexture(128, 7, pool: false));
			_splatMat.SetColor("_BaseColor", new Color(0.36f, 0.014f, 0.016f, 0.96f));
			_splatMat.EnableKeyword("_EMISSION");
			_splatMat.SetColor("_EmissionColor", new Color(0.05f, 0.002f, 0.002f));
			_splatMat.SetFloat("_Smoothness", 0.88f);
			_splatMat.SetFloat("_Metallic", 0f);
			CityMaterialLibrary.Transparent(_splatMat, additive: false, twoSided: false);
			_splatMat.renderQueue = 2940;
			_poolMat = new Material(_splatMat)
			{
				name = "Blood Pool",
				hideFlags = HideFlags.DontSave
			};
			_poolMat.SetTexture("_BaseMap", SplatTexture(128, 31, pool: true));
			_poolMat.SetColor("_BaseColor", new Color(0.28f, 0.009f, 0.011f, 0.97f));
			_poolMat.SetColor("_EmissionColor", new Color(0.04f, 0.0015f, 0.0015f));
			_poolMat.SetFloat("_Smoothness", 0.93f);
			_poolMat.renderQueue = 2939;
			_quad = new Mesh
			{
				name = "Blood Quad",
				hideFlags = HideFlags.DontSave
			};
			_quad.SetVertices(new Vector3[4]
			{
				new Vector3(-0.5f, -0.5f, 0f),
				new Vector3(0.5f, -0.5f, 0f),
				new Vector3(0.5f, 0.5f, 0f),
				new Vector3(-0.5f, 0.5f, 0f)
			});
			_quad.SetNormals(new Vector3[4]
			{
				Vector3.back,
				Vector3.back,
				Vector3.back,
				Vector3.back
			});
			_quad.SetUVs(0, new Vector2[4]
			{
				new Vector2(0f, 0f),
				new Vector2(1f, 0f),
				new Vector2(1f, 1f),
				new Vector2(0f, 1f)
			});
			_quad.SetTriangles(new int[6] { 0, 2, 1, 0, 3, 2 }, 0);
			_quad.RecalculateTangents();
			_quad.RecalculateBounds();
		}
	}

	private static ParticleSystem MakeSystem(string name, Material mat, bool drops)
	{
		GameObject gameObject = new GameObject(name)
		{
			hideFlags = HideFlags.DontSave
		};
		gameObject.transform.SetParent(_root, worldPositionStays: false);
		ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
		particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
		ParticleSystem.MainModule main = particleSystem.main;
		main.loop = false;
		main.playOnAwake = false;
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.maxParticles = (drops ? 2500 : 300);
		main.gravityModifier = (drops ? 1f : 0.05f);
		main.startSpeed = 0f;
		ParticleSystem.EmissionModule emission = particleSystem.emission;
		emission.enabled = false;
		ParticleSystem.ShapeModule shape = particleSystem.shape;
		shape.enabled = false;
		if (drops)
		{
			ParticleSystem.CollisionModule collision = particleSystem.collision;
			collision.enabled = true;
			collision.type = ParticleSystemCollisionType.World;
			collision.mode = ParticleSystemCollisionMode.Collision3D;
			collision.lifetimeLoss = 1f;
			collision.bounce = 0f;
			collision.dampen = 1f;
			collision.quality = ParticleSystemCollisionQuality.Medium;
			collision.collidesWith = GroundMask;
			collision.radiusScale = 0.5f;
		}
		else
		{
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particleSystem.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
			ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particleSystem.colorOverLifetime;
			colorOverLifetime.enabled = true;
			Gradient gradient = new Gradient();
			gradient.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(Color.white, 0f),
				new GradientColorKey(Color.white, 1f)
			}, new GradientAlphaKey[2]
			{
				new GradientAlphaKey(1f, 0f),
				new GradientAlphaKey(0f, 1f)
			});
			colorOverLifetime.color = gradient;
			ParticleSystem.LimitVelocityOverLifetimeModule limitVelocityOverLifetime = particleSystem.limitVelocityOverLifetime;
			limitVelocityOverLifetime.enabled = true;
			limitVelocityOverLifetime.limit = 0.5f;
			limitVelocityOverLifetime.dampen = 0.3f;
		}
		ParticleSystemRenderer component = gameObject.GetComponent<ParticleSystemRenderer>();
		component.sharedMaterial = mat;
		component.shadowCastingMode = ShadowCastingMode.Off;
		component.receiveShadows = false;
		if (drops)
		{
			component.renderMode = ParticleSystemRenderMode.Stretch;
			component.velocityScale = 0.035f;
			component.lengthScale = 1.4f;
		}
		particleSystem.Play();
		return particleSystem;
	}

	private static Texture2D Dot(int size, float power)
	{
		Texture2D texture2D = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
		{
			name = "Blood Dot",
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

	private static float Hash(int x, int y, int s)
	{
		int num = x * 374761393 + y * 668265263 + s * 1442695041;
		int num2 = (num ^ (num >>> 13)) * 1274126177;
		return (float)(uint)((num2 ^ (num2 >>> 16)) & 0xFFFFFF) / 16777215f;
	}

	private static float Noise(float u, float v, int seed)
	{
		int num = Mathf.FloorToInt(u);
		int num2 = Mathf.FloorToInt(v);
		float num3 = u - (float)num;
		float num4 = v - (float)num2;
		num3 = num3 * num3 * (3f - 2f * num3);
		num4 = num4 * num4 * (3f - 2f * num4);
		return Mathf.Lerp(Mathf.Lerp(Hash(num, num2, seed), Hash(num + 1, num2, seed), num3), Mathf.Lerp(Hash(num, num2 + 1, seed), Hash(num + 1, num2 + 1, seed), num3), num4);
	}

	private static Texture2D SplatTexture(int size, int seed, bool pool)
	{
		Texture2D texture2D = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
		{
			name = (pool ? "Blood Pool" : "Blood Splat"),
			hideFlags = HideFlags.DontSave,
			wrapMode = TextureWrapMode.Clamp
		};
		Color32[] array = new Color32[size * size];
		System.Random random = new System.Random(seed);
		List<Vector3> list = new List<Vector3>();
		if (!pool)
		{
			for (int i = 0; i < 14; i++)
			{
				float f = (float)random.NextDouble() * MathF.PI * 2f;
				float num = 0.45f + (float)random.NextDouble() * 0.45f;
				list.Add(new Vector3(Mathf.Cos(f) * num, Mathf.Sin(f) * num, 0.02f + (float)random.NextDouble() * 0.05f));
			}
		}
		for (int j = 0; j < size; j++)
		{
			for (int k = 0; k < size; k++)
			{
				float num2 = ((float)k + 0.5f) / (float)size * 2f - 1f;
				float num3 = ((float)j + 0.5f) / (float)size * 2f - 1f;
				float num4 = Mathf.Sqrt(num2 * num2 + num3 * num3);
				float f2 = Mathf.Atan2(num3, num2);
				float num5 = (pool ? (0.62f + 0.12f * Noise(Mathf.Cos(f2) * 2f + 5f, Mathf.Sin(f2) * 2f + 5f, seed)) : (0.38f + 0.22f * Noise(Mathf.Cos(f2) * 3f + 9f, Mathf.Sin(f2) * 3f + 9f, seed) + 0.08f * Noise(num2 * 9f + 3f, num3 * 9f + 3f, seed + 4)));
				float num6 = Mathf.Clamp01((num5 - num4) * (pool ? 18f : 26f));
				foreach (Vector3 item in list)
				{
					float num7 = Mathf.Sqrt((num2 - item.x) * (num2 - item.x) + (num3 - item.y) * (num3 - item.y));
					num6 = Mathf.Max(num6, Mathf.Clamp01((item.z - num7) * 60f));
				}
				float t = Mathf.Clamp01(1f - num4 / Mathf.Max(0.2f, num5));
				byte b = (byte)(255f * Mathf.Lerp(1f, 0.55f, t));
				array[j * size + k] = new Color32(b, b, b, (byte)(num6 * 255f));
			}
		}
		texture2D.SetPixels32(array);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		return texture2D;
	}

	private static Vector3 X0Y(this Vector2 v)
	{
		return new Vector3(v.x, 0f, v.y);
	}
}
