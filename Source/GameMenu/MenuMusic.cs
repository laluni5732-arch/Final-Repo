using System;
using System.Linq;
using UnityEngine;

namespace GameMenu;

public class MenuMusic : MonoBehaviour
{
	public const string Folder = "Music";

	public const string ClipName = "MainMenuMusic";

	private const float BaseVolume = 0.8f;

	private const float FadeIn = 2f;

	private const float FadeOut = 1.4f;

	private static MenuMusic _instance;

	private static int _menus;

	private AudioSource _src;

	private float _fade;

	private float _lastReal = -1f;

	public static bool Playing
	{
		get
		{
			if (_instance != null && _instance._src != null)
			{
				return _instance._src.isPlaying;
			}
			return false;
		}
	}

	public static float CurrentVolume
	{
		get
		{
			if (!(_instance != null) || !(_instance._src != null))
			{
				return 0f;
			}
			return _instance._src.volume;
		}
	}

	private bool Wanted
	{
		get
		{
			if (_menus > 0 && !GameFlow.IsLoading)
			{
				return !GameFlow.InGame;
			}
			return false;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_instance = null;
		_menus = 0;
	}

	public static void Ensure()
	{
		if (!(_instance != null))
		{
			GameObject obj = new GameObject("[Menu Music]");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			_instance = obj.AddComponent<MenuMusic>();
		}
	}

	public static AudioClip FindClip()
	{
		AudioClip audioClip = Resources.Load<AudioClip>("Music/MainMenuMusic");
		if (audioClip != null)
		{
			return audioClip;
		}
		return Resources.LoadAll<AudioClip>("Music").OrderBy((AudioClip c) => c.name, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
	}

	internal static void MenuOpened()
	{
		_menus++;
	}

	internal static void MenuClosed()
	{
		_menus = Mathf.Max(0, _menus - 1);
	}

	private void Awake()
	{
		_src = base.gameObject.AddComponent<AudioSource>();
		_src.playOnAwake = false;
		_src.loop = true;
		_src.spatialBlend = 0f;
		_src.priority = 0;
		_src.ignoreListenerPause = true;
		_src.volume = 0f;
	}

	private void Update()
	{
		float realtimeSinceStartup = Time.realtimeSinceStartup;
		float num = ((_lastReal < 0f) ? 0f : Mathf.Clamp(realtimeSinceStartup - _lastReal, 0f, 5f));
		_lastReal = realtimeSinceStartup;
		float num2 = 0.8f * Mathf.Clamp01(GameSettings.Current.musicVolume / 100f);
		if (Wanted)
		{
			if (!_src.isPlaying)
			{
				if (_src.clip == null)
				{
					_src.clip = FindClip();
				}
				if (_src.clip == null)
				{
					return;
				}
				_fade = 0f;
				_src.time = 0f;
				_src.Play();
			}
			_fade = Mathf.MoveTowards(_fade, 1f, num / 2f);
		}
		else if (_src.isPlaying)
		{
			_fade = Mathf.MoveTowards(_fade, 0f, num / 1.4f);
			if (_fade <= 0f)
			{
				_src.Stop();
				_src.clip = null;
			}
		}
		_src.volume = num2 * _fade * _fade;
	}
}
