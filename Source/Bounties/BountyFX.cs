using System;
using CyberpunkCity;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bounties;

public static class BountyFX
{
	private static Material _additive;

	private static Mesh _ring;

	private static Mesh _disc;

	private static MaterialPropertyBlock _mpb;

	private static AudioClip _roar;

	private static AudioClip _boom;

	private static AudioClip _spit;

	private static AudioClip _splat;

	private static AudioClip _whoosh;

	private static AudioClip _thud;

	public static BountyTarget Source { get; internal set; }

	internal static Material Transparent
	{
		get
		{
			if (_additive == null)
			{
				_additive = new Material(Shader.Find("Sprites/Default"))
				{
					hideFlags = HideFlags.DontSave,
					name = "BountyFX"
				};
				_additive.renderQueue = 3100;
			}
			return _additive;
		}
	}

	private static Mesh RingMesh
	{
		get
		{
			if (!(_ring != null))
			{
				return _ring = BuildRing(0.82f, 1f, 64);
			}
			return _ring;
		}
	}

	internal static Mesh DiscMesh
	{
		get
		{
			if (!(_disc != null))
			{
				return _disc = BuildRing(0f, 1f, 48);
			}
			return _disc;
		}
	}

	public static AudioClip Roar
	{
		get
		{
			if (!(_roar != null))
			{
				return _roar = Synth("Roar", 1.1f, delegate(float t, float n)
				{
					float num = Mathf.Clamp01(t / 0.12f) * Mathf.Exp((0f - Mathf.Max(0f, t - 0.5f)) * 3.5f);
					float num2 = 70f + 25f * Mathf.Sin(t * 13f);
					return num * (0.55f * Mathf.Sin(t * num2 * 6.283f) * (0.6f + 0.4f * Mathf.Sin(t * 41f)) + 0.45f * n);
				}, 0.35f);
			}
			return _roar;
		}
	}

	public static AudioClip Boom
	{
		get
		{
			if (!(_boom != null))
			{
				return _boom = Synth("Boom", 0.9f, (float t, float n) => Mathf.Exp((0f - t) * 5f) * (0.75f * Mathf.Sin(t * (55f - 25f * t) * 6.283f) + 0.4f * n * Mathf.Exp((0f - t) * 12f)), 0.2f);
			}
			return _boom;
		}
	}

	public static AudioClip Spit
	{
		get
		{
			if (!(_spit != null))
			{
				return _spit = Synth("Spit", 0.28f, (float t, float n) => Mathf.Exp((0f - t) * 14f) * (0.7f * n + 0.3f * Mathf.Sin(t * 900f * (1f - t))));
			}
			return _spit;
		}
	}

	public static AudioClip Splat
	{
		get
		{
			if (!(_splat != null))
			{
				return _splat = Synth("Splat", 0.4f, (float t, float n) => Mathf.Exp((0f - t) * 9f) * (0.8f * n + 0.25f * Mathf.Sin(t * 180f)));
			}
			return _splat;
		}
	}

	public static AudioClip Whoosh
	{
		get
		{
			if (!(_whoosh != null))
			{
				return _whoosh = Synth("Whoosh", 0.5f, (float t, float n) => Mathf.Sin(t / 0.5f * MathF.PI) * n * 0.6f, 0.15f);
			}
			return _whoosh;
		}
	}

	public static AudioClip Thud
	{
		get
		{
			if (!(_thud != null))
			{
				return _thud = Synth("Thud", 0.35f, (float t, float n) => Mathf.Exp((0f - t) * 16f) * (0.8f * Mathf.Sin(t * 95f * 6.283f) + 0.3f * n));
			}
			return _thud;
		}
	}

