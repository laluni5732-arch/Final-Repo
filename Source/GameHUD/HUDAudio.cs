using System;
using UnityEngine;

namespace GameHUD;

public static class HUDAudio
{
	private const int Rate = 44100;

	private static AudioSource _source;

	private static AudioClip _shot;

	private static AudioClip _shotgun;

	private static AudioClip _swing;

	private static AudioClip _dry;

	private static AudioClip _reload;

	private static AudioClip _pickup;

	private static AudioClip _heal;

	private static AudioClip _hurt;

	private static AudioClip _crack;

	private static AudioClip _click;

	private static AudioClip _deny;

	public static float Volume = 0.8f;

	public static AudioClip Shot
	{
		get
		{
			if (!(_shot != null))
			{
				return _shot = Make("Shot", 0.32f, (float t, float n) => n * Mathf.Exp((0f - t) * 26f) * 0.7f + Mathf.Sin(MathF.PI * 190f * t) * Mathf.Exp((0f - t) * 16f) * 0.6f, 0.35f);
			}
			return _shot;
		}
	}

	public static AudioClip Shotgun
	{
		get
		{
			if (!(_shotgun != null))
			{
				return _shotgun = Make("Shotgun", 0.5f, (float t, float n) => n * Mathf.Exp((0f - t) * 11f) * 0.8f + Mathf.Sin(MathF.PI * 124f * t) * Mathf.Exp((0f - t) * 9f) * 0.7f, 0.22f);
			}
			return _shotgun;
		}
	}

	public static AudioClip Swing
	{
		get
		{
			if (!(_swing != null))
			{
				return _swing = Make("Swing", 0.26f, (float t, float n) => n * Mathf.Pow(Mathf.Sin(MathF.PI * t / 0.26f), 2f) * 0.45f, 0.08f);
			}
			return _swing;
		}
	}

	public static AudioClip DryFire
	{
		get
		{
			if (!(_dry != null))
			{
				return _dry = Make("Dry", 0.06f, (float t, float n) => Mathf.Sin(MathF.PI * 5200f * t) * Mathf.Exp((0f - t) * 160f) * 0.5f + n * Mathf.Exp((0f - t) * 300f) * 0.3f, 1f);
			}
			return _dry;
		}
	}

	public static AudioClip Reload
	{
		get
		{
			if (!(_reload != null))
			{
				return _reload = Make("Reload", 0.32f, delegate(float t, float n)
				{
					float num = Click(t, 0f, 1900f);
					float num2 = Click(t, 0.17f, 1300f);
					return (num + num2) * 0.5f + n * (Mathf.Exp((0f - t) * 90f) + Mathf.Exp((0f - Mathf.Abs(t - 0.17f)) * 90f)) * 0.15f;
				}, 1f);
			}
			return _reload;
		}
	}

	public static AudioClip Pickup
	{
		get
		{
			if (!(_pickup != null))
			{
				return _pickup = Make("Pickup", 0.2f, (float t, float n) => Mathf.Sin(MathF.PI * 2f * ((t < 0.08f) ? 880f : 1320f) * t) * Mathf.Exp((0f - t % 0.08f) * 30f) * 0.35f, 1f);
			}
			return _pickup;
		}
	}

	public static AudioClip HealSound
	{
		get
		{
			if (!(_heal != null))
			{
				return _heal = Make("Heal", 0.45f, (float t, float n) => Mathf.Sin(MathF.PI * 2f * (380f + 900f * t) * t) * Mathf.Sin(MathF.PI * t / 0.45f) * 0.3f, 1f);
			}
			return _heal;
		}
	}

	public static AudioClip Hurt
	{
		get
		{
			if (!(_hurt != null))
			{
				return _hurt = Make("Hurt", 0.3f, (float t, float n) => Mathf.Sin(MathF.PI * 140f * t) * Mathf.Exp((0f - t) * 14f) * 0.8f + n * Mathf.Exp((0f - t) * 40f) * 0.3f, 0.3f);
			}
			return _hurt;
		}
	}

	public static AudioClip SegmentBreak
	{
		get
		{
			if (!(_crack != null))
			{
				return _crack = Make("Crack", 0.4f, (float t, float n) => n * Mathf.Exp((0f - t) * 18f) * 0.45f + Mathf.Sin(MathF.PI * 4200f * t) * Mathf.Exp((0f - t) * 22f) * 0.25f + Mathf.Sin(MathF.PI * 280f * t) * Mathf.Exp((0f - t) * 10f) * 0.4f, 0.6f);
			}
			return _crack;
		}
	}

	public static AudioClip UIClick
	{
		get
		{
			if (!(_click != null))
			{
				return _click = Make("Click", 0.05f, (float t, float n) => Mathf.Sin(MathF.PI * 3000f * t) * Mathf.Exp((0f - t) * 120f) * 0.35f, 1f);
			}
			return _click;
		}
	}

	public static AudioClip Deny
	{
		get
		{
			if (!(_deny != null))
			{
				return _deny = Make("Deny", 0.18f, (float t, float n) => Mathf.Sign(Mathf.Sin(MathF.PI * 320f * t)) * Mathf.Exp((0f - t) * 14f) * 0.18f, 1f);
			}
			return _deny;
		}
	}

	public static event Action<AudioClip> Played;

	public static void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
	{
		if (!(clip == null))
		{
			HUDAudio.Played?.Invoke(clip);
			if (_source == null)
			{
				GameObject obj = new GameObject("HUD Audio")
				{
					hideFlags = HideFlags.HideAndDontSave
				};
				UnityEngine.Object.DontDestroyOnLoad(obj);
				_source = obj.AddComponent<AudioSource>();
				_source.spatialBlend = 0f;
				_source.playOnAwake = false;
				_source.ignoreListenerPause = true;
			}
			_source.pitch = pitch;
			_source.PlayOneShot(clip, volume * Volume);
		}
	}

	private static float Click(float t, float at, float freq)
	{
		float num = t - at;
		if (!(num < 0f))
		{
			return Mathf.Sin(MathF.PI * 2f * freq * num) * Mathf.Exp((0f - num) * 90f);
		}
		return 0f;
	}

	private static AudioClip Make(string name, float seconds, Func<float, float, float> f, float noiseSmooth)
	{
		int num = Mathf.Max(1, (int)(44100f * seconds));
		float[] array = new float[num];
		System.Random random = new System.Random(name.GetHashCode());
		float num2 = 0f;
		for (int i = 0; i < num; i++)
		{
			num2 = Mathf.Lerp(num2, (float)random.NextDouble() * 2f - 1f, noiseSmooth);
			float arg = (float)i / 44100f;
			float num3 = Mathf.Clamp01((float)(num - i) / 441f);
			array[i] = Mathf.Clamp(f(arg, num2) * num3, -1f, 1f);
		}
		AudioClip audioClip = AudioClip.Create("HUD_" + name, num, 1, 44100, stream: false);
		audioClip.SetData(array, 0);
		audioClip.hideFlags = HideFlags.DontSave;
		return audioClip;
	}
}