	public static event Action<BountyTarget, FxEvent> Emitted;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Source = null;
		BountyFX.Emitted = null;
	}

	private static void Emit(FxEvent e)
	{
		BountyTarget source = Source;
		if (source != null && !source.IsRemote)
		{
			BountyFX.Emitted?.Invoke(source, e);
		}
	}

	internal static void EmitFrom(BountyTarget source, FxEvent e)
	{
		if (source != null && !source.IsRemote)
		{
			BountyFX.Emitted?.Invoke(source, e);
		}
	}

	public static void Replay(BountyTarget copy, FxEvent e)
	{
		BountyTarget source = Source;
		Source = null;
		try
		{
			switch (e.kind)
			{
			case FxKind.Shockwave:
				Shockwave(e.position, e.a, e.color, e.b);
				break;
			case FxKind.Flash:
				Flash(e.position, e.color, e.a, e.b, e.c);
				break;
			case FxKind.Shake:
				Shake(e.a, e.b, e.position, e.c);
				break;
			case FxKind.Sound:
				Sound(ClipById(e.clip), e.position, e.a, e.b);
				break;
			case FxKind.Bubble:
				if (copy != null)
				{
					Bubble(copy.transform, e.position, e.a, e.color, e.b);
				}
				break;
			case FxKind.Projectile:
			{
				BountyProjectile bountyProjectile = BountyProjectile.Launch(e.position, e.vector, (copy != null) ? copy.transform : null, e.color);
				bountyProjectile.damage = e.a;
				bountyProjectile.gravity = e.b;
				bountyProjectile.puddleRadius = e.c;
				bountyProjectile.puddleDamagePerSecond = e.d;
				bountyProjectile.puddleDuration = e.e;
				break;
			}
			}
		}
		finally
		{
			Source = source;
		}
	}

	private static byte ClipId(AudioClip clip)
	{
		if (clip == null)
		{
			return 0;
		}
		if (clip == _roar)
		{
			return 1;
		}
		if (clip == _boom)
		{
			return 2;
		}
		if (clip == _spit)
		{
			return 3;
		}
		if (clip == _splat)
		{
			return 4;
		}
		if (clip == _whoosh)
		{
			return 5;
		}
		if (clip == _thud)
		{
			return 6;
		}
		return 0;
	}

	private static AudioClip ClipById(byte id)
	{
		return id switch
		{
			1 => Roar, 
			2 => Boom, 
			3 => Spit, 
			4 => Splat, 
			5 => Whoosh, 
			6 => Thud, 
			_ => null, 
		};
	}

	public static Color Hdr(Color c, float intensity, float alpha)
	{
		return new Color(c.r * intensity, c.g * intensity, c.b * intensity, Mathf.Clamp01(alpha));
	}

	internal static void SetColor(Renderer r, Color c)
	{
		if (_mpb == null)
		{
			_mpb = new MaterialPropertyBlock();
		}
		_mpb.SetColor("_Color", c);
		r.SetPropertyBlock(_mpb);
	}

	private static Mesh BuildRing(float inner, float outer, int seg)
	{
		Mesh mesh = new Mesh
		{
			name = "FX Ring",
			hideFlags = HideFlags.DontSave
		};
		Vector3[] array = new Vector3[(seg + 1) * 2];
		Color[] array2 = new Color[array.Length];
		int[] array3 = new int[seg * 6];
		for (int i = 0; i <= seg; i++)
		{
			float f = (float)i / (float)seg * MathF.PI * 2f;
			Vector3 vector = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
			array[i * 2] = vector * inner;
			array[i * 2 + 1] = vector * outer;
			array2[i * 2] = new Color(1f, 1f, 1f, (inner > 0f) ? 0.15f : 1f);
			array2[i * 2 + 1] = new Color(1f, 1f, 1f, (inner > 0f) ? 1f : 0.2f);
			if (i == seg)
			{
				break;
			}
			int num = i * 6;
			int num2 = (array3[num] = i * 2);
			array3[num + 1] = num2 + 2;
			array3[num + 2] = num2 + 1;
			array3[num + 3] = num2 + 1;
			array3[num + 4] = num2 + 2;
			array3[num + 5] = num2 + 3;
		}
		mesh.vertices = array;
		mesh.colors = array2;
		mesh.triangles = array3;
		mesh.RecalculateBounds();
		return mesh;
	}

	private static GameObject MeshObject(string name, Mesh mesh, Vector3 pos, Color color)
	{
		GameObject gameObject = new GameObject(name);
		gameObject.transform.position = pos;
		gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterial = Transparent;
		meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
		meshRenderer.receiveShadows = false;
		SetColor(meshRenderer, color);
		return gameObject;
	}

	public static void Shockwave(Vector3 position, float radius, Color color, float duration = 0.55f)
	{
		Emit(new FxEvent
		{
			kind = FxKind.Shockwave,
			position = position,
			color = color,
			a = radius,
			b = duration
		});
		GameObject go = MeshObject("Shockwave", RingMesh, position + Vector3.up * 0.08f, Hdr(color, 3f, 1f));
		MeshRenderer mr = go.GetComponent<MeshRenderer>();
		FXAnimator fXAnimator = go.AddComponent<FXAnimator>();
		fXAnimator.duration = duration;
		fXAnimator.update = delegate(float t)
		{
			float num = 1f - Mathf.Pow(1f - t, 3f);
			go.transform.localScale = new Vector3(radius * num, 1f, radius * num);
			SetColor(mr, Hdr(color, 3f, 1f - t));
		};
		GameObject dust = MeshObject("Shockwave Dust", DiscMesh, position + Vector3.up * 0.05f, Hdr(color, 0.6f, 0.5f));
		MeshRenderer dmr = dust.GetComponent<MeshRenderer>();
		FXAnimator fXAnimator2 = dust.AddComponent<FXAnimator>();
		fXAnimator2.duration = duration * 1.6f;
		fXAnimator2.update = delegate(float t)
		{
			float num = 1f - Mathf.Pow(1f - t, 2f);
			dust.transform.localScale = new Vector3(radius * 0.85f * num, 1f, radius * 0.85f * num);
			SetColor(dmr, Hdr(color, 0.6f, 0.5f * (1f - t)));
		};
	}

	public static void Flash(Vector3 position, Color color, float intensity, float range, float duration = 0.25f)
	{
		Emit(new FxEvent
		{
			kind = FxKind.Flash,
			position = position,
			color = color,
			a = intensity,
			b = range,
			c = duration
		});
		GameObject gameObject = new GameObject("Flash");
		gameObject.transform.position = position;
		Light l = gameObject.AddComponent<Light>();
		l.type = LightType.Point;
		l.color = color;
		l.range = range;
		l.intensity = intensity;
		l.shadows = LightShadows.None;
		FXAnimator fXAnimator = gameObject.AddComponent<FXAnimator>();
		fXAnimator.duration = duration;
		fXAnimator.update = delegate(float t)
		{
			l.intensity = intensity * (1f - t) * (1f - t);
		};
	}

	public static void Shake(float amplitude, float duration, Vector3 source, float falloffDistance = 25f)
	{
		Emit(new FxEvent
		{
			kind = FxKind.Shake,
			position = source,
			a = amplitude,
			b = duration,
			c = falloffDistance
		});
		CityPlayerController active = CityPlayerController.Active;
		if (active == null || active.playerCamera == null)
		{
			return;
		}
		float num = Vector3.Distance(active.transform.position, source);
		float num2 = Mathf.Clamp01(1f - num / falloffDistance);
		if (!(num2 <= 0f))
		{
			CameraShake cameraShake = active.playerCamera.GetComponent<CameraShake>();
			if (cameraShake == null)
			{
				cameraShake = active.playerCamera.gameObject.AddComponent<CameraShake>();
			}
			cameraShake.Add(amplitude * num2, duration);
		}
	}

	public static GameObject Bubble(Transform follow, Vector3 offset, float radius, Color color, float duration)
	{
		if (Source != null && follow == Source.transform)
		{
			Emit(new FxEvent
			{
				kind = FxKind.Bubble,
				position = offset,
				color = color,
				a = radius,
				b = duration
			});
		}
		GameObject go = new GameObject("Shield");
		go.transform.SetParent(follow, worldPositionStays: false);
		go.transform.localPosition = offset;
		go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
		MeshRenderer mr = go.AddComponent<MeshRenderer>();
		mr.sharedMaterial = Transparent;
		mr.shadowCastingMode = ShadowCastingMode.Off;
		FXAnimator fXAnimator = go.AddComponent<FXAnimator>();
		fXAnimator.duration = duration;
		fXAnimator.update = delegate(float t)
		{
			float num = 0.75f + 0.25f * Mathf.Sin(Time.time * 9f);
			float num2 = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((1f - t) / 0.15f);
			go.transform.localScale = Vector3.one * radius * 2f * (0.96f + 0.04f * num);
			SetColor(mr, Hdr(color, 1.6f, 0.22f * num2 * num));
		};
		return go;
	}

	public static void Sound(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f)
	{
		if (!(clip == null))
		{
			byte b = ClipId(clip);
			if (b != 0)
			{
				Emit(new FxEvent
				{
					kind = FxKind.Sound,
					clip = b,
					position = position,
					a = volume,
					b = pitch
				});
			}
			GameObject gameObject = new GameObject("FX Sound");
			gameObject.transform.position = position;
			AudioSource audioSource = gameObject.AddComponent<AudioSource>();
			audioSource.clip = clip;
			audioSource.spatialBlend = 1f;
			audioSource.rolloffMode = AudioRolloffMode.Linear;
			audioSource.minDistance = 4f;
			audioSource.maxDistance = 70f;
			audioSource.volume = Mathf.Clamp01(volume * HUDAudio.Volume);
			audioSource.pitch = pitch;
			audioSource.Play();
			UnityEngine.Object.Destroy(gameObject, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
		}
	}

	private static AudioClip Synth(string name, float seconds, Func<float, float, float> fn, float noiseSmoothing = 0.6f)
	{
		int num = Mathf.CeilToInt(seconds * 44100f);
		float[] array = new float[num];
		System.Random random = new System.Random(name.GetHashCode());
		float num2 = 0f;
		for (int i = 0; i < num; i++)
		{
			num2 = Mathf.Lerp((float)random.NextDouble() * 2f - 1f, num2, noiseSmoothing);
			array[i] = Mathf.Clamp(fn((float)i / 44100f, num2), -1f, 1f);
		}
		AudioClip audioClip = AudioClip.Create("Bounty_" + name, num, 1, 44100, stream: false);
		audioClip.SetData(array, 0);
		audioClip.hideFlags = HideFlags.DontSave;
		return audioClip;
	}
}
