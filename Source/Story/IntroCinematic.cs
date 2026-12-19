using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Bounties;
using Characters;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using GameMenu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Vehicles;
using Voices;

namespace Story;

public class IntroCinematic : MonoBehaviour
{
	private class Spin : MonoBehaviour
	{
		public Vector3 axis = Vector3.up;

		public float degreesPerSecond = 6f;

		public float tick;

		private float _acc;

		private void Update()
		{
			if (tick <= 0f)
			{
				base.transform.Rotate(axis, degreesPerSecond * Time.unscaledDeltaTime, Space.Self);
				return;
			}
			_acc += Time.unscaledDeltaTime;
			while (_acc >= tick)
			{
				_acc -= tick;
				base.transform.Rotate(axis, degreesPerSecond * tick, Space.Self);
			}
		}
	}

	private class Blink : MonoBehaviour
	{
		public Light light;

		public GameObject bulb;

		public float period = 1.4f;

		public float on = 0.35f;

		private void Update()
		{
			bool flag = Mathf.Repeat(Time.unscaledTime, period) < on;
			if (light != null)
			{
				light.enabled = flag;
			}
			if (bulb != null && bulb.activeSelf != flag)
			{
				bulb.SetActive(flag);
			}
		}
	}

	private sealed class HomeRefs
	{
		public Transform s;

		public Light lamp;

		public Light neon;

		public GameObject windowGlow;

		public GameObject lampPole;

		public GameObject lampShade;
	}

	private class Spark : MonoBehaviour
	{
		public Light light;

		private float _next;

		private void Update()
		{
			if (!(light == null) && !(Time.unscaledTime < _next))
			{
				light.intensity = ((UnityEngine.Random.value < 0.4f) ? UnityEngine.Random.Range(3f, 7f) : 0.3f);
				_next = Time.unscaledTime + UnityEngine.Random.Range(0.03f, 0.15f);
			}
		}
	}

	private class Mover : MonoBehaviour
	{
		public Vector3 velocity;

		public int wrapAxis = 2;

		public float wrapMin;

		public float wrapSpan;

		private void Update()
		{
			Vector3 localPosition = base.transform.localPosition + ((base.transform.parent != null) ? base.transform.parent.InverseTransformVector(velocity) : velocity) * Time.unscaledDeltaTime;
			if (wrapSpan > 0f)
			{
				float num = localPosition[wrapAxis];
				if (num < wrapMin)
				{
					num += wrapSpan;
				}
				else if (num > wrapMin + wrapSpan)
				{
					num -= wrapSpan;
				}
				localPosition[wrapAxis] = num;
			}
			base.transform.localPosition = localPosition;
		}
	}

	private class Glitch : MonoBehaviour
	{
		public Text text;

		private float _next;

		private void Update()
		{
			if (!(text == null) && !(Time.unscaledTime < _next))
			{
				bool flag = UnityEngine.Random.value < 0.25f;
				Color color = text.color;
				color.a = (flag ? 0.15f : 1f);
				text.color = color;
				base.transform.localPosition = new Vector3(flag ? 0.006f : 0f, base.transform.localPosition.y, base.transform.localPosition.z);
				_next = Time.unscaledTime + (flag ? 0.05f : UnityEngine.Random.Range(0.15f, 0.6f));
			}
		}
	}

	[Flags]
	public enum Phase
	{
		None = 0,
		Intro = 1,
		WakeUp = 2,
		Both = 3
	}

	private static readonly Dictionary<string, (string big, string small, (string text, string spoken)[] lines)> ChapterText = new Dictionary<string, (string, string, (string, string)[])>
	{
		["subs"] = ("THE SUBS", "CHAPTER TWO", new(string, string)[2]
		{
			("The Subs. Fences, lawns and quiet streets, for the people who still have something to lose.", null),
			("Smugglers, fences and forgers hide behind the hedges. HSC calls them pests, and sends hunters like you.", "Smugglers, fences and forgers hide behind the hedges. H.S.C. calls them pests, and sends hunters like you.")
		}),
		["slums"] = ("THE SLUMS", "CHAPTER THREE", new(string, string)[3]
		{
			("The Slums. You were born here, long before HSC owned your name.", "The Slums. You were born here, long before H.S.C. owned your name."),
			("The streets remember you, even if you don't remember them.", null),
			("Crime bosses run the blocks. HSC runs the crime bosses.", "Crime bosses run the blocks. H.S.C. runs the crime bosses.")
		}),
		["rich"] = ("THE RICH DISTRICT", "CHAPTER FOUR", new(string, string)[3]
		{
			("The Rich district. Clean air, gold glass, and prices three times higher for anyone who doesn't belong.", null),
			("Up here, criminals give orders from penthouses, and HSC sends them flowers.", "Up here, criminals give orders from penthouses, and H.S.C. sends them flowers."),
			("Somewhere up there are the people who decided what your life was worth.", null)
		}),
		["hotel"] = ("THE HOTEL", "FINAL CHAPTER", new(string, string)[3]
		{
			("The hotel. Marchetti owns the top floors, and HSC keeps a room up there it never puts on a bill.", "The hotel. Marchetti owns the top floors, and H.S.C. keeps a room up there it never puts on a bill."),
			("Floor after floor of guards, cameras, and people who owe HSC a favour.", "Floor after floor of guards, cameras, and people who owe H.S.C. a favour."),
			("Whatever they took from you, it's up there.", null)
		})
	};

	private Action _chapterNext;

	private Func<IEnumerator> _film;

	private string _filmName = "";

	private List<MemoryLine> _filmLines;

	private static readonly Color CFather = new Color(0.45f, 0.7f, 1f);

	private static readonly Color CHer = new Color(1f, 0.55f, 0.8f);

	public static string OnlyScene;

	private CharacterDefinition _hero;

	private Phase _phases;

	private Action _done;

	private bool _finished;

	private float _beat;

	private bool _skip;

	private bool _needRelease;

	private float _skipHeld;

	private float _skipShow = 4f;

	private const float SkipHoldTime = 1f;

	private bool _tookOver;

	private Camera _cam;

	private Camera _playerCam;

	private readonly List<AudioListener> _listeners = new List<AudioListener>();

	private readonly List<Canvas> _hidden = new List<Canvas>();

	private readonly List<Renderer> _playerRenderers = new List<Renderer>();

	private readonly List<GameObject> _rain = new List<GameObject>();

	private CityPlayerController _pc;

	private Vector3 _stageBase;

	private bool _fog;

	private FogMode _fogMode;

	private float _fogDensity;

	private Color _fogColor;

	private Color _ambSky;

	private Color _ambEq;

	private Color _ambGround;

	private AmbientMode _ambMode;

	private float _ambIntensity;

	private Light _sun;

	private float _sunIntensity;

	private Transform _set;

	private readonly List<Coroutine> _sceneRoutines = new List<Coroutine>();

	private Func<float, (Vector3 pos, Quaternion rot, float fov)> _shot;

	private float _shotStart;

	private float _shotLength;

	private float _shake;

	private AudioSource _music;

	private AudioSource _sfx;

	private float _musicWant;

	private Canvas _canvas;

	private RectTransform _barTop;

	private RectTransform _barBottom;

	private Text _subWho;

	private Text _subText;

	private Text _title;

	private Text _titleSmall;

	private Text _skipText;

	private Image _black;

	private Image _white;

	private Image _skipFill;

	private Image _lidTop;

	private Image _lidBottom;

	private CanvasGroup _titleGroup;

	private CanvasGroup _subGroup;

	private CanvasGroup _skipGroup;

	private RectTransform _bootPanel;

	private Text _boot;

	private Text _stamp;

	private float _letterbox;

	private float _letterboxWant;

	private float _titleWant;

	private float _subWant;

	private float _blackAlpha;

	private float _flash;

	private const float BarHeight = 132f;

	private string _stampText = "";

	private static readonly Color CNarrator = new Color(0.78f, 0.84f, 0.92f);

	private static readonly Color CStalbert = new Color(1f, 0.8f, 0.35f);

	private static readonly Color CHsc = new Color(0.3f, 0.85f, 1f);

	private static readonly Color CDoctor = new Color(0.5f, 1f, 0.7f);

	private static readonly Color CNurse = new Color(0.75f, 1f, 0.85f);

	private static readonly Color CCollector = new Color(1f, 0.32f, 0.38f);

	private static readonly Color CSystem = new Color(0.45f, 1f, 0.85f);

	private static CharacterDefinition PlayerHero
	{
		get
		{
			if (!(PlayerCharacter.Local != null))
			{
				return null;
			}
			return PlayerCharacter.Local.Definition;
		}
	}

	private CharacterDefinition FatherDef
	{
		get
		{
			if (!StoryState.PlaysDaughter)
			{
				return _hero;
			}
			return CharacterRoster.Find(StoryState.FormerCharacter) ?? _hero;
		}
	}

	private static CharacterDefinition DaughterDef => CharacterRoster.Find("daughter");

	public static IntroCinematic Current { get; private set; }

	public static bool Playing => Current != null;

	public static string SceneName { get; private set; } = "";

	private Color HeroColor
	{
		get
		{
			if (!(_hero != null))
			{
				return new Color(0.2f, 0.95f, 0.88f);
			}
			return _hero.accent;
		}
	}

	private static VoiceProfile HeroVoice => PhoneCall.PlayerVoice?.Invoke() ?? VoiceCast.Player;

	public static bool PlayChapter(string id, Action done)
	{
		string key = (id ?? "").Trim().ToLowerInvariant();
		if (!ChapterText.ContainsKey(key) || Current != null)
		{
			try
			{
				done?.Invoke();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			return false;
		}
		IntroCinematic c = PlayFilm("chapter-" + key, PlayerHero, done);
		c._film = () => c.Chapter(key);
		return true;
	}

	private IEnumerator Chapter(string key)
	{
		(string, string, (string, string)[]) tuple = ChapterText[key];
		string item = tuple.Item1;
		string item2 = tuple.Item2;
		(string text, string spoken)[] lines = tuple.Item3;
		(string, string)[] array = lines;
		for (int i = 0; i < array.Length; i++)
		{
			var (text, text2) = array[i];
			try
			{
				VoiceBank.Prefetch(VoiceCast.Narrator, text2 ?? text);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
		ClearSet();
		CityLook();
		if (key == "hotel")
		{
			HotelFlight();
		}
		else
		{
			ZoneFlight((key == "subs") ? ZoneId.Subs : ((key == "slums") ? ZoneId.Slums : ZoneId.Rich));
		}
		Also(FadeBlack(0f, 1.6f));
		Also(TitleCard(item, item2, 1.1f, 4.4f));
		yield return Wait(5.6f);
		for (int j = 0; j < lines.Length; j++)
		{
			if (j == 1)
			{
				NextChapterShot();
			}
			yield return Narrate(lines[j].text, lines[j].spoken);
		}
		yield return Wait(1.2f);
		yield return FadeBlack(1f, 0.9f);
	}

	private void NextChapterShot()
	{
		Action chapterNext = _chapterNext;
		_chapterNext = null;
		chapterNext?.Invoke();
	}

	private void ZoneFlight(ZoneId zone)
	{
		FindZoneStreet(zone, out var a, out var b);
		Vector3 center = (CityZones.HasLayout ? CityZones.LabelPoint(zone) : ((a + b) * 0.5f));
		float num = 160f;
		foreach (var (zoneId, rect) in CityZones.Regions)
		{
			if (zoneId == zone && rect.Contains(new Vector2(center.x, center.z)))
			{
				num = Mathf.Max(rect.width, rect.height);
				break;
			}
		}
		center.y = GroundAt(center, a.y);
		float radius = Mathf.Clamp(num * 0.42f, 70f, 150f);
		float a2 = UnityEngine.Random.Range(0f, 360f);
		float num2 = center.y + 55f;
		for (int i = 0; i <= 12; i++)
		{
			Vector3 p = Orbit(center, radius, a2 + (float)i * 5f, 0f);
			num2 = Mathf.Max(num2, RoofAt(p) + 22f);
		}
		float height = num2 - center.y;
		ShotF(16f, delegate(float t)
		{
			Vector3 vector = Orbit(center, radius, a2 + t * 60f, height - t * 6f);
			Vector3 at = center + Vector3.up * 4f;
			return (pos: vector, rot: Look(vector, at), fov: 50f);
		});
		_chapterNext = delegate
		{
			Vector3 dir = (b - a).normalized;
			float num3 = 0f;
			for (int j = 0; j <= 8; j++)
			{
				num3 = Mathf.Max(num3, RoofAt(Vector3.Lerp(a, b, (float)j / 8f)) - a.y);
			}
			float hi = Mathf.Max(26f, num3 + 8f);
			float lo = Mathf.Max(13f, num3 + 4f);
			_flash = 0.15f;
			ShotF(16f, delegate(float t)
			{
				Vector3 vector = Vector3.Lerp(a, b, 0.1f + t * 0.75f) + Vector3.up * Mathf.Lerp(hi, lo, t);
				Vector3 at = vector + dir * 40f + Vector3.down * Mathf.Lerp(hi * 0.55f, lo * 0.5f, t);
				return (pos: vector, rot: Look(vector, at), fov: 52f);
			});
		};
	}

	private void HotelFlight()
	{
		Facility facility = StoryHotel();
		if (facility == null || facility.root == null)
		{
			ZoneFlight(ZoneId.Rich);
			return;
		}
		Bounds bounds = new Bounds(facility.door, Vector3.one);
		Renderer[] componentsInChildren = facility.root.GetComponentsInChildren<Renderer>();
		foreach (Renderer renderer in componentsInChildren)
		{
			if (renderer.enabled && !(renderer is ParticleSystemRenderer))
			{
				bounds.Encapsulate(renderer.bounds);
			}
		}
		float top = Mathf.Max(bounds.max.y, facility.door.y + 20f);
		Vector3 outw = facility.outward;
		outw.y = 0f;
		outw = ((outw.sqrMagnitude > 0.0001f) ? outw.normalized : Vector3.back);
		Vector3 side = Vector3.Cross(Vector3.up, outw);
		Vector3 door = facility.door;
		float back = Mathf.Max(34f, (top - door.y) * 0.55f);
		ShotF(16f, delegate(float t)
		{
			Vector3 vector = door + outw * back + side * Mathf.Lerp(-10f, 6f, t) + Vector3.up * Mathf.Lerp(3f, (top - door.y) * 0.45f, t);
			Vector3 at = door + Vector3.up * Mathf.Lerp((top - door.y) * 0.35f, (top - door.y) * 0.85f, t);
			return (pos: vector, rot: Look(vector, at), fov: 48f);
		});
		Vector3 roof = ((Mathf.Max(bounds.extents.x, bounds.extents.z) > 3f) ? new Vector3(bounds.center.x, top, bounds.center.z) : (new Vector3(door.x, top, door.z) - outw * 6f));
		Vector3 crest = door + outw * (back * 1.15f) + Vector3.up * (top - door.y + 9f);
		_chapterNext = delegate
		{
			_flash = 0.15f;
			ShotF(16f, delegate(float t)
			{
				Vector3 vector = crest + side * Mathf.Lerp(-12f, 12f, t) + Vector3.up * Mathf.Lerp(0f, 3f, t) - outw * (back * 0.25f * t);
				return (pos: vector, rot: Look(vector, roof + Vector3.up * 2f), fov: 46f);
			});
		};
	}

	private static Facility StoryHotel()
	{
		Facility result = null;
		foreach (Facility item in CityFacilities.OfKind(FacilityKind.Hotel))
		{
			if (StoryState.HasFlag("story-hotel:" + item.id))
			{
				return item;
			}
		}
		Vector3 vector = ((CityPlayerSpawner.Player != null) ? CityPlayerSpawner.Player.transform.position : Vector3.zero);
		float num = float.MaxValue;
		foreach (Facility item2 in CityFacilities.OfKind(FacilityKind.Hotel))
		{
			float num2 = (item2.door - vector).sqrMagnitude + ((item2.zone == ZoneId.Rich) ? 0f : 1E+09f);
			if (num2 < num)
			{
				num = num2;
				result = item2;
			}
		}
		return result;
	}

	private static Vector3 Orbit(Vector3 c, float radius, float deg, float up)
	{
		return c + new Vector3(Mathf.Sin(deg * (MathF.PI / 180f)), 0f, Mathf.Cos(deg * (MathF.PI / 180f))) * radius + Vector3.up * up;
	}

	private static float RoofAt(Vector3 p)
	{
		if (!Physics.Raycast(new Vector3(p.x, 900f, p.z), Vector3.down, out var hitInfo, 1500f, -1, QueryTriggerInteraction.Ignore))
		{
			return p.y;
		}
		return hitInfo.point.y;
	}

	private static float GroundAt(Vector3 p, float fallback)
	{
		float num = float.MaxValue;
		Vector3[] array = new Vector3[5]
		{
			Vector3.zero,
			new Vector3(6f, 0f, 0f),
			new Vector3(-6f, 0f, 0f),
			new Vector3(0f, 0f, 6f),
			new Vector3(0f, 0f, -6f)
		};
		for (int i = 0; i < array.Length; i++)
		{
			Vector3 vector = array[i];
			if (Physics.Raycast(new Vector3(p.x + vector.x, 900f, p.z + vector.z), Vector3.down, out var hitInfo, 1500f, -1, QueryTriggerInteraction.Ignore))
			{
				num = Mathf.Min(num, hitInfo.point.y);
			}
		}
		if (!(num < float.MaxValue))
		{
			return fallback;
		}
		return num;
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> ChapterScript()
	{
		foreach (KeyValuePair<string, (string, string, (string, string)[])> kv in ChapterText)
		{
			(string text, string spoken)[] item = kv.Value.Item3;
			for (int i = 0; i < item.Length; i++)
			{
				var (text, spoken) = item[i];
				yield return new ScriptedLine(VoiceCast.Narrator, text, spoken, "Chapter: " + kv.Key);
			}
		}
	}

	private static BountyRig HumanDad(Transform parent, Vector3 pos, float yaw, string name = "Father", float scale = 1f)
	{
		return CineKit.Person(parent, pos, yaw, new HumanLook
		{
			build = HumanBuild.Male,
			outfit = Outfit.Suit,
			hairStyle = 0,
			scale = 1.02f,
			skin = new Color(0.74f, 0.55f, 0.43f),
			hair = new Color(0.09f, 0.065f, 0.05f),
			top = new Color(0.17f, 0.18f, 0.21f),
			bottom = new Color(0.15f, 0.16f, 0.19f),
			shoes = new Color(0.04f, 0.035f, 0.03f),
			accent = new Color(0.2f, 0.4f, 0.82f)
		}, name, scale);
	}

	private static HumanLook KaliskyLook()
	{
		HumanLook humanLook = HumanFactory.Staff(Outfit.Doctor, 7);
		humanLook.build = HumanBuild.Male;
		humanLook.hairStyle = 0;
		humanLook.hair = new Color(0.55f, 0.55f, 0.56f);
		return humanLook;
	}

	private static HumanLook NurseLook()
	{
		HumanLook humanLook = HumanFactory.Staff(Outfit.Nurse, 11);
		humanLook.build = HumanBuild.Female;
		return humanLook;
	}

	private static HumanLook CollectorLook()
	{
		return new HumanLook
		{
			build = HumanBuild.Male,
			outfit = Outfit.Coat,
			scale = 1.06f,
			hairStyle = 0,
			skin = new Color(0.62f, 0.46f, 0.36f),
			hair = new Color(0.04f, 0.035f, 0.035f),
			top = new Color(0.05f, 0.05f, 0.06f),
			bottom = new Color(0.04f, 0.04f, 0.05f),
			shoes = new Color(0.02f, 0.02f, 0.02f),
			accent = new Color(0.8f, 0.1f, 0.15f),
			glow = new Color(0.7f, 0.06f, 0.12f)
		};
	}

	private static HumanLook TechLook(int seed)
	{
		HumanLook humanLook = HumanFactory.Staff(Outfit.Doctor, seed);
		humanLook.top = (humanLook.bottom = new Color(0.07f, 0.075f, 0.085f));
		humanLook.glow = new Color(0.3f, 0.85f, 1f);
		return humanLook;
	}

	private static HumanLook FrameLook(int i)
	{
		return new HumanLook
		{
			build = HumanBuild.Heavy,
			outfit = ((i % 2 != 0) ? Outfit.Jacket : Outfit.Worker),
			hairStyle = 2,
			scale = 1.04f,
			skin = new Color(0.42f, 0.4f, 0.38f),
			hair = new Color(0.1f, 0.1f, 0.1f),
			top = new Color(0.2f, 0.19f, 0.17f),
			bottom = new Color(0.13f, 0.13f, 0.13f),
			shoes = new Color(0.05f, 0.05f, 0.05f),
			accent = new Color(0.5f, 0.32f, 0.2f),
			glow = new Color(1f, 0.45f, 0.12f)
		};
	}

	private static Vector3 Dir(float yaw)
	{
		return new Vector3(Mathf.Sin(yaw * (MathF.PI / 180f)), 0f, Mathf.Cos(yaw * (MathF.PI / 180f)));
	}

	private static float YawTo(Vector3 from, Vector3 to)
	{
		return Mathf.Atan2(to.x - from.x, to.z - from.z) * 57.29578f;
	}

	private static Vector3 Front(Vector3 head, Vector3 facing, float dist, float side = 0f, float up = 0f)
	{
		facing.y = 0f;
		facing = ((facing.sqrMagnitude > 0.0001f) ? facing.normalized : Vector3.forward);
		Vector3 vector = Vector3.Cross(Vector3.up, facing);
		return head + facing * dist + vector * side + Vector3.up * up;
	}

	private void Close(float seconds, Vector3 head, Vector3 facing, float dist = 1.15f, float side = 0.32f, float fov = 30f)
	{
		head += Vector3.up * 0.1f;
		Shot(seconds, Front(head, facing, dist, side, 0.05f), head, Front(head, facing, dist * 0.84f, side * 0.84f, 0.04f), head, fov, fov - 3f);
	}

	private void MonitorShot(float seconds, Transform monitor, Vector3 normal)
	{
		if (!(monitor == null))
		{
			Vector3 vector = monitor.position + Vector3.up * 1.45f;
			normal.y = 0f;
			normal = ((normal.sqrMagnitude > 0.0001f) ? normal.normalized : Vector3.back);
			Shot(seconds, vector + normal * 2.05f + Vector3.up * 0.06f, vector, vector + normal * 1.8f + Vector3.up * 0.04f, vector, 34f, 32f);
		}
	}

	private void SubjectShot(float seconds, Vector3 head, float dist, float side)
	{
		Vector3 vector = head + Vector3.up * 0.18f;
		Shot(seconds, head + new Vector3(side, -0.02f, dist), vector, head + new Vector3(side * 0.85f, -0.02f, dist * 0.85f), vector, 36f, 33f);
	}

	private static void Seat(BountyRig rig, Vector3 hip)
	{
		if (!(rig == null) && !(rig.Root == null))
		{
			rig.Root.localPosition = hip - Vector3.up * rig.HipHeight;
			rig.Sit = 1f;
		}
	}

	private static void LookAt(BountyRig rig, Vector3 at)
	{
		if (!(rig == null))
		{
			rig.HasLookTarget = true;
			rig.LookTarget = at;
		}
	}

	private static void Show(BountyRig rig, bool on)
	{
		if (!(rig == null))
		{
			((rig.Root != null) ? rig.Root : rig.transform).gameObject.SetActive(on);
		}
	}

	private static Transform GlowRing(Transform parent, Vector3 center, float radius, float thickness, Material m, int n = 24)
	{
		Transform transform = new GameObject("Ring").transform;
		transform.SetParent(parent, worldPositionStays: false);
		transform.localPosition = center;
		float z = MathF.PI * 2f * radius / (float)n * 1.08f;
		for (int i = 0; i < n; i++)
		{
			float f = (float)i * MathF.PI * 2f / (float)n;
			Vector3 localPos = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * radius;
			CineKit.Box(transform, localPos, new Vector3(thickness, thickness, z), m, Quaternion.LookRotation(new Vector3(0f - Mathf.Sin(f), 0f, Mathf.Cos(f))), shadows: false);
		}
		return transform;
	}

	private static void Room(Transform s, float w, float d, float h, Material floor, Material wall, Material ceiling)
	{
		CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(w, 0.2f, d), floor, null, shadows: false);
		if (ceiling != null)
		{
			CineKit.Box(s, new Vector3(0f, h + 0.05f, 0f), new Vector3(w, 0.1f, d), ceiling, null, shadows: false);
		}
		CineKit.Box(s, new Vector3(0f, h * 0.5f, d * 0.5f), new Vector3(w, h, 0.2f), wall);
		CineKit.Box(s, new Vector3(0f, h * 0.5f, (0f - d) * 0.5f), new Vector3(w, h, 0.2f), wall);
		CineKit.Box(s, new Vector3((0f - w) * 0.5f, h * 0.5f, 0f), new Vector3(0.2f, h, d), wall);
		CineKit.Box(s, new Vector3(w * 0.5f, h * 0.5f, 0f), new Vector3(0.2f, h, d), wall);
	}

	private IEnumerator Settle()
	{
		yield return null;
		yield return null;
	}

	private HomeRefs HomeSet(string name, bool morning)
	{
		HomeRefs homeRefs = new HomeRefs();
		Transform transform = (homeRefs.s = NewSet(name));
		if (morning)
		{
			Stage(new Color(0.05f, 0.055f, 0.06f), new Color(0.1f, 0.1f, 0.11f), 0.01f, new Color(0.4f, 0.42f, 0.46f), new Color(0.3f, 0.28f, 0.26f), new Color(0.08f, 0.07f, 0.06f));
		}
		else
		{
			Stage(new Color(0.02f, 0.015f, 0.012f), new Color(0.04f, 0.03f, 0.02f), 0.01f, new Color(0.32f, 0.24f, 0.18f), new Color(0.22f, 0.16f, 0.12f), new Color(0.06f, 0.05f, 0.04f));
		}
		Material floor = CineKit.Lit(new Color(0.25f, 0.16f, 0.1f), 0f, 0.45f);
		Material wall = CineKit.Lit(new Color(0.42f, 0.33f, 0.26f), 0f, 0.2f);
		Room(transform, 7.2f, 7.2f, 2.8f, floor, wall, CineKit.Lit(new Color(0.3f, 0.26f, 0.22f)));
		Material m = CineKit.Lit(new Color(0.22f, 0.13f, 0.08f), 0f, 0.4f);
		Material m2 = CineKit.Lit(new Color(0.1f, 0.08f, 0.06f));
		Color c = (morning ? new Color(0.75f, 0.8f, 0.88f) : new Color(0.13f, 0.22f, 0.45f));
		homeRefs.windowGlow = CineKit.Box(transform, new Vector3(0.8f, 1.6f, 3.49f), new Vector3(1.6f, 1.1f, 0.02f), CineKit.Glow(c, morning ? 1.6f : 1.2f), null, shadows: false);
		CineKit.Box(transform, new Vector3(0.8f, 1.6f, 3.47f), new Vector3(0.05f, 1.1f, 0.05f), m2, null, shadows: false);
		CineKit.Box(transform, new Vector3(0.8f, 1.6f, 3.47f), new Vector3(1.6f, 0.05f, 0.05f), m2, null, shadows: false);
		CineKit.Box(transform, new Vector3(0.8f, 1.02f, 3.4f), new Vector3(1.8f, 0.05f, 0.2f), m);
		CineKit.Box(transform, new Vector3(0.8f, 2.18f, 3.47f), new Vector3(1.75f, 0.06f, 0.06f), m2, null, shadows: false);
		for (int i = -1; i <= 1; i += 2)
		{
			CineKit.Box(transform, new Vector3(0.8f + (float)i * 0.83f, 1.6f, 3.47f), new Vector3(0.06f, 1.2f, 0.06f), m2, null, shadows: false);
		}
		if (!morning)
		{
			Material m3 = CineKit.Glow(new Color(0.5f, 0.6f, 0.85f), 0.9f);
			System.Random random = new System.Random(44);
			for (int j = 0; j < 16; j++)
			{
				Mover mover = CineKit.Box(transform, new Vector3(0.05f + (float)random.NextDouble() * 1.5f, 1.1f + (float)random.NextDouble() * 1f, 3.465f), new Vector3(0.006f, 0.07f + (float)random.NextDouble() * 0.08f, 0.004f), m3, null, shadows: false).AddComponent<Mover>();
				mover.velocity = new Vector3(0f, 0f - (0.25f + (float)random.NextDouble() * 0.4f), 0f);
				mover.wrapAxis = 1;
				mover.wrapMin = 1.08f;
				mover.wrapSpan = 1.04f;
			}
			homeRefs.neon = CineKit.PointAt(transform, new Vector3(0.8f, 1f, 3.25f), new Color(1f, 0.3f, 0.6f), 0.5f, 1.6f);
			CineKit.Flicker flicker = homeRefs.neon.gameObject.AddComponent<CineKit.Flicker>();
			flicker.light = homeRefs.neon;
			flicker.baseIntensity = homeRefs.neon.intensity;
			flicker.amount = 0.15f;
			flicker.speed = 2f;
			CineKit.Box(transform, new Vector3(0.8f, 1.11f, 3.47f), new Vector3(1.5f, 0.012f, 0.01f), CineKit.Glow(new Color(1f, 0.3f, 0.6f), 2.5f), null, shadows: false);
		}
		else
		{
			CineKit.SpotAt(transform, new Vector3(0.8f, 2.4f, 3.3f), new Vector3(1.6f, 0.7f, 0.5f), new Color(0.85f, 0.9f, 1f), 1.1f, 70f, shadows: true);
		}
		Material m4 = CineKit.Lit(new Color(0.35f, 0.12f, 0.1f), 0f, 0.3f);
		CineKit.Box(transform, new Vector3(-1.2f, 0.25f, 2.6f), new Vector3(2.2f, 0.5f, 0.9f), m4);
		CineKit.Box(transform, new Vector3(-1.2f, 0.65f, 3f), new Vector3(2.2f, 0.7f, 0.25f), m4);
		for (int k = -1; k <= 1; k += 2)
		{
			CineKit.Box(transform, new Vector3(-1.2f + (float)k * 1.05f, 0.62f, 2.6f), new Vector3(0.14f, 0.28f, 0.9f), m4);
		}
		CineKit.Box(transform, new Vector3(-0.45f, 0.53f, 2.62f), new Vector3(0.6f, 0.05f, 0.7f), CineKit.Lit(new Color(0.55f, 0.45f, 0.25f), 0f, 0.1f), Quaternion.Euler(0f, 8f, 0f));
		homeRefs.lampPole = CineKit.Pillar(transform, new Vector3(1.6f, 0f, 2.6f), 0.08f, 1.5f, CineKit.Lit(new Color(0.15f, 0.12f, 0.1f), 0.6f, 0.5f));
		homeRefs.lampShade = CineKit.Ball(transform, new Vector3(1.6f, 1.55f, 2.6f), 0.35f, CineKit.Glow(new Color(1f, 0.75f, 0.45f), 2f));
		homeRefs.lamp = CineKit.PointAt(transform, new Vector3(1.6f, 1.5f, 2.4f), new Color(1f, 0.72f, 0.45f), 0.9f, 2.2f, shadows: true);
		CineKit.PointAt(transform, new Vector3(-1f, 2.4f, 0.5f), new Color(1f, 0.85f, 0.7f), 0.4f, 2.6f);
		CineKit.Box(transform, new Vector3(-1f, 0.005f, 1.4f), new Vector3(2.8f, 0.01f, 1.8f), CineKit.Lit(new Color(0.32f, 0.12f, 0.1f), 0f, 0.05f), null, shadows: false);
		CineKit.Box(transform, new Vector3(-1.2f, 0.42f, 1.6f), new Vector3(1f, 0.05f, 0.55f), m);
		(float, float)[] array = new(float, float)[4]
		{
			(-1.62f, 1.38f),
			(-0.78f, 1.38f),
			(-1.62f, 1.82f),
			(-0.78f, 1.82f)
		};
		for (int l = 0; l < array.Length; l++)
		{
			var (x, z) = array[l];
			CineKit.Box(transform, new Vector3(x, 0.2f, z), new Vector3(0.05f, 0.4f, 0.05f), m);
		}
		CineKit.Box(transform, new Vector3(3.2f, 0.45f, 0.2f), new Vector3(0.6f, 0.9f, 2.4f), CineKit.Lit(new Color(0.55f, 0.52f, 0.46f), 0f, 0.3f));
		CineKit.Box(transform, new Vector3(3.2f, 0.92f, 0.2f), new Vector3(0.64f, 0.04f, 2.44f), CineKit.Lit(new Color(0.2f, 0.2f, 0.21f), 0.2f, 0.6f));
		CineKit.Box(transform, new Vector3(3.3f, 1.9f, 0.2f), new Vector3(0.4f, 0.6f, 2.4f), CineKit.Lit(new Color(0.5f, 0.47f, 0.42f)));
		CineKit.Box(transform, new Vector3(3.15f, 0.9f, -1.5f), new Vector3(0.7f, 1.8f, 0.7f), CineKit.Lit(new Color(0.75f, 0.76f, 0.78f), 0.2f, 0.6f));
		CineKit.Panel(transform, new Vector3(2.795f, 1.25f, -1.45f), new Vector2(0.28f, 0.22f), Vector3.left, CineKit.Lit(new Color(0.95f, 0.93f, 0.85f)));
		CineKit.Text3D(transform, new Vector3(2.79f, 1.25f, -1.45f), Vector3.right, "DADDY\n+ ME", 0.06f, new Color(0.9f, 0.3f, 0.45f), DeviceFonts.Heavy, 0.26f, TextAnchor.MiddleCenter, 2);
		CineKit.Box(transform, new Vector3(1.7f, 0.74f, 0.4f), new Vector3(0.9f, 0.04f, 0.7f), m);
		CineKit.Box(transform, new Vector3(1.7f, 0.37f, 0.4f), new Vector3(0.08f, 0.72f, 0.08f), m);
		float[] array2 = new float[2] { -0.2f, 1f };
		foreach (float num in array2)
		{
			CineKit.Box(transform, new Vector3(1.7f, 0.45f, num), new Vector3(0.42f, 0.04f, 0.42f), m);
			CineKit.Box(transform, new Vector3(1.7f, 0.22f, num), new Vector3(0.05f, 0.44f, 0.05f), m);
			float num2 = ((num < 0.4f) ? (-0.2f) : 0.2f);
			CineKit.Box(transform, new Vector3(1.7f, 0.72f, num + num2), new Vector3(0.42f, 0.5f, 0.04f), m);
		}
		CineKit.Box(transform, new Vector3(-3.48f, 1.55f, 0.6f), new Vector3(0.03f, 0.42f, 0.55f), m2);
		CineKit.Panel(transform, new Vector3(-3.46f, 1.55f, 0.6f), new Vector2(0.47f, 0.34f), Vector3.right, CineKit.Glow(new Color(0.55f, 0.42f, 0.3f), 0.35f));
		return homeRefs;
	}

	private IEnumerator MemWipeLog(MemoryRecord rec)
	{
		Transform s = NewSet("mem-wipe");
		Stage(new Color(0.02f, 0.04f, 0.045f), new Color(0.04f, 0.07f, 0.08f), 0.02f, new Color(0.34f, 0.44f, 0.46f), new Color(0.22f, 0.29f, 0.3f), new Color(0.07f, 0.09f, 0.09f));
		Color cyan = new Color(0.3f, 0.9f, 0.95f);
		Material steel = CineKit.Lit(new Color(0.6f, 0.62f, 0.65f), 0.9f, 0.7f);
		Room(s, 8f, 8f, 3.2f, CineKit.Lit(new Color(0.38f, 0.46f, 0.46f), 0f, 0.8f), CineKit.Lit(new Color(0.5f, 0.58f, 0.58f), 0f, 0.4f), CineKit.Lit(new Color(0.22f, 0.26f, 0.27f)));
		CineKit.Box(s, new Vector3(0f, 2.5f, 3.88f), new Vector3(6f, 0.04f, 0.03f), CineKit.Glow(cyan, 3f), null, shadows: false);
		CineKit.Text3D(s, new Vector3(0f, 2.85f, 3.88f), Vector3.forward, "HSC MEDICAL  //  NEURAL MAINTENANCE", 0.18f, new Color(0.3f, 0.6f, 0.62f), DeviceFonts.Display, 6f);
		CineKit.Pillar(s, Vector3.zero, 0.45f, 0.4f, steel);
		CineKit.Box(s, new Vector3(0f, 0.45f, 0.05f), new Vector3(0.62f, 0.1f, 0.62f), CineKit.Lit(new Color(0.2f, 0.42f, 0.42f), 0f, 0.5f));
		CineKit.Box(s, new Vector3(0f, 0.9f, -0.33f), new Vector3(0.62f, 0.85f, 0.1f), CineKit.Lit(new Color(0.2f, 0.42f, 0.42f), 0f, 0.5f), Quaternion.Euler(-14f, 0f, 0f));
		BountyRig hunter = Dad(s, Vector3.zero, 0f, "You");
		Seat(hunter, new Vector3(0f, 0.53f, 0.04f));
		BountyRig nurse = CineKit.Person(s, new Vector3(-0.95f, 0f, 0.85f), YawTo(new Vector3(-0.95f, 0f, 0.85f), Vector3.zero), NurseLook(), "Nurse");
		BountyRig doc = CineKit.Person(s, new Vector3(1.05f, 0f, 0.95f), YawTo(new Vector3(1.05f, 0f, 0.95f), Vector3.zero), KaliskyLook(), "Dr. Kalisky");
		CineKit.Box(s, new Vector3(0.8f, 0.3f, -0.15f), new Vector3(0.4f, 0.6f, 0.4f), steel);
		GameObject bear = CineKit.TeddyBear(s, new Vector3(0.8f, 0.61f, -0.15f), Quaternion.Euler(0f, -30f, 0f), 0.26f);
		CineKit.SpotAt(s, new Vector3(0.4f, 1.6f, 0.6f), new Vector3(0.8f, 0.72f, -0.15f), new Color(1f, 0.92f, 0.8f), 1.1f, 22f);
		Transform mon = Monitor(s, new Vector3(-1.7f, 0f, -0.2f), new Vector3(1f, 0f, 0.35f), "<b>NEURAL MAINTENANCE // HSC-MED-0001</b>\nSESSION   208\nRECURRING CONTENT   \"BUG\"   <color=#ff5566>PURGE</color>\nPERSONAL EFFECT   TEDDY BEAR   <color=#66ff99>RETAIN</color>\nCOMPLIANCE   97%\nNEXT SESSION   +7 DAYS", cyan, glitch: false);
		yield return Settle();
		Vector3 hh = HeadOf(hunter, P(0f, 1.25f, 0f));
		Vector3 nh = HeadOf(nurse, P(-0.95f, 1.6f, 0.85f));
		Vector3 kh = HeadOf(doc, P(1.05f, 1.72f, 0.95f));
		LookAt(nurse, hh);
		LookAt(doc, hh);
		LookAt(hunter, P(0f, 2.2f, 3f));
		Transform transform = GlowRing(s, s.InverseTransformPoint(hh) + new Vector3(0f, 0.4f, 0f), 0.26f, 0.018f, CineKit.Glow(cyan, 1.7f));
		Segment(s, transform.localPosition + new Vector3(0f, 0.02f, 0f), new Vector3(0f, 3.2f, -0.5f), 0.05f, steel);
		Light haloLight = CineKit.PointAt(transform, Vector3.zero, cyan, 0.5f, 0.4f);
		CineKit.SpotAt(s, new Vector3(0f, 3f, 1.2f), s.InverseTransformPoint(hh), new Color(0.9f, 0.97f, 1f), 1.4f, 40f, shadows: true);
		CineKit.SpotAt(s, new Vector3(0.6f, 2.6f, -0.6f), s.InverseTransformPoint(nh), new Color(0.85f, 0.97f, 1f), 1.2f, 30f);
		CineKit.SpotAt(s, new Vector3(-0.5f, 2.6f, -0.4f), s.InverseTransformPoint(kh), new Color(0.85f, 0.97f, 1f), 1.2f, 30f);
		Also(Beeps(1.1f));
		_ = mon.position + Vector3.up * 1.45f;
		Vector3 normalized = new Vector3(1f, 0f, 0.35f).normalized;
		MonitorShot(6f, mon, normalized);
		Also(FadeBlack(0f, 1.2f));
		yield return Wait(0.8f);
		Stamp("● HSC MEDICAL  //  WARD 6  //  SESSION 208", new Color(0.5f, 1f, 0.95f, 0.85f));
		int i = 0;
		yield return Line(rec, i++);
		Close(5f, nh, hh - nh, 0.8f, -0.42f, 32f);
		yield return Line(rec, i++);
		SubjectShot(5f, hh, 1.15f, 0.25f);
		_shake = 0.2f;
		yield return Line(rec, i++);
		_shake = 0f;
		Close(5f, kh, hh - kh, 0.85f, 0.42f, 32f);
		yield return Line(rec, i++);
		Vector3 vector = ((bear != null) ? (bear.transform.position + Vector3.up * 0.12f) : P(0.8f, 0.75f, -0.15f));
		Shot(5f, vector + new Vector3(-0.15f, 0.35f, 0.75f), vector, vector + new Vector3(-0.1f, 0.25f, 0.55f), vector, 30f, 26f);
		yield return Line(rec, i++);
		_ = (kh + hh) * 0.5f;
		Shot(6f, P(-0.5f, 2.1f, 3.2f), P(0.1f, 1.3f, 0.3f), P(-0.4f, 2f, 2.8f), P(0.1f, 1.3f, 0.3f), 44f, 40f);
		yield return Line(rec, i++);
		SubjectShot(4f, hh, 1.05f, 0.15f);
		Also(Ramp(haloLight, haloLight.intensity, haloLight.intensity * 12f, 1.6f));
		yield return Wait(1f);
		_flash = 1.3f;
		Sfx(CineKit.Chime, 0.6f);
		if (hunter != null)
		{
			hunter.HasLookTarget = false;
		}
		yield return Line(rec, i);
		yield return Wait(0.5f);
		yield return FadeBlack(1f, 1f);
	}

	private IEnumerator MemRallyTape(MemoryRecord rec)
	{
		Transform s = NewSet("mem-rally");
		Stage(new Color(0.016f, 0.016f, 0.03f), new Color(0.03f, 0.03f, 0.05f), 0.022f, new Color(0.2f, 0.19f, 0.26f), new Color(0.11f, 0.1f, 0.13f), new Color(0.03f, 0.03f, 0.04f));
		RallySet(s, out var stalbertHead);
		Color amber = new Color(1f, 0.82f, 0.4f, 0.9f);
		Shot(9f, P(-3.2f, 3f, -6f), P(0f, 2.6f, 9.5f), P(-2.2f, 3f, -3.2f), P(0f, 2.7f, 9.5f), 40f, 36f);
		Also(FadeBlack(0f, 1.2f));
		yield return Wait(0.8f);
		Stamp("● HELIX NEWS  //  LIVE  //  26.11.3026  21:14", amber);
		int i = 0;
		yield return Line(rec, i++);
		Vector3 sh = stalbertHead;
		Shot(9f, sh + new Vector3(0.9f, -0.15f, -2.9f), sh + Vector3.down * 0.12f, sh + new Vector3(0.6f, -0.12f, -2.3f), sh + Vector3.down * 0.1f, 30f, 28f);
		yield return Line(rec, i++);
		Shot(9f, sh + new Vector3(-0.45f, -0.05f, -1.5f), sh, sh + new Vector3(-0.3f, -0.04f, -1.15f), sh, 28f, 25f);
		yield return Line(rec, i++);
		Shot(8f, P(0.7f, 3.2f, 10.6f), P(0f, 1.7f, 2.5f), P(0.4f, 3.1f, 10.3f), P(0f, 1.6f, 2f), 40f, 36f);
		yield return Line(rec, i++);
		_flash = 0.5f;
		s = NewSet("mem-sponsor");
		Stage(new Color(0.78f, 0.84f, 0.88f), new Color(0.8f, 0.85f, 0.9f), 0f, new Color(0.7f, 0.76f, 0.82f), new Color(0.55f, 0.6f, 0.65f), new Color(0.35f, 0.37f, 0.4f));
		CineKit.Box(s, new Vector3(0f, 1.5f, 3f), new Vector3(12f, 6f, 0.2f), CineKit.Lit(new Color(0.88f, 0.9f, 0.93f), 0f, 0.4f));
		CineKit.Text3D(s, new Vector3(0f, 1.85f, 2.88f), Vector3.forward, "HSC", 1.1f, new Color(0.08f, 0.5f, 0.72f), DeviceFonts.Heavy, 6f);
		CineKit.Text3D(s, new Vector3(0f, 1.05f, 2.88f), Vector3.forward, "HERE FOR ALL YOUR NEEDS", 0.2f, new Color(0.1f, 0.6f, 0.85f), DeviceFonts.Display, 6f);
		CineKit.Text3D(s, new Vector3(0f, 0.72f, 2.88f), Vector3.forward, "THIS BROADCAST IS BROUGHT TO YOU BY HUMAN SYSTEMS CHECK", 0.08f, new Color(0.3f, 0.35f, 0.42f), DeviceFonts.Display, 6f);
		CineKit.PointAt(s, new Vector3(0f, 2f, 0.5f), Color.white, 1.2f, 2.6f);
		Shot(6f, P(0f, 1.5f, -0.6f), P(0f, 1.5f, 3f), P(0f, 1.5f, -0.2f), P(0f, 1.5f, 3f), 40f, 38f);
		Stamp("■ SPONSOR", new Color(0.1f, 0.4f, 0.6f, 0.9f));
		yield return Line(rec, i++);
		_flash = 0.4f;
		s = NewSet("mem-copy");
		Stage(new Color(0.02f, 0.012f, 0.03f), new Color(0.02f, 0.01f, 0.03f), 0f, new Color(0.08f, 0.06f, 0.1f), new Color(0.05f, 0.04f, 0.06f), new Color(0.01f, 0.01f, 0.01f));
		CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(8f, 0.2f, 8f), CineKit.Lit(new Color(0.03f, 0.03f, 0.035f), 0.2f, 0.7f), null, shadows: false);
		Color color = new Color(0.78f, 0.6f, 1f);
		Transform transform = Monitor(s, new Vector3(0f, 0f, 1.6f), Vector3.back, "<b>STALBERT 3026 // HSC BROADCAST ARCHIVE</b>\nCOPIES ON FILE   4,112\nRUNNING TIME   41:07  <color=#ff5566>(EDITED)</color>\n\n<b>THIS COPY</b>\nRUNNING TIME   42:16   <color=#c39bff>UNEDITED</color>\nSOURCE   UNKNOWN", color, glitch: true);
		CineKit.PointAt(s, new Vector3(0f, 1.6f, 0.9f), color, 0.5f, 0.9f);
		_ = transform.position + Vector3.up * 1.45f;
		MonitorShot(9f, transform, Vector3.back);
		Stamp("● SIGNAL // UNKNOWN", new Color(0.8f, 0.65f, 1f, 0.9f));
		yield return Line(rec, i);
		yield return Wait(0.6f);
		yield return FadeBlack(1f, 1f);
	}

	private IEnumerator MemBirthday(MemoryRecord rec)
	{
		HomeRefs homeRefs = HomeSet("mem-birthday", morning: false);
		Transform s = homeRefs.s;
		BountyRig dad = HumanDad(s, new Vector3(-1.55f, 0f, 2.45f), 180f);
		Seat(dad, new Vector3(-1.55f, 0.52f, 2.45f));
		BountyRig girl = Girl(s, new Vector3(-0.8f, 0f, 2.42f), 180f, child: true);
		Seat(girl, new Vector3(-0.8f, 0.52f, 2.42f));
		GameObject bear = CineKit.TeddyBear(s, new Vector3(-1.3f, 0.66f, 2.08f), Quaternion.Euler(-15f, 200f, 0f));
		CineKit.Pillar(s, new Vector3(-1.5f, 0.445f, 1.55f), 0.16f, 0.05f, CineKit.Lit(new Color(0.55f, 0.6f, 0.65f), 0.8f, 0.6f));
		for (int i = 0; i < 2; i++)
		{
			CineKit.Pillar(s, new Vector3(-1.38f + (float)i * 0.05f, 0.447f, 1.7f), 0.03f, 0.008f, CineKit.Lit(new Color(0.04f, 0.04f, 0.04f), 0.3f, 0.8f), shadows: false);
		}
		Transform cake = new GameObject("Cake").transform;
		cake.SetParent(s, worldPositionStays: false);
		cake.localPosition = new Vector3(-0.98f, 0.445f, 1.6f);
		CineKit.Pillar(cake, Vector3.zero, 0.26f, 0.11f, CineKit.Lit(new Color(0.95f, 0.88f, 0.78f), 0f, 0.3f));
		CineKit.Pillar(cake, new Vector3(0f, 0.11f, 0f), 0.265f, 0.02f, CineKit.Lit(new Color(1f, 0.55f, 0.72f), 0f, 0.5f));
		GameObject flames = new GameObject("Flames");
		flames.transform.SetParent(cake, worldPositionStays: false);
		Material m = CineKit.Glow(new Color(1f, 0.7f, 0.3f));
		for (int j = 0; j < 7; j++)
		{
			float f = (float)j * MathF.PI * 2f / 7f;
			Vector3 vector = new Vector3(Mathf.Cos(f) * 0.08f, 0.13f, Mathf.Sin(f) * 0.08f);
			CineKit.Pillar(cake, vector, 0.008f, 0.06f, CineKit.Lit(new Color(0.4f, 0.7f, 1f)), shadows: false);
			CineKit.Ball(flames.transform, vector + new Vector3(0f, 0.075f, 0f), 0.016f, m).transform.localScale = new Vector3(0.012f, 0.026f, 0.012f);
		}
		Light light = CineKit.PointAt(flames.transform, new Vector3(0f, 0.25f, 0f), new Color(1f, 0.65f, 0.3f), 0.9f, 0.6f);
		CineKit.Flicker flicker = light.gameObject.AddComponent<CineKit.Flicker>();
		flicker.light = light;
		flicker.baseIntensity = light.intensity;
		flicker.amount = 0.25f;
		yield return Settle();
		Vector3 dh = HeadOf(dad, P(-1.55f, 1.2f, 2.45f));
		Vector3 gh = HeadOf(girl, P(-0.8f, 1f, 2.42f));
		Vector3 bp = ((bear != null) ? (bear.transform.position + Vector3.up * 0.1f) : P(-1.3f, 0.75f, 2.08f));
		LookAt(dad, bp);
		LookAt(girl, bp);
		CineKit.SpotAt(s, new Vector3(-0.6f, 2.3f, 0.6f), s.InverseTransformPoint((dh + gh) * 0.5f), new Color(1f, 0.82f, 0.64f), 1.3f, 50f, shadows: true);
		CineKit.PointAt(s, new Vector3(-1.1f, 0.9f, 1.75f), new Color(1f, 0.7f, 0.42f), 0.35f, 0.8f);
		Shot(9f, P(-1.15f, 1.35f, -0.4f), P(-1.15f, 0.85f, 2.2f), P(-1.15f, 1.3f, 0.1f), P(-1.15f, 0.85f, 2.2f), 40f, 36f);
		Also(FadeBlack(0f, 1.4f));
		yield return Wait(0.9f);
		Stamp("● HOME VIDEO  //  HER 7TH BIRTHDAY", new Color(1f, 0.85f, 0.6f, 0.85f));
		int i2 = 0;
		yield return Line(rec, i2++);
		Shot(6f, bp + new Vector3(0.3f, 0.35f, -0.85f), bp, bp + new Vector3(0.22f, 0.28f, -0.68f), bp, 32f, 29f);
		yield return Line(rec, i2++);
		LookAt(girl, dh);
		Close(5f, gh, Vector3.back, 1f, 0.2f, 28f);
		yield return Line(rec, i2++);
		LookAt(dad, gh);
		Close(6f, dh, Vector3.back, 1.1f, -0.25f, 28f);
		yield return Line(rec, i2++);
		Close(5f, gh, Vector3.back, 0.95f, 0.15f, 26f);
		yield return Line(rec, i2++);
		Vector3 vector2 = (dh + gh) * 0.5f;
		Shot(6f, vector2 + new Vector3(0.3f, 0.15f, -2.1f), vector2 + Vector3.up * 0.05f, vector2 + new Vector3(0.2f, 0.12f, -1.8f), vector2 + Vector3.up * 0.05f, 36f, 33f);
		yield return Line(rec, i2);
		Vector3 vector3 = cake.position + Vector3.up * 0.15f;
		LookAt(girl, vector3);
		Shot(3f, vector3 + new Vector3(0.1f, 0.25f, -0.6f), vector3, vector3 + new Vector3(0.08f, 0.2f, -0.5f), vector3, 30f, 28f);
		yield return Wait(1.4f);
		flames.SetActive(value: false);
		yield return Wait(0.8f);
		yield return FadeBlack(1f, 1f);
	}

	private IEnumerator MemFreeSynth(MemoryRecord rec)
	{
		Transform parent = NewSet("mem-signal");
		Color violet = new Color(0.78f, 0.6f, 1f);
		Stage(new Color(0.04f, 0.03f, 0.07f), new Color(0.05f, 0.04f, 0.08f), 0.012f, new Color(0.22f, 0.19f, 0.3f), new Color(0.13f, 0.11f, 0.17f), new Color(0.04f, 0.035f, 0.05f));
		Material m = CineKit.Lit(new Color(0.16f, 0.16f, 0.17f), 0.1f, 0.85f);
		CineKit.Panel(parent, new Vector3(0f, 8f, 75f), new Vector2(220f, 40f), Vector3.back, CineKit.Glow(new Color(0.22f, 0.1f, 0.3f), 1f));
		CineKit.SpotAt(parent, new Vector3(3f, 7f, -5f), new Vector3(0f, 3.5f, 2.5f), new Color(0.6f, 0.65f, 0.9f), 0.9f, 45f, shadows: true);
		CineKit.Box(parent, new Vector3(0f, -0.1f, 0f), new Vector3(16f, 0.2f, 16f), m, null, shadows: false);
		Material m2 = CineKit.Lit(new Color(0.25f, 0.26f, 0.28f), 0.8f, 0.5f);
		CineKit.Box(parent, new Vector3(0f, 0.5f, 8f), new Vector3(16f, 1f, 0.3f), m);
		System.Random random = new System.Random(77);
		Material m3 = CineKit.Glow(new Color(1f, 0.8f, 0.55f), 1.6f);
		for (int i = 0; i < 26; i++)
		{
			float num = -40f + (float)i * 3.2f + (float)random.NextDouble() * 2f;
			float num2 = 20f + (float)random.NextDouble() * 30f;
			float num3 = 4f + (float)random.NextDouble() * ((i % 5 == 0) ? 30f : 8f);
			CineKit.Box(parent, new Vector3(num, num3 * 0.5f - 6f, num2), new Vector3(2.6f, num3, 2.6f), CineKit.Lit(new Color(0.03f, 0.03f, 0.04f)), null, shadows: false);
			for (int j = 0; j < 3; j++)
			{
				if (random.NextDouble() < 0.6)
				{
					CineKit.Box(parent, new Vector3(num + ((float)random.NextDouble() - 0.5f) * 1.8f, -6f + (float)random.NextDouble() * num3, num2 - 1.31f), new Vector3(0.4f, 0.3f, 0.02f), m3, null, shadows: false);
				}
			}
		}
		for (int k = 0; k < 4; k++)
		{
			float f = (float)k * MathF.PI * 0.5f + MathF.PI / 4f;
			Segment(parent, new Vector3(Mathf.Cos(f) * 0.6f, 0f, 2.5f + Mathf.Sin(f) * 0.6f), new Vector3(Mathf.Cos(f) * 0.08f, 9f, 2.5f + Mathf.Sin(f) * 0.08f), 0.06f, m2);
		}
		for (int l = 1; l < 9; l++)
		{
			CineKit.Box(parent, new Vector3(0f, (float)l * 1f, 2.5f), new Vector3(1.2f - (float)l * 0.12f, 0.04f, 0.04f), m2);
		}
		GameObject obj = CineKit.Ball(parent, new Vector3(0f, 9.1f, 2.5f), 0.18f, CineKit.Glow(new Color(1f, 0.1f, 0.1f), 6f));
		Light red = CineKit.PointAt(parent, new Vector3(0f, 9.1f, 2.5f), new Color(1f, 0.1f, 0.1f), 0.6f, 2f);
		Blink blink = obj.AddComponent<Blink>();
		blink.light = red;
		blink.bulb = null;
		CineKit.Box(parent, new Vector3(1.4f, 0.6f, 2.2f), new Vector3(1f, 1.2f, 0.7f), m2);
		CineKit.Box(parent, new Vector3(1.4f, 0.8f, 1.84f), new Vector3(0.7f, 0.4f, 0.02f), CineKit.Glow(violet * 0.35f, 1f), null, shadows: false);
		CineKit.Text3D(parent, new Vector3(1.4f, 0.8f, 1.82f), Vector3.forward, "77.7  ON AIR", 0.08f, Color.white, DeviceFonts.Display, 0.7f);
		CineKit.Pillar(parent, new Vector3(-0.9f, 0f, 1.2f), 0.5f, 0.12f, m2);
		CineKit.Pillar(parent, new Vector3(-0.9f, 0.12f, 1.2f), 0.42f, 0.01f, CineKit.Glow(violet, 3f), shadows: false);
		BountyRig ghost = CineKit.Person(parent, new Vector3(-0.9f, 0.13f, 1.2f), 180f, new HumanLook
		{
			build = HumanBuild.Male,
			outfit = Outfit.Hoodie,
			hairStyle = 2,
			skin = Color.white,
			hair = Color.white,
			top = Color.white,
			bottom = Color.white,
			shoes = Color.white
		}, "Unknown Caller");
		Holo(ghost, violet, 0.55f);
		Light ghostLight = CineKit.PointAt(parent, new Vector3(-0.9f, 1.2f, 0.6f), violet, 0.6f, 0.8f);
		CineKit.Text3D(parent, new Vector3(-0.9f, 2.35f, 1.2f), Vector3.forward, "FREE SYNTH SIGNAL", 0.16f, violet, DeviceFonts.Heavy, 3f);
		CineKit.SpotAt(parent, new Vector3(-4f, 6f, -4f), new Vector3(0f, 1f, 2f), new Color(0.4f, 0.45f, 0.7f), 0.35f, 50f, shadows: true);
		yield return Settle();
		Vector3 gh = HeadOf(ghost, P(-0.9f, 1.75f, 1.2f));
		Shot(9f, P(3.4f, 1.5f, -3.4f), P(-0.2f, 2.6f, 2f), P(2.6f, 1.6f, -2.5f), P(-0.3f, 2.9f, 2f), 46f, 42f);
		Also(FadeBlack(0f, 1.4f));
		yield return Wait(0.9f);
		Stamp("● 77.7 FM  //  UNLICENSED", new Color(0.85f, 0.7f, 1f, 0.85f));
		int i2 = 0;
		yield return Line(rec, i2++);
		Shot(8f, P(-0.2f, 1.6f, -1.6f), gh + Vector3.down * 0.4f, P(-0.4f, 1.6f, -1.1f), gh + Vector3.down * 0.3f, 36f, 32f);
		yield return Line(rec, i2++);
		Close(6f, gh, Vector3.back, 1.1f, 0.25f, 28f);
		yield return Line(rec, i2++);
		_flash = 0.5f;
		_shake = 0.5f;
		Show(ghost, on: false);
		ghostLight.color = new Color(1f, 0.2f, 0.25f);
		Stamp("■ HSC  //  FREQUENCY BLOCKED", new Color(1f, 0.35f, 0.4f, 0.9f));
		Shot(5f, P(2.4f, 1.4f, -1.4f), P(0.6f, 2.4f, 2.2f), P(2.2f, 1.4f, -1f), P(0.6f, 2.6f, 2.2f), 44f, 42f);
		yield return Line(rec, i2++);
		_shake = 0f;
		Show(ghost, on: true);
		ghostLight.color = violet;
		Stamp("● 77.7 FM  //  UNLICENSED", new Color(0.85f, 0.7f, 1f, 0.85f));
		Close(6f, gh, Vector3.back, 1.25f, -0.3f);
		yield return Line(rec, i2++);
		_flash = 0.6f;
		Show(ghost, on: false);
		if (red != null)
		{
			red.enabled = false;
		}
		Stamp("SIGNAL LOST", new Color(0.7f, 0.7f, 0.75f, 0.8f));
		Shot(6f, P(2.6f, 1.5f, -2.5f), P(-0.2f, 2.8f, 2f), P(3.4f, 1.5f, -3.4f), P(-0.2f, 2.6f, 2f), 42f, 46f);
		yield return Line(rec, i2);
		yield return Wait(0.6f);
		yield return FadeBlack(1f, 1f);
	}

	private IEnumerator MemTheBill(MemoryRecord rec)
	{
		Transform s = NewSet("mem-bill");
		Stage(new Color(0.05f, 0.055f, 0.06f), new Color(0.08f, 0.085f, 0.09f), 0.015f, new Color(0.34f, 0.35f, 0.38f), new Color(0.22f, 0.22f, 0.24f), new Color(0.07f, 0.07f, 0.08f));
		Room(s, 9f, 9f, 3.4f, CineKit.Lit(new Color(0.55f, 0.57f, 0.6f), 0f, 0.85f), CineKit.Lit(new Color(0.72f, 0.74f, 0.77f)), CineKit.Lit(new Color(0.6f, 0.62f, 0.65f)));
		for (int i = -1; i <= 1; i++)
		{
			CineKit.Box(s, new Vector3((float)i * 2.5f, 3.38f, 0f), new Vector3(0.3f, 0.03f, 7f), CineKit.Glow(new Color(0.92f, 0.96f, 1f), 2f), null, shadows: false);
		}
		CineKit.Text3D(s, new Vector3(0f, 2.9f, 4.38f), Vector3.forward, "HSC MEDICAL BILLING", 0.3f, new Color(0.08f, 0.5f, 0.72f), DeviceFonts.Heavy, 8f);
		Material m = CineKit.Lit(new Color(0.85f, 0.86f, 0.88f), 0.1f, 0.6f);
		CineKit.Box(s, new Vector3(0f, 0.74f, 1.2f), new Vector3(2.2f, 0.06f, 0.9f), m);
		CineKit.Box(s, new Vector3(0f, 0.37f, 1.55f), new Vector3(2.1f, 0.72f, 0.1f), m);
		Vector3 colPos = new Vector3(0.2f, 0f, 2.1f);
		Vector3 heroPos = new Vector3(-0.15f, 0f, 0.05f);
		BountyRig col = CineKit.Person(s, colPos, YawTo(colPos, heroPos), CollectorLook(), "The Collector");
		BountyRig hero = Dad(s, heroPos, YawTo(heroPos, colPos), "You");
		Color c = new Color(1f, 0.25f, 0.3f);
		Transform inv = new GameObject("Invoice").transform;
		inv.SetParent(s, worldPositionStays: false);
		inv.localPosition = new Vector3(-1.9f, 1.75f, 1.6f);
		inv.localRotation = Quaternion.Euler(0f, -35f, 0f);
		CineKit.Panel(inv, new Vector3(0f, 0f, 0.01f), new Vector2(1.6f, 1.5f), Vector3.back, CineKit.Holo(c, 0.7f));
		CineKit.Text3D(inv, new Vector3(0f, 0.6f, 0f), Vector3.forward, "INVOICE  //  HSC-MED-0001", 0.08f, Color.white, DeviceFonts.Display, 1.5f);
		string[] array = new string[5] { "RECONSTRUCTION ........ 61,000,000", "NEURAL LATTICE ........ 22,000,000", "OCULAR IMPLANTS ......... 9,000,000", "WEEKLY MAINTENANCE ...... 8,000,000", "<b>TOTAL ............... 100,000,000</b>" };
		GameObject[] lines = new GameObject[array.Length];
		for (int j = 0; j < array.Length; j++)
		{
			lines[j] = CineKit.Text3D(inv, new Vector3(0f, 0.38f - (float)j * 0.17f, 0f), Vector3.forward, array[j], 0.055f, (j == array.Length - 1) ? new Color(1f, 0.6f, 0.62f) : new Color(1f, 0.88f, 0.9f), DeviceFonts.Display, 1.45f, TextAnchor.MiddleLeft).gameObject;
			lines[j].SetActive(value: false);
		}
		CineKit.PointAt(s, new Vector3(-1.6f, 1.7f, 1.2f), c, 0.5f, 1.2f);
		Transform card = new GameObject("Card").transform;
		card.SetParent(s, worldPositionStays: false);
		card.localPosition = new Vector3(0.75f, 0.775f, 0.95f);
		card.localRotation = Quaternion.Euler(90f, 20f, 0f);
		CineKit.Box(card, Vector3.zero, new Vector3(0.086f, 0.054f, 0.002f), CineKit.Lit(new Color(0.85f, 0.9f, 0.95f), 0.2f, 0.8f), null, shadows: false);
		Transform obj = new GameObject("Print").transform;
		obj.SetParent(card, worldPositionStays: false);
		obj.localPosition = new Vector3(0f, 0f, -0.0015f);
		obj.localScale = Vector3.one * 0.6f;
		CineKit.Text3D(obj, new Vector3(0f, 0.016f, 0f), Vector3.forward, "HELIX MEDICAL CARD", 0.01f, new Color(0.1f, 0.4f, 0.6f), DeviceFonts.Display, 0.14f);
		CineKit.Text3D(obj, new Vector3(0f, -0.022f, 0f), Vector3.forward, "200 CR", 0.02f, new Color(0.15f, 0.15f, 0.2f), DeviceFonts.Heavy, 0.14f);
		yield return Settle();
		Vector3 ch = HeadOf(col, P(colPos.x, 1.84f, colPos.z));
		Vector3 hh = HeadOf(hero, P(heroPos.x, 1.75f, heroPos.z));
		LookAt(col, hh);
		LookAt(hero, ch);
		Vector3 d = ch - hh;
		d.y = 0f;
		d.Normalize();
		CineKit.SpotAt(s, s.InverseTransformPoint(ch) + new Vector3(-1.2f, 1.2f, -1.6f), s.InverseTransformPoint(ch), new Color(0.95f, 0.95f, 1f), 1.4f, 30f, shadows: true);
		CineKit.SpotAt(s, s.InverseTransformPoint(hh) + new Vector3(1.1f, 1f, 1.6f), s.InverseTransformPoint(hh), new Color(0.95f, 0.95f, 1f), 1.2f, 30f);
		Vector3 cardPos = card.position;
		CineKit.SpotAt(s, new Vector3(0.55f, 1.7f, 0.5f), new Vector3(0.75f, 0.78f, 0.95f), new Color(1f, 0.97f, 0.9f), 0.7f, 26f);
		Vector3 position = inv.position;
		Vector3 vector = inv.rotation * Vector3.back;
		Shot(8f, position + vector * 2.7f + Vector3.up * 0.05f, position, position + vector * 2.3f, position, 42f, 40f);
		Also(FadeBlack(0f, 1.2f));
		yield return Wait(0.8f);
		Stamp("● HSC MEDICAL BILLING  //  CASE 0001", new Color(1f, 0.6f, 0.62f, 0.85f));
		int i2 = 0;
		yield return Line(rec, i2++);
		Also(Reveal(lines, 0.9f));
		yield return Line(rec, i2++);
		yield return Wait(0.4f);
		Vector3 vector2 = hh - d * 0.8f + Vector3.Cross(Vector3.up, d) * 0.4f + Vector3.up * 0.08f;
		Shot(7f, vector2, ch, vector2 + d * 0.2f, ch, 32f, 29f);
		yield return Line(rec, i2++);
		Close(5f, hh, d, 1.2f, -0.3f);
		yield return Line(rec, i2++);
		Close(6f, ch, -d, 1.25f, 0.3f, 28f);
		yield return Line(rec, i2++);
		Shot(7f, cardPos + new Vector3(-0.04f, 0.26f, -0.16f), cardPos, cardPos + new Vector3(-0.03f, 0.2f, -0.12f), cardPos, 30f, 27f);
		Stamp("● EVIDENCE  //  FORGER'S FILE", new Color(1f, 0.9f, 0.7f, 0.85f));
		yield return Line(rec, i2);
		yield return Wait(0.6f);
		yield return FadeBlack(1f, 1f);
	}

	private IEnumerator Reveal(GameObject[] items, float every)
	{
		foreach (GameObject gameObject in items)
		{
			if (gameObject != null)
			{
				gameObject.SetActive(value: true);
			}
			Sfx(CineKit.Beep, 0.2f);
			for (float t = 0f; t < every; t += Time.unscaledDeltaTime)
			{
				yield return null;
			}
		}
	}

	private IEnumerator MemHome(MemoryRecord rec)
	{
		HomeRefs h = HomeSet("mem-flat", morning: false);
		Transform s = h.s;
		if (h.lampPole != null)
		{
			h.lampPole.SetActive(value: false);
		}
		if (h.lampShade != null)
		{
			h.lampShade.SetActive(value: false);
		}
		if (h.lamp != null)
		{
			h.lamp.enabled = false;
		}
		Material m = CineKit.Lit(new Color(0.22f, 0.13f, 0.08f), 0f, 0.4f);
		CineKit.Box(s, new Vector3(0.35f, 0.45f, 2.95f), new Vector3(0.42f, 0.04f, 0.42f), m);
		for (int i = 0; i < 4; i++)
		{
			CineKit.Box(s, new Vector3(0.35f + ((i % 2 == 0) ? (-0.18f) : 0.18f), 0.22f, 2.95f + ((i < 2) ? (-0.18f) : 0.18f)), new Vector3(0.04f, 0.44f, 0.04f), m);
		}
		BountyRig dad = HumanDad(s, new Vector3(1.2f, 0f, 2.9f), -8f);
		BountyRig girl = Girl(s, new Vector3(0.35f, 0.47f, 2.95f), 10f, child: true);
		yield return Settle();
		Vector3 dh = HeadOf(dad, P(1.2f, 1.75f, 2.9f));
		Vector3 gh = HeadOf(girl, P(0.35f, 1.6f, 2.95f));
		Vector3 at = P(0.8f, 1.4f, 6f);
		LookAt(dad, at);
		LookAt(girl, at);
		CineKit.PointAt(s, new Vector3(0.8f, 1.6f, 3.3f), new Color(0.45f, 0.6f, 1f), 0.7f, 0.7f);
		CineKit.SpotAt(s, new Vector3(2.4f, 2.2f, 0.6f), s.InverseTransformPoint((dh + gh) * 0.5f), new Color(1f, 0.8f, 0.6f), 0.5f, 40f);
		Vector3 both = (dh + gh) * 0.5f;
		Shot(10f, P(-0.4f, 1.6f, 0.3f), both + new Vector3(0f, 0.05f, 0.6f), P(-0.1f, 1.58f, 0.8f), both + new Vector3(0f, 0.05f, 0.6f), 40f, 36f);
		Also(FadeBlack(0f, 1.4f));
		yield return Wait(0.9f);
		Stamp("● HOME CAM  //  FLAT 4B", new Color(1f, 0.85f, 0.65f, 0.85f));
		int i2 = 0;
		yield return Line(rec, i2++);
		Close(6f, dh, Vector3.forward, 0.5f, -0.12f, 42f);
		yield return Line(rec, i2++);
		Close(5f, gh, Vector3.forward, 0.44f, 0.1f, 42f);
		yield return Line(rec, i2++);
		Close(6f, dh, Vector3.forward, 0.5f, 0.1f, 40f);
		yield return Line(rec, i2++);
		Shot(7f, both + new Vector3(0.15f, -0.2f, -1.7f), both + new Vector3(0f, 0.15f, 0.6f), both + new Vector3(0.1f, -0.18f, -1.45f), both + new Vector3(0f, 0.15f, 0.6f), 44f, 41f);
		yield return Line(rec, i2++);
		LookAt(dad, gh);
		LookAt(girl, dh);
		Vector3 vector = dh + Vector3.up * 0.08f;
		Shot(6f, gh + new Vector3(-0.35f, 0.14f, -0.45f), vector, gh + new Vector3(-0.3f, 0.13f, -0.38f), vector, 40f, 37f);
		yield return Line(rec, i2++);
		yield return FadeBlack(1f, 1f);
		Show(dad, on: false);
		Show(girl, on: false);
		if (h.lamp != null)
		{
			h.lamp.enabled = false;
		}
		Transform obj = new GameObject("Notice").transform;
		obj.SetParent(s, worldPositionStays: false);
		obj.localPosition = new Vector3(-1.2f, 1.5f, -3.49f);
		CineKit.Panel(obj, Vector3.zero, new Vector2(0.6f, 0.4f), Vector3.forward, CineKit.Lit(new Color(0.85f, 0.85f, 0.82f)));
		CineKit.Text3D(obj, new Vector3(0f, 0f, 0.002f), Vector3.back, "HSC  //  LEASE TERMINATED\nTENANTS DECEASED\nCONTENTS CLAIMED", 0.05f, new Color(0.7f, 0.1f, 0.12f), DeviceFonts.Display, 0.56f, TextAnchor.MiddleCenter, 3);
		CineKit.SpotAt(s, new Vector3(-1.2f, 2.6f, -2.2f), new Vector3(-1.2f, 1.5f, -3.45f), new Color(0.8f, 0.85f, 1f), 1f, 30f);
		Stamp("● HOME CAM  //  FLAT 4B  //  LAST RECORDING", new Color(0.8f, 0.82f, 0.85f, 0.8f));
		Vector3 position = obj.position;
		Shot(8f, position + new Vector3(0.3f, 0.05f, 1.8f), position, position + new Vector3(0.2f, 0.02f, 1.4f), position, 36f, 33f);
		yield return FadeBlack(0f, 1f);
		yield return Line(rec, i2);
		yield return Wait(0.6f);
		yield return FadeBlack(1f, 1f);
	}

	private IEnumerator MemDecommissioned(MemoryRecord rec)
	{
		Transform s = NewSet("mem-scrap");
		Stage(new Color(0.05f, 0.038f, 0.03f), new Color(0.08f, 0.055f, 0.04f), 0.02f, new Color(0.36f, 0.29f, 0.24f), new Color(0.22f, 0.17f, 0.13f), new Color(0.07f, 0.055f, 0.045f));
		Material material = CineKit.Lit(new Color(0.28f, 0.16f, 0.1f), 0.6f, 0.3f);
		Material material2 = CineKit.Lit(new Color(0.3f, 0.3f, 0.32f), 0.8f, 0.45f);
		CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(30f, 0.2f, 30f), CineKit.Lit(new Color(0.08f, 0.07f, 0.06f), 0f, 0.4f), null, shadows: false);
		System.Random random = new System.Random(9);
		for (int i = 0; i < 70; i++)
		{
			float f = (float)random.NextDouble() * MathF.PI * 2f;
			float num = 5f + (float)random.NextDouble() * 7f;
			Vector3 size = new Vector3(0.4f + (float)random.NextDouble() * 1.8f, 0.3f + (float)random.NextDouble() * 1.4f, 0.4f + (float)random.NextDouble() * 1.8f);
			CineKit.Box(s, new Vector3(Mathf.Cos(f) * num, size.y * 0.35f, 2f + Mathf.Sin(f) * num), size, (random.NextDouble() < 0.5) ? material : material2, Quaternion.Euler(((float)random.NextDouble() - 0.5f) * 50f, (float)random.NextDouble() * 360f, ((float)random.NextDouble() - 0.5f) * 50f));
		}
		for (int j = -1; j <= 1; j += 2)
		{
			CineKit.Box(s, new Vector3((float)j * 1.6f, 2.2f, 2f), new Vector3(0.25f, 4.4f, 0.25f), material2);
		}
		CineKit.Box(s, new Vector3(0f, 4.4f, 2f), new Vector3(3.5f, 0.3f, 0.3f), material2);
		CineKit.Text3D(s, new Vector3(0f, 4.4f, 1.84f), Vector3.forward, "HSC DECOMMISSIONING  //  BAY 3", 0.13f, new Color(1f, 0.75f, 0.35f), DeviceFonts.Display, 3.2f);
		BountyDefinition bountyDefinition = BountyManager.Find("mordred");
		Transform transform = new GameObject("RJ-7").transform;
		transform.SetParent(s, worldPositionStays: false);
		transform.localPosition = new Vector3(0f, 0f, 2f);
		transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
		BountyRig frame;
		if (bountyDefinition != null && bountyDefinition.model != null)
		{
			frame = CharacterModels.Spawn(bountyDefinition.model, bountyDefinition.modelYaw, transform, 0.6f, 2.7f);
			if (frame != null)
			{
				frame.AlwaysPose = true;
			}
			Light[] componentsInChildren = transform.GetComponentsInChildren<Light>(includeInactive: true);
			for (int k = 0; k < componentsInChildren.Length; k++)
			{
				componentsInChildren[k].enabled = false;
			}
		}
		else
		{
			frame = CineKit.Person(s, new Vector3(0f, 0f, 2f), 180f, FrameLook(0), "RJ-7", 1.4f);
		}
		for (int l = -1; l <= 1; l += 2)
		{
			Segment(s, new Vector3((float)l * 0.35f, 4.25f, 2f), new Vector3((float)l * 0.3f, 2.4f, 2.05f), 0.03f, material2);
		}
		Vector3 t1Pos = new Vector3(-1.1f, 0f, 1.1f);
		Vector3 vector = new Vector3(1.2f, 0f, 0.9f);
		BountyRig tech1 = CineKit.Person(s, t1Pos, YawTo(t1Pos, new Vector3(0f, 0f, 2f)), TechLook(23), "Technician");
		BountyRig tech2 = CineKit.Person(s, vector, YawTo(vector, new Vector3(0f, 0f, 2f)), TechLook(29), "Technician 2");
		Vector3 sparkPos = new Vector3(-0.55f, 2f, 1.8f);
		Light light = CineKit.PointAt(s, sparkPos, new Color(1f, 0.75f, 0.4f), 0.6f, 1f);
		light.gameObject.AddComponent<Spark>().light = light;
		CineKit.Ball(s, sparkPos, 0.05f, CineKit.Glow(new Color(1f, 0.85f, 0.5f), 8f));
		CineKit.SpotAt(s, new Vector3(0f, 4.2f, -1.5f), new Vector3(0f, 2f, 2f), new Color(1f, 0.85f, 0.65f), 2.4f, 45f, shadows: true);
		CineKit.SpotAt(s, new Vector3(-2.4f, 2.6f, -2.2f), new Vector3(0f, 1.8f, 2f), new Color(1f, 0.9f, 0.75f), 1.6f, 40f);
		CineKit.SpotAt(s, new Vector3(3f, 3f, -1f), new Vector3(0f, 1.5f, 1f), new Color(0.6f, 0.7f, 0.9f), 1f, 50f);
		CineKit.SpotAt(s, new Vector3(0f, 3.5f, 5f), new Vector3(0f, 2f, 2f), new Color(0.55f, 0.65f, 0.9f), 1.4f, 45f);
		CineKit.PointAt(s, new Vector3(-1.2f, 2.4f, -0.2f), new Color(1f, 0.85f, 0.7f), 0.5f, 2.5f);
		CineKit.Pillar(s, new Vector3(-2.4f, 0f, -2.2f), 0.05f, 2.6f, CineKit.Lit(new Color(0.2f, 0.2f, 0.2f), 0.6f, 0.4f));
		Transform mon = Monitor(s, new Vector3(2.3f, 0f, 0.3f), new Vector3(-0.6f, 0f, -0.8f), "<b>HSC PARTS LEDGER</b>\nSOURCE   WAR FRAME RJ-7\nPART   LEFT ARM   <color=#66ff99>RECONDITIONED</color>\nPART   OPTICS   <color=#66ff99>RECONDITIONED</color>\n\nCURRENT OWNER   <color=#ffcc55>HSC-MED-0001</color>", new Color(1f, 0.75f, 0.4f), glitch: false);
		yield return Settle();
		Vector3 fh = ((frame != null && frame.Head != null) ? frame.Head.position : P(0f, 2.55f, 2f));
		Vector3 t1h = HeadOf(tech1, P(t1Pos.x, 1.7f, t1Pos.z));
		LookAt(tech1, P(sparkPos.x, sparkPos.y, sparkPos.z));
		LookAt(tech2, fh);
		LookAt(frame, P(0f, 1.8f, -2f));
		Light eye = CineKit.PointAt(s, s.InverseTransformPoint(fh) + new Vector3(0f, 0f, -0.25f), new Color(1f, 0.35f, 0.15f), 0.8f, 0.4f);
		Shot(10f, P(-2.6f, 1.3f, -3.4f), P(0f, 2.1f, 2f), P(-1.8f, 1.5f, -2.4f), P(0f, 2.2f, 2f), 42f, 38f);
		Also(FadeBlack(0f, 1.4f));
		yield return Wait(0.9f);
		Stamp("● BLACK BOX  //  RJ-7  //  FINAL ENTRY", new Color(1f, 0.75f, 0.45f, 0.85f));
		int i2 = 0;
		yield return Line(rec, i2++);
		Close(7f, fh, Vector3.back, 1.6f, 0.4f, 32f);
		yield return Line(rec, i2++);
		LookAt(tech1, fh);
		Close(5f, t1h, fh - t1h, 0.8f, 0.22f, 34f);
		yield return Line(rec, i2++);
		LookAt(tech1, P(sparkPos.x, sparkPos.y, sparkPos.z));
		if (eye != null)
		{
			eye.intensity *= 1.6f;
		}
		Close(5f, fh, Vector3.back, 1.25f, -0.3f, 28f);
		yield return Line(rec, i2++);
		Shot(6f, P(0.2f, 1.6f, -1.6f), P(-0.4f, 1.7f, 1.6f), P(0.1f, 1.6f, -1.1f), P(-0.4f, 1.7f, 1.6f), 36f, 32f);
		yield return Line(rec, i2++);
		_ = mon.position + Vector3.up * 1.45f;
		Vector3 normalized = new Vector3(-0.6f, 0f, -0.8f).normalized;
		MonitorShot(6f, mon, normalized);
		yield return Line(rec, i2);
		yield return Wait(0.6f);
		yield return FadeBlack(1f, 1f);
	}

	private IEnumerator MemHunter0417(MemoryRecord rec)
	{
		Transform transform = NewSet("mem-clinic");
		Stage(new Color(0.02f, 0.025f, 0.02f), new Color(0.04f, 0.05f, 0.04f), 0.03f, new Color(0.18f, 0.2f, 0.17f), new Color(0.11f, 0.12f, 0.1f), new Color(0.03f, 0.035f, 0.03f));
		Color c = new Color(0.95f, 0.85f, 0.55f);
		Room(transform, 6f, 6f, 2.7f, CineKit.Lit(new Color(0.16f, 0.17f, 0.15f), 0f, 0.6f), CineKit.Lit(new Color(0.3f, 0.32f, 0.27f), 0f, 0.2f), CineKit.Lit(new Color(0.15f, 0.16f, 0.14f)));
		Material m = CineKit.Lit(new Color(0.3f, 0.28f, 0.22f), 0.3f, 0.3f);
		CineKit.Box(transform, new Vector3(-1.2f, 0.45f, 1.4f), new Vector3(0.8f, 0.9f, 2f), m);
		CineKit.Box(transform, new Vector3(-1.2f, 1f, 1.4f), new Vector3(0.7f, 0.2f, 1.85f), CineKit.Lit(new Color(0.62f, 0.62f, 0.58f), 0f, 0.1f));
		CineKit.Ball(transform, new Vector3(-1.2f, 1.08f, 2.2f), 0.24f, CineKit.Lit(new Color(0.62f, 0.62f, 0.58f), 0f, 0.1f));
		CineKit.Box(transform, new Vector3(0.9f, 0.8f, 1.9f), new Vector3(0.6f, 0.04f, 0.4f), CineKit.Lit(new Color(0.5f, 0.52f, 0.55f), 0.8f, 0.6f));
		CineKit.Pillar(transform, new Vector3(0.9f, 0f, 1.9f), 0.05f, 0.8f, m);
		Light lamp = CineKit.PointAt(transform, new Vector3(0f, 2.4f, 1f), new Color(0.75f, 0.9f, 0.7f), 0.7f, 1.8f, shadows: true);
		CineKit.Flicker flicker = lamp.gameObject.AddComponent<CineKit.Flicker>();
		flicker.light = lamp;
		flicker.baseIntensity = lamp.intensity;
		flicker.amount = 0.3f;
		flicker.speed = 12f;
		CineKit.Box(transform, new Vector3(0f, 2.62f, 1f), new Vector3(1.2f, 0.04f, 0.12f), CineKit.Glow(new Color(0.75f, 0.9f, 0.7f), 2f), null, shadows: false);
		CineKit.Box(transform, new Vector3(0.6f, 0.06f, 0.2f), new Vector3(0.3f, 0.12f, 0.3f), CineKit.Lit(new Color(0.1f, 0.1f, 0.12f), 0.5f, 0.5f));
		CineKit.Box(transform, new Vector3(0.6f, 0.125f, 0.2f), new Vector3(0.1f, 0.01f, 0.14f), CineKit.Glow(c, 1.1f), null, shadows: false);
		CineKit.Box(transform, new Vector3(0.6f, 0.22f, 0.9f), new Vector3(0.55f, 0.44f, 0.45f), m);
		BountyRig ghost = CineKit.Person(transform, new Vector3(0.6f, 0f, 0.9f), 200f, FrameLook(1), "Hunter 0417");
		Seat(ghost, new Vector3(0.6f, 0.47f, 0.95f));
		Holo(ghost, c, 0.9f);
		CineKit.PointAt(transform, new Vector3(0.6f, 1.2f, 0.3f), c, 0.5f, 0.8f);
		Transform photo = new GameObject("Photo").transform;
		photo.SetParent(transform, worldPositionStays: false);
		photo.localPosition = new Vector3(0.22f, 0.002f, 0.12f);
		photo.localRotation = Quaternion.Euler(0f, -12f, 0f);
		CineKit.Box(photo, Vector3.zero, new Vector3(0.1f, 0.003f, 0.14f), CineKit.Lit(new Color(0.88f, 0.86f, 0.8f), 0f, 0.3f), null, shadows: false);
		Print(new Vector3(0f, 0.0018f, 0.023f), new Vector3(0.088f, 0.0005f, 0.082f), new Color(0.5f, 0.68f, 0.88f));
		Print(new Vector3(0f, 0.0018f, -0.034f), new Vector3(0.088f, 0.0005f, 0.032f), new Color(0.32f, 0.47f, 0.26f));
		Dot(new Vector3(0.028f, 0.0024f, 0.05f), 0.012f, new Color(1f, 0.9f, 0.45f));
		Color c2 = new Color(0.25f, 0.42f, 0.78f);
		Color c3 = new Color(0.16f, 0.18f, 0.28f);
		Color c4 = new Color(0.86f, 0.66f, 0.5f);
		Print(new Vector3(-0.005f, 0.0024f, -0.032f), new Vector3(0.007f, 0.0005f, 0.022f), c3);
		Print(new Vector3(0.005f, 0.0024f, -0.032f), new Vector3(0.007f, 0.0005f, 0.022f), c3);
		Print(new Vector3(0f, 0.0024f, -0.006f), new Vector3(0.02f, 0.0005f, 0.03f), c2);
		Print(new Vector3(-0.0145f, 0.0024f, -0.004f), new Vector3(0.006f, 0.0005f, 0.024f), c2);
		Print(new Vector3(0.0145f, 0.0024f, -0.004f), new Vector3(0.006f, 0.0005f, 0.024f), c2);
		Dot(new Vector3(-0.0145f, 0.003f, -0.018f), 0.006f, c4);
		Dot(new Vector3(0.0145f, 0.003f, -0.018f), 0.006f, c4);
		Dot(new Vector3(0f, 0.0024f, 0.019f), 0.017f, c4);
		Print(new Vector3(0f, 0.003f, 0.025f), new Vector3(0.017f, 0.0005f, 0.006f), new Color(0.22f, 0.14f, 0.08f));
		Print(new Vector3(-0.0035f, 0.003f, 0.019f), new Vector3(0.0025f, 0.0005f, 0.0025f), new Color(0.1f, 0.08f, 0.06f));
		Print(new Vector3(0.0035f, 0.003f, 0.019f), new Vector3(0.0025f, 0.0005f, 0.0025f), new Color(0.1f, 0.08f, 0.06f));
		Print(new Vector3(0f, 0.003f, 0.0125f), new Vector3(0.007f, 0.0005f, 0.0015f), new Color(0.55f, 0.25f, 0.22f));
		CineKit.SpotAt(transform, new Vector3(0.1f, 0.8f, -0.4f), new Vector3(0.22f, 0.01f, 0.12f), new Color(1f, 0.95f, 0.85f), 1.1f, 16f);
		yield return Settle();
		Vector3 gh = HeadOf(ghost, P(0.6f, 1.25f, 0.95f));
		LookAt(ghost, P(-0.5f, 1.2f, -1.5f));
		Vector3 facing = P(-0.5f, 1.2f, -1.5f) - gh;
		Shot(9f, P(-2.2f, 1.5f, -2.2f), P(0f, 0.8f, 1.2f), P(-1.7f, 1.45f, -1.6f), P(0.1f, 0.8f, 1.2f), 40f, 36f);
		Also(FadeBlack(0f, 1.4f));
		yield return Wait(0.9f);
		Stamp("● HUNTER 0417  //  PERSONAL LOG  //  WEEK 312", new Color(0.95f, 0.88f, 0.65f, 0.85f));
		int i = 0;
		yield return Line(rec, i++);
		Vector3 position = photo.position;
		Shot(6f, position + new Vector3(-0.04f, 0.46f, -0.3f), position, position + new Vector3(-0.03f, 0.37f, -0.24f), position, 30f, 27f);
		yield return Line(rec, i++);
		Close(6f, gh, facing, 1.3f, 0.3f, 32f);
		yield return Line(rec, i++);
		Close(6f, gh, facing, 1.1f, -0.2f, 29f);
		yield return Line(rec, i++);
		lamp.color = new Color(1f, 0.15f, 0.2f);
		_flash = 0.3f;
		Stamp("■ HSC  //  CONTRACT TERMINATED", new Color(1f, 0.35f, 0.4f, 0.9f));
		Shot(6f, P(-1.6f, 1.6f, -1.4f), gh + Vector3.down * 0.3f, P(-1.2f, 1.5f, -1f), gh + Vector3.down * 0.3f, 36f, 32f);
		yield return Line(rec, i++);
		Also(Collapse(ghost, 1.2f));
		Sfx(CineKit.Beep, 0.6f);
		yield return Wait(1f);
		Vector3 vector = (P(0.6f, 0.13f, 0.2f) + photo.position) * 0.5f;
		Shot(6f, vector + new Vector3(-0.3f, 0.62f, -0.72f), vector, vector + new Vector3(-0.24f, 0.5f, -0.58f), vector, 36f, 33f);
		yield return Line(rec, i);
		yield return Wait(0.6f);
		yield return FadeBlack(1f, 1f);
		void Dot(Vector3 at, float d, Color c5)
		{
			GameObject obj = CineKit.Ball(photo, at, d, CineKit.Lit(c5));
			obj.transform.localScale = new Vector3(d, 0.0005f, d);
			Renderer component = obj.GetComponent<Renderer>();
			if (component != null)
			{
				component.shadowCastingMode = ShadowCastingMode.Off;
			}
		}
		void Print(Vector3 at, Vector3 size, Color c5)
		{
			CineKit.Box(photo, at, size, CineKit.Lit(c5), null, shadows: false);
		}
	}

	private IEnumerator MemTheWatch(MemoryRecord rec)
	{
		HomeRefs homeRefs = HomeSet("mem-watch", morning: true);
		Transform s = homeRefs.s;
		if (homeRefs.lampPole != null)
		{
			homeRefs.lampPole.SetActive(value: false);
		}
		if (homeRefs.lampShade != null)
		{
			homeRefs.lampShade.SetActive(value: false);
		}
		if (homeRefs.lamp != null)
		{
			homeRefs.lamp.enabled = false;
		}
		BountyRig dad = HumanDad(s, new Vector3(1.7f, 0f, 1f), 180f);
		Seat(dad, new Vector3(1.7f, 0.5f, 1f));
		BountyRig girl = Girl(s, new Vector3(1.66f, 0f, -0.18f), 0f, child: true);
		Seat(girl, new Vector3(1.66f, 0.5f, -0.18f));
		Transform watch = Watch(s, new Vector3(1.66f, 0.765f, 0.42f), Quaternion.Euler(0f, 160f, 0f));
		yield return Settle();
		Vector3 dh = HeadOf(dad, P(1.7f, 1.25f, 1f));
		Vector3 gh = HeadOf(girl, P(1.66f, 1.05f, -0.18f));
		Vector3 wp = watch.position;
		LookAt(dad, wp);
		LookAt(girl, wp);
		CineKit.SpotAt(s, new Vector3(0.6f, 2.3f, 0.3f), s.InverseTransformPoint((dh + gh) * 0.5f), new Color(1f, 0.93f, 0.82f), 1.2f, 50f, shadows: true);
		CineKit.SpotAt(s, new Vector3(2.3f, 2.2f, -0.5f), s.InverseTransformPoint(dh), new Color(1f, 0.9f, 0.78f), 1f, 22f);
		CineKit.SpotAt(s, new Vector3(1.1f, 2.1f, 1.4f), s.InverseTransformPoint(gh), new Color(1f, 0.92f, 0.82f), 0.9f, 22f);
		CineKit.SpotAt(s, new Vector3(1.4f, 1.4f, 0.1f), s.InverseTransformPoint(wp), new Color(1f, 0.92f, 0.75f), 1.6f, 16f);
		Shot(9f, P(-0.3f, 1.4f, 0.2f), P(1.6f, 1f, 0.45f), P(0.1f, 1.35f, 0.25f), P(1.6f, 1f, 0.45f), 38f, 34f);
		Also(FadeBlack(0f, 1.4f));
		yield return Wait(0.9f);
		Stamp("● HOME VIDEO  //  SUNDAY MORNING", new Color(1f, 0.9f, 0.7f, 0.85f));
		int i = 0;
		Shot(7f, wp + new Vector3(-0.2f, 0.28f, -0.26f), wp, wp + new Vector3(-0.14f, 0.2f, -0.18f), wp, 30f, 26f);
		yield return Line(rec, i++);
		LookAt(dad, gh);
		Close(6f, dh, Vector3.back, 0.95f, -0.25f);
		yield return Line(rec, i++);
		yield return Line(rec, i++);
		LookAt(girl, dh);
		Close(5f, gh, Vector3.forward, 0.75f, 0.22f, 32f);
		yield return Line(rec, i++);
		Close(6f, dh, Vector3.back, 0.85f, 0.2f, 28f);
		yield return Line(rec, i++);
		yield return FadeBlack(1f, 0.9f);
		s = NewSet("mem-watch-case");
		Stage(new Color(0.02f, 0.018f, 0.015f), new Color(0.03f, 0.025f, 0.02f), 0f, new Color(0.14f, 0.12f, 0.1f), new Color(0.09f, 0.08f, 0.06f), new Color(0.02f, 0.02f, 0.02f));
		CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(6f, 0.2f, 6f), CineKit.Lit(new Color(0.05f, 0.04f, 0.035f), 0.2f, 0.8f), null, shadows: false);
		CineKit.Box(s, new Vector3(0f, 0.5f, 1.2f), new Vector3(1.4f, 1f, 0.7f), CineKit.Lit(new Color(0.12f, 0.08f, 0.05f), 0.3f, 0.7f));
		CineKit.Box(s, new Vector3(0f, 1.01f, 1.2f), new Vector3(1.2f, 0.02f, 0.5f), CineKit.Lit(new Color(0.25f, 0.04f, 0.06f), 0f, 0.1f));
		CineKit.Box(s, new Vector3(0f, 1.2f, 1.2f), new Vector3(1.3f, 0.36f, 0.6f), CineKit.Holo(new Color(0.8f, 0.85f, 0.9f), 0.06f), null, shadows: false);
		Watch(s, new Vector3(-0.06f, 1.025f, 1.2f), Quaternion.Euler(0f, 180f, 0f));
		Transform obj = new GameObject("Tag").transform;
		obj.SetParent(s, worldPositionStays: false);
		obj.localPosition = new Vector3(0.07f, 1.022f, 1.17f);
		obj.localRotation = Quaternion.Euler(90f, -8f, 0f);
		CineKit.Box(obj, Vector3.zero, new Vector3(0.12f, 0.07f, 0.002f), CineKit.Lit(new Color(0.9f, 0.88f, 0.8f)), null, shadows: false);
		CineKit.Text3D(obj, new Vector3(0f, 0f, -0.002f), Vector3.forward, "LOT 0001-7\nPATIENT EFFECTS\n400 CR", 0.013f, new Color(0.15f, 0.1f, 0.1f), DeviceFonts.Display, 0.11f, TextAnchor.MiddleCenter, 3);
		CineKit.SpotAt(s, new Vector3(0f, 2.2f, 0.6f), new Vector3(0f, 1.02f, 1.2f), new Color(1f, 0.92f, 0.8f), 1.4f, 20f, shadows: true);
		Vector3 vector = P(0f, 1.03f, 1.19f);
		Shot(8f, vector + new Vector3(-0.03f, 0.4f, -0.37f), vector, vector + new Vector3(-0.02f, 0.38f, -0.33f), vector, 22f, 19f);
		Stamp("● WATCHMAKER  //  CASE 0001-7", new Color(1f, 0.85f, 0.5f, 0.85f));
		yield return FadeBlack(0f, 0.9f);
		yield return Line(rec, i);
		yield return Wait(0.6f);
		yield return FadeBlack(1f, 1f);
	}

	private static Transform Watch(Transform parent, Vector3 pos, Quaternion rot)
	{
		Transform transform = new GameObject("Gold Watch").transform;
		transform.SetParent(parent, worldPositionStays: false);
		transform.localPosition = pos;
		transform.localRotation = rot;
		Material m = CineKit.Lit(new Color(1f, 0.76f, 0.33f), 0.55f, 0.7f);
		CineKit.Pillar(transform, Vector3.zero, 0.052f, 0.012f, m);
		CineKit.Pillar(transform, new Vector3(0f, 0.012f, 0f), 0.044f, 0.001f, CineKit.Lit(new Color(0.95f, 0.93f, 0.86f), 0f, 0.6f), shadows: false);
		CineKit.Pillar(transform, new Vector3(0f, 0f, 0.03f), 0.012f, 0.008f, m);
		Material m2 = CineKit.Lit(new Color(0.05f, 0.05f, 0.05f));
		for (int i = 0; i < 12; i++)
		{
			float f = (float)i * 30f * (MathF.PI / 180f);
			CineKit.Box(transform, new Vector3(Mathf.Sin(f) * 0.018f, 0.0135f, Mathf.Cos(f) * 0.018f), new Vector3(0.0012f, 0.0006f, 0.004f), m2, Quaternion.Euler(0f, (float)i * 30f, 0f), shadows: false);
		}
		CineKit.Box(transform, new Vector3(0.004f, 0.014f, 0.005f), new Vector3(0.0016f, 0.0006f, 0.012f), m2, Quaternion.Euler(0f, 40f, 0f), shadows: false);
		Transform obj = new GameObject("Second Hand").transform;
		obj.SetParent(transform, worldPositionStays: false);
		obj.localPosition = new Vector3(0f, 0.0145f, 0f);
		CineKit.Box(obj, new Vector3(0f, 0f, 0.008f), new Vector3(0.0008f, 0.0006f, 0.016f), CineKit.Lit(new Color(0.6f, 0.1f, 0.08f)), null, shadows: false);
		Spin spin = obj.gameObject.AddComponent<Spin>();
		spin.degreesPerSecond = 6f;
		spin.tick = 1f;
		for (int j = 0; j < 8; j++)
		{
			CineKit.Box(transform, new Vector3(0f, 0.004f, 0.034f + (float)j * 0.012f), new Vector3(0.004f, 0.003f, 0.01f), m, Quaternion.Euler(0f, (j % 2 == 0) ? 0f : 90f, 0f), shadows: false);
		}
		return transform;
	}

	private IEnumerator MemTrial40(MemoryRecord rec)
	{
		BountyRig t1;
		BountyRig t2;
		Transform s = ChamberSet("mem-trial", out t1, out t2);
		Color pink = new Color(1f, 0.4f, 0.78f);
		BountyRig subject = Girl(s, Vector3.zero, 0f, child: false, "Subject 0002");
		BountyRig[] frames = new BountyRig[3];
		for (int i = 0; i < 3; i++)
		{
			float f = ((float)i * 120f + 60f) * (MathF.PI / 180f);
			Vector3 vector = new Vector3(Mathf.Sin(f) * 2.6f, 0f, Mathf.Cos(f) * 2.6f);
			frames[i] = CineKit.Person(s, vector, YawTo(vector, Vector3.zero), FrameLook(i), "Frame " + (i + 1));
		}
		BountyRig doc = CineKit.Person(s, new Vector3(0.6f, 0.9f, 8.3f), 180f, KaliskyLook(), "Dr. Kalisky");
		yield return Settle();
		Vector3 her = HeadOf(subject, P(0f, 1.6f, 0f));
		Vector3 kh = HeadOf(doc, P(0.6f, 2.6f, 8.3f));
		BountyRig[] array = frames;
		for (int j = 0; j < array.Length; j++)
		{
			LookAt(array[j], her);
		}
		LookAt(doc, her);
		LookAt(t1, her);
		LookAt(t2, her);
		LookAt(subject, (frames[0] != null && frames[0].Head != null) ? frames[0].Head.position : P(0f, 1.6f, 2.6f));
		Light glow = CineKit.Point(s, new Vector3(0f, 1.4f, 0.8f), pink, 1f, 6f);
		CineKit.SpotAt(s, new Vector3(0.6f, 2.9f, 7f), s.InverseTransformPoint(kh), new Color(0.75f, 0.88f, 1f), 0.55f, 26f);
		CineKit.SpotAt(s, new Vector3(1.4f, 3.2f, -2.2f), s.InverseTransformPoint(her), new Color(1f, 0.92f, 0.95f), 1.2f, 30f, shadows: true);
		Shot(9f, P(-1.2f, 2.7f, 6.5f), her + Vector3.down * 0.5f, P(-1f, 2.4f, 5.4f), her + Vector3.down * 0.5f, 42f, 38f);
		Also(FadeBlack(0f, 1.2f));
		yield return Wait(0.8f);
		Stamp("● HSC TEST FACILITY 9  //  CHAMBER B  //  TRIAL 40", new Color(1f, 0.7f, 0.85f, 0.85f));
		int i2 = 0;
		yield return Line(rec, i2++);
		Close(6f, kh, her - kh, 1f, 0.3f);
		yield return Line(rec, i2++);
		Vector3 vector2 = ((frames[0] != null && frames[0].Head != null) ? frames[0].Head.position : P(2.2f, 1.7f, 1.3f));
		Close(5f, her, vector2 - her, 1f, -0.3f, 28f);
		yield return Line(rec, i2++);
		Close(5f, kh, her - kh, 0.85f, -0.2f, 28f);
		yield return Line(rec, i2++);
		LookAt(subject, kh);
		Close(5f, her, kh - her, 0.9f, 0.25f, 26f);
		yield return Line(rec, i2++);
		Also(Ramp(glow, 1f, 7f, 1.2f));
		_flash = 0.7f;
		_shake = 0.4f;
		Sfx(CineKit.Boom, 0.6f);
		array = frames;
		foreach (BountyRig rig in array)
		{
			Also(Collapse(rig, 0.9f));
		}
		Shot(6f, P(-3.6f, 2f, -3.2f), P(0f, 0.9f, 0f), P(-3f, 2.2f, -2.6f), P(0f, 0.9f, 0f), 44f, 40f);
		yield return Line(rec, i2++);
		_shake = 0f;
		Close(6f, kh, her - kh, 1.1f, 0.3f);
		yield return Line(rec, i2);
		yield return Wait(0.5f);
		yield return FadeBlack(1f, 1f);
	}

	private Transform ChamberSet(string name, out BountyRig t1, out BountyRig t2)
	{
		Transform transform = NewSet(name);
		Stage(new Color(0.05f, 0.055f, 0.06f), new Color(0.08f, 0.09f, 0.1f), 0.015f, new Color(0.42f, 0.45f, 0.48f), new Color(0.3f, 0.32f, 0.35f), new Color(0.1f, 0.1f, 0.11f));
		Material m = CineKit.Lit(new Color(0.8f, 0.82f, 0.84f), 0f, 0.6f);
		CineKit.Box(transform, new Vector3(0f, -0.1f, 0f), new Vector3(14f, 0.2f, 14f), m, null, shadows: false);
		CineKit.Box(transform, new Vector3(0f, 5.1f, 0f), new Vector3(14f, 0.2f, 14f), m, null, shadows: false);
		CineKit.Box(transform, new Vector3(-7f, 2.5f, 0f), new Vector3(0.2f, 5f, 14f), m);
		CineKit.Box(transform, new Vector3(7f, 2.5f, 0f), new Vector3(0.2f, 5f, 14f), m);
		CineKit.Box(transform, new Vector3(0f, 2.5f, -7f), new Vector3(14f, 5f, 0.2f), m);
		GlowRing(transform, new Vector3(0f, 0.005f, 0f), 3.2f, 0.04f, CineKit.Glow(new Color(0.35f, 0.6f, 0.7f), 1.2f), 48);
		CineKit.Box(transform, new Vector3(0f, 0.9f, 7f), new Vector3(14f, 1.8f, 0.2f), m);
		CineKit.Box(transform, new Vector3(0f, 4.3f, 7f), new Vector3(14f, 1.6f, 0.2f), m);
		for (int i = -1; i <= 1; i += 2)
		{
			CineKit.Box(transform, new Vector3((float)i * 6f, 2.6f, 7f), new Vector3(2f, 1.6f, 0.2f), m);
		}
		CineKit.Box(transform, new Vector3(0f, 2.6f, 7f), new Vector3(10f, 1.6f, 0.04f), CineKit.Holo(new Color(0.35f, 0.55f, 0.65f), 0.12f), null, shadows: false);
		CineKit.Box(transform, new Vector3(0f, 0.85f, 9f), new Vector3(10f, 0.1f, 4f), CineKit.Lit(new Color(0.25f, 0.27f, 0.3f)), null, shadows: false);
		CineKit.Box(transform, new Vector3(0f, 2.6f, 10.8f), new Vector3(10f, 3.6f, 0.2f), CineKit.Lit(new Color(0.18f, 0.2f, 0.22f)));
		CineKit.Text3D(transform, new Vector3(0f, 4.4f, 6.88f), Vector3.forward, "HSC TESTING FACILITY 9  //  CHAMBER B", 0.22f, new Color(0.2f, 0.4f, 0.5f), DeviceFonts.Display, 8f);
		t1 = CineKit.Person(transform, new Vector3(-2f, 0.9f, 8.4f), 180f, HumanFactory.Staff(Outfit.Doctor, 41), "Technician");
		t2 = CineKit.Person(transform, new Vector3(1.8f, 0.9f, 8.6f), 190f, HumanFactory.Staff(Outfit.Doctor, 43), "Technician 2");
		CineKit.Spot(transform, new Vector3(0f, 4.9f, 0f), Vector3.down, new Color(0.9f, 0.95f, 1f), 8f, 7f, 50f);
		CineKit.PointAt(transform, new Vector3(0f, 2.8f, 8.2f), new Color(0.6f, 0.8f, 1f), 0.6f, 1.5f);
		CineKit.PointAt(transform, new Vector3(-0.6f, 3.3f, 7.6f), new Color(0.75f, 0.88f, 1f), 0.6f, 1.8f);
		return transform;
	}

	private IEnumerator MemOrchestrated(MemoryRecord rec)
	{
		Transform s = NewSet("mem-office");
		Stage(new Color(0.01f, 0.012f, 0.02f), new Color(0.02f, 0.025f, 0.04f), 0.006f, new Color(0.12f, 0.13f, 0.17f), new Color(0.07f, 0.075f, 0.1f), new Color(0.02f, 0.02f, 0.025f), 600f);
		Color color = new Color(0.3f, 0.85f, 1f);
		new Color(0.5f, 1f, 0.7f);
		Material m = CineKit.Lit(new Color(0.06f, 0.06f, 0.07f), 0.3f, 0.85f);
		Material m2 = CineKit.Lit(new Color(0.16f, 0.15f, 0.15f), 0f, 0.3f);
		CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(10f, 0.2f, 10f), m, null, shadows: false);
		CineKit.Box(s, new Vector3(0f, 3.25f, 0f), new Vector3(10f, 0.1f, 10f), m2, null, shadows: false);
		CineKit.Box(s, new Vector3(-5f, 1.6f, 0f), new Vector3(0.2f, 3.2f, 10f), m2);
		CineKit.Box(s, new Vector3(5f, 1.6f, 0f), new Vector3(0.2f, 3.2f, 10f), m2);
		CineKit.Box(s, new Vector3(0f, 1.6f, -5f), new Vector3(10f, 3.2f, 0.2f), m2);
		for (int i = -2; i <= 2; i++)
		{
			CineKit.Box(s, new Vector3((float)i * 2.2f, 1.6f, 4.9f), new Vector3(0.08f, 3.2f, 0.08f), m2);
		}
		System.Random random = new System.Random(37);
		Material material = CineKit.Glow(new Color(1f, 0.85f, 0.6f), 1.4f);
		Material material2 = CineKit.Glow(new Color(0.55f, 0.75f, 1f), 1.4f);
		for (int j = 0; j < 40; j++)
		{
			float num = -70f + (float)j * 3.6f + (float)random.NextDouble() * 2f;
			float num2 = 40f + (float)random.NextDouble() * 60f;
			float num3 = 20f + (float)random.NextDouble() * 60f;
			CineKit.Box(s, new Vector3(num, num3 * 0.5f - 60f, num2), new Vector3(3f, num3, 3f), CineKit.Lit(new Color(0.03f, 0.035f, 0.05f)), null, shadows: false);
			for (int k = 0; k < 5; k++)
			{
				if (random.NextDouble() < 0.55)
				{
					CineKit.Box(s, new Vector3(num + ((float)random.NextDouble() - 0.5f) * 2.2f, -60f + (float)random.NextDouble() * num3, num2 - 1.51f), new Vector3(0.6f, 0.4f, 0.02f), (random.NextDouble() < 0.5) ? material : material2, null, shadows: false);
				}
			}
		}
		Material m3 = CineKit.Lit(new Color(0.08f, 0.06f, 0.05f), 0.2f, 0.75f);
		CineKit.Box(s, new Vector3(-1.2f, 0.74f, 1.2f), new Vector3(1.8f, 0.06f, 0.8f), m3);
		CineKit.Box(s, new Vector3(-1.2f, 0.37f, 1.55f), new Vector3(1.7f, 0.72f, 0.06f), m3);
		CineKit.Pillar(s, new Vector3(-0.6f, 0.77f, 1.3f), 0.12f, 0.02f, CineKit.Lit(new Color(0.6f, 0.55f, 0.4f), 0.9f, 0.6f));
		CineKit.Pillar(s, new Vector3(-0.6f, 0.79f, 1.3f), 0.02f, 0.35f, CineKit.Lit(new Color(0.6f, 0.55f, 0.4f), 0.9f, 0.6f));
		CineKit.Ball(s, new Vector3(-0.6f, 1.16f, 1.3f), 0.12f, CineKit.Glow(new Color(1f, 0.85f, 0.6f), 1.6f));
		CineKit.PointAt(s, new Vector3(-0.6f, 1.2f, 1.1f), new Color(1f, 0.82f, 0.6f), 0.7f, 1f, shadows: true);
		CineKit.Pillar(s, new Vector3(1.2f, 0f, 0.6f), 1.4f, 0.8f, CineKit.Lit(new Color(0.1f, 0.1f, 0.12f), 0.6f, 0.6f));
		CineKit.Pillar(s, new Vector3(1.2f, 0.8f, 0.6f), 1.3f, 0.01f, CineKit.Glow(color * 0.4f, 1f), shadows: false);
		Transform map = new GameObject("Map").transform;
		map.SetParent(s, worldPositionStays: false);
		map.localPosition = new Vector3(1.2f, 0.84f, 0.6f);
		Material m4 = CineKit.Glow(color, 1.2f);
		for (int l = -2; l <= 2; l++)
		{
			CineKit.Box(map, new Vector3((float)l * 0.13f, 0f, 0f), new Vector3(0.006f, 0.002f, 1f), m4, null, shadows: false);
			CineKit.Box(map, new Vector3(0f, 0f, (float)l * 0.13f), new Vector3(1f, 0.002f, 0.006f), m4, null, shadows: false);
		}
		Material m5 = CineKit.Glow(new Color(1f, 0.2f, 0.25f));
		CineKit.Box(map, new Vector3(-0.13f, 0.003f, -0.05f), new Vector3(0.012f, 0.003f, 0.62f), m5, null, shadows: false);
		CineKit.Box(map, new Vector3(0.05f, 0.003f, 0.26f), new Vector3(0.36f, 0.003f, 0.012f), m5, null, shadows: false);
		Material m6 = CineKit.Glow(new Color(0.4f, 0.65f, 1f));
		_ = CineKit.Box(map, new Vector3(-0.13f, 0.012f, 0.18f), new Vector3(0.025f, 0.015f, 0.045f), m6, null, shadows: false).transform;
		Transform truck = CineKit.Box(map, new Vector3(0.23f, 0.014f, 0.26f), new Vector3(0.06f, 0.02f, 0.03f), m5, null, shadows: false).transform;
		CineKit.Text3D(map, new Vector3(0.28f, 0.1f, 0.34f), Vector3.forward, "FREIGHT UNIT 9\nDRIVER PROFILE: WIPED", 0.022f, new Color(1f, 0.5f, 0.5f), DeviceFonts.Display, 0.4f, TextAnchor.MiddleLeft, 2);
		Transform obj = new GameObject("File Photo").transform;
		obj.SetParent(map, worldPositionStays: false);
		obj.localPosition = new Vector3(-0.32f, 0.12f, 0.36f);
		obj.localScale = Vector3.one * 0.16f;
		Holo(HumanDad(obj, new Vector3(-0.38f, 0f, 0f), 180f, "File: Father"), color, 1.2f);
		Holo(CineKit.Person(obj, new Vector3(0.38f, 0f, 0f), 180f, DaughterLook(), "File: Daughter", 0.66f), new Color(1f, 0.55f, 0.8f), 1.2f);
		CineKit.Text3D(map, new Vector3(-0.32f, 0.47f, 0.36f), Vector3.forward, "CANDIDATES  //  FLAT 4B\nNO MEDICAL CARDS ON FILE", 0.022f, color, DeviceFonts.Display, 0.5f, TextAnchor.MiddleCenter, 2);
		CineKit.PointAt(s, new Vector3(1.2f, 1.3f, 0.6f), color, 0.5f, 0.6f);
		Vector3 kPos = new Vector3(-0.4f, 0f, 3.4f);
		Vector3 tPos = new Vector3(-2.6f, 0f, 0.4f);
		BountyRig doc = CineKit.Person(s, kPos, YawTo(kPos, tPos), KaliskyLook(), "Dr. Kalisky");
		CineKit.Pillar(s, tPos, 0.5f, 0.06f, CineKit.Lit(new Color(0.1f, 0.1f, 0.12f), 0.6f, 0.6f));
		BountyRig tech = CineKit.Person(s, tPos + new Vector3(0f, 0.06f, 0f), YawTo(tPos, kPos), TechLook(23), "Technician (call)");
		Holo(tech, color, 0.8f);
		yield return Settle();
		Vector3 kh = HeadOf(doc, P(kPos.x, 1.72f, kPos.z));
		Vector3 th = HeadOf(tech, P(tPos.x, 1.75f, tPos.z));
		LookAt(doc, map.position);
		LookAt(tech, kh);
		CineKit.SpotAt(s, s.InverseTransformPoint(kh) + new Vector3(0.9f, 0.8f, -1.6f), s.InverseTransformPoint(kh), new Color(0.75f, 0.8f, 0.95f), 1.3f, 26f, shadows: true);
		Vector3 mp = map.position;
		Shot(10f, P(2.6f, 1.7f, -2.6f), kh + Vector3.down * 0.3f, P(2f, 1.65f, -1.8f), kh + Vector3.down * 0.3f, 42f, 38f);
		Also(FadeBlack(0f, 1.4f));
		yield return Wait(0.9f);
		Stamp("● DR. KALISKY  //  PRIVATE DICTATION", new Color(0.6f, 1f, 0.75f, 0.85f));
		int i2 = 0;
		yield return Line(rec, i2++);
		Close(6f, th, kh - th, 1.2f, 0.3f);
		yield return Line(rec, i2++);
		Vector3 vector = mp + new Vector3(-0.1f, 0.16f, 0.18f);
		Shot(8f, mp + new Vector3(-0.25f, 0.95f, -0.9f), vector, mp + new Vector3(-0.2f, 0.82f, -0.72f), vector, 40f, 37f);
		Also(Slide(truck, truck.localPosition, new Vector3(-0.11f, 0.014f, 0.26f), 6f));
		yield return Line(rec, i2++);
		Close(5f, th, kh - th, 0.95f, -0.25f, 28f);
		yield return Line(rec, i2++);
		LookAt(doc, th);
		Close(6f, kh, th - kh, 1.1f, 0.3f, 28f);
		yield return Line(rec, i2++);
		Close(6f, kh, th - kh, 0.9f, -0.2f, 26f);
		yield return Line(rec, i2++);
		Transform obj2 = new GameObject("Stamp").transform;
		obj2.SetParent(map, worldPositionStays: false);
		obj2.localPosition = new Vector3(-0.32f, 0.3f, 0.3f);
		CineKit.Text3D(obj2, Vector3.zero, Vector3.forward, "ACCIDENT", 0.08f, new Color(1f, 0.25f, 0.3f), DeviceFonts.Heavy, 0.6f);
		_flash = 0.25f;
		Sfx(CineKit.Boom, 0.5f);
		Shot(6f, mp + new Vector3(-0.3f, 0.45f, -0.6f), mp + new Vector3(-0.32f, 0.3f, 0.3f), mp + new Vector3(-0.3f, 0.4f, -0.45f), mp + new Vector3(-0.32f, 0.3f, 0.3f), 32f, 29f);
		yield return Line(rec, i2);
		yield return Wait(0.6f);
		yield return FadeBlack(1f, 1f);
	}

	private IEnumerator Slide(Transform t, Vector3 from, Vector3 to, float seconds)
	{
		for (float k = 0f; k < seconds; k += Time.unscaledDeltaTime)
		{
			if (t == null)
			{
				yield break;
			}
			t.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, k / seconds));
			yield return null;
		}
		if (t != null)
		{
			t.localPosition = to;
		}
	}

	public static IntroCinematic PlayMemory(MemoryRecord rec, Action done)
	{
		if (rec == null)
		{
			done?.Invoke();
			return null;
		}
		if (Current != null)
		{
			return Current;
		}
		IntroCinematic c = PlayFilm("memory-" + rec.id, PlayerHero, done);
		c._filmLines = rec.lines;
		c._film = () => c.MemoryFilm(rec);
		return c;
	}

	public static IntroCinematic PlayFinale(string which, Transform roof, Action done)
	{
		if (Current != null)
		{
			return Current;
		}
		IntroCinematic c = PlayFilm(which, PlayerHero, done);
		c._filmLines = FinaleLines(which);
		IntroCinematic introCinematic = c;
		Func<IEnumerator> film = ((which == "spare") ? ((Func<IEnumerator>)(() => c.Spare(roof))) : ((!(which == "end")) ? ((Func<IEnumerator>)(() => c.Recognition(roof))) : ((Func<IEnumerator>)(() => c.End(roof)))));
		introCinematic._film = film;
		return c;
	}

	private static IntroCinematic PlayFilm(string name, CharacterDefinition hero, Action done)
	{
		IntroCinematic introCinematic = Play(hero, Phase.None, done);
		introCinematic._filmName = name;
		return introCinematic;
	}

	private IEnumerator RunFilm()
	{
		try
		{
			if (_filmLines != null)
			{
				foreach (MemoryLine filmLine in _filmLines)
				{
					VoiceBank.Prefetch(filmLine.Voice, string.IsNullOrEmpty(filmLine.spoken) ? filmLine.text : filmLine.spoken);
				}
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		StartMusic();
		_musicWant = 0.4f;
		_letterboxWant = 1f;
		SceneName = _filmName;
		yield return Step(_film());
		if (_skip)
		{
			Voice.StopAll();
			yield return FadeBlack(1f, 0.4f, evenWhenSkipping: true);
		}
		EndScene();
		StopMusic();
		SceneName = "";
		ScreenFade.Run(0f, 0.15f, 0.9f, null);
		Finish();
	}

	private BountyRig Dad(Transform parent, Vector3 pos, float yaw, string name = "Father")
	{
		CharacterDefinition characterDefinition = FatherDef;
		if (characterDefinition != null && characterDefinition.Id == "daughter")
		{
			characterDefinition = null;
		}
		return CineKit.Hero(parent, pos, yaw, characterDefinition, name);
	}

	private static BountyRig Girl(Transform parent, Vector3 pos, float yaw, bool child, string name = "Daughter")
	{
		CharacterDefinition daughterDef = DaughterDef;
		if (daughterDef == null || daughterDef.model == null)
		{
			return CineKit.Person(parent, pos, yaw, DaughterLook(), name, child ? 0.66f : 0.94f);
		}
		Transform transform = new GameObject(name).transform;
		transform.SetParent(parent, worldPositionStays: false);
		transform.localPosition = pos;
		transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
		BountyRig bountyRig = CharacterModels.Spawn(daughterDef, transform, child ? 0.42f : 0.55f, child ? 1.2f : 0f);
		if (bountyRig != null)
		{
			bountyRig.AlwaysPose = true;
		}
		return bountyRig;
	}

	private static void Holo(BountyRig rig, Color c, float strength = 1.4f)
	{
		if (rig == null)
		{
			return;
		}
		Material material = CineKit.Holo(c, strength);
		Renderer[] componentsInChildren = rig.GetComponentsInChildren<Renderer>();
		foreach (Renderer renderer in componentsInChildren)
		{
			Material[] sharedMaterials = renderer.sharedMaterials;
			for (int j = 0; j < sharedMaterials.Length; j++)
			{
				sharedMaterials[j] = material;
			}
			renderer.sharedMaterials = sharedMaterials;
			renderer.shadowCastingMode = ShadowCastingMode.Off;
		}
	}

	private static Vector3 HeadOf(BountyRig rig, Vector3 fallback)
	{
		if (!(rig != null) || !(rig.Head != null))
		{
			return fallback;
		}
		return rig.Head.position;
	}

	private IEnumerator Line(MemoryRecord r, int i)
	{
		if (r != null && i >= 0 && i < r.lines.Count)
		{
			MemoryLine memoryLine = r.lines[i];
			yield return Say(memoryLine.Voice, memoryLine.Name, memoryLine.Color, memoryLine.text, memoryLine.spoken);
		}
	}

	private IEnumerator Say(Speaker who, string name, string text, string spoken = null)
	{
		return Say(MemoryLibrary.VoiceOf(who), name ?? MemoryLibrary.NameOf(who), MemoryLibrary.ColorOf(who), text, spoken);
	}

	private IEnumerator ChipBoot(MemoryRecord rec)
	{
		SetBlack(1f);
		_bootPanel.gameObject.SetActive(value: true);
		_boot.color = rec.accent;
		StringBuilder sb = new StringBuilder();
		string[] array = new string[5]
		{
			"MEMORY CHIP  //  " + rec.label,
			"INTEGRITY CHECK ........ OK",
			"DECRYPTING ........ OK",
			"",
			"<b>" + rec.title.ToUpperInvariant() + "</b>"
		};
		foreach (string value in array)
		{
			sb.AppendLine(value);
			_boot.text = sb.ToString();
			Sfx(CineKit.Beep, 0.25f);
			yield return Wait(0.3f);
		}
		yield return Wait(0.8f);
		_bootPanel.gameObject.SetActive(value: false);
		_boot.color = new Color(0.45f, 1f, 0.85f);
	}

	private IEnumerator MemoryFilm(MemoryRecord rec)
	{
		yield return ChipBoot(rec);
		switch (rec.id)
		{
		case "med-0001":
			yield return MemOperation(rec, her: false);
			yield break;
		case "med-0002":
			yield return MemOperation(rec, her: true);
			yield break;
		case "crash-night":
			yield return MemCrashNight(rec);
			yield break;
		case "test-facility":
			yield return MemTestFacility(rec);
			yield break;
		case "her":
			yield return MemBackup(rec, hers: true);
			yield break;
		case "him":
			yield return MemBackup(rec, hers: false);
			yield break;
		case "wipe-log":
			yield return MemWipeLog(rec);
			yield break;
		case "stalbert-3026":
			yield return MemRallyTape(rec);
			yield break;
		case "birthday":
			yield return MemBirthday(rec);
			yield break;
		case "free-synth":
			yield return MemFreeSynth(rec);
			yield break;
		case "the-bill":
			yield return MemTheBill(rec);
			yield break;
		case "home":
			yield return MemHome(rec);
			yield break;
		case "decommissioned":
			yield return MemDecommissioned(rec);
			yield break;
		case "hunter-0417":
			yield return MemHunter0417(rec);
			yield break;
		case "the-watch":
			yield return MemTheWatch(rec);
			yield break;
		case "trial-40":
			yield return MemTrial40(rec);
			yield break;
		case "orchestrated":
			yield return MemOrchestrated(rec);
			yield break;
		}
		for (int i = 0; i < rec.lines.Count; i++)
		{
			yield return Line(rec, i);
		}
	}

	private IEnumerator MemOperation(MemoryRecord rec, bool her)
	{
		Transform parent = NewSet(her ? "mem-0002" : "mem-0001");
		Stage(new Color(0.03f, 0.06f, 0.065f), new Color(0.05f, 0.09f, 0.1f), 0.02f, new Color(0.3f, 0.4f, 0.41f), new Color(0.2f, 0.27f, 0.28f), new Color(0.07f, 0.09f, 0.09f));
		Color color = new Color(0.3f, 0.9f, 0.95f);
		Material m = CineKit.Lit(new Color(0.6f, 0.62f, 0.65f), 0.9f, 0.7f);
		Material m2 = CineKit.Lit(new Color(0.08f, 0.09f, 0.1f), 0.3f, 0.6f);
		Material m3 = CineKit.Lit(new Color(0.46f, 0.56f, 0.56f), 0f, 0.45f);
		CineKit.Box(parent, new Vector3(0f, -0.1f, 0f), new Vector3(12f, 0.2f, 12f), CineKit.Lit(new Color(0.4f, 0.5f, 0.5f), 0f, 0.85f), null, shadows: false);
		CineKit.Box(parent, new Vector3(0f, 3.45f, 0f), new Vector3(12f, 0.1f, 12f), CineKit.Lit(new Color(0.2f, 0.24f, 0.25f)), null, shadows: false);
		(Vector3, Vector3)[] array = new(Vector3, Vector3)[4]
		{
			(new Vector3(0f, 1.7f, -5f), new Vector3(12f, 3.4f, 0.2f)),
			(new Vector3(0f, 1.7f, 5f), new Vector3(12f, 3.4f, 0.2f)),
			(new Vector3(-5f, 1.7f, 0f), new Vector3(0.2f, 3.4f, 12f)),
			(new Vector3(5f, 1.7f, 0f), new Vector3(0.2f, 3.4f, 12f))
		};
		for (int i = 0; i < array.Length; i++)
		{
			var (localPos, size) = array[i];
			CineKit.Box(parent, localPos, size, m3);
		}
		CineKit.Box(parent, new Vector3(0f, 2.6f, -4.88f), new Vector3(9.6f, 0.04f, 0.03f), CineKit.Glow(color, 3f), null, shadows: false);
		CineKit.Text3D(parent, new Vector3(0f, 2.95f, -4.88f), Vector3.back, "HSC MEDICAL  //  OR-3", 0.2f, new Color(0.3f, 0.6f, 0.62f), DeviceFonts.Display, 6f);
		CineKit.Pillar(parent, Vector3.zero, 0.45f, 0.8f, m);
		CineKit.Box(parent, new Vector3(0f, 0.86f, 0f), new Vector3(0.78f, 0.1f, 2.1f), m2);
		CineKit.Box(parent, new Vector3(0f, 0.935f, 0f), new Vector3(0.7f, 0.05f, 2f), CineKit.Lit(new Color(0.2f, 0.42f, 0.42f), 0f, 0.5f));
		BountyRig patient = (her ? Girl(parent, new Vector3(0f, 0.96f, 0.7f), 0f, child: true, "Patient") : Dad(parent, new Vector3(0f, 0.96f, 0.95f), 0f, "Patient"));
		if (patient != null)
		{
			patient.Down = 1f;
		}
		CineKit.Pillar(parent, new Vector3(0f, 2.6f, -0.1f), 1f, 0.14f, m);
		CineKit.Pillar(parent, new Vector3(0f, 2.585f, -0.1f), 0.8f, 0.02f, CineKit.Glow(new Color(1f, 0.98f, 0.94f)), shadows: false);
		CineKit.Spot(parent, new Vector3(0f, 2.55f, -0.1f), new Vector3(0f, -1f, 0.05f), new Color(1f, 0.98f, 0.94f), 10f, 5f, 58f);
		Material m4 = CineKit.Glow(new Color(1f, 0.15f, 0.12f), 8f);
		Vector3 headPos = new Vector3(0f, 1.05f, her ? (-0.25f) : (-0.62f));
		for (int j = -1; j <= 1; j += 2)
		{
			Vector3 a = new Vector3((float)j * 0.95f, 3.4f, -0.5f);
			Vector3 vector = new Vector3((float)j * 0.8f, 2.35f, -0.4f);
			Vector3 vector2 = new Vector3((float)j * 0.28f, 1.42f, headPos.z);
			Segment(parent, a, vector, 0.1f, m);
			Segment(parent, vector, vector2, 0.07f, m);
			CineKit.Ball(parent, vector2, 0.05f, m4);
		}
		string text = (her ? "<b>HSC MEDICAL // RECORD HSC-MED-0002</b>\nATTENDING   DR. KALISKY\nPATIENT   [REDACTED]\nSEX   F      AGE   [REDACTED]\nCOMPATIBILITY   <color=#66ff99>PERFECT</color>\nSTATUS   STABLE\n<color=#ff4455>TOHRA AUTHORIZED</color>" : "<b>HSC MEDICAL // RECORD HSC-MED-0001</b>\nATTENDING   DR. KALISKY\nPATIENT   UNKNOWN\nAGE / SEX   UNKNOWN\nCOMPATIBILITY   <color=#ffcc55>PARTIAL</color>\nSTATUS   <color=#ff5566>CRITICAL</color>\nDOCUMENTS   BURNED");
		Vector3 monNormal = new Vector3(0.75f, 0f, 0.66f);
		Transform mon = Monitor(parent, new Vector3(-1.55f, 0f, -0.7f), monNormal, text, her ? new Color(1f, 0.6f, 0.8f) : color, her);
		HumanLook humanLook = HumanFactory.Staff(Outfit.Doctor, 7);
		humanLook.build = HumanBuild.Male;
		humanLook.hairStyle = 0;
		humanLook.hair = new Color(0.55f, 0.55f, 0.56f);
		BountyRig doctor = CineKit.Person(parent, new Vector3(0.82f, 0f, 0.05f), -90f, humanLook, "Dr. Kalisky");
		HumanLook humanLook2 = HumanFactory.Staff(Outfit.Nurse, 11);
		humanLook2.build = HumanBuild.Female;
		BountyRig nurse = CineKit.Person(parent, new Vector3(-0.8f, 0f, 0.95f), 140f, humanLook2, "Nurse");
		Vector3 lookTarget = P(0f, 1.05f, her ? 0.1f : (-0.3f));
		P(0f, 1.1f, headPos.z);
		if (doctor != null)
		{
			doctor.HasLookTarget = true;
			doctor.LookTarget = lookTarget;
		}
		if (nurse != null)
		{
			nurse.HasLookTarget = true;
			nurse.LookTarget = lookTarget;
		}
		if (her && patient != null)
		{
			patient.HasLookTarget = true;
			patient.LookTarget = P(0.82f, 1.7f, 0.05f);
		}
		CineKit.PointAt(parent, new Vector3(0f, 3.1f, 1.5f), new Color(0.6f, 0.9f, 0.9f), 0.45f, 2.5f);
		CineKit.SpotAt(parent, new Vector3(-0.6f, 2.7f, 0.9f), new Vector3(0.82f, 1.65f, 0.05f), new Color(0.85f, 0.97f, 1f), 1.4f, 30f);
		CineKit.SpotAt(parent, new Vector3(0.6f, 2.7f, -0.4f), new Vector3(-0.8f, 1.55f, 0.95f), new Color(0.85f, 0.97f, 1f), 1.2f, 30f);
		CineKit.PointAt(parent, new Vector3(-1.3f, 1.4f, -0.4f), her ? new Color(1f, 0.5f, 0.75f) : color, 0.6f, 0.8f);
		Also(Beeps(her ? 0.7f : 0.85f));
		yield return Settle();
		_ = mon.position + Vector3.up * 1.45f;
		Vector3 n = monNormal.normalized;
		Vector3 docHead = HeadOf(doctor, P(0.82f, 1.7f, 0.05f));
		Vector3 nurseHead = HeadOf(nurse, P(-0.8f, 1.62f, 0.95f));
		Vector3 patientHead = HeadOf(patient, P(0f, 1.1f, headPos.z));
		Vector3 nurseFacing = Dir(140f);
		Vector3 c = P(0f, 1.15f, -0.2f);
		MonitorShot(6f, mon, n);
		Also(FadeBlack(0f, 1.2f));
		yield return Wait(0.8f);
		int i2 = 0;
		yield return Line(rec, i2++);
		ShotF(12f, delegate(float t)
		{
			float f = Mathf.Lerp(-12f, 38f, t) * (MathF.PI / 180f);
			Vector3 vector4 = c + new Vector3(Mathf.Sin(f) * 2.5f, 1.05f, Mathf.Cos(f) * 2.5f + 0.2f);
			return (pos: vector4, rot: Look(vector4, c), fov: 46f);
		});
		yield return Line(rec, i2++);
		yield return Line(rec, i2++);
		if (!her)
		{
			Close(5f, nurseHead, nurseFacing, 1.1f, 0.3f, 32f);
			yield return Line(rec, i2++);
			Vector3 vector3 = patientHead;
			Shot(5f, vector3 + new Vector3(0f, 0.75f, 0.45f), vector3, vector3 + new Vector3(0f, 0.6f, 0.36f), vector3, 36f, 32f);
			_shake = 0.25f;
			yield return Line(rec, i2++);
			_shake = 0f;
			Close(6f, docHead, Vector3.left, 1.05f, 0.4f, 32f);
			yield return Line(rec, i2++);
			Close(5f, nurseHead, nurseFacing, 1f, -0.3f);
			yield return Line(rec, i2++);
			Shot(6f, P(1.5f, 2.3f, 2.6f), P(0f, 1.1f, -0.3f), P(1.2f, 2.15f, 2.1f), P(0f, 1.1f, -0.3f), 40f, 36f);
			yield return Line(rec, i2++);
			_flash = 0.6f;
		}
		else
		{
			Vector3 face = patientHead;
			Shot(5f, face + new Vector3(-0.15f, 0.62f, 0.42f), face, face + new Vector3(-0.1f, 0.5f, 0.33f), face, 34f, 30f);
			yield return Line(rec, i2++);
			Close(5f, nurseHead, nurseFacing, 1.1f, 0.3f, 32f);
			yield return Line(rec, i2++);
			Close(6f, docHead, Vector3.left, 1.05f, 0.4f, 32f);
			yield return Line(rec, i2++);
			Close(4f, nurseHead, nurseFacing, 1f, -0.3f);
			yield return Line(rec, i2++);
			Close(7f, docHead, Vector3.left, 0.95f, 0.45f);
			yield return Line(rec, i2++);
			Shot(6f, face + new Vector3(0.12f, 0.55f, 0.38f), face, face + new Vector3(0.08f, 0.45f, 0.3f), face, 32f, 28f);
			yield return Line(rec, i2++);
			yield return Line(rec, i2++);
			yield return FadeBlack(0.7f, 0.8f);
			if (patient != null)
			{
				patient.HasLookTarget = false;
			}
			_flash = 0.5f;
			yield return FadeBlack(0f, 0.6f);
		}
		MonitorShot(5f, mon, n);
		yield return Line(rec, i2);
		yield return Wait(0.6f);
		yield return FadeBlack(1f, 1f);
	}

	private IEnumerator MemCrashNight(MemoryRecord rec)
	{
		Transform s = NewSet("mem-crash");
		Stage(new Color(0.006f, 0.008f, 0.014f), new Color(0.015f, 0.02f, 0.03f), 0.04f, new Color(0.06f, 0.07f, 0.1f), new Color(0.04f, 0.04f, 0.06f), new Color(0.02f, 0.02f, 0.02f));
		CineKit.Box(s, new Vector3(0f, -0.05f, 0f), new Vector3(16f, 0.1f, 400f), CineKit.Lit(new Color(0.04f, 0.04f, 0.045f), 0f, 0.6f), null, shadows: false);
		Material m = CineKit.Glow(new Color(0.9f, 0.88f, 0.8f), 1.2f);
		for (int i = 0; i < 30; i++)
		{
			Rush(CineKit.Box(s, new Vector3(-1.85f, 0.006f, -100f + (float)i * 8f), new Vector3(0.13f, 0.01f, 3f), m, null, shadows: false).transform, 18f);
		}
		Material m2 = CineKit.Lit(new Color(0.12f, 0.12f, 0.13f), 0.6f, 0.5f);
		for (int j = 0; j < 10; j++)
		{
			Transform obj = new GameObject("Lamp").transform;
			obj.SetParent(s, worldPositionStays: false);
			float num = ((j % 2 == 0) ? 1f : (-1f));
			obj.localPosition = new Vector3(num * 5.4f, 0f, -100f + (float)j * 24f);
			CineKit.Pillar(obj, Vector3.zero, 0.16f, 7f, m2);
			CineKit.Box(obj, new Vector3((0f - num) * 1.5f, 6.92f, 0f), new Vector3(0.5f, 0.06f, 0.22f), CineKit.Glow(new Color(1f, 0.75f, 0.45f), 5f), null, shadows: false);
			CineKit.PointAt(obj, new Vector3((0f - num) * 1.5f, 6.6f, 0f), new Color(1f, 0.75f, 0.45f), 0.7f, 6.5f);
			Rush(obj, 18f);
		}
		CityRuntimeMaterials.Ensure();
		Material paint = ((CityRuntimeMaterials.Paints != null && CityRuntimeMaterials.Paints.Length != 0) ? CityRuntimeMaterials.Paints[0] : CineKit.Lit(new Color(0.3f, 0.05f, 0.06f), 0.5f, 0.8f));
		Transform car = CarDisplay.BuildFilm(s, CityCarFactory.Kind.Sedan, paint, "Family Car").transform;
		CityCarFactory.Model film = CityCarFactory.GetFilm(CityCarFactory.Kind.Sedan);
		Vector3 vector = ((film != null && film.seats != null && film.seats.Length != 0) ? film.seats[0] : new Vector3(-0.38f, 0.55f, 0.1f));
		Vector3 seat1 = ((film != null && film.seats != null && film.seats.Length > 1) ? film.seats[1] : new Vector3(0.38f, 0.55f, 0.1f));
		BountyRig dad = HumanDad(car, vector, 0f);
		if (dad != null)
		{
			dad.Root.localPosition = vector - Vector3.up * dad.HipHeight;
			dad.Sit = 1f;
			dad.HasLookTarget = true;
			dad.LookTarget = car.TransformPoint(0f, 1.2f, 30f);
		}
		seat1 += Vector3.up * 0.2f;
		CineKit.Box(car, seat1 + new Vector3(0f, -0.120000005f, 0.04f), new Vector3(0.4f, 0.2f, 0.42f), CineKit.Lit(new Color(0.12f, 0.13f, 0.16f), 0f, 0.3f));
		BountyRig girl = Girl(car, seat1, 0f, child: true);
		Vector3 girlHead = car.TransformPoint(seat1 + new Vector3(0f, 0.5f, 0f));
		if (girl != null)
		{
			girl.Root.localPosition = seat1 - Vector3.up * girl.HipHeight;
			girl.Sit = 1f;
			girl.HasLookTarget = true;
			girl.LookTarget = car.TransformPoint(vector + new Vector3(0f, 0.65f, 0f));
			girlHead = HeadOf(girl, girlHead);
		}
		CineKit.TeddyBear(car, seat1 + new Vector3(0f, 0.08f, 0.24f), Quaternion.Euler(-10f, 180f, 0f), 0.22f);
		Vector3 localTarget = (vector + seat1) * 0.5f + new Vector3(0f, 0.7f, 0f);
		CineKit.SpotAt(car, new Vector3(0f, 0.98f, 0.55f), localTarget, new Color(0.4f, 0.8f, 1f), 1.5f, 110f);
		CineKit.PointAt(car, new Vector3(0f, 1.05f, 0.55f), new Color(1f, 0.75f, 0.5f), 0.5f, 0.7f);
		CineKit.PointAt(car, new Vector3(0f, 1.18f, -0.35f), new Color(1f, 0.82f, 0.62f), 0.3f, 1.1f);
		CineKit.SpotAt(car, seat1 + new Vector3(-0.35f, 0.85f, 0.75f), seat1 + new Vector3(0f, 0.55f, 0f), new Color(1f, 0.85f, 0.7f), 0.9f, 35f);
		AudioSource road = s.gameObject.AddComponent<AudioSource>();
		road.clip = CineKit.Road;
		road.loop = true;
		road.spatialBlend = 0f;
		road.volume = 0.25f;
		road.Play();
		Vector3 mid = (vector + seat1 - Vector3.up * 0.2f) * 0.5f;
		Shot(12f, car.TransformPoint(mid + new Vector3(0.15f, 0.8f, 2.75f)), car.TransformPoint(mid + new Vector3(-0.05f, 0.55f, 0f)), car.TransformPoint(mid + new Vector3(0.05f, 0.76f, 2.35f)), car.TransformPoint(mid + new Vector3(-0.1f, 0.55f, 0f)), 36f, 32f);
		_shake = 0.1f;
		Also(FadeBlack(0f, 1.4f));
		yield return Wait(1f);
		int i2 = 0;
		yield return Line(rec, i2++);
		if (dad != null)
		{
			dad.LookTarget = girlHead;
		}
		yield return Line(rec, i2++);
		Vector3 vector2 = girlHead;
		Shot(6f, car.TransformPoint(seat1 + new Vector3(-0.5f, 0.75f, 0.9f)), vector2, car.TransformPoint(seat1 + new Vector3(-0.42f, 0.72f, 0.75f)), vector2, 30f, 26f);
		yield return Line(rec, i2++);
		if (dad != null)
		{
			dad.LookTarget = car.TransformPoint(0f, 1.2f, 30f);
		}
		yield return Line(rec, i2++);
		if (girl != null)
		{
			girl.LookTarget = car.TransformPoint(4f, 1.2f, 12f);
		}
		Shot(4.5f, car.TransformPoint(mid + new Vector3(0.02f, 0.8f, -1.05f)), car.TransformPoint(1.4f, 1f, 7f), car.TransformPoint(mid + new Vector3(0.04f, 0.78f, -0.9f)), car.TransformPoint(1.6f, 1f, 6f), 50f, 46f);
		Transform transform = new GameObject("Oncoming").transform;
		transform.SetParent(s, worldPositionStays: false);
		Light beam = CineKit.Spot(transform, Vector3.zero, new Vector3(-1f, -0.05f, -2f), new Color(1f, 0.97f, 0.9f), 2f, 60f, 60f, shadows: false);
		for (int k = -1; k <= 1; k += 2)
		{
			CineKit.Ball(transform, new Vector3((float)k * 0.9f, 0f, 0f), 0.4f, CineKit.Glow(new Color(1f, 0.97f, 0.9f), 10f));
		}
		Also(Approach(transform, beam, new Vector3(18f, 1.3f, 36f), new Vector3(2.2f, 1.3f, 3f), 3.6f));
		Sfx(CineKit.Horn, 0.7f);
		yield return Line(rec, i2++);
		yield return Line(rec, i2++);
		_flash = 1.4f;
		_shake = 1.6f;
		Sfx(CineKit.Crash);
		road.Stop();
		yield return Wait(0.3f);
		yield return FadeBlack(1f, 0.35f);
		_shake = 0f;
		yield return Wait(1.2f);
		s = NewSet("mem-crash-after");
		Stage(new Color(0.012f, 0.01f, 0.01f), new Color(0.06f, 0.03f, 0.02f), 0.035f, new Color(0.16f, 0.13f, 0.13f), new Color(0.1f, 0.075f, 0.065f), new Color(0.03f, 0.022f, 0.016f));
		CineKit.Box(s, new Vector3(0f, -0.05f, 0f), new Vector3(30f, 0.1f, 60f), CineKit.Lit(new Color(0.035f, 0.035f, 0.04f), 0f, 0.8f), null, shadows: false);
		GameObject obj2 = CarDisplay.BuildFilm(s, CityCarFactory.Kind.Sedan, CineKit.Lit(new Color(0.08f, 0.03f, 0.03f), 0.3f, 0.3f), "Wreck");
		LightsOff(obj2);
		obj2.transform.localPosition = new Vector3(2.4f, 0.92f, 5.2f);
		obj2.transform.localRotation = Quaternion.Euler(0f, 28f, 92f);
		CineKit.Fire(s, new Vector3(2.6f, 0f, 4.2f), 1.3f, 5f);
		CineKit.Fire(s, new Vector3(1.3f, 0f, 6.1f), 0.8f);
		BountyRig bountyRig = Girl(s, new Vector3(-0.6f, 0f, 1.2f), 70f, child: true, "Daughter (hurt)");
		if (bountyRig != null)
		{
			bountyRig.Down = 1f;
		}
		BountyRig standing = HumanDad(s, new Vector3(-1.7f, 0f, 0.4f), 60f);
		Vector3 dadHead = P(-1.7f, 1.7f, 0.4f);
		if (standing != null)
		{
			standing.HasLookTarget = true;
			standing.LookTarget = P(-0.6f, 0.1f, 1.2f);
			dadHead = HeadOf(standing, dadHead);
		}
		CineKit.TeddyBear(s, new Vector3(0.6f, 0.05f, 1.6f), Quaternion.Euler(-78f, 25f, 0f), 0.26f);
		CineKit.Fire(s, new Vector3(0.65f, 0.06f, 1.65f), 0.14f, 0.2f);
		Transform obj3 = new GameObject("Call").transform;
		obj3.SetParent(s, worldPositionStays: false);
		obj3.localPosition = new Vector3(-1.2f, 1.35f, 0.75f);
		obj3.localRotation = Quaternion.Euler(0f, -45f, 0f);
		CineKit.Panel(obj3, Vector3.zero, new Vector2(0.62f, 0.3f), Vector3.back, CineKit.Holo(new Color(1f, 0.2f, 0.2f), 1.3f));
		CineKit.Text3D(obj3, new Vector3(0f, 0f, -0.01f), Vector3.forward, "EMERGENCY  //  MEDICAL CARD NOT FOUND\nCALL ENDED", 0.04f, new Color(1f, 0.6f, 0.6f), DeviceFonts.Display, 0.6f, TextAnchor.MiddleCenter, 2);
		CineKit.SpotAt(s, new Vector3(-3f, 9f, -2f), new Vector3(-0.8f, 0f, 1f), new Color(0.35f, 0.45f, 0.65f), 0.7f, 60f, shadows: true);
		CineKit.PointAt(s, new Vector3(-1.2f, 1.4f, 0.5f), new Color(1f, 0.25f, 0.25f), 0.6f, 0.8f);
		CineKit.SpotAt(s, new Vector3(0.6f, 2f, 2.6f), s.InverseTransformPoint(dadHead), new Color(1f, 0.6f, 0.3f), 1.5f, 30f, shadows: true);
		CineKit.SpotAt(s, new Vector3(-2.6f, 6.5f, 2.4f), new Vector3(-0.6f, 0.1f, 1.2f), new Color(0.8f, 0.85f, 1f), 1f, 30f, shadows: true);
		Shot(9f, P(1.3f, 1.85f, -1.7f), P(-1f, 1.15f, 0.6f), P(0.8f, 1.8f, -1.2f), P(-1f, 1.18f, 0.6f), 42f, 40f);
		yield return FadeBlack(0f, 1.6f);
		yield return Line(rec, i2++);
		Close(5f, dadHead, Dir(60f), 1.2f, -0.35f, 32f);
		yield return Line(rec, i2++);
		Transform transform2 = new GameObject("HSC Van").transform;
		transform2.SetParent(s, worldPositionStays: false);
		transform2.localPosition = new Vector3(-7f, 0f, 9f);
		transform2.localRotation = Quaternion.Euler(0f, 110f, 0f);
		Material m3 = CineKit.Lit(new Color(0.11f, 0.12f, 0.14f), 0.7f, 0.82f);
		CineKit.Box(transform2, new Vector3(0f, 1.25f, 0f), new Vector3(2.1f, 2.1f, 5.4f), m3);
		CineKit.Box(transform2, new Vector3(0f, 0.95f, 2.75f), new Vector3(2f, 1.5f, 0.2f), m3);
		CineKit.Box(transform2, new Vector3(0f, 1.75f, 2.66f), new Vector3(1.9f, 0.7f, 0.04f), CineKit.Lit(new Color(0.02f, 0.03f, 0.04f), 0.2f, 0.95f), Quaternion.Euler(-12f, 0f, 0f), shadows: false);
		CineKit.Box(transform2, new Vector3(1.06f, 0.42f, 0f), new Vector3(0.02f, 0.05f, 5.2f), CineKit.Glow(new Color(0.3f, 0.85f, 1f), 3f), null, shadows: false);
		CineKit.Box(transform2, new Vector3(-1.06f, 0.42f, 0f), new Vector3(0.02f, 0.05f, 5.2f), CineKit.Glow(new Color(0.3f, 0.85f, 1f), 3f), null, shadows: false);
		for (int l = -1; l <= 1; l += 2)
		{
			CineKit.Pillar(transform2, new Vector3((float)l * 0.95f, 0f, (float)l * 1.7f), 0.7f, 0.7f, CineKit.Lit(new Color(0.03f, 0.03f, 0.03f), 0f, 0.4f));
		}
		CineKit.Text3D(transform2, new Vector3(1.06f, 1.5f, 0f), Vector3.left, "HSC", 0.6f, new Color(0.3f, 0.85f, 1f), DeviceFonts.Heavy, 3f);
		CineKit.SpotAt(s, new Vector3(-3.2f, 5.5f, 4.2f), new Vector3(-6.6f, 1.2f, 8.6f), new Color(0.7f, 0.8f, 1f), 1f, 40f, shadows: true);
		for (int n = -1; n <= 1; n += 2)
		{
			CineKit.Ball(transform2, new Vector3((float)n * 0.75f, 0.8f, 2.86f), 0.22f, CineKit.Glow(new Color(0.85f, 0.95f, 1f), 8f));
		}
		CineKit.Spot(transform2, new Vector3(0f, 0.8f, 3f), new Vector3(0f, -0.1f, 1f), new Color(0.85f, 0.95f, 1f), 12f, 30f, 60f, shadows: false);
		HumanLook humanLook = HumanFactory.Staff(Outfit.Doctor, 23);
		humanLook.top = (humanLook.bottom = new Color(0.06f, 0.06f, 0.07f));
		humanLook.glow = new Color(0.3f, 0.85f, 1f);
		BountyRig bountyRig2 = CineKit.Person(s, new Vector3(-4.6f, 0f, 6f), 150f, humanLook, "Technician");
		BountyRig bountyRig3 = CineKit.Person(s, new Vector3(-3.4f, 0f, 7.4f), 165f, HumanFactory.Staff(Outfit.Guard, 31), "Technician 2");
		if (bountyRig2 != null)
		{
			bountyRig2.HasLookTarget = true;
			bountyRig2.LookTarget = P(-0.6f, 0.2f, 1.2f);
		}
		if (bountyRig3 != null)
		{
			bountyRig3.HasLookTarget = true;
			bountyRig3.LookTarget = dadHead;
		}
		if (standing != null)
		{
			standing.LookTarget = P(-4.6f, 1.6f, 6f);
		}
		Vector3 t1Head = HeadOf(bountyRig2, P(-4.6f, 1.7f, 6f));
		CineKit.SpotAt(s, s.InverseTransformPoint(t1Head) + new Vector3(0.6f, 0.9f, -1.4f), s.InverseTransformPoint(t1Head), new Color(0.75f, 0.9f, 1f), 1.3f, 26f);
		Shot(8f, P(1.5f, 0.6f, -2.5f), P(-4f, 1.3f, 6.5f), P(1f, 0.8f, -1.8f), P(-4.5f, 1.4f, 7f), 38f, 32f);
		yield return Line(rec, i2++);
		Close(6f, t1Head, Dir(150f), 1.3f, 0.35f, 32f);
		yield return Line(rec, i2);
		yield return Wait(0.6f);
		yield return FadeBlack(1f, 1.2f);
	}

	private IEnumerator MemTestFacility(MemoryRecord rec)
	{
		Transform parent = NewSet("mem-facility");
		Stage(new Color(0.05f, 0.055f, 0.06f), new Color(0.08f, 0.09f, 0.1f), 0.015f, new Color(0.42f, 0.45f, 0.48f), new Color(0.3f, 0.32f, 0.35f), new Color(0.1f, 0.1f, 0.11f));
		Material m = CineKit.Lit(new Color(0.8f, 0.82f, 0.84f), 0f, 0.6f);
		CineKit.Box(parent, new Vector3(0f, -0.1f, 0f), new Vector3(14f, 0.2f, 14f), m, null, shadows: false);
		CineKit.Box(parent, new Vector3(0f, 5.1f, 0f), new Vector3(14f, 0.2f, 14f), m, null, shadows: false);
		CineKit.Box(parent, new Vector3(-7f, 2.5f, 0f), new Vector3(0.2f, 5f, 14f), m);
		CineKit.Box(parent, new Vector3(7f, 2.5f, 0f), new Vector3(0.2f, 5f, 14f), m);
		CineKit.Box(parent, new Vector3(0f, 2.5f, -7f), new Vector3(14f, 5f, 0.2f), m);
		CineKit.Box(parent, new Vector3(0f, 0.9f, 7f), new Vector3(14f, 1.8f, 0.2f), m);
		CineKit.Box(parent, new Vector3(0f, 4.3f, 7f), new Vector3(14f, 1.6f, 0.2f), m);
		CineKit.Box(parent, new Vector3(0f, 2.6f, 7f), new Vector3(10f, 1.6f, 0.04f), CineKit.Holo(new Color(0.35f, 0.55f, 0.65f), 0.12f), null, shadows: false);
		CineKit.Text3D(parent, new Vector3(0f, 4.4f, 6.88f), Vector3.forward, "HSC TESTING FACILITY 9  //  CHAMBER B", 0.22f, new Color(0.2f, 0.4f, 0.5f), DeviceFonts.Display, 8f);
		HumanLook look = HumanFactory.Staff(Outfit.Doctor, 41);
		BountyRig bountyRig = CineKit.Person(parent, new Vector3(-2f, 0.9f, 8.4f), 180f, look, "Technician");
		BountyRig bountyRig2 = CineKit.Person(parent, new Vector3(1.8f, 0.9f, 8.6f), 190f, HumanFactory.Staff(Outfit.Doctor, 43), "Technician 2");
		Color c = new Color(1f, 0.4f, 0.78f);
		BountyRig bountyRig3 = Girl(parent, new Vector3(0f, 0f, 0f), 0f, child: false, "Subject 0002");
		Vector3 her = P(0f, 1.5f, 0f);
		if (bountyRig3 != null)
		{
			her = HeadOf(bountyRig3, her);
		}
		if (bountyRig != null)
		{
			bountyRig.HasLookTarget = true;
			bountyRig.LookTarget = her;
		}
		if (bountyRig2 != null)
		{
			bountyRig2.HasLookTarget = true;
			bountyRig2.LookTarget = her;
		}
		Material m2 = CineKit.Glow(c, 1.6f);
		for (int i = 0; i < 3; i++)
		{
			GlowRing(parent, new Vector3(0f, 0.35f + (float)i * 0.42f, 0f), 0.6f - (float)i * 0.05f, 0.026f, m2, 32);
		}
		Light glowLight = CineKit.Point(parent, new Vector3(0f, 1.4f, 0.8f), c, 1f, 6f);
		CineKit.Spot(parent, new Vector3(0f, 4.9f, 0f), Vector3.down, new Color(0.9f, 0.95f, 1f), 8f, 7f, 50f);
		CineKit.PointAt(parent, new Vector3(0f, 2.8f, 8.2f), new Color(0.6f, 0.8f, 1f), 0.6f, 1.5f);
		CineKit.PointAt(parent, new Vector3(-0.6f, 3.3f, 7.6f), new Color(0.75f, 0.88f, 1f), 1.3f, 1.8f);
		Shot(9f, P(0f, 2.6f, 6.3f), her, P(0f, 2.3f, 5.2f), her, 40f, 34f);
		Also(FadeBlack(0f, 1.2f));
		yield return Wait(0.8f);
		int i2 = 0;
		yield return Line(rec, i2++);
		Also(Ramp(glowLight, 1f, 8f, 6f));
		Shot(6f, her + new Vector3(1.6f, 0.1f, 1.6f), her, her + new Vector3(1f, 0.05f, 1f), her, 34f, 28f);
		yield return Line(rec, i2++);
		_shake = 0.6f;
		Shot(5f, her + new Vector3(-0.7f, 0f, 0.9f), her, her + new Vector3(-0.5f, 0f, 0.65f), her, 30f, 24f);
		yield return Line(rec, i2++);
		Vector3 vector = P(-2f, 2.5f, 8.4f);
		Shot(4f, P(-1.4f, 2.3f, 6.2f), vector, P(-1.6f, 2.4f, 6.6f), vector, 30f, 26f);
		yield return Line(rec, i2++);
		_flash = 1.6f;
		_shake = 2f;
		Sfx(CineKit.Boom);
		Sfx(CineKit.Crash, 0.7f);
		yield return Wait(0.35f);
		yield return FadeBlack(1f, 0.3f);
		_shake = 0f;
		yield return Wait(1f);
		parent = NewSet("mem-clipping");
		Stage(new Color(0.02f, 0.02f, 0.02f), new Color(0.02f, 0.02f, 0.02f), 0f, new Color(0.25f, 0.24f, 0.22f), new Color(0.18f, 0.17f, 0.16f), new Color(0.05f, 0.05f, 0.05f));
		Transform obj = new GameObject("Clipping").transform;
		obj.SetParent(parent, worldPositionStays: false);
		obj.localPosition = new Vector3(0f, 1.5f, 2f);
		obj.localRotation = Quaternion.Euler(0f, 0f, -4f);
		CineKit.Box(obj, new Vector3(0f, 0f, 0.01f), new Vector3(1.5f, 2f, 0.01f), CineKit.Lit(new Color(0.85f, 0.82f, 0.72f), 0f, 0.1f), null, shadows: false);
		Color color = new Color(0.07f, 0.07f, 0.07f);
		CineKit.Text3D(obj, new Vector3(0f, 0.8f, 0f), Vector3.forward, "HELIX DAILY", 0.14f, color, DeviceFonts.Heavy, 1.4f);
		CineKit.Box(obj, new Vector3(0f, 0.68f, 0.004f), new Vector3(1.35f, 0.012f, 0.002f), CineKit.Lit(color), null, shadows: false);
		CineKit.Text3D(obj, new Vector3(0f, 0.45f, 0f), Vector3.forward, "ROGUE CYBORG LEVELS\nHSC TEST FACILITY", 0.085f, color, DeviceFonts.Heavy, 1.42f, TextAnchor.MiddleCenter, 2);
		CineKit.Box(obj, new Vector3(0f, -0.15f, 0.004f), new Vector3(1.2f, 0.62f, 0.002f), CineKit.Lit(new Color(0.25f, 0.24f, 0.22f)), null, shadows: false);
		CineKit.Text3D(obj, new Vector3(0f, -0.15f, -0.002f), Vector3.forward, "[ smoke over Facility 9 ]", 0.05f, new Color(0.6f, 0.58f, 0.55f), DeviceFonts.Body, 1.2f);
		CineKit.Text3D(obj, new Vector3(0f, -0.7f, 0f), Vector3.forward, "No survivors. HSC urges citizens to stay indoors. \"The unit will be recovered,\" a spokesperson said.", 0.05f, color, DeviceFonts.Body, 1.3f, TextAnchor.UpperLeft, 3);
		CineKit.SpotAt(parent, new Vector3(0.4f, 3f, 0.4f), new Vector3(0f, 1.72f, 2f), new Color(1f, 0.95f, 0.85f), 1.2f, 55f, shadows: true);
		Vector3 vector2 = P(0f, 1.78f, 2f);
		Shot(12f, P(0.1f, 1.8f, -0.3f), vector2, P(0.05f, 1.79f, 0.3f), vector2, 46f, 44f);
		yield return FadeBlack(0f, 1f);
		yield return Line(rec, i2++);
		yield return Line(rec, i2++);
		yield return FadeBlack(1f, 0.6f);
		parent = NewSet("mem-orders");
		Stage(new Color(0.01f, 0.012f, 0.015f), new Color(0.01f, 0.01f, 0.01f), 0f, new Color(0.05f, 0.06f, 0.07f), new Color(0.03f, 0.03f, 0.04f), new Color(0.01f, 0.01f, 0.01f));
		CineKit.Box(parent, new Vector3(0f, -0.1f, 0f), new Vector3(8f, 0.2f, 8f), CineKit.Lit(new Color(0.03f, 0.03f, 0.035f), 0.2f, 0.7f), null, shadows: false);
		Transform transform = Monitor(parent, new Vector3(0f, 0f, 1.6f), Vector3.back, "<b>HSC MEDICAL // SUBJECT HSC-MED-0002</b>\nSTATUS   <color=#ff5566>AT LARGE</color>\nORDERS   RECOVER\nEMOTIONAL SUPPRESSION   <color=#ffcc55>x2</color>\nMEMORY WIPE   WEEKLY\nSEE ALSO   HSC-MED-0001", new Color(0.3f, 0.9f, 0.95f), glitch: true);
		_ = transform.position + Vector3.up * 1.45f;
		MonitorShot(8f, transform, Vector3.back);
		yield return FadeBlack(0f, 0.8f);
		yield return Line(rec, i2);
		yield return Wait(0.6f);
		yield return FadeBlack(1f, 1f);
	}

	private IEnumerator Ramp(Light l, float from, float to, float seconds)
	{
		for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
		{
			if (l == null)
			{
				break;
			}
			l.intensity = Mathf.Lerp(from, to, t / seconds) * (0.8f + 0.2f * Mathf.PerlinNoise(Time.unscaledTime * 9f, 0f));
			yield return null;
		}
	}

	private IEnumerator MemBackup(MemoryRecord rec, bool hers)
	{
		HomeRefs homeRefs = HomeSet("mem-home", morning: false);
		Transform s = homeRefs.s;
		Vector3 gSpot = (hers ? new Vector3(-1.2f, 0f, 2.45f) : new Vector3(-0.4f, 0.5f, 2.4f));
		Vector3 dSpot = (hers ? new Vector3(-1.2f, 0f, 1.6f) : new Vector3(-0.4f, 0f, 1.75f));
		BountyRig girl = Girl(s, new Vector3(gSpot.x, 0f, gSpot.z), 180f, child: true);
		BountyRig dad = HumanDad(s, new Vector3(dSpot.x, 0f, dSpot.z), 0f);
		if (hers)
		{
			Seat(girl, new Vector3(gSpot.x, 0.52f, gSpot.z));
			Seat(dad, new Vector3(dSpot.x, 0.47f, dSpot.z));
		}
		else if (girl != null)
		{
			girl.Root.localPosition = gSpot;
			girl.Sit = 0f;
		}
		GameObject bear = (hers ? CineKit.TeddyBear(s, new Vector3(-1.2f, 0.72f, 1.88f), Quaternion.Euler(-10f, 0f, 0f)) : CineKit.TeddyBear(s, new Vector3(-0.95f, 0.62f, 2.45f), Quaternion.Euler(0f, 160f, 0f)));
		yield return Settle();
		Vector3 gh = HeadOf(girl, P(gSpot.x, hers ? 1f : 1.65f, gSpot.z));
		Vector3 dh = HeadOf(dad, P(dSpot.x, hers ? 1.2f : 1.75f, dSpot.z));
		LookAt(girl, dh);
		LookAt(dad, gh);
		CineKit.SpotAt(s, new Vector3(dSpot.x + 0.7f, 2.4f, dSpot.z - 0.9f), s.InverseTransformPoint(gh), new Color(1f, 0.82f, 0.64f), 1.2f, 30f, shadows: true);
		CineKit.SpotAt(s, new Vector3(dSpot.x + 0.6f, 2.5f, 3.2f), s.InverseTransformPoint(dh), new Color(1f, 0.85f, 0.7f), 1.1f, 30f);
		Vector3 vector = (gh + dh) * 0.5f;
		Vector3 vector2 = P(1f, 0f, 0f) - P(0f, 0f, 0f);
		Shot(10f, vector + vector2 * 2.1f + new Vector3(0f, 0.12f, 0.05f), vector, vector + vector2 * 1.75f + new Vector3(0f, 0.1f, 0f), vector, 38f, 35f);
		Also(FadeBlack(0f, 1.4f));
		yield return Wait(0.8f);
		Stamp(hers ? "● HOME VIDEO  //  TEDDY" : "● HOME VIDEO  //  THE TIE", new Color(1f, 0.85f, 0.6f, 0.85f));
		int i = 0;
		if (hers)
		{
			yield return Line(rec, i++);
			if (bear != null)
			{
				bear.transform.localPosition = new Vector3(-1.2f, 0.66f, 2.2f);
				bear.transform.localRotation = Quaternion.Euler(-10f, 180f, 0f);
			}
			yield return Line(rec, i++);
			Close(5f, gh, dh - gh, 0.55f, 0.35f, 34f);
			yield return Line(rec, i++);
			Close(6f, dh, gh - dh, 0.65f, -0.35f, 37f);
			yield return Line(rec, i++);
		}
		else
		{
			yield return Line(rec, i++);
			Close(5f, gh, dh - gh, 0.5f, 0.35f, 34f);
			yield return Line(rec, i++);
			if (bear != null)
			{
				bear.transform.localPosition = new Vector3(-0.38f, 1.02f, 2.25f);
				bear.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
			}
			Close(6f, dh, gh - dh, 0.5f, -0.36f, 40f);
			yield return Line(rec, i++);
		}
		yield return FadeBlack(1f, 0.9f);
		Stamp("");
		s = NewSet("mem-backup");
		Color col = (hers ? new Color(1f, 0.45f, 0.8f) : new Color(0.4f, 0.65f, 1f));
		Stage(col * 0.02f, col * 0.05f, 0.05f, col * 0.25f, col * 0.12f, col * 0.04f);
		CineKit.Pillar(s, new Vector3(0f, 0f, 0f), 2.2f, 0.04f, CineKit.Glow(col, 2f), shadows: false);
		BountyRig bountyRig = (hers ? Girl(s, new Vector3(0f, 0.05f, 0f), 180f, child: false, "Her") : Dad(s, new Vector3(0f, 0.05f, 0f), 180f, "Him"));
		Holo(bountyRig, col, hers ? 1.4f : 0.3f);
		Vector3 vector3 = P(0f, hers ? 1.6f : 1.7f, 0f);
		if (bountyRig != null)
		{
			vector3 = HeadOf(bountyRig, vector3);
			bountyRig.HasLookTarget = true;
			bountyRig.LookTarget = vector3 + Vector3.back * 3f;
		}
		System.Random random = new System.Random(hers ? 3 : 4);
		for (int j = 0; j < 40; j++)
		{
			Mover mover = CineKit.Ball(s, new Vector3(-3f + (float)random.NextDouble() * 6f, (float)random.NextDouble() * 4f, -2f + (float)random.NextDouble() * 4f), 0.03f, CineKit.Glow(col, 3f)).AddComponent<Mover>();
			mover.velocity = new Vector3(0f, 0.15f + (float)random.NextDouble() * 0.2f, 0f);
			mover.wrapAxis = 1;
			mover.wrapMin = 0f;
			mover.wrapSpan = 4f;
		}
		CineKit.PointAt(s, new Vector3(0f, 2.2f, -1.2f), col, 0.6f, 2f);
		Shot(11f, vector3 + new Vector3(0.3f, -0.1f, -2.6f), vector3, vector3 + new Vector3(0.1f, -0.05f, -1.4f), vector3, 34f, 30f);
		yield return FadeBlack(0f, 1.2f);
		yield return Line(rec, i++);
		yield return Line(rec, i++);
		CineKit.Text3D(s, new Vector3(0f, 2.6f, 0f), Vector3.forward, (hers ? "HSC-MED-0002" : "HSC-MED-0001") + "  //  BACKUP\nINTEGRITY " + (hers ? "41%" : "38%") + "  //  RESTORATION POSSIBLE", 0.12f, col, DeviceFonts.Display, 4f, TextAnchor.MiddleCenter, 2);
		yield return Line(rec, i);
		yield return Wait(0.8f);
		yield return FadeBlack(1f, 1.2f);
	}

	private static List<MemoryLine> FinaleLines(string which)
	{
		List<MemoryLine> list = new List<MemoryLine>();
		switch (which)
		{
		case "recognition":
			list.Add(new MemoryLine(Speaker.Daughter, "Stay back! They told me you'd come to shut me down."));
			list.Add(new MemoryLine(Speaker.FatherCyborg, "I'm not here to... Your face. I know your face."));
			list.Add(new MemoryLine(Speaker.Daughter, "You had a tie. A blue tie. You let me fix it."));
			list.Add(new MemoryLine(Speaker.FatherCyborg, "Every week I wake up next to a burnt teddy bear. It's yours. You're..."));
			list.Add(new MemoryLine(Speaker.Daughter, "Dad?"));
			list.Add(new MemoryLine(Speaker.Collector, "What are you waiting for? HSC-MED-0002 is a rogue unit. Terminate it.", "What are you waiting for? H.S.C. Med, zero zero zero two, is a rogue unit. Terminate it."));
			list.Add(new MemoryLine(Speaker.FatherCyborg, "She's not an it. She's my daughter."));
			list.Add(new MemoryLine(Speaker.Collector, "She is HSC property. So are you. End it, or we end you.", "She is H.S.C. property. So are you. End it, or we end you."));
			list.Add(new MemoryLine(Speaker.Daughter, "Dad... it's okay. Do what they say. Live."));
			break;
		case "spare":
			list.Add(new MemoryLine(Speaker.FatherCyborg, "No. Not again. Never again."));
			list.Add(new MemoryLine(Speaker.Collector, "Then we'll shut you down. Permanently."));
			list.Add(new MemoryLine(Speaker.System, "Shutdown command received. Subject HSC-MED-0001. Goodbye.", "Shutdown command received. Subject, H.S.C. Med, zero zero zero one. Goodbye."));
			list.Add(new MemoryLine(Speaker.Daughter, "No, no, no! Dad! Stay with me!"));
			list.Add(new MemoryLine(Speaker.FatherCyborg, "Take my chip. It's all of me that's left. Bring me back, bug."));
			list.Add(new MemoryLine(Speaker.Daughter, "I will. I promise. Every single night."));
			list.Add(new MemoryLine(Speaker.Narrator, "HSC took her father twice. She will not let them do it a third time.", "H.S.C. took her father twice. She will not let them do it a third time."));
			break;
		case "end":
			list.Add(new MemoryLine(Speaker.FatherCyborg, "I'm sorry. I'm so sorry, bug."));
			list.Add(new MemoryLine(Speaker.Daughter, "It's okay, Dad. You found me. That's enough."));
			list.Add(new MemoryLine(Speaker.Collector, "Target terminated. Good work. Your balance has been adjusted."));
			list.Add(new MemoryLine(Speaker.FatherCyborg, "Her chip. She kept a copy of herself. Of us."));
			list.Add(new MemoryLine(Speaker.FatherCyborg, "I'm going to bring you back. Whatever it takes."));
			list.Add(new MemoryLine(Speaker.Narrator, "HSC wanted a weapon. They made an enemy.", "H.S.C. wanted a weapon. They made an enemy."));
			break;
		}
		return list;
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> FinaleScript()
	{
		string[] array = new string[3] { "recognition", "spare", "end" };
		foreach (string w in array)
		{
			foreach (MemoryLine item in FinaleLines(w))
			{
				yield return new ScriptedLine((item.who == Speaker.FatherCyborg) ? VoiceCast.Player : MemoryLibrary.VoiceOf(item.who), item.text, item.spoken, "Finale: " + w);
			}
		}
	}

	private IEnumerator FL(string which, int i, string name = null)
	{
		List<MemoryLine> list = _filmLines ?? FinaleLines(which);
		if (i >= 0 && i < list.Count)
		{
			MemoryLine memoryLine = list[i];
			string who = name ?? ((memoryLine.who == Speaker.FatherCyborg) ? "You" : ((memoryLine.who == Speaker.Daughter) ? "HSC-MED-0002" : memoryLine.Name));
			Color whoColor = ((memoryLine.who == Speaker.FatherCyborg) ? HeroColor : memoryLine.Color);
			VoiceProfile voice = ((memoryLine.who == Speaker.FatherCyborg) ? HeroVoice : memoryLine.Voice);
			yield return Say(voice, who, whoColor, memoryLine.text, memoryLine.spoken);
		}
	}

	private Transform RoofSet(string name, Transform roof)
	{
		ClearSet();
		_set = new GameObject("Set: " + name).transform;
		_set.SetParent(base.transform, worldPositionStays: false);
		if (roof != null)
		{
			_set.SetPositionAndRotation(roof.position, roof.rotation);
		}
		else
		{
			_set.position = _stageBase;
		}
		CityLook();
		return _set;
	}

	private Vector3 R(float x, float y, float z)
	{
		if (!(_set != null))
		{
			return new Vector3(x, y, z);
		}
		return _set.TransformPoint(new Vector3(x, y, z));
	}

	private void RoofActors(Transform s, out BountyRig dad, out BountyRig girl, out Vector3 dadHead, out Vector3 girlHead, out Light sparks)
	{
		CineKit.Box(s, new Vector3(0f, 0.22f, 7.15f), new Vector3(1f, 0.44f, 0.7f), CineKit.Lit(new Color(0.2f, 0.21f, 0.23f), 0.8f, 0.5f));
		girl = Girl(s, new Vector3(0f, 0f, 7f), 180f, child: false);
		girlHead = R(0f, 1f, 7f);
		if (girl != null)
		{
			girl.Sit = 1f;
			girl.Root.localPosition = new Vector3(0f, 0.46f - girl.HipHeight, 7f);
			girlHead = HeadOf(girl, girlHead);
		}
		dad = Dad(s, new Vector3(0f, 0f, 3.6f), 0f, "You");
		dadHead = R(0f, ((FatherDef != null) ? FatherDef.eyeHeight : 1.65f) + 0.05f, 3.6f);
		if (dad != null)
		{
			dadHead = HeadOf(dad, dadHead);
		}
		if (girl != null)
		{
			girl.HasLookTarget = true;
			girl.LookTarget = dadHead;
		}
		if (dad != null)
		{
			dad.HasLookTarget = true;
			dad.LookTarget = girlHead;
		}
		sparks = CineKit.PointAt(s, new Vector3(0.55f, 0.55f, 6.4f), CHer, 0.45f, 0.9f);
		sparks.gameObject.AddComponent<Spark>().light = sparks;
		CineKit.SpotAt(s, new Vector3(-2.5f, 4f, 3f), new Vector3(0f, 0.9f, 7f), new Color(0.85f, 0.9f, 1f), 1.6f, 40f, shadows: true);
		CineKit.SpotAt(s, new Vector3(2.5f, 4f, 8.5f), new Vector3(0f, 1.6f, 3.6f), new Color(0.8f, 0.85f, 1f), 1.2f, 40f);
	}

	private IEnumerator Recognition(Transform roof)
	{
		Transform s = RoofSet("recognition", roof);
		RoofActors(s, out var dad, out var _, out var dh, out var gh, out var _);
		Vector3 axis = gh - dh;
		axis.y = 0f;
		axis.Normalize();
		Vector3 right = Vector3.Cross(Vector3.up, axis);
		Shot(8f, R(4.5f, 2.2f, 0.5f), (dh + gh) * 0.5f, R(3.4f, 1.8f, 1.6f), (dh + gh) * 0.5f, 44f, 38f);
		yield return FadeBlack(0f, 1f, evenWhenSkipping: true);
		yield return Wait(0.6f);
		Shot(5f, dh - axis * 0.8f + right * 0.45f + Vector3.up * 0.05f, gh, dh - axis * 0.6f + right * 0.4f, gh, 34f, 30f);
		yield return FL("recognition", 0);
		Shot(6f, gh + axis * 0.2f + right * 0.6f + Vector3.up * 0.5f, dh, gh + right * 0.5f + Vector3.up * 0.45f, dh, 32f, 28f);
		yield return FL("recognition", 1);
		Shot(5f, gh - axis * 1.4f + right * 0.3f, gh, gh - axis * 1f + right * 0.2f, gh, 30f, 25f);
		yield return FL("recognition", 2);
		Shot(6f, dh + axis * 1.2f - right * 0.3f, dh, dh + axis * 0.9f - right * 0.2f, dh, 30f, 25f);
		yield return FL("recognition", 3);
		if (dad != null && dad.Root != null)
		{
			dad.Root.localPosition = new Vector3(0f, 0f, 4.4f);
		}
		Shot(4f, gh - axis * 0.9f + Vector3.up * 0.05f, gh, gh - axis * 0.7f, gh, 26f, 22f);
		yield return FL("recognition", 4, "Your daughter");
		Shot(8f, R(-5f, 3.2f, -1f), (dh + gh) * 0.5f, R(-4f, 2.6f, 0f), (dh + gh) * 0.5f, 46f, 40f);
		yield return FL("recognition", 5);
		Shot(5f, dh + axis * 1.2f - right * 0.3f, dh, dh + axis * 0.9f - right * 0.2f, dh, 30f, 25f);
		yield return FL("recognition", 6);
		yield return FL("recognition", 7);
		Shot(6f, gh - axis * 1.1f + right * 0.15f, gh, gh - axis * 0.8f + right * 0.1f, gh, 28f, 23f);
		yield return FL("recognition", 8, "Your daughter");
		yield return Wait(0.8f);
		yield return FadeBlack(1f, 0.8f, evenWhenSkipping: true);
	}

	private IEnumerator Spare(Transform roof)
	{
		Transform s = RoofSet("spare", roof);
		RoofActors(s, out var dad, out var girl, out var dh, out var gh, out var _);
		if (dad != null && dad.Root != null)
		{
			dad.Root.localPosition = new Vector3(0f, 0f, 4.4f);
		}
		Vector3 vector = gh - dh;
		vector.y = 0f;
		vector.Normalize();
		Vector3 vector2 = Vector3.Cross(Vector3.up, vector);
		Shot(6f, dh + vector * 1.2f - vector2 * 0.3f, dh, dh + vector * 0.9f - vector2 * 0.2f, dh, 30f, 25f);
		yield return FadeBlack(0f, 0.8f, evenWhenSkipping: true);
		yield return FL("spare", 0);
		Shot(7f, R(-5f, 3.2f, -1f), (dh + gh) * 0.5f, R(-4f, 2.6f, 0f), (dh + gh) * 0.5f, 46f, 40f);
		yield return FL("spare", 1);
		_flash = 0.5f;
		Sfx(CineKit.Beep, 0.8f);
		yield return FL("spare", 2);
		Also(Collapse(dad, 1.4f));
		_shake = 0.5f;
		yield return Wait(0.6f);
		_shake = 0f;
		if (girl != null)
		{
			Also(MoveTo(girl, new Vector3(0.7f, 0.32f - girl.HipHeight, 4.6f), 1.2f));
		}
		Vector3 down = R(0f, 0.3f, 4.4f);
		Shot(6f, R(2.4f, 1.3f, 3.2f), down, R(1.9f, 1f, 3.6f), down, 34f, 30f);
		yield return FL("spare", 3, "Your daughter");
		if (girl != null)
		{
			girl.HasLookTarget = true;
			girl.LookTarget = down;
		}
		GameObject chip = CineKit.Ball(s, new Vector3(-0.3f, 0.2f, 4.2f), 0.06f, CineKit.Glow(CFather, 8f));
		CineKit.Point(chip.transform, Vector3.zero, CFather, 1f, 2f);
		yield return FL("spare", 4);
		if (chip != null)
		{
			chip.transform.localPosition = new Vector3(0.45f, 0.7f, 4.5f);
		}
		yield return FL("spare", 5, "Your daughter");
		Shot(10f, R(0f, 2.5f, 1f), down, R(0f, 9f, -6f), down, 40f, 50f);
		yield return FL("spare", 6);
		Also(TitleCard("HELIX CITY", "HER STORY", 0f, 4f));
		yield return Wait(4.4f);
		yield return FadeBlack(1f, 1.2f, evenWhenSkipping: true);
	}

	private IEnumerator End(Transform roof)
	{
		Transform s = RoofSet("end", roof);
		RoofActors(s, out var dad, out var girl, out var dh, out var gh, out var sparks);
		if (dad != null && dad.Root != null)
		{
			dad.Root.localPosition = new Vector3(0f, 0f, 4.4f);
		}
		Vector3 axis = gh - dh;
		axis.y = 0f;
		axis.Normalize();
		Vector3 right = Vector3.Cross(Vector3.up, axis);
		Shot(6f, dh + axis * 1.2f - right * 0.3f, dh, dh + axis * 0.9f - right * 0.2f, dh, 30f, 25f);
		yield return FadeBlack(0f, 0.8f, evenWhenSkipping: true);
		yield return FL("end", 0);
		Shot(6f, gh - axis * 1.1f + right * 0.15f, gh, gh - axis * 0.8f + right * 0.1f, gh, 28f, 23f);
		yield return FL("end", 1, "Your daughter");
		_flash = 1.2f;
		Sfx(CineKit.Boom, 0.8f);
		if (sparks != null)
		{
			sparks.enabled = false;
		}
		Also(Collapse(girl, 1.6f));
		yield return Wait(1.6f);
		Shot(8f, R(-5f, 3.2f, -1f), (dh + gh) * 0.5f, R(-4f, 2.6f, 0f), (dh + gh) * 0.5f, 46f, 40f);
		yield return FL("end", 2);
		GameObject chip = CineKit.Ball(s, new Vector3(0.3f, 0.1f, 6.8f), 0.06f, CineKit.Glow(CHer, 8f));
		CineKit.Point(chip.transform, Vector3.zero, CHer, 1f, 2f);
		Vector3 vector = R(0.3f, 0.1f, 6.8f);
		Shot(5f, vector + new Vector3(0f, 0.6f, 0f) - axis * 1f, vector, vector + new Vector3(0f, 0.45f, 0f) - axis * 0.7f, vector, 34f, 28f);
		yield return FL("end", 3);
		if (chip != null)
		{
			chip.transform.localPosition = new Vector3(0.25f, 1.2f, 4.6f);
		}
		Shot(6f, dh + axis * 1.2f - right * 0.3f, dh, dh + axis * 0.9f - right * 0.2f, dh, 30f, 25f);
		yield return FL("end", 4);
		Shot(10f, R(0f, 2.5f, 1f), gh, R(0f, 9f, -6f), gh, 40f, 50f);
		yield return FL("end", 5);
		Also(TitleCard("HELIX CITY", "BRING DOWN HSC", 0f, 4f));
		yield return Wait(4.4f);
		yield return FadeBlack(1f, 1.2f, evenWhenSkipping: true);
	}

	private IEnumerator Collapse(BountyRig rig, float seconds)
	{
		if (rig == null)
		{
			yield break;
		}
		rig.HasLookTarget = false;
		float sit = rig.Sit;
		for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
		{
			if (rig == null)
			{
				yield break;
			}
			rig.Sit = Mathf.Lerp(sit, 0f, rig.Down = Mathf.SmoothStep(0f, 1f, t / seconds));
			yield return null;
		}
		if (rig != null)
		{
			rig.Down = 1f;
			rig.Sit = 0f;
		}
	}

	private IEnumerator MoveTo(BountyRig rig, Vector3 localTo, float seconds)
	{
		if (rig == null || rig.Root == null)
		{
			yield break;
		}
		Vector3 from = rig.Root.localPosition;
		for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
		{
			if (rig == null || rig.Root == null)
			{
				yield break;
			}
			rig.Root.localPosition = Vector3.Lerp(from, localTo, Mathf.SmoothStep(0f, 1f, t / seconds));
			rig.MoveSpeed = ((t < seconds * 0.85f) ? 3f : 0f);
			yield return null;
		}
		if (rig != null)
		{
			rig.MoveSpeed = 0f;
		}
	}

	private IEnumerable<(string name, Func<IEnumerator> body)> IntroScenes()
	{
		yield return (name: "rally", body: Rally);
		yield return (name: "hsc", body: Hsc);
		yield return (name: "wars", body: Wars);
		yield return (name: "city", body: City);
		yield return (name: "crash", body: Crash);
		yield return (name: "surgery", body: Surgery);
		yield return (name: "debt", body: Debt);
		yield return (name: "tower", body: Tower);
	}

	private IEnumerator Rally()
	{
		Transform s = NewSet("rally");
		Stage(new Color(0.012f, 0.016f, 0.035f), new Color(0.02f, 0.03f, 0.06f), 0.022f, new Color(0.16f, 0.18f, 0.28f), new Color(0.09f, 0.09f, 0.14f), new Color(0.03f, 0.03f, 0.04f));
		RallySet(s, out var stalbertHead);
		Shot(17f, P(0f, 2f, -15f), P(0f, 2.7f, 10f), P(0f, 2.5f, -3.5f), P(0f, 2.7f, 10f), 38f, 33f);
		Also(FadeBlack(0f, 2.2f));
		Also(TitleCard("NOVEMBER 3026", "THE UNITED STATES ELECTIONS", 0.8f, 4.2f));
		yield return Wait(5.4f);
		yield return Narrate("November, 3026. America is choosing a president.", "November, thirty twenty-six. America is choosing a president.");
		yield return Narrate("One candidate speaks for the people no one else will. Synths. Cyborgs.");
		Shot(14f, P(1.7f, 2.75f, 6.3f), stalbertHead, P(0.85f, 2.8f, 7.6f), stalbertHead, 30f, 24f);
		yield return Wait(0.5f);
		yield return Say(VoiceCast.Stalbert, "Malik \"AI\" Stalbert", CStalbert, "Regardless of whether we were born, built, augmented, or assembled, we deserve the right to determine who we are and how we exist.");
		yield return Wait(0.4f);
		Shot(13f, P(-10f, 6.5f, -0.5f), P(0f, 2f, 7f), P(-6.5f, 4.5f, 2.5f), P(0f, 2.3f, 8f), 40f, 36f);
		yield return Narrate("Malik \"AI\" Stalbert wins. Some say a shadow government made him. Some say he was built to keep Helix City in line. No one has ever proved either.", "Malik, A.I., Stalbert wins. Some say a shadow government made him. Some say he was built to keep Helix City in line. No one has ever proved either.");
		yield return FadeBlack(1f, 0.9f);
	}

	private void RallySet(Transform s, out Vector3 stalbertHead)
	{
		CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(90f, 0.2f, 90f), CineKit.Lit(new Color(0.045f, 0.05f, 0.06f), 0.1f, 0.78f), null, shadows: false);
		CineKit.Box(s, new Vector3(0f, 0.6f, 10.5f), new Vector3(14f, 1.2f, 6f), CineKit.Lit(new Color(0.07f, 0.08f, 0.1f), 0.3f, 0.6f));
		CineKit.Box(s, new Vector3(0f, 1.21f, 7.51f), new Vector3(14.02f, 0.05f, 0.05f), CineKit.Glow(new Color(0.3f, 0.85f, 1f), 2f), null, shadows: false);
		CineKit.Box(s, new Vector3(0f, 5f, 13.6f), new Vector3(22f, 10f, 0.4f), CineKit.Lit(new Color(0.03f, 0.05f, 0.1f), 0f, 0.3f));
		CineKit.Text3D(s, new Vector3(0f, 6.5f, 13.37f), Vector3.forward, "STALBERT", 1.8f, Color.white, DeviceFonts.Heavy, 16f);
		CineKit.Text3D(s, new Vector3(0f, 4.9f, 13.37f), Vector3.forward, "AUTONOMY FOR ALL", 0.62f, new Color(0.35f, 0.9f, 1f), DeviceFonts.Display, 16f);
		CineKit.Text3D(s, new Vector3(0f, 4.05f, 13.37f), Vector3.forward, "BORN  ·  BUILT  ·  AUGMENTED  ·  ASSEMBLED", 0.28f, new Color(0.82f, 0.87f, 0.96f), DeviceFonts.Display, 16f);
		for (int i = -1; i <= 1; i += 2)
		{
			CineKit.Box(s, new Vector3((float)i * 8.6f, 5f, 13.37f), new Vector3(0.14f, 9.4f, 0.04f), CineKit.Glow(new Color(1f, 0.22f, 0.3f), 5f), null, shadows: false);
			CineKit.Box(s, new Vector3((float)i * 8.2f, 5f, 13.37f), new Vector3(0.06f, 9.4f, 0.04f), CineKit.Glow(Color.white, 3f), null, shadows: false);
		}
		CineKit.Box(s, new Vector3(0f, 1.75f, 9.1f), new Vector3(0.95f, 1.1f, 0.55f), CineKit.Lit(new Color(0.12f, 0.13f, 0.16f), 0.4f, 0.6f));
		CineKit.Box(s, new Vector3(0f, 2.12f, 8.815f), new Vector3(0.62f, 0.05f, 0.02f), CineKit.Glow(new Color(0.3f, 0.85f, 1f)), null, shadows: false);
		CineKit.Text3D(s, new Vector3(0f, 1.85f, 8.81f), Vector3.forward, "S", 0.34f, new Color(0.35f, 0.9f, 1f), DeviceFonts.Heavy, 0.8f);
		CineKit.Box(s, new Vector3(0f, 2.45f, 9f), new Vector3(0.025f, 0.3f, 0.025f), CineKit.Lit(new Color(0.2f, 0.2f, 0.22f), 0.8f, 0.6f), Quaternion.Euler(-28f, 0f, 0f));
		stalbertHead = P(0f, 3f, 9.65f);
		BountyRig bountyRig = CineKit.Person(s, new Vector3(0f, 1.2f, 9.65f), 180f, new HumanLook
		{
			build = HumanBuild.Male,
			outfit = Outfit.Suit,
			scale = 1.03f,
			hairStyle = 2,
			skin = new Color(0.45f, 0.3f, 0.22f),
			hair = new Color(0.05f, 0.04f, 0.04f),
			top = new Color(0.1f, 0.11f, 0.14f),
			bottom = new Color(0.08f, 0.09f, 0.11f),
			shoes = new Color(0.03f, 0.03f, 0.03f),
			accent = new Color(0.85f, 0.65f, 0.2f)
		}, "Stalbert");
		if (bountyRig != null)
		{
			bountyRig.HasLookTarget = true;
			bountyRig.LookTarget = P(0f, 1.7f, 0f);
		}
		System.Random rng = new System.Random(3026);
		for (int j = 0; j < 6; j++)
		{
			for (int k = 0; k < 9; k++)
			{
				float x = (float)(k - 4) * 1.55f + (R() - 0.5f) * 0.7f;
				float z = 6.2f - (float)j * 1.45f + (R() - 0.5f) * 0.5f;
				float num = R();
				HumanLook humanLook;
				if (num < 0.28f)
				{
					humanLook = SynthLook(k + j * 9);
				}
				else
				{
					humanLook = HumanFactory.RandomLook(rng, ZoneId.Downtown);
					if (num > 0.88f)
					{
						humanLook.glow = new Color(1f, 0.5f, 0.15f);
					}
				}
				BountyRig bountyRig2 = CineKit.Person(s, new Vector3(x, 0f, z), (R() - 0.5f) * 24f, humanLook, "Crowd");
				if (bountyRig2 != null)
				{
					bountyRig2.HasLookTarget = true;
					bountyRig2.LookTarget = stalbertHead + new Vector3((R() - 0.5f) * 0.6f, 0f, 0f);
				}
			}
		}
		(Vector3, float)[] array = new(Vector3, float)[2]
		{
			(new Vector3(-6.5f, 5.4f, 8.5f), 0.8f),
			(new Vector3(6f, 5.2f, 3.5f), 0.85f)
		};
		for (int l = 0; l < array.Length; l++)
		{
			var (vector, num2) = array[l];
			CineKit.Panel(s, vector + Vector3.forward * 0.01f, new Vector2(2.8f, 0.85f) * num2, Vector3.back, CineKit.Holo(new Color(0.3f, 0.85f, 1f), 0.9f));
			CineKit.Text3D(s, vector, Vector3.forward, "STALBERT 3026", 0.36f * num2, Color.white, DeviceFonts.Heavy, 2.8f * num2);
		}
		Vector3 vector2 = new Vector3(0f, 2.95f, 9.65f);
		CineKit.SpotAt(s, new Vector3(1.5f, 7.5f, 4.5f), vector2, new Color(1f, 0.92f, 0.8f), 3.2f, 24f, shadows: true);
		CineKit.SpotAt(s, new Vector3(-0.6f, 5.5f, 12.6f), vector2 + Vector3.down * 0.4f, new Color(0.55f, 0.8f, 1f), 3f, 40f);
		CineKit.SpotAt(s, new Vector3(-2.2f, 3.2f, 6.2f), vector2, new Color(0.4f, 0.6f, 1f), 0.7f, 30f);
		CineKit.Spot(s, new Vector3(-6f, 1.4f, 11.5f), new Vector3(0.25f, 1f, 0.45f), new Color(0.2f, 0.6f, 1f), 14f, 16f, 70f, shadows: false);
		CineKit.Spot(s, new Vector3(6f, 1.4f, 11.5f), new Vector3(-0.25f, 1f, 0.45f), new Color(1f, 0.25f, 0.45f), 14f, 16f, 70f, shadows: false);
		CineKit.SpotAt(s, new Vector3(0f, 8.5f, 12f), new Vector3(0f, 1.2f, 1.5f), new Color(0.45f, 0.7f, 1f), 1.8f, 62f);
		CineKit.SpotAt(s, new Vector3(-10f, 5f, 5f), new Vector3(-2f, 1.1f, 2f), new Color(1f, 0.3f, 0.6f), 1.1f, 55f);
		CineKit.SpotAt(s, new Vector3(10f, 5f, 5f), new Vector3(2f, 1.1f, 2f), new Color(0.3f, 0.85f, 1f), 1.1f, 55f);
		CineKit.SpotAt(s, new Vector3(0f, 6f, -10f), new Vector3(0f, 1.2f, 2f), new Color(0.4f, 0.45f, 0.75f), 0.6f, 60f);
		float R()
		{
			return (float)rng.NextDouble();
		}
	}

	private static HumanLook SynthLook(int i)
	{
		return new HumanLook
		{
			build = ((i % 2 != 0) ? HumanBuild.Female : HumanBuild.Male),
			outfit = Outfit.Prisoner,
			hairStyle = 2,
			skin = new Color(0.84f, 0.86f, 0.9f),
			hair = new Color(0.86f, 0.88f, 0.92f),
			top = new Color(0.9f, 0.92f, 0.95f),
			bottom = new Color(0.86f, 0.88f, 0.92f),
			shoes = new Color(0.75f, 0.77f, 0.8f),
			accent = new Color(0.3f, 0.85f, 1f),
			glow = new Color(0.3f, 0.85f, 1f)
		};
	}

	private IEnumerator Hsc()
	{
		Transform parent = NewSet("hsc");
		Stage(new Color(0.74f, 0.8f, 0.85f), new Color(0.78f, 0.84f, 0.88f), 0.03f, new Color(0.7f, 0.76f, 0.82f), new Color(0.55f, 0.6f, 0.65f), new Color(0.35f, 0.37f, 0.4f));
		CineKit.Box(parent, new Vector3(0f, -0.1f, 0f), new Vector3(70f, 0.2f, 40f), CineKit.Lit(new Color(0.84f, 0.86f, 0.89f), 0f, 0.92f), null, shadows: false);
		CineKit.Box(parent, new Vector3(0f, 6f, 10f), new Vector3(70f, 12f, 0.4f), CineKit.Lit(new Color(0.88f, 0.9f, 0.93f), 0f, 0.4f));
		for (int i = -6; i <= 6; i += 3)
		{
			CineKit.Box(parent, new Vector3(0f, 9.5f, i), new Vector3(60f, 0.08f, 0.32f), CineKit.Glow(new Color(0.95f, 0.98f, 1f), 2.2f), null, shadows: false);
		}
		for (int j = -1; j <= 1; j += 2)
		{
			CineKit.Box(parent, new Vector3(0f, 0.006f, (float)j * 1.25f), new Vector3(70f, 0.012f, 0.07f), CineKit.Glow(new Color(0.3f, 0.85f, 1f), 3f), null, shadows: false);
		}
		CineKit.Text3D(parent, new Vector3(0f, 7.3f, 9.78f), Vector3.forward, "HSC", 2.8f, new Color(0.08f, 0.5f, 0.72f), DeviceFonts.Heavy, 14f);
		CineKit.Text3D(parent, new Vector3(0f, 5.25f, 9.78f), Vector3.forward, "HUMAN  SYSTEMS  CHECK", 0.45f, new Color(0.15f, 0.2f, 0.27f), DeviceFonts.Display, 14f);
		CineKit.Text3D(parent, new Vector3(0f, 4.5f, 9.78f), Vector3.forward, "HERE FOR ALL YOUR NEEDS", 0.36f, new Color(0.1f, 0.6f, 0.85f), DeviceFonts.Display, 14f);
		Transform transform = new GameObject("Line").transform;
		transform.SetParent(parent, worldPositionStays: false);
		transform.gameObject.AddComponent<Mover>().velocity = new Vector3(0.45f, 0f, 0f);
		Material m = CineKit.Lit(new Color(0.25f, 0.27f, 0.3f), 0.8f, 0.6f);
		Material m2 = CineKit.Holo(new Color(0.35f, 0.85f, 1f), 0.45f);
		Material m3 = CineKit.Glow(new Color(0.35f, 0.88f, 1f), 3f);
		int num = 0;
		for (int k = -10; k <= 8; k++)
		{
			for (int l = -1; l <= 1; l += 2)
			{
				float x = (float)k * 1.6f;
				float z = (float)l * 2.4f;
				CineKit.Pillar(transform, new Vector3(x, 0f, z), 1.05f, 0.14f, m);
				CineKit.Pillar(transform, new Vector3(x, 0.14f, z), 0.92f, 2.15f, m2, shadows: false);
				CineKit.Pillar(transform, new Vector3(x, 2.29f, z), 1.05f, 0.12f, m3, shadows: false);
				CineKit.Person(transform, new Vector3(x, 0.14f, z), (l > 0) ? 180f : 0f, SynthLook(num++), "Synth");
			}
		}
		CineKit.Point(parent, new Vector3(0f, 4f, 0f), new Color(0.95f, 0.98f, 1f), 2.4f, 26f);
		CineKit.Point(parent, new Vector3(-8f, 2.5f, 0f), new Color(0.4f, 0.85f, 1f), 1.6f, 12f);
		CineKit.Point(parent, new Vector3(4f, 2.5f, 0f), new Color(0.4f, 0.85f, 1f), 1.6f, 12f);
		Shot(12f, P(-13f, 1.65f, 0f), P(-4f, 1.45f, 0.5f), P(-5.5f, 1.6f, 0f), P(3f, 1.45f, 0.4f), 42f, 38f);
		Also(FadeBlack(0f, 1.3f));
		yield return Wait(1.1f);
		yield return Say(VoiceCast.HscAnnouncer, "HSC", CHsc, "HSC. Human Systems Check. Here for all your needs.", "H. S. C. Human Systems Check. Here for all your needs.");
		yield return Narrate("Under Stalbert, Human Systems Check builds Synths by the million. They work. They serve. They are everywhere.");
		Shot(9f, P(0f, 3.2f, -6f), P(0f, 5.6f, 9.7f), P(0f, 3.7f, -10f), P(0f, 5.9f, 9.7f), 36f, 46f);
		yield return Wait(1.6f);
		yield return Say(VoiceCast.HscAnnouncer, "HSC", CHsc, "Here for all your needs.");
		yield return Wait(1.4f);
		yield return FadeBlack(1f, 0.9f);
	}

	private IEnumerator Wars()
	{
		Transform parent = NewSet("wars");
		Stage(new Color(0.2f, 0.06f, 0.025f), new Color(0.3f, 0.095f, 0.04f), 0.028f, new Color(0.44f, 0.18f, 0.09f), new Color(0.27f, 0.11f, 0.07f), new Color(0.06f, 0.035f, 0.025f), 300f);
		CineKit.Box(parent, new Vector3(0f, -0.1f, 30f), new Vector3(180f, 0.2f, 180f), CineKit.Lit(new Color(0.07f, 0.06f, 0.055f), 0f, 0.2f), null, shadows: false);
		System.Random rng = new System.Random(3040);
		Material material = CineKit.Lit(new Color(0.08f, 0.075f, 0.07f), 0f, 0.25f);
		Material material2 = CineKit.Lit(new Color(0.16f, 0.15f, 0.14f), 0f, 0.2f);
		Material m = CineKit.Glow(new Color(1f, 0.38f, 0.1f), 3f);
		for (int i = 0; i < 110; i++)
		{
			Vector3 size = new Vector3(0.2f + R() * 1.6f, 0.15f + R() * 0.9f, 0.2f + R() * 1.6f);
			Vector3 localPos = new Vector3((R() - 0.5f) * 30f, size.y * 0.3f, -6f + R() * 40f);
			if (Mathf.Abs(localPos.x) < 1.2f && localPos.z < 6f)
			{
				localPos.x += Mathf.Sign(localPos.x + 0.01f) * 1.5f;
			}
			CineKit.Box(parent, localPos, size, (R() < 0.5f) ? material : material2, Quaternion.Euler((R() - 0.5f) * 40f, R() * 360f, (R() - 0.5f) * 40f));
		}
		for (int j = 0; j < 20; j++)
		{
			float num = -66f + (float)j * 7f + (R() - 0.5f) * 4f;
			float num2 = 34f + R() * 28f;
			float num3 = 6f + R() * 7f;
			float num4 = 6f + R() * 5f;
			float num5 = 10f + R() * 32f;
			CineKit.Box(parent, new Vector3(num, num5 * 0.5f, num2), new Vector3(num3, num5, num4), material, Quaternion.Euler(0f, 0f, (R() - 0.5f) * 5f));
			for (int k = 0; k < 2; k++)
			{
				CineKit.Box(parent, new Vector3(num + (R() - 0.5f) * num3 * 0.5f, num5 + 1f + R() * 3f, num2), new Vector3(num3 * (0.2f + R() * 0.4f), 2f + R() * 6f, num4 * 0.8f), material, Quaternion.Euler((R() - 0.5f) * 20f, 0f, (R() - 0.5f) * 40f));
			}
			for (int l = 0; l < 6; l++)
			{
				if (R() < 0.35f)
				{
					CineKit.Box(parent, new Vector3(num + (R() - 0.5f) * num3 * 0.8f, 2f + R() * num5 * 0.9f, num2 - num4 * 0.5f - 0.03f), new Vector3(0.7f, 1f, 0.05f), m, null, shadows: false);
				}
			}
		}
		(Vector3, float, float)[] array = new(Vector3, float, float)[5]
		{
			(new Vector3(3.5f, 0f, 9f), 0.9f, 4f),
			(new Vector3(-4.5f, 0f, 14f), 1.2f, 5f),
			(new Vector3(7.5f, 0f, 18f), 1.5f, 6f),
			(new Vector3(-9f, 0f, 6f), 0.7f, 3f),
			(new Vector3(0.5f, 0f, 26f), 2.2f, 8f)
		};
		for (int n = 0; n < array.Length; n++)
		{
			var (localPos2, size2, power) = array[n];
			CineKit.Fire(parent, localPos2, size2, power);
		}
		CineKit.Ball(parent, new Vector3(-34f, 1f, 75f), 12f, CineKit.Glow(new Color(1f, 0.35f, 0.1f), 2.5f));
		CineKit.Ball(parent, new Vector3(28f, 0f, 85f), 16f, CineKit.Glow(new Color(1f, 0.3f, 0.08f), 2f));
		GameObject obj = CarDisplay.Build(parent, CityCarFactory.Kind.Sedan, CineKit.Lit(new Color(0.05f, 0.045f, 0.04f), 0.2f, 0.2f), collider: false, "Burnt Car");
		LightsOff(obj);
		obj.transform.localPosition = new Vector3(3.2f, 0f, 9.6f);
		obj.transform.localRotation = Quaternion.Euler(0f, 35f, 7f);
		BountyRig bountyRig = CineKit.Person(parent, new Vector3(-2.3f, 0.04f, 6.2f), 70f, SynthLook(1), "Decommissioned Synth");
		if (bountyRig != null)
		{
			bountyRig.Down = 1f;
		}
		BountyRig cyborg = CineKit.Person(parent, new Vector3(-3.4f, 0f, 11f), 90f, new HumanLook
		{
			build = HumanBuild.Male,
			outfit = Outfit.Jacket,
			hairStyle = 2,
			skin = new Color(0.55f, 0.42f, 0.34f),
			hair = new Color(0.1f, 0.08f, 0.07f),
			top = new Color(0.2f, 0.18f, 0.16f),
			bottom = new Color(0.12f, 0.12f, 0.13f),
			shoes = new Color(0.05f, 0.05f, 0.05f),
			accent = new Color(1f, 0.5f, 0.15f),
			glow = new Color(1f, 0.5f, 0.15f)
		}, "Wandering Cyborg");
		Transform walker = ((cyborg != null) ? cyborg.Root : null);
		CineKit.SpotAt(parent, new Vector3(0f, 30f, 64f), new Vector3(0f, 0f, 12f), new Color(1f, 0.45f, 0.2f), 0.5f, 60f);
		CineKit.SpotAt(parent, new Vector3(-5f, 9f, -10f), new Vector3(-1f, 1f, 10f), new Color(0.35f, 0.4f, 0.6f), 0.35f, 50f);
		if (walker != null)
		{
			CineKit.PointAt(walker, new Vector3(0.9f, 2f, 1.2f), new Color(1f, 0.5f, 0.2f), 1.1f, 1.6f);
		}
		Shot(15f, P(0f, 1.1f, -5f), P(0f, 3f, 22f), P(0.5f, 1.8f, 4f), P(0f, 4.5f, 26f), 42f, 38f);
		Also(FadeBlack(0f, 1.6f));
		Also(TitleCard("3040", "AFTER THE WARS", 0.9f, 4f));
		yield return Wait(5.3f);
		yield return Narrate("Then came the wars. Faction against faction, the government among them. No one agrees on who started it. Most of the Earth burned.", "Then came the wars. Faction against faction, the government among them. No one agrees on who started it. Most of the Earth burned.");
		if (walker != null && cyborg != null)
		{
			walker.gameObject.AddComponent<Mover>().velocity = walker.forward * 0.9f;
			cyborg.MoveSpeed = 0.9f;
			ShotF(14f, delegate(float t)
			{
				Vector3 vector = ((walker != null) ? walker.position : P(0f, 0f, 11f));
				Vector3 vector2 = vector + new Vector3(Mathf.Lerp(3.2f, 1.6f, t), 1.5f, -3.6f);
				return (pos: vector2, rot: Look(vector2, vector + Vector3.up * 1.3f), fov: 38f);
			});
		}
		yield return Narrate("Synths were hunted for acting too human. Cyborgs became relics of a war no one wanted to remember. Some were shut down. The rest still wander, looking for a purpose.");
		yield return FadeBlack(1f, 0.9f);
		float R()
		{
			return (float)rng.NextDouble();
		}
	}

	private IEnumerator City()
	{
		ClearSet();
		CityLook();
		FindSlumsStreet(out var a, out var b);
		Vector3 dir = (b - a).normalized;
		ShotF(18f, delegate(float t)
		{
			Vector3 vector = Vector3.Lerp(a, b, t) + Vector3.up * Mathf.Lerp(34f, 19f, t);
			Vector3 at = vector + dir * 40f + Vector3.down * Mathf.Lerp(17f, 9f, t);
			return (pos: vector, rot: Look(vector, at), fov: 52f);
		});
		Also(FadeBlack(0f, 1.6f));
		Also(TitleCard("HELIX CITY", "THE SLUMS", 1.1f, 4.4f));
		yield return Wait(5.6f);
		yield return Narrate("Helix City. The Slums. Packed, neglected, dangerous. Poverty, crime, and whatever gets you through the night.");
		yield return Narrate("You were born here. You raised your daughter here.");
		yield return Wait(1f);
		yield return FadeBlack(1f, 0.9f);
	}

	private static void FindSlumsStreet(out Vector3 a, out Vector3 b)
	{
		FindZoneStreet(ZoneId.Slums, out a, out b);
	}

	private static void FindZoneStreet(ZoneId zone, out Vector3 a, out Vector3 b)
	{
		GameObject player = CityPlayerSpawner.Player;
		Vector3 vector = ((player != null) ? player.transform.position : Vector3.zero);
		a = vector + new Vector3(0f, 0f, -60f);
		b = vector + new Vector3(0f, 0f, 60f);
		if (CityZones.HasLayout && CityZones.Pitch > 1f)
		{
			Rect rect = default(Rect);
			bool flag = false;
			foreach (var (zoneId, rect2) in CityZones.Regions)
			{
				if (zoneId == zone && rect2.width * rect2.height > rect.width * rect.height)
				{
					rect = rect2;
					flag = true;
				}
			}
			if (flag)
			{
				Vector2 origin = CityZones.Origin;
				float pitch = CityZones.Pitch;
				if (rect.height >= rect.width)
				{
					float x = origin.x + Mathf.Round((rect.center.x - origin.x) / pitch) * pitch;
					float num = Mathf.Min(rect.height * 0.8f, 170f);
					a = new Vector3(x, 0f, rect.center.y - num * 0.5f);
					b = new Vector3(x, 0f, rect.center.y + num * 0.5f);
				}
				else
				{
					float z = origin.y + Mathf.Round((rect.center.y - origin.y) / pitch) * pitch;
					float num2 = Mathf.Min(rect.width * 0.8f, 170f);
					a = new Vector3(rect.center.x - num2 * 0.5f, 0f, z);
					b = new Vector3(rect.center.x + num2 * 0.5f, 0f, z);
				}
			}
		}
		float y = vector.y;
		if (Physics.Raycast(new Vector3(a.x, 900f, a.z), Vector3.down, out var hitInfo, 1500f, -1, QueryTriggerInteraction.Ignore))
		{
			y = hitInfo.point.y;
		}
		a.y = (b.y = y);
	}

	private IEnumerator Crash()
	{
		Transform s = NewSet("crash");
		Stage(new Color(0.006f, 0.008f, 0.014f), new Color(0.015f, 0.02f, 0.03f), 0.04f, new Color(0.06f, 0.07f, 0.1f), new Color(0.04f, 0.04f, 0.06f), new Color(0.02f, 0.02f, 0.02f));
		CineKit.Box(s, new Vector3(0f, -0.05f, 0f), new Vector3(16f, 0.1f, 400f), CineKit.Lit(new Color(0.04f, 0.04f, 0.045f), 0f, 0.6f), null, shadows: false);
		Material paint = CineKit.Glow(new Color(0.9f, 0.88f, 0.8f), 1.2f);
		for (int i = -1; i <= 1; i += 2)
		{
			CineKit.Box(s, new Vector3((float)i * 3.7f, 0.004f, 0f), new Vector3(0.12f, 0.01f, 400f), paint, null, shadows: false);
		}
		for (int j = 0; j < 30; j++)
		{
			Rush(CineKit.Box(s, new Vector3(-1.85f, 0.006f, -100f + (float)j * 8f), new Vector3(0.13f, 0.01f, 3f), paint, null, shadows: false).transform, 24f);
		}
		Material m = CineKit.Lit(new Color(0.12f, 0.12f, 0.13f), 0.6f, 0.5f);
		Material m2 = CineKit.Glow(new Color(1f, 0.75f, 0.45f), 5f);
		for (int k = 0; k < 10; k++)
		{
			Transform obj = new GameObject("Lamp").transform;
			obj.SetParent(s, worldPositionStays: false);
			float num = ((k % 2 == 0) ? 1f : (-1f));
			obj.localPosition = new Vector3(num * 5.4f, 0f, -100f + (float)k * 24f);
			CineKit.Pillar(obj, Vector3.zero, 0.16f, 7f, m);
			CineKit.Box(obj, new Vector3((0f - num) * 0.8f, 7f, 0f), new Vector3(1.7f, 0.1f, 0.12f), m);
			CineKit.Box(obj, new Vector3((0f - num) * 1.5f, 6.92f, 0f), new Vector3(0.5f, 0.06f, 0.22f), m2, null, shadows: false);
			CineKit.PointAt(obj, new Vector3((0f - num) * 1.5f, 6.6f, 0f), new Color(1f, 0.75f, 0.45f), 0.7f, 6.5f);
			Rush(obj, 24f);
		}
		CityRuntimeMaterials.Ensure();
		Material paint2 = ((CityRuntimeMaterials.Paints != null && CityRuntimeMaterials.Paints.Length != 0) ? CityRuntimeMaterials.Paints[0] : CineKit.Lit(new Color(0.3f, 0.05f, 0.06f), 0.5f, 0.8f));
		GameObject gameObject = CarDisplay.BuildFilm(s, CityCarFactory.Kind.Sedan, paint2, "Family Car");
		Transform car = gameObject.transform;
		CityCarFactory.Model film = CityCarFactory.GetFilm(CityCarFactory.Kind.Sedan);
		Vector3 vector = ((film != null && film.seats != null && film.seats.Length != 0) ? film.seats[0] : new Vector3(-0.38f, 0.55f, 0.1f));
		Vector3 vector2 = ((film != null && film.seats != null && film.seats.Length > 1) ? film.seats[1] : new Vector3(0.38f, 0.55f, 0.1f));
		BountyRig hero = HumanDad(car, vector, 0f, "You");
		if (hero != null)
		{
			hero.Root.localPosition = vector - Vector3.up * hero.HipHeight;
			hero.Sit = 1f;
			hero.HasLookTarget = true;
			hero.LookTarget = car.TransformPoint(0f, 1.2f, 30f);
		}
		vector2 += Vector3.up * 0.2f;
		CineKit.Box(car, vector2 + new Vector3(0f, -0.120000005f, 0.04f), new Vector3(0.4f, 0.2f, 0.42f), CineKit.Lit(new Color(0.12f, 0.13f, 0.16f), 0f, 0.3f));
		BountyRig bountyRig = Girl(car, vector2, 0f, child: true);
		Vector3 girlHead = car.TransformPoint(vector2 + new Vector3(0f, 0.5f, 0f));
		if (bountyRig != null)
		{
			bountyRig.Root.localPosition = vector2 - Vector3.up * bountyRig.HipHeight;
			bountyRig.Sit = 1f;
			bountyRig.HasLookTarget = true;
			bountyRig.LookTarget = car.TransformPoint(vector + new Vector3(0f, 0.65f, 0f));
			if (bountyRig.Head != null)
			{
				girlHead = bountyRig.Head.position;
			}
		}
		CineKit.TeddyBear(car, vector2 + new Vector3(0f, 0.08f, 0.24f), Quaternion.Euler(-10f, 180f, 0f), 0.22f);
		Vector3 localTarget = (vector + vector2) * 0.5f + new Vector3(0f, 0.7f, 0f);
		CineKit.SpotAt(car, new Vector3(0f, 0.98f, 0.55f), localTarget, new Color(0.4f, 0.8f, 1f), 1.5f, 110f);
		CineKit.PointAt(car, new Vector3(0f, 1.05f, 0.55f), new Color(0.4f, 0.8f, 1f), 0.6f, 0.7f);
		CineKit.PointAt(car, new Vector3(0f, 1.18f, -0.35f), new Color(1f, 0.82f, 0.62f), 0.3f, 1.1f);
		for (int l = -1; l <= 1; l += 2)
		{
			CineKit.Spot(car, new Vector3((float)l * 0.6f, 0.72f, 2.2f), new Vector3(0f, -0.07f, 1f), new Color(1f, 0.95f, 0.85f), 7f, 45f, 50f, shadows: false);
		}
		AudioSource road = s.gameObject.AddComponent<AudioSource>();
		road.clip = CineKit.Road;
		road.loop = true;
		road.spatialBlend = 0f;
		road.volume = 0.3f;
		road.Play();
		Vector3 mid = (vector + vector2 - Vector3.up * 0.2f) * 0.5f;
		Shot(9.5f, car.TransformPoint(mid + new Vector3(0.15f, 0.8f, 2.75f)), car.TransformPoint(mid + new Vector3(-0.05f, 0.55f, 0f)), car.TransformPoint(mid + new Vector3(0.05f, 0.76f, 2.35f)), car.TransformPoint(mid + new Vector3(-0.1f, 0.55f, 0f)), 36f, 32f);
		_shake = 0.12f;
		Also(FadeBlack(0f, 1.6f));
		yield return Wait(1.4f);
		yield return Narrate("One night, on the way home...");
		yield return Wait(1.2f);
		if (hero != null)
		{
			hero.LookTarget = girlHead;
		}
		yield return Wait(1.6f);
		if (hero != null)
		{
			hero.LookTarget = car.TransformPoint(0f, 1.2f, 30f);
		}
		Shot(4f, car.TransformPoint(mid + new Vector3(0.02f, 0.8f, -1.05f)), car.TransformPoint(1.4f, 1f, 7f), car.TransformPoint(mid + new Vector3(0.04f, 0.78f, -0.9f)), car.TransformPoint(1.6f, 1f, 6f), 50f, 46f);
		Transform transform = new GameObject("Oncoming").transform;
		transform.SetParent(s, worldPositionStays: false);
		Light beam = CineKit.Spot(transform, Vector3.zero, new Vector3(-1f, -0.05f, -2f), new Color(1f, 0.97f, 0.9f), 2f, 60f, 60f, shadows: false);
		for (int n = -1; n <= 1; n += 2)
		{
			CineKit.Ball(transform, new Vector3((float)n * 0.9f, 0f, 0f), 0.4f, CineKit.Glow(new Color(1f, 0.97f, 0.9f), 10f));
		}
		Also(Approach(transform, beam, new Vector3(18f, 1.3f, 36f), new Vector3(2.2f, 1.3f, 3f), 3.1f));
		Sfx(CineKit.Horn, 0.7f);
		yield return Wait(3f);
		_flash = 1.4f;
		_shake = 1.6f;
		Sfx(CineKit.Crash);
		road.Stop();
		yield return Wait(0.3f);
		yield return FadeBlack(1f, 0.35f);
		_shake = 0f;
		yield return Wait(1.8f);
		s = NewSet("crash-after");
		Stage(new Color(0.012f, 0.01f, 0.01f), new Color(0.06f, 0.03f, 0.02f), 0.04f, new Color(0.15f, 0.12f, 0.12f), new Color(0.1f, 0.07f, 0.06f), new Color(0.03f, 0.022f, 0.016f));
		CineKit.Box(s, new Vector3(0f, -0.05f, 0f), new Vector3(16f, 0.1f, 60f), CineKit.Lit(new Color(0.035f, 0.035f, 0.04f), 0f, 0.7f), null, shadows: false);
		for (int num2 = 0; num2 < 6; num2++)
		{
			CineKit.Box(s, new Vector3(-1.85f, 0.006f, -10f + (float)num2 * 8f), new Vector3(0.13f, 0.01f, 3f), paint, null, shadows: false);
		}
		GameObject obj2 = CarDisplay.BuildFilm(s, CityCarFactory.Kind.Sedan, CineKit.Lit(new Color(0.08f, 0.03f, 0.03f), 0.3f, 0.3f), "Wreck");
		LightsOff(obj2);
		obj2.transform.localPosition = new Vector3(2.4f, 0.92f, 5.2f);
		obj2.transform.localRotation = Quaternion.Euler(0f, 28f, 92f);
		CineKit.Box(s, new Vector3(6.2f, 1.6f, 9.5f), new Vector3(2.6f, 3.2f, 8f), CineKit.Lit(new Color(0.06f, 0.06f, 0.065f), 0.4f, 0.4f), Quaternion.Euler(0f, 22f, 0f));
		CineKit.Ball(s, new Vector3(5.4f, 0.9f, 5.7f), 0.3f, CineKit.Glow(new Color(1f, 0.95f, 0.85f), 6f));
		CineKit.Fire(s, new Vector3(2.6f, 0f, 4.2f), 1.3f, 5f);
		CineKit.Fire(s, new Vector3(1.3f, 0f, 6.1f), 0.8f);
		CineKit.Fire(s, new Vector3(2.4f, 1.7f, 5.3f), 0.9f);
		System.Random random = new System.Random(7);
		for (int num3 = 0; num3 < 40; num3++)
		{
			float num4 = (float)random.NextDouble();
			Vector3 localPos = new Vector3(-2f + (float)random.NextDouble() * 7f, 0.02f, -0.5f + (float)random.NextDouble() * 9f);
			CineKit.Box(s, localPos, Vector3.one * (0.04f + num4 * 0.18f), (num4 < 0.4f) ? CineKit.Lit(new Color(0.5f, 0.6f, 0.65f), 0.6f, 0.95f) : CineKit.Lit(new Color(0.1f, 0.1f, 0.1f), 0.5f, 0.4f), Quaternion.Euler((float)random.NextDouble() * 360f, (float)random.NextDouble() * 360f, 0f), shadows: false);
		}
		BountyRig down = HumanDad(s, new Vector3(-1.5f, 0f, 3.4f), 120f, "You (down)");
		if (down != null)
		{
			down.Down = 1f;
		}
		CineKit.SpotAt(s, new Vector3(0.8f, 2.2f, 4.6f), new Vector3(-1.4f, 0.2f, 3.2f), new Color(1f, 0.55f, 0.25f), 2.6f, 40f, shadows: true);
		CineKit.Fire(s, new Vector3(-0.55f, 0f, 4.1f), 0.35f, 0.9f);
		CineKit.PointAt(s, new Vector3(-0.9f, 0.45f, 3.9f), new Color(1f, 0.58f, 0.3f), 0.9f, 2.4f);
		CineKit.SpotAt(s, new Vector3(0.6f, 3.2f, 1.6f), new Vector3(-1.4f, 0.15f, 3.3f), new Color(0.7f, 0.78f, 1f), 1.3f, 30f, shadows: true);
		CineKit.SpotAt(s, new Vector3(-3.2f, 6.5f, 1.2f), new Vector3(-0.6f, 0.1f, 2.2f), new Color(0.75f, 0.8f, 1f), 0.8f, 40f, shadows: true);
		CineKit.Pillar(s, new Vector3(-4.2f, 0f, 1.6f), 0.16f, 6.6f, CineKit.Lit(new Color(0.12f, 0.12f, 0.13f), 0.6f, 0.5f));
		CineKit.TeddyBear(s, new Vector3(0.25f, 0.05f, 0.45f), Quaternion.Euler(-78f, 25f, 0f), 0.26f);
		CineKit.Fire(s, new Vector3(0.3f, 0.06f, 0.52f), 0.14f, 0.2f);
		CineKit.SpotAt(s, new Vector3(-3f, 9f, -2f), new Vector3(0f, 0f, 3f), new Color(0.3f, 0.4f, 0.6f), 0.6f, 60f, shadows: true);
		CineKit.SpotAt(s, new Vector3(1.4f, 1.6f, -0.6f), new Vector3(0.25f, 0.08f, 0.45f), new Color(1f, 0.8f, 0.6f), 1.2f, 20f);
		Shot(11f, P(0.95f, 0.2f, -0.95f), P(0.25f, 0.1f, 0.45f), P(1.7f, 1.35f, -3f), P(-0.3f, 0.4f, 3.1f), 28f, 42f);
		yield return FadeBlack(0f, 2.4f);
		yield return Narrate("No medical card. No insurance. No ambulance was ever coming.");
		Vector3 vector3 = ((down != null && down.Root != null) ? ((HeadOf(down, P(-1.5f, 0.2f, 3.4f)) + down.Root.position) * 0.5f + Vector3.up * 0.1f) : P(-1.2f, 0.25f, 3.3f));
		Shot(8f, vector3 + new Vector3(1.45f, 0.85f, -1.25f), vector3, vector3 + new Vector3(1.15f, 0.7f, -1f), vector3, 40f, 36f);
		yield return Narrate("By the time anyone got you to a hospital, there wasn't much of you left.");
		yield return Wait(0.8f);
		yield return FadeBlack(1f, 1f);
	}

	private static void LightsOff(GameObject car)
	{
		Renderer[] componentsInChildren = car.GetComponentsInChildren<Renderer>();
		foreach (Renderer renderer in componentsInChildren)
		{
			Material[] sharedMaterials = renderer.sharedMaterials;
			bool flag = false;
			for (int j = 0; j < sharedMaterials.Length; j++)
			{
				Material material = sharedMaterials[j];
				Material material2 = ((material == CityRuntimeMaterials.HeadlightOn) ? CityRuntimeMaterials.HeadlightOff : ((material == CityRuntimeMaterials.TailOn) ? CityRuntimeMaterials.TailOff : ((material == CityRuntimeMaterials.Indicator || material == CityRuntimeMaterials.DashScreen) ? CityRuntimeMaterials.TrimBlack : null)));
				if (material2 != null)
				{
					sharedMaterials[j] = material2;
					flag = true;
				}
			}
			if (flag)
			{
				renderer.sharedMaterials = sharedMaterials;
			}
		}
	}

	private static HumanLook DaughterLook()
	{
		return new HumanLook
		{
			build = HumanBuild.Female,
			outfit = Outfit.Dress,
			hairStyle = 1,
			skin = new Color(0.78f, 0.58f, 0.45f),
			hair = new Color(0.22f, 0.13f, 0.07f),
			top = new Color(0.95f, 0.72f, 0.3f),
			bottom = new Color(0.95f, 0.72f, 0.3f),
			shoes = new Color(0.9f, 0.9f, 0.92f),
			accent = new Color(1f, 0.45f, 0.6f)
		};
	}

	private static void Rush(Transform t, float speed)
	{
		Mover mover = t.gameObject.AddComponent<Mover>();
		mover.velocity = new Vector3(0f, 0f, 0f - speed);
		mover.wrapMin = -100f;
		mover.wrapSpan = 240f;
	}

	private IEnumerator Approach(Transform t, Light beam, Vector3 from, Vector3 to, float seconds)
	{
		for (float k = 0f; k < seconds; k += Time.unscaledDeltaTime)
		{
			if (t == null)
			{
				break;
			}
			float num = k / seconds;
			num *= num;
			t.localPosition = Vector3.Lerp(from, to, num);
			t.localRotation = Quaternion.LookRotation((to - from).normalized, Vector3.up);
			if (beam != null)
			{
				beam.intensity = Mathf.Lerp(2f, 40f, num);
			}
			yield return null;
		}
	}

	private IEnumerator Surgery()
	{
		Transform parent = NewSet("surgery");
		Stage(new Color(0.03f, 0.06f, 0.065f), new Color(0.05f, 0.09f, 0.1f), 0.02f, new Color(0.3f, 0.4f, 0.41f), new Color(0.2f, 0.27f, 0.28f), new Color(0.07f, 0.09f, 0.09f));
		Material m = CineKit.Lit(new Color(0.4f, 0.5f, 0.5f), 0f, 0.85f);
		Material m2 = CineKit.Lit(new Color(0.46f, 0.56f, 0.56f), 0f, 0.45f);
		Material m3 = CineKit.Lit(new Color(0.6f, 0.62f, 0.65f), 0.9f, 0.7f);
		Material m4 = CineKit.Lit(new Color(0.08f, 0.09f, 0.1f), 0.3f, 0.6f);
		Color color = new Color(0.3f, 0.9f, 0.95f);
		CineKit.Box(parent, new Vector3(0f, -0.1f, 0f), new Vector3(12f, 0.2f, 12f), m, null, shadows: false);
		CineKit.Box(parent, new Vector3(0f, 3.45f, 0f), new Vector3(12f, 0.1f, 12f), CineKit.Lit(new Color(0.2f, 0.24f, 0.25f)), null, shadows: false);
		CineKit.Box(parent, new Vector3(0f, 1.7f, -5f), new Vector3(12f, 3.4f, 0.2f), m2);
		CineKit.Box(parent, new Vector3(0f, 1.7f, 5f), new Vector3(12f, 3.4f, 0.2f), m2);
		CineKit.Box(parent, new Vector3(-5f, 1.7f, 0f), new Vector3(0.2f, 3.4f, 12f), m2);
		CineKit.Box(parent, new Vector3(5f, 1.7f, 0f), new Vector3(0.2f, 3.4f, 12f), m2);
		(Vector3, Vector3)[] array = new(Vector3, Vector3)[4]
		{
			(new Vector3(0f, 2.6f, -4.88f), new Vector3(9.6f, 0.04f, 0.03f)),
			(new Vector3(0f, 2.6f, 4.88f), new Vector3(9.6f, 0.04f, 0.03f)),
			(new Vector3(-4.88f, 2.6f, 0f), new Vector3(0.03f, 0.04f, 9.6f)),
			(new Vector3(4.88f, 2.6f, 0f), new Vector3(0.03f, 0.04f, 9.6f))
		};
		for (int i = 0; i < array.Length; i++)
		{
			var (localPos, size) = array[i];
			CineKit.Box(parent, localPos, size, CineKit.Glow(color, 3f), null, shadows: false);
		}
		CineKit.Text3D(parent, new Vector3(0f, 2.95f, -4.88f), Vector3.back, "HSC MEDICAL  //  OR-3", 0.2f, new Color(0.3f, 0.6f, 0.62f), DeviceFonts.Display, 6f);
		CineKit.Pillar(parent, Vector3.zero, 0.45f, 0.8f, m3);
		CineKit.Box(parent, new Vector3(0f, 0.86f, 0f), new Vector3(0.78f, 0.1f, 2.1f), m4);
		CineKit.Box(parent, new Vector3(0f, 0.935f, 0f), new Vector3(0.7f, 0.05f, 2f), CineKit.Lit(new Color(0.2f, 0.42f, 0.42f), 0f, 0.5f));
		BountyRig bountyRig = CineKit.Hero(parent, new Vector3(0f, 0.96f, 0.95f), 0f, _hero, "Patient");
		if (bountyRig != null)
		{
			bountyRig.Down = 1f;
		}
		CineKit.Box(parent, new Vector3(0f, 3.05f, -0.1f), new Vector3(0.08f, 0.8f, 0.08f), m3);
		CineKit.Pillar(parent, new Vector3(0f, 2.6f, -0.1f), 1f, 0.14f, m3);
		CineKit.Pillar(parent, new Vector3(0f, 2.585f, -0.1f), 0.8f, 0.02f, CineKit.Glow(new Color(1f, 0.98f, 0.94f)), shadows: false);
		CineKit.Spot(parent, new Vector3(0f, 2.55f, -0.1f), new Vector3(0f, -1f, 0.05f), new Color(1f, 0.98f, 0.94f), 10f, 5f, 58f);
		Material m5 = CineKit.Glow(new Color(1f, 0.15f, 0.12f), 8f);
		Vector3 b = new Vector3(0f, 1.05f, -0.62f);
		for (int j = -1; j <= 1; j += 2)
		{
			Vector3 a = new Vector3((float)j * 0.95f, 3.4f, -0.5f);
			Vector3 vector = new Vector3((float)j * 0.8f, 2.35f, -0.4f);
			Vector3 vector2 = new Vector3((float)j * 0.28f, 1.42f, -0.62f);
			Segment(parent, a, vector, 0.1f, m3);
			Segment(parent, vector, vector2, 0.07f, m3);
			CineKit.Ball(parent, vector, 0.14f, m4);
			CineKit.Ball(parent, vector2, 0.05f, m5);
			Segment(parent, vector2, b, 0.006f, m5, shadows: false);
		}
		Transform mon1 = Monitor(parent, new Vector3(-1.55f, 0f, -0.7f), new Vector3(0.75f, 0f, 0.66f), "<b>HSC MEDICAL // RECORD HSC-MED-0001</b>\nATTENDING   DR. KALISKY\nPATIENT   UNKNOWN\nAGE / SEX   UNKNOWN\nPROCEDURE   EMERGENCY CYBERNETIC RECONSTRUCTION\nCOMPATIBILITY   <color=#ffcc55>PARTIAL</color>\nSTATUS   <color=#ff5566>CRITICAL</color>", color, glitch: false);
		Vector3 mon2Normal = new Vector3(-0.5f, 0f, 0.87f);
		Transform mon2 = Monitor(parent, new Vector3(2f, 0f, -1.2f), mon2Normal, "<b>HSC MEDICAL // RECORD HSC-MED-0002</b>\nPATIENT   [REDACTED]\nSEX   F      AGE   [REDACTED]\nPROCEDURE   EMERGENCY CYBERNETIC RECONSTRUCTION\nCOMPATIBILITY   <color=#66ff99>PERFECT</color>\nSTATUS   STABLE\n<color=#ff4455>TOHRA AUTHORIZED</color>", new Color(1f, 0.6f, 0.35f), glitch: true);
		HumanLook humanLook = HumanFactory.Staff(Outfit.Doctor, 7);
		humanLook.build = HumanBuild.Male;
		humanLook.hairStyle = 0;
		humanLook.hair = new Color(0.55f, 0.55f, 0.56f);
		BountyRig doctor = CineKit.Person(parent, new Vector3(0.82f, 0f, 0.05f), -90f, humanLook, "Dr. Kalisky");
		Vector3 lookTarget = P(0f, 1.05f, -0.3f);
		if (doctor != null)
		{
			doctor.HasLookTarget = true;
			doctor.LookTarget = lookTarget;
		}
		HumanLook humanLook2 = HumanFactory.Staff(Outfit.Nurse, 11);
		humanLook2.build = HumanBuild.Female;
		BountyRig bountyRig2 = CineKit.Person(parent, new Vector3(-0.8f, 0f, 0.95f), 140f, humanLook2, "Nurse");
		if (bountyRig2 != null)
		{
			bountyRig2.HasLookTarget = true;
			bountyRig2.LookTarget = lookTarget;
		}
		CineKit.PointAt(parent, new Vector3(0f, 3.1f, 1.5f), new Color(0.6f, 0.9f, 0.9f), 0.45f, 2.5f);
		CineKit.SpotAt(parent, new Vector3(-0.6f, 2.7f, 0.9f), new Vector3(0.82f, 1.65f, 0.05f), new Color(0.85f, 0.97f, 1f), 1.4f, 30f);
		CineKit.SpotAt(parent, new Vector3(0.6f, 2.7f, -0.4f), new Vector3(-0.8f, 1.55f, 0.95f), new Color(0.85f, 0.97f, 1f), 1.2f, 30f);
		CineKit.PointAt(parent, new Vector3(-1.3f, 1.4f, -0.4f), color, 0.6f, 0.8f);
		CineKit.PointAt(parent, new Vector3(1.6f, 1.4f, -0.9f), new Color(1f, 0.4f, 0.3f), 0.5f, 0.8f);
		Also(Beeps(0.82f));
		Vector3 c = P(0f, 1.15f, -0.25f);
		ShotF(13f, delegate(float t)
		{
			float f = Mathf.Lerp(-12f, 38f, t) * (MathF.PI / 180f);
			Vector3 vector3 = c + new Vector3(Mathf.Sin(f) * 2.5f, 1.05f, Mathf.Cos(f) * 2.5f + 0.2f);
			return (pos: vector3, rot: Look(vector3, c), fov: 46f);
		});
		Also(FadeBlack(0f, 1.3f));
		yield return Wait(1.2f);
		yield return Say(VoiceCast.DrKalisky, "Dr. Kalisky", CDoctor, "Front half burned. Skull fractured. Retinas seared. They'll have to come out.");
		yield return Say(VoiceCast.Nurse, "Nurse", CNurse, "No identification, doctor. Everything burned in the crash.");
		_ = mon1.position + Vector3.up * 1.45f;
		Vector3 normalized = new Vector3(0.75f, 0f, 0.66f).normalized;
		MonitorShot(7.5f, mon1, normalized);
		yield return Say(VoiceCast.DrKalisky, "Dr. Kalisky", CDoctor, "The brain is intact. That's all we need. Prepare for emergency cybernetic reconstruction.");
		yield return Say(VoiceCast.Nurse, "Nurse", CNurse, "Compatibility is only partial.");
		Vector3 head = HeadOf(doctor, P(0.82f, 1.7f, 0.05f));
		Close(7f, head, Vector3.left, 1.05f, 0.4f, 32f);
		yield return Say(VoiceCast.DrKalisky, "Dr. Kalisky", CDoctor, "Partial will have to do. Begin.");
		_ = mon2.position + Vector3.up * 1.45f;
		Vector3 normalized2 = mon2Normal.normalized;
		MonitorShot(3.4f, mon2, normalized2);
		yield return Wait(3.2f);
		Shot(4f, P(1.5f, 2.3f, 2.6f), P(0f, 1.1f, -0.35f), P(1.2f, 2.15f, 2.1f), P(0f, 1.1f, -0.35f), 40f, 36f);
		_flash = 0.5f;
		yield return Wait(2.2f);
		yield return FadeBlack(1f, 1f);
	}

	private static void Segment(Transform parent, Vector3 a, Vector3 b, float thickness, Material m, bool shadows = true)
	{
		Vector3 vector = b - a;
		CineKit.Box(parent, (a + b) * 0.5f, new Vector3(thickness, thickness, vector.magnitude), m, Quaternion.LookRotation(vector.normalized, Vector3.up), shadows);
	}

	private static Transform Monitor(Transform parent, Vector3 basePos, Vector3 normal, string text, Color color, bool glitch)
	{
		Transform transform = new GameObject("Monitor").transform;
		transform.SetParent(parent, worldPositionStays: false);
		transform.localPosition = basePos;
		Material m = CineKit.Lit(new Color(0.5f, 0.52f, 0.55f), 0.9f, 0.6f);
		CineKit.Pillar(transform, Vector3.zero, 0.06f, 1.15f, m);
		CineKit.Pillar(transform, Vector3.zero, 0.45f, 0.04f, m);
		Transform obj = new GameObject("Screen").transform;
		obj.SetParent(transform, worldPositionStays: false);
		obj.localPosition = new Vector3(0f, 1.45f, 0f);
		obj.localRotation = Quaternion.LookRotation(-normal.normalized, Vector3.up);
		CineKit.Box(obj, new Vector3(0f, 0f, 0.03f), new Vector3(0.98f, 0.64f, 0.05f), CineKit.Lit(new Color(0.06f, 0.06f, 0.07f), 0.4f, 0.6f));
		CineKit.Panel(obj, new Vector3(0f, 0f, 0.002f), new Vector2(0.92f, 0.58f), Vector3.back, CineKit.Glow(color * 0.12f, 1f));
		Text text2 = CineKit.Text3D(obj, new Vector3(0f, 0.03f, -0.002f), Vector3.forward, text, 0.036f, color, DeviceFonts.Display, 0.86f, TextAnchor.UpperLeft, 11);
		Mover mover = CineKit.Box(obj, new Vector3(-0.4f, -0.23f, -0.003f), new Vector3(0.03f, 0.03f, 0.002f), CineKit.Glow(new Color(0.3f, 1f, 0.5f), 5f), null, shadows: false).AddComponent<Mover>();
		mover.velocity = new Vector3(0.3f, 0f, 0f);
		mover.wrapAxis = 0;
		mover.wrapMin = -0.42f;
		mover.wrapSpan = 0.84f;
		if (glitch)
		{
			text2.gameObject.AddComponent<Glitch>().text = text2;
		}
		return transform;
	}

	private IEnumerator Beeps(float every)
	{
		while (true)
		{
			Sfx(CineKit.Beep, 0.5f);
			for (float t = 0f; t < every; t += Time.unscaledDeltaTime)
			{
				yield return null;
			}
		}
	}

	private IEnumerator Debt()
	{
		Transform transform = NewSet("debt");
		Stage(new Color(0.012f, 0.004f, 0.008f), new Color(0.05f, 0.01f, 0.015f), 0.03f, new Color(0.12f, 0.08f, 0.1f), new Color(0.07f, 0.045f, 0.055f), new Color(0.015f, 0.012f, 0.012f));
		CineKit.Box(transform, new Vector3(0f, -0.1f, 0f), new Vector3(40f, 0.2f, 40f), CineKit.Lit(new Color(0.02f, 0.02f, 0.025f), 0.25f, 0.6f), null, shadows: false);
		Color color = new Color(1f, 0.22f, 0.28f);
		Transform obj = new GameObject("Invoice").transform;
		obj.SetParent(transform, worldPositionStays: false);
		obj.localPosition = new Vector3(0f, 2.3f, 4.2f);
		CineKit.Panel(obj, new Vector3(0f, 0f, 0.01f), new Vector2(5.6f, 3f), Vector3.back, CineKit.Holo(color, 1f));
		Material m = CineKit.Glow(color, 5f);
		CineKit.Box(obj, new Vector3(0f, 1.5f, 0f), new Vector3(5.6f, 0.025f, 0.01f), m, null, shadows: false);
		CineKit.Box(obj, new Vector3(0f, -1.5f, 0f), new Vector3(5.6f, 0.025f, 0.01f), m, null, shadows: false);
		CineKit.Box(obj, new Vector3(-2.8f, 0f, 0f), new Vector3(0.025f, 3f, 0.01f), m, null, shadows: false);
		CineKit.Box(obj, new Vector3(2.8f, 0f, 0f), new Vector3(0.025f, 3f, 0.01f), m, null, shadows: false);
		Color color2 = new Color(1f, 0.88f, 0.9f);
		CineKit.Text3D(obj, new Vector3(0f, 1.15f, -0.01f), Vector3.forward, "HSC MEDICAL BILLING", 0.2f, color2, DeviceFonts.Display, 5.3f);
		CineKit.Text3D(obj, new Vector3(0f, 0.82f, -0.01f), Vector3.forward, "PATIENT  HSC-MED-0001   //   EMERGENCY CYBERNETIC RECONSTRUCTION", 0.1f, color2, DeviceFonts.Display, 5.3f);
		CineKit.Text3D(obj, new Vector3(0f, 0.5f, -0.01f), Vector3.forward, "BALANCE DUE", 0.16f, color, DeviceFonts.Display, 5.3f);
		CineKit.Text3D(obj, new Vector3(0f, -0.05f, -0.01f), Vector3.forward, "$100,000,000", 0.48f, new Color(1f, 0.4f, 0.45f), DeviceFonts.Heavy, 5.3f);
		CineKit.Text3D(obj, new Vector3(0f, -0.75f, -0.01f), Vector3.forward, "PAYMENT PLAN:  INDENTURED SERVICE", 0.12f, color2, DeviceFonts.Display, 5.3f);
		CineKit.Text3D(obj, new Vector3(0f, -1.08f, -0.01f), Vector3.forward, "HSC. HERE FOR ALL YOUR NEEDS.", 0.1f, color, DeviceFonts.Display, 5.3f);
		CineKit.PointAt(transform, new Vector3(0f, 2.2f, 3.5f), new Color(1f, 0.15f, 0.2f), 0.9f, 3.5f);
		Vector3 vector = new Vector3(0.85f, 0f, 1.7f);
		Vector3 vector2 = new Vector3(-0.6f, 0f, -0.3f);
		Vector3 vector3 = vector2 - vector;
		float yaw = Mathf.Atan2(vector3.x, vector3.z) * 57.29578f;
		float yaw2 = Mathf.Atan2(0f - vector3.x, 0f - vector3.z) * 57.29578f;
		BountyRig bountyRig = CineKit.Person(transform, vector, yaw, new HumanLook
		{
			build = HumanBuild.Male,
			outfit = Outfit.Coat,
			scale = 1.06f,
			hairStyle = 0,
			skin = new Color(0.62f, 0.46f, 0.36f),
			hair = new Color(0.04f, 0.035f, 0.035f),
			top = new Color(0.05f, 0.05f, 0.06f),
			bottom = new Color(0.04f, 0.04f, 0.05f),
			shoes = new Color(0.02f, 0.02f, 0.02f),
			accent = new Color(0.8f, 0.1f, 0.15f),
			glow = new Color(0.7f, 0.06f, 0.12f)
		}, "The Collector");
		BountyRig bountyRig2 = CineKit.Hero(transform, vector2, yaw2, _hero);
		Vector3 colHead = P(vector.x, 1.84f, vector.z);
		Vector3 heroHead = P(vector2.x, ((_hero != null) ? _hero.eyeHeight : 1.65f) + 0.05f, vector2.z);
		if (bountyRig != null)
		{
			bountyRig.HasLookTarget = true;
			bountyRig.LookTarget = heroHead;
		}
		if (bountyRig2 != null)
		{
			bountyRig2.HasLookTarget = true;
			bountyRig2.LookTarget = colHead;
		}
		Vector3 d = colHead - heroHead;
		d.y = 0f;
		d.Normalize();
		Vector3 right = Vector3.Cross(Vector3.up, d);
		Vector3 vector4 = new Vector3(vector.x, 1.84f, vector.z);
		Vector3 vector5 = heroHead - transform.position;
		CineKit.SpotAt(transform, new Vector3(-2.2f, 3.6f, -0.6f), vector4, new Color(0.75f, 0.8f, 1f), 1.6f, 32f, shadows: true);
		CineKit.SpotAt(transform, new Vector3(1.9f, 3.4f, -2.6f), vector5, new Color(0.9f, 0.86f, 0.95f), 1.4f, 32f, shadows: true);
		CineKit.SpotAt(transform, new Vector3(-1.8f, 2.8f, -2.4f), vector5 + Vector3.down * 0.5f, new Color(0.5f, 0.55f, 0.75f), 0.5f, 45f);
		Vector3 vector6 = d;
		CineKit.SpotAt(transform, vector5 + vector6 * 1.6f - Vector3.Cross(Vector3.up, vector6) * 0.9f + Vector3.up * 0.9f, vector5, new Color(0.95f, 0.9f, 1f), 1.6f, 26f);
		CineKit.SpotAt(transform, vector4 - vector6 * 1.6f + Vector3.Cross(Vector3.up, vector6) * 0.9f + Vector3.up * 0.7f, vector4, new Color(1f, 0.85f, 0.85f), 1.2f, 26f);
		Shot(9f, P(0f, 1.6f, -4.4f), P(0f, 2.2f, 4.2f), P(0f, 1.75f, -2.4f), P(0f, 2.25f, 4.2f), 42f, 38f);
		Also(FadeBlack(0f, 1.3f));
		yield return Wait(1.2f);
		yield return Narrate("You woke up as something else. Something HSC owns. And then the bill came.", "You woke up as something else. Something H.S.C. owns. And then the bill came.");
		Vector3 vector7 = heroHead - d * 1.15f + right * 0.75f + Vector3.up * 0.12f;
		Vector3 overCol = colHead + d * 1.15f - right * 0.75f + Vector3.up * 0.04f;
		Shot(7f, vector7, colHead, vector7 + d * 0.2f, colHead, 34f, 30f);
		yield return Say(VoiceCast.Collector, "The Collector", CCollector, "Since you can't pay off your tab, you will work for me until your debt is paid.");
		Shot(5f, overCol, heroHead, overCol - d * 0.15f, heroHead, 34f, 31f);
		yield return Say(HeroVoice, "You", HeroColor, "But what if I don't want to work with you?");
		Shot(5f, colHead - d * 1.3f + right * 0.15f, colHead, colHead - d * 1f + right * 0.1f, colHead, 26f, 22f);
		yield return Say(VoiceCast.Collector, "The Collector", CCollector, "Then we'll shut you down permanently.");
		Shot(5f, overCol, heroHead, overCol - d * 0.2f, heroHead, 31f, 28f);
		yield return Say(HeroVoice, "You", HeroColor, "Okay, you win. I'll work for you.");
		Shot(11f, P(-3.6f, 2.2f, -3.2f), P(0f, 2.2f, 4.2f), P(-2.3f, 1.9f, -2.5f), P(0f, 2.2f, 4.2f), 40f, 35f);
		yield return Say(VoiceCast.DrKalisky, "Dr. Kalisky", CDoctor, "The corporation saved your life. In return, you are required to serve it.");
		yield return Narrate("Every week, HSC brings you in for maintenance. Every week, you forget a little more.", "Every week, H.S.C. brings you in for maintenance. Every week, you forget a little more.");
		yield return FadeBlack(1f, 1f);
	}

	private IEnumerator Tower()
	{
		ClearSet();
		CityLook();
		Vector3 door;
		Vector3 basePos;
		float num;
		Vector3 outward;
		if (HscHeadquarters.Exists)
		{
			door = HscHeadquarters.Entrance;
			basePos = HscHeadquarters.Position;
			num = HscHeadquarters.Top;
			outward = HscHeadquarters.Outward;
		}
		else
		{
			GameObject player = CityPlayerSpawner.Player;
			basePos = ((player != null) ? player.transform.position : Vector3.zero);
			door = basePos;
			num = basePos.y + 120f;
			outward = Vector3.back;
		}
		outward.y = 0f;
		outward = ((outward.sqrMagnitude > 0.01f) ? outward.normalized : Vector3.back);
		Vector3 side = Vector3.Cross(Vector3.up, outward);
		float h = Mathf.Max(40f, num - door.y);
		float dist = Mathf.Clamp(CityZones.RoadWidth * 0.6f, 8f, 14f);
		ShotF(17f, delegate(float t)
		{
			float num2 = Mathf.Pow(t, 1.35f);
			Vector3 vector = door + outward * (dist + num2 * 30f) + side * Mathf.Lerp(-7f, 7f, t) + Vector3.up * Mathf.Lerp(2.5f, h * 1.08f, num2);
			Vector3 at = new Vector3(basePos.x, door.y, basePos.z) + Vector3.up * Mathf.Lerp(h * 0.55f, h * 0.92f, t);
			return (pos: vector, rot: Look(vector, at), fov: Mathf.Lerp(64f, 50f, t));
		});
		Also(FadeBlack(0f, 1.6f));
		yield return Wait(1.2f);
		yield return Say(VoiceCast.HscAnnouncer, "HSC", CHsc, "HSC. Here for all your needs.", "H. S. C. Here for all your needs.");
		yield return Narrate("Now you hunt for them. One bounty at a time, you pay them back.");
		yield return Narrate("But every week you wake up next to a burnt little teddy bear... and you don't know why.");
		Also(TitleCard("HELIX CITY", "", 0f, 4.6f));
		yield return Wait(5f);
		yield return FadeBlack(1f, 1.5f);
		yield return Wait(0.8f);
	}

	private IEnumerator WakeUp()
	{
		ClearSet();
		CityLook();
		SetBlack(1f);
		RestBed bed = RestBed.Apartment;
		CityPlayerController pc = _pc;
		if (bed == null || pc == null)
		{
			yield return FadeBlack(0f, 1f, evenWhenSkipping: true);
			yield break;
		}
		Transform transform = bed.transform;
		Vector3 fwd = transform.forward;
		_ = transform.right;
		Vector3 position = transform.position;
		StoryDirector.PrepareApartment();
		Vector3 teddy = StoryDirector.TeddyPosition(bed);
		Vector3 lying = position - fwd * 0.95f + Vector3.up * 0.34f;
		Vector3 sitting = position - fwd * 0.88f + Vector3.up * 0.86f;
		Quaternion lyingRot = Quaternion.LookRotation((Vector3.up + fwd * 0.35f).normalized, -fwd);
		ShotF(1f, (float t) => (pos: lying, rot: lyingRot, fov: 62f));
		_bootPanel.gameObject.SetActive(value: true);
		_boot.text = "";
		SetLids(1f);
		SetBlack(0f);
		yield return Wait(0.8f);
		Sfx(CineKit.Chime, 0.8f);
		Also(BootText());
		yield return Lids(1f, 0.55f, 0.7f);
		yield return Lids(0.55f, 1f, 0.25f);
		yield return Wait(0.35f);
		yield return Lids(1f, 0.2f, 1.1f);
		if (StoryState.PlaysDaughter)
		{
			yield return Say(VoiceCast.System, "HSC Neural OS", CSystem, "Unregistered subject. Memory partition intact. Good morning.");
		}
		else
		{
			yield return Say(VoiceCast.System, "HSC Neural OS", CSystem, "Memory partition restored. Weekly maintenance complete. Good morning.");
		}
		yield return Lids(0.2f, 0f, 0.6f);
		Vector3 seatedLook = sitting + fwd * 2f + Vector3.down * 0.7f;
		ShotF(2.6f, delegate(float t)
		{
			Vector3 item = Vector3.Lerp(lying, sitting, t);
			Quaternion item2 = Quaternion.Slerp(lyingRot, Look(sitting, seatedLook), t);
			return (pos: item, rot: item2, fov: Mathf.Lerp(62f, 58f, t));
		});
		yield return Wait(2.6f);
		_bootPanel.gameObject.SetActive(value: false);
		Vector3 bearLook = teddy + Vector3.up * 0.1f;
		ShotF(2.2f, (float t) => (pos: sitting, rot: Quaternion.Slerp(Look(sitting, seatedLook), Look(sitting, bearLook), t), fov: Mathf.Lerp(58f, 50f, t)));
		yield return Wait(2.4f);
		if (StoryState.PlaysDaughter)
		{
			yield return Say(HeroVoice, "You", HeroColor, "...Dad's tie. I'll bring you back. I promise.");
		}
		else
		{
			yield return Say(HeroVoice, "You", HeroColor, "...Where did you come from?");
		}
		yield return Wait(0.6f);
		yield return FadeBlack(1f, 0.5f);
		Vector3 vector = StoryDirector.StandPosition(bed);
		Vector3 vector2 = teddy - vector;
		vector2.y = 0f;
		pc.Teleport(vector, Quaternion.LookRotation((vector2.sqrMagnitude > 0.01f) ? vector2.normalized : fwd, Vector3.up));
		ShowPlayer(show: true);
		_shot = null;
		if (_cam != null)
		{
			_cam.enabled = false;
		}
		if (_playerCam != null)
		{
			_playerCam.enabled = true;
		}
		yield return Wait(0.2f);
		yield return FadeBlack(0f, 0.9f, evenWhenSkipping: true);
	}

	private IEnumerator BootText()
	{
		string[] array = ((!StoryState.PlaysDaughter) ? new string[8] { "HSC NEURAL OS 7.3 ................. BOOT", "OPTICAL IMPLANTS .................. <color=#7dffb0>ONLINE</color>", "MOTOR CONTROL ..................... <color=#7dffb0>ONLINE</color>", "MEMORY PARTITION .................. <color=#7dffb0>RESTORED</color>", "WEEKLY MAINTENANCE ................ <color=#7dffb0>COMPLETE</color>", "", "SUBJECT   HSC-MED-0001      COMPATIBILITY   <color=#ffcc55>PARTIAL</color>", "OUTSTANDING BALANCE   <color=#ff6677>$100,000,000</color>" } : new string[8] { "HSC NEURAL OS 7.3 ................. BOOT", "OPTICAL IMPLANTS .................. <color=#7dffb0>ONLINE</color>", "MOTOR CONTROL ..................... <color=#7dffb0>ONLINE</color>", "MEMORY PARTITION .................. <color=#7dffb0>INTACT</color>", "EMOTIONAL SUPPRESSION ............. <color=#ff6677>OFFLINE</color>", "", "SUBJECT   HSC-MED-0002      COMPATIBILITY   <color=#7dffb0>PERFECT</color>", "HSC REGISTRY   <color=#ff6677>NOT FOUND</color>" });
		StringBuilder sb = new StringBuilder();
		string[] array2 = array;
		foreach (string value in array2)
		{
			sb.AppendLine(value);
			if (_boot != null)
			{
				_boot.text = sb.ToString();
			}
			for (float t = 0f; t < 0.32f; t += Time.unscaledDeltaTime)
			{
				yield return null;
			}
		}
	}

	[VoiceScript]
	private static IEnumerable<ScriptedLine> Script()
	{
		VoiceProfile n = VoiceCast.Narrator;
		yield return new ScriptedLine(n, "November, 3026. America is choosing a president.", "November, thirty twenty-six. America is choosing a president.", "Intro cinematic");
		yield return new ScriptedLine(n, "One candidate speaks for the people no one else will. Synths. Cyborgs.", null, "Intro cinematic");
		yield return new ScriptedLine(VoiceCast.Stalbert, "Regardless of whether we were born, built, augmented, or assembled, we deserve the right to determine who we are and how we exist.", null, "Intro cinematic");
		yield return new ScriptedLine(n, "Malik \"AI\" Stalbert wins. Some say a shadow government made him. Some say he was built to keep Helix City in line. No one has ever proved either.", "Malik, A.I., Stalbert wins. Some say a shadow government made him. Some say he was built to keep Helix City in line. No one has ever proved either.", "Intro cinematic");
		yield return new ScriptedLine(VoiceCast.HscAnnouncer, "HSC. Human Systems Check. Here for all your needs.", "H. S. C. Human Systems Check. Here for all your needs.", "Intro cinematic");
		yield return new ScriptedLine(n, "Under Stalbert, Human Systems Check builds Synths by the million. They work. They serve. They are everywhere.", null, "Intro cinematic");
		yield return new ScriptedLine(VoiceCast.HscAnnouncer, "Here for all your needs.", null, "Intro cinematic");
		yield return new ScriptedLine(n, "Then came the wars. Faction against faction, the government among them. No one agrees on who started it. Most of the Earth burned.", null, "Intro cinematic");
		yield return new ScriptedLine(n, "Synths were hunted for acting too human. Cyborgs became relics of a war no one wanted to remember. Some were shut down. The rest still wander, looking for a purpose.", null, "Intro cinematic");
		yield return new ScriptedLine(n, "Helix City. The Slums. Packed, neglected, dangerous. Poverty, crime, and whatever gets you through the night.", null, "Intro cinematic");
		yield return new ScriptedLine(n, "You were born here. You raised your daughter here.", null, "Intro cinematic");
		yield return new ScriptedLine(n, "One night, on the way home...", null, "Intro cinematic");
		yield return new ScriptedLine(n, "No medical card. No insurance. No ambulance was ever coming.", null, "Intro cinematic");
		yield return new ScriptedLine(n, "By the time anyone got you to a hospital, there wasn't much of you left.", null, "Intro cinematic");
		yield return new ScriptedLine(VoiceCast.DrKalisky, "Front half burned. Skull fractured. Retinas seared. They'll have to come out.", null, "Intro cinematic");
		yield return new ScriptedLine(VoiceCast.Nurse, "No identification, doctor. Everything burned in the crash.", null, "Intro cinematic");
		yield return new ScriptedLine(VoiceCast.DrKalisky, "The brain is intact. That's all we need. Prepare for emergency cybernetic reconstruction.", null, "Intro cinematic");
		yield return new ScriptedLine(VoiceCast.Nurse, "Compatibility is only partial.", null, "Intro cinematic");
		yield return new ScriptedLine(VoiceCast.DrKalisky, "Partial will have to do. Begin.", null, "Intro cinematic");
		yield return new ScriptedLine(n, "You woke up as something else. Something HSC owns. And then the bill came.", "You woke up as something else. Something H.S.C. owns. And then the bill came.", "Intro cinematic");
		yield return new ScriptedLine(VoiceCast.Collector, "Since you can't pay off your tab, you will work for me until your debt is paid.", null, "Intro cinematic");
		yield return new ScriptedLine(VoiceCast.Player, "But what if I don't want to work with you?", null, "Intro cinematic");
		yield return new ScriptedLine(VoiceCast.Collector, "Then we'll shut you down permanently.", null, "Intro cinematic");
		yield return new ScriptedLine(VoiceCast.Player, "Okay, you win. I'll work for you.", null, "Intro cinematic");
		yield return new ScriptedLine(VoiceCast.DrKalisky, "The corporation saved your life. In return, you are required to serve it.", null, "Intro cinematic");
		yield return new ScriptedLine(n, "Every week, HSC brings you in for maintenance. Every week, you forget a little more.", "Every week, H.S.C. brings you in for maintenance. Every week, you forget a little more.", "Intro cinematic");
		yield return new ScriptedLine(VoiceCast.HscAnnouncer, "HSC. Here for all your needs.", "H. S. C. Here for all your needs.", "Intro cinematic");
		yield return new ScriptedLine(n, "Now you hunt for them. One bounty at a time, you pay them back.", null, "Intro cinematic");
		yield return new ScriptedLine(n, "But every week you wake up next to a burnt little teddy bear... and you don't know why.", null, "Intro cinematic");
		yield return new ScriptedLine(VoiceCast.System, "Memory partition restored. Weekly maintenance complete. Good morning.", null, "Wake-up");
		yield return new ScriptedLine(VoiceCast.Player, "...Where did you come from?", null, "Wake-up");
		yield return new ScriptedLine(VoiceCast.System, "Unregistered subject. Memory partition intact. Good morning.", null, "Wake-up");
		yield return new ScriptedLine(VoiceCast.Daughter, "...Dad's tie. I'll bring you back. I promise.", null, "Wake-up");
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Current = null;
		SceneName = "";
		OnlyScene = null;
	}

	public static IntroCinematic Play(CharacterDefinition hero, Phase phases, Action done)
	{
		if (Current != null)
		{
			return Current;
		}
		IntroCinematic introCinematic = new GameObject("Intro Cinematic").AddComponent<IntroCinematic>();
		introCinematic._hero = hero;
		introCinematic._phases = phases;
		introCinematic._done = done;
		Current = introCinematic;
		introCinematic.BuildUI();
		return introCinematic;
	}

	private void Start()
	{
		StartCoroutine(Run());
	}

	private IEnumerator Run()
	{
		SetBlack(1f);
		float wait = 0f;
		while (GameFlow.IsLoading && wait < 120f)
		{
			wait += Time.unscaledDeltaTime;
			yield return null;
		}
		yield return null;
		yield return null;
		try
		{
			TakeOver();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
			Finish();
			yield break;
		}
		if (_film != null)
		{
			yield return RunFilm();
			yield break;
		}
		if ((_phases & Phase.Intro) != Phase.None)
		{
			PrefetchLines();
			StartMusic();
			_letterboxWant = 1f;
			foreach (var item in IntroScenes())
			{
				if (_skip)
				{
					break;
				}
				if (string.IsNullOrEmpty(OnlyScene) || !(item.name != OnlyScene))
				{
					(SceneName, _) = item;
					yield return Step(item.body());
					EndScene();
				}
			}
			if (_skip)
			{
				Voice.StopAll();
				yield return FadeBlack(1f, 0.5f, evenWhenSkipping: true);
			}
			EndScene();
			StopMusic();
			StoryState.IntroSeen = true;
		}
		if (((_phases & Phase.WakeUp) != Phase.None && string.IsNullOrEmpty(OnlyScene)) || OnlyScene == "wake")
		{
			_skip = false;
			_skipHeld = 0f;
			_needRelease = true;
			SceneName = "wake";
			_letterboxWant = 0f;
			yield return Step(WakeUp());
			EndScene();
			StoryState.WokeUp = true;
		}
		SceneName = "";
		Finish();
	}

	private IEnumerator Step(IEnumerator body)
	{
		Stack<IEnumerator> stack = new Stack<IEnumerator>();
		stack.Push(body);
		while (stack.Count > 0)
		{
			_beat = Time.unscaledTime;
			if (_skip)
			{
				break;
			}
			IEnumerator enumerator = stack.Peek();
			bool flag;
			try
			{
				flag = enumerator.MoveNext();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
				break;
			}
			if (!flag)
			{
				stack.Pop();
			}
			else if (enumerator.Current is IEnumerator item)
			{
				stack.Push(item);
			}
			else
			{
				yield return enumerator.Current;
			}
		}
	}

	private IEnumerator Wait(float seconds)
	{
		for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
		{
			if (_skip)
			{
				break;
			}
			yield return null;
		}
	}

	private IEnumerator Say(VoiceProfile voice, string who, Color whoColor, string text, string spoken = null, float min = 0f)
	{
		if (_skip)
		{
			yield break;
		}
		ShowSubtitle(who, whoColor, text);
		IEnumerator e = VoiceSequence.SayAndWait(voice, text, null, spoken, () => _skip, null, min, 9f, 0.35f);
		while (true)
		{
			bool flag;
			try
			{
				flag = e.MoveNext();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
				break;
			}
			if (!flag)
			{
				break;
			}
			yield return e.Current;
		}
		HideSubtitle();
	}

	private void Update()
	{
		if (!_finished)
		{
			CityPlayerController.UIWantsKeyboard = true;
			CityPlayerController.UIWantsCursor = true;
			if (Cursor.lockState != CursorLockMode.Locked)
			{
				Cursor.lockState = CursorLockMode.Locked;
			}
			Cursor.visible = false;
			PhoneCall.Hold = true;
			ReadSkip();
			AnimateUI();
			if (Time.frameCount % 30 == 0)
			{
				HideOtherCanvases();
			}
			if (_tookOver && Time.unscaledTime - _beat > 30f)
			{
				Debug.LogWarning("[Story] The intro stopped moving; handing control back.");
				Finish();
			}
		}
	}

	private void ReadSkip()
	{
		Keyboard current = Keyboard.current;
		bool flag = current != null && (current.spaceKey.isPressed || current.escapeKey.isPressed || current.enterKey.isPressed);
		if (current != null && current.anyKey.wasPressedThisFrame)
		{
			_skipShow = 3f;
		}
		if (_needRelease)
		{
			if (!flag)
			{
				_needRelease = false;
			}
			flag = false;
		}
		_skipHeld = (flag ? (_skipHeld + Time.unscaledDeltaTime) : Mathf.MoveTowards(_skipHeld, 0f, Time.unscaledDeltaTime * 3f));
		_skipShow = Mathf.Max(0f, _skipShow - Time.unscaledDeltaTime);
		if (!_skip && _skipHeld >= 1f)
		{
			_skip = true;
			_needRelease = true;
			Voice.StopAll();
		}
	}

	private void TakeOver()
	{
		GameObject player = CityPlayerSpawner.Player;
		_pc = ((player != null) ? player.GetComponent<CityPlayerController>() : null);
		if (_pc != null)
		{
			_pc.enabled = false;
			_playerCam = _pc.playerCamera;
		}
		if (_playerCam == null)
		{
			_playerCam = Camera.main;
		}
		if (_playerCam != null)
		{
			_playerCam.enabled = false;
		}
		if (player != null)
		{
			AudioListener[] componentsInChildren = player.GetComponentsInChildren<AudioListener>();
			foreach (AudioListener audioListener in componentsInChildren)
			{
				if (audioListener.enabled)
				{
					audioListener.enabled = false;
					_listeners.Add(audioListener);
				}
			}
		}
		if (_playerCam != null)
		{
			AudioListener[] componentsInChildren = _playerCam.GetComponentsInChildren<AudioListener>();
			foreach (AudioListener audioListener2 in componentsInChildren)
			{
				if (audioListener2.enabled)
				{
					audioListener2.enabled = false;
					_listeners.Add(audioListener2);
				}
			}
		}
		GameObject gameObject = new GameObject("Intro Camera");
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		gameObject.tag = "MainCamera";
		_cam = gameObject.AddComponent<Camera>();
		_cam.nearClipPlane = 0.03f;
		_cam.farClipPlane = 900f;
		_cam.fieldOfView = 40f;
		_cam.allowHDR = true;
		UniversalAdditionalCameraData universalAdditionalCameraData = gameObject.AddComponent<UniversalAdditionalCameraData>();
		universalAdditionalCameraData.renderPostProcessing = true;
		universalAdditionalCameraData.renderShadows = true;
		if (_playerCam != null)
		{
			_cam.cullingMask = _playerCam.cullingMask;
			UniversalAdditionalCameraData universalAdditionalCameraData2 = _playerCam.GetUniversalAdditionalCameraData();
			if (universalAdditionalCameraData2 != null)
			{
				universalAdditionalCameraData.antialiasing = universalAdditionalCameraData2.antialiasing;
				universalAdditionalCameraData.antialiasingQuality = universalAdditionalCameraData2.antialiasingQuality;
				universalAdditionalCameraData.volumeLayerMask = universalAdditionalCameraData2.volumeLayerMask;
			}
		}
		gameObject.AddComponent<AudioListener>();
		_fog = RenderSettings.fog;
		_fogMode = RenderSettings.fogMode;
		_fogDensity = RenderSettings.fogDensity;
		_fogColor = RenderSettings.fogColor;
		_ambMode = RenderSettings.ambientMode;
		_ambSky = RenderSettings.ambientSkyColor;
		_ambEq = RenderSettings.ambientEquatorColor;
		_ambGround = RenderSettings.ambientGroundColor;
		_ambIntensity = RenderSettings.ambientIntensity;
		_sun = RenderSettings.sun;
		_sunIntensity = ((_sun != null) ? _sun.intensity : 0f);
		Vector3 vector = ((player != null) ? player.transform.position : Vector3.zero);
		_stageBase = new Vector3(vector.x, 2600f, vector.z);
		HideOtherCanvases();
		ShowPlayer(show: false);
		foreach (CityRain item in CityRain.All)
		{
			if (item != null)
			{
				_rain.Add(item.gameObject);
			}
		}
		ItemPickup.IconsHidden = true;
		_tookOver = true;
		_beat = Time.unscaledTime;
	}

	private void HideOtherCanvases()
	{
		Canvas[] array = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
		foreach (Canvas canvas in array)
		{
			if (!(canvas == null) && canvas.enabled && canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace && !(canvas == _canvas) && !(canvas.GetComponentInParent<ScreenFade>() != null))
			{
				string text = canvas.gameObject.name;
				if (!(text == "Loading Screen") && !(text == "FPS Counter"))
				{
					canvas.enabled = false;
					_hidden.Add(canvas);
				}
			}
		}
	}

	private void ShowPlayer(bool show)
	{
		if (show)
		{
			foreach (Renderer playerRenderer in _playerRenderers)
			{
				if (playerRenderer != null)
				{
					playerRenderer.enabled = true;
				}
			}
			_playerRenderers.Clear();
			return;
		}
		GameObject player = CityPlayerSpawner.Player;
		if (player == null)
		{
			return;
		}
		Renderer[] componentsInChildren = player.GetComponentsInChildren<Renderer>();
		foreach (Renderer renderer in componentsInChildren)
		{
			if (renderer.enabled)
			{
				renderer.enabled = false;
				_playerRenderers.Add(renderer);
			}
		}
	}

	private void SetRain(bool on)
	{
		foreach (GameObject item in _rain)
		{
			if (item != null && item.activeSelf != on)
			{
				item.SetActive(on);
			}
		}
	}

	private static bool PlayerUp(CityPlayerController pc)
	{
		PlayerHealth playerHealth = ((pc != null) ? pc.GetComponent<PlayerHealth>() : null);
		if (!(playerHealth == null))
		{
			return playerHealth.IsAlive;
		}
		return true;
	}

	private void Finish()
	{
		if (_finished)
		{
			return;
		}
		_finished = true;
		StopAllCoroutines();
		try
		{
			Voice.StopAll();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		try
		{
			ClearSet();
		}
		catch (Exception exception2)
		{
			Debug.LogException(exception2);
		}
		try
		{
			CityLook();
		}
		catch (Exception exception3)
		{
			Debug.LogException(exception3);
		}
		try
		{
			ShowPlayer(show: true);
			ItemPickup.IconsHidden = false;
			if (_playerCam != null)
			{
				_playerCam.enabled = true;
			}
			foreach (AudioListener listener in _listeners)
			{
				if (listener != null)
				{
					listener.enabled = true;
				}
			}
			foreach (Canvas item in _hidden)
			{
				if (item != null)
				{
					item.enabled = true;
				}
			}
			if (_cam != null)
			{
				UnityEngine.Object.Destroy(_cam.gameObject);
			}
		}
		catch (Exception exception4)
		{
			Debug.LogException(exception4);
		}
		finally
		{
			if (_pc != null)
			{
				_pc.enabled = PlayerUp(_pc);
			}
			CityPlayerController.UIWantsKeyboard = false;
			CityPlayerController.UIWantsCursor = false;
			PhoneCall.Hold = false;
		}
		if (_tookOver)
		{
			if ((_phases & Phase.Intro) != Phase.None)
			{
				StoryState.IntroSeen = true;
			}
			if ((_phases & Phase.WakeUp) != Phase.None)
			{
				StoryState.WokeUp = true;
			}
		}
		Current = null;
		SceneName = "";
		Action done = _done;
		_done = null;
		try
		{
			done?.Invoke();
		}
		catch (Exception exception5)
		{
			Debug.LogException(exception5);
		}
		UnityEngine.Object.Destroy(base.gameObject);
	}

	private void OnDestroy()
	{
		if (Current == this)
		{
			Current = null;
		}
		if (_finished)
		{
			return;
		}
		CityPlayerController.UIWantsKeyboard = false;
		CityPlayerController.UIWantsCursor = false;
		PhoneCall.Hold = false;
		ItemPickup.IconsHidden = false;
		try
		{
			ShowPlayer(show: true);
			SetRain(on: true);
			if (_pc != null)
			{
				_pc.enabled = PlayerUp(_pc);
			}
			if (_playerCam != null)
			{
				_playerCam.enabled = true;
			}
			foreach (AudioListener listener in _listeners)
			{
				if (listener != null)
				{
					listener.enabled = true;
				}
			}
			foreach (Canvas item in _hidden)
			{
				if (item != null)
				{
					item.enabled = true;
				}
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private Transform NewSet(string name)
	{
		ClearSet();
		_set = new GameObject("Set: " + name).transform;
		_set.SetParent(base.transform, worldPositionStays: false);
		_set.position = _stageBase;
		return _set;
	}

	private Vector3 P(float x, float y, float z)
	{
		if (!(_set != null))
		{
			return new Vector3(x, y, z);
		}
		return _set.position + new Vector3(x, y, z);
	}

	private void ClearSet()
	{
		if (_set != null)
		{
			UnityEngine.Object.Destroy(_set.gameObject);
		}
		_set = null;
	}

	private void EndScene()
	{
		foreach (Coroutine sceneRoutine in _sceneRoutines)
		{
			if (sceneRoutine != null)
			{
				StopCoroutine(sceneRoutine);
			}
		}
		_sceneRoutines.Clear();
		ClearSet();
		HideSubtitle();
		_titleWant = 0f;
		_shake = 0f;
		_flash = 0f;
		_shot = null;
		Stamp("");
	}

	private void Also(IEnumerator routine)
	{
		_sceneRoutines.Add(StartCoroutine(routine));
	}

	private void Stage(Color background, Color fog, float fogDensity, Color ambSky, Color ambEq, Color ambGround, float farClip = 400f)
	{
		if (!(_cam == null))
		{
			_cam.clearFlags = CameraClearFlags.Color;
			_cam.backgroundColor = background;
			_cam.farClipPlane = farClip;
			RenderSettings.fog = fogDensity > 0f;
			RenderSettings.fogMode = FogMode.Exponential;
			RenderSettings.fogDensity = fogDensity;
			RenderSettings.fogColor = fog;
			RenderSettings.ambientMode = AmbientMode.Trilight;
			RenderSettings.ambientSkyColor = ambSky;
			RenderSettings.ambientEquatorColor = ambEq;
			RenderSettings.ambientGroundColor = ambGround;
			RenderSettings.ambientIntensity = 1f;
			if (_sun != null)
			{
				_sun.intensity = 0f;
			}
			SetRain(on: false);
		}
	}

	private void CityLook()
	{
		if (_tookOver)
		{
			RenderSettings.fog = _fog;
			RenderSettings.fogMode = _fogMode;
			RenderSettings.fogDensity = _fogDensity;
			RenderSettings.fogColor = _fogColor;
			RenderSettings.ambientMode = _ambMode;
			RenderSettings.ambientSkyColor = _ambSky;
			RenderSettings.ambientEquatorColor = _ambEq;
			RenderSettings.ambientGroundColor = _ambGround;
			RenderSettings.ambientIntensity = _ambIntensity;
			if (_sun != null)
			{
				_sun.intensity = _sunIntensity;
			}
			SetRain(on: true);
			if (_cam != null)
			{
				_cam.clearFlags = CameraClearFlags.Skybox;
				_cam.farClipPlane = ((_playerCam != null) ? _playerCam.farClipPlane : 900f);
			}
		}
	}

	private void Shot(float seconds, Vector3 fromPos, Vector3 fromLook, Vector3 toPos, Vector3 toLook, float fov = 40f, float fovTo = -1f)
	{
		if (fovTo < 0f)
		{
			fovTo = fov;
		}
		ShotF(seconds, delegate(float t)
		{
			Vector3 vector = Vector3.Lerp(fromPos, toPos, t);
			Vector3 at = Vector3.Lerp(fromLook, toLook, t);
			return (pos: vector, rot: Look(vector, at), fov: Mathf.Lerp(fov, fovTo, t));
		});
	}

	private void ShotF(float seconds, Func<float, (Vector3 pos, Quaternion rot, float fov)> path)
	{
		_shot = path;
		_shotStart = Time.unscaledTime;
		_shotLength = Mathf.Max(0.01f, seconds);
		ApplyShot();
	}

	private static Quaternion Look(Vector3 from, Vector3 at, Vector3? up = null)
	{
		Vector3 forward = at - from;
		if (forward.sqrMagnitude < 1E-06f)
		{
			forward = Vector3.forward;
		}
		Vector3 upwards = up ?? Vector3.up;
		if (Mathf.Abs(Vector3.Dot(forward.normalized, upwards.normalized)) > 0.999f)
		{
			upwards = Vector3.forward;
		}
		return Quaternion.LookRotation(forward, upwards);
	}

	private void LateUpdate()
	{
		if (!_finished)
		{
			ApplyShot();
		}
	}

	private void ApplyShot()
	{
		if (!(_cam == null) && _shot != null)
		{
			float num = Mathf.Clamp01((Time.unscaledTime - _shotStart) / _shotLength);
			num = num * num * (3f - 2f * num);
			(Vector3, Quaternion, float) tuple;
			try
			{
				tuple = _shot(num);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
				_shot = null;
				return;
			}
			if (_shake > 0f)
			{
				float num2 = Time.unscaledTime * 23f;
				tuple.Item1 += new Vector3(Mathf.PerlinNoise(num2, 1.3f) - 0.5f, Mathf.PerlinNoise(2.7f, num2) - 0.5f, 0f) * (_shake * 0.12f);
				tuple.Item2 *= Quaternion.Euler((Mathf.PerlinNoise(num2, 5f) - 0.5f) * _shake * 3f, (Mathf.PerlinNoise(9f, num2) - 0.5f) * _shake * 3f, 0f);
			}
			_cam.transform.SetPositionAndRotation(tuple.Item1, tuple.Item2);
			_cam.fieldOfView = tuple.Item3;
		}
	}

	private void StartMusic()
	{
		_music = base.gameObject.AddComponent<AudioSource>();
		_music.clip = CineKit.Drone;
		_music.loop = true;
		_music.spatialBlend = 0f;
		_music.volume = 0f;
		_music.Play();
		_musicWant = 0.55f;
	}

	private void StopMusic()
	{
		_musicWant = 0f;
	}

	private void Sfx(AudioClip clip, float volume = 1f)
	{
		if (!(clip == null))
		{
			if (_sfx == null)
			{
				_sfx = base.gameObject.AddComponent<AudioSource>();
				_sfx.spatialBlend = 0f;
			}
			_sfx.PlayOneShot(clip, volume);
		}
	}

	private void BuildUI()
	{
		GameObject gameObject = new GameObject("Screen", typeof(RectTransform));
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		_canvas = gameObject.AddComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = 92;
		CanvasScaler canvasScaler = gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.matchWidthOrHeight = 0.5f;
		RectTransform rectTransform = (RectTransform)gameObject.transform;
		_barTop = Bar(rectTransform, "Letterbox Top", top: true);
		_barBottom = Bar(rectTransform, "Letterbox Bottom", top: false);
		RectTransform rectTransform2 = HUDTheme.Rect("Subtitles", rectTransform);
		rectTransform2.anchorMin = new Vector2(0.5f, 0f);
		rectTransform2.anchorMax = new Vector2(0.5f, 0f);
		rectTransform2.pivot = new Vector2(0.5f, 0f);
		rectTransform2.anchoredPosition = new Vector2(0f, 26f);
		rectTransform2.sizeDelta = new Vector2(1500f, 110f);
		_subGroup = rectTransform2.gameObject.AddComponent<CanvasGroup>();
		_subGroup.alpha = 0f;
		_subWho = DeviceUI.Text(rectTransform2, "", DeviceFonts.Display, 15, Color.white, TextAnchor.UpperCenter, wrap: false, "Speaker");
		_subWho.rectTransform.FillParent(0f, 0f, 0f, 78f);
		_subText = DeviceUI.Text(rectTransform2, "", DeviceFonts.Body, 33, new Color(0.95f, 0.97f, 1f), TextAnchor.UpperCenter, wrap: true, "Line");
		_subText.rectTransform.FillParent(0f, 26f);
		DeviceUI.Shadow(_subText);
		RectTransform rectTransform3 = HUDTheme.Rect("Title Card", rectTransform);
		Vector2 anchorMin = (rectTransform3.anchorMax = new Vector2(0.5f, 0.5f));
		rectTransform3.anchorMin = anchorMin;
		rectTransform3.sizeDelta = new Vector2(1600f, 260f);
		_titleGroup = rectTransform3.gameObject.AddComponent<CanvasGroup>();
		_titleGroup.alpha = 0f;
		_title = DeviceUI.Text(rectTransform3, "", DeviceFonts.Heavy, 84, Color.white, TextAnchor.MiddleCenter, wrap: false, "Title");
		_title.rectTransform.FillParent(0f, 30f, 0f, 90f);
		DeviceUI.Shadow(_title, 3f);
		Image image = DeviceUI.Img(rectTransform3, new Color(0.35f, 0.85f, 1f, 0.9f), null, "Rule");
		RectTransform rectTransform4 = image.rectTransform;
		anchorMin = (image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
		rectTransform4.anchorMin = anchorMin;
		image.rectTransform.sizeDelta = new Vector2(420f, 2f);
		image.rectTransform.anchoredPosition = new Vector2(0f, -38f);
		_titleSmall = DeviceUI.Text(rectTransform3, "", DeviceFonts.Display, 22, new Color(0.6f, 0.9f, 1f), TextAnchor.UpperCenter, wrap: false, "Subtitle");
		_titleSmall.rectTransform.FillParent(0f, 182f);
		RectTransform rectTransform5 = HUDTheme.Rect("Skip", rectTransform);
		Vector2 vector3 = (rectTransform5.pivot = new Vector2(1f, 0f));
		anchorMin = (rectTransform5.anchorMax = vector3);
		rectTransform5.anchorMin = anchorMin;
		rectTransform5.anchoredPosition = new Vector2(-40f, 30f);
		rectTransform5.sizeDelta = new Vector2(260f, 34f);
		_skipGroup = rectTransform5.gameObject.AddComponent<CanvasGroup>();
		_skipGroup.alpha = 0f;
		_skipText = DeviceUI.Text(rectTransform5, DeviceUI.Track("HOLD SPACE TO SKIP"), DeviceFonts.Display, 12, new Color(0.75f, 0.85f, 0.95f), TextAnchor.UpperRight, wrap: false, "Label");
		_skipText.rectTransform.FillParent();
		Image image2 = DeviceUI.Img(rectTransform5, new Color(1f, 1f, 1f, 0.15f), null, "Track");
		image2.rectTransform.anchorMin = new Vector2(0f, 0f);
		image2.rectTransform.anchorMax = new Vector2(1f, 0f);
		image2.rectTransform.pivot = new Vector2(1f, 0f);
		image2.rectTransform.sizeDelta = new Vector2(0f, 3f);
		_skipFill = DeviceUI.Img(rectTransform5, new Color(0.35f, 0.85f, 1f, 1f), null, "Fill");
		_skipFill.rectTransform.anchorMin = new Vector2(0f, 0f);
		_skipFill.rectTransform.anchorMax = new Vector2(0f, 0f);
		_skipFill.rectTransform.pivot = new Vector2(0f, 0f);
		_skipFill.rectTransform.sizeDelta = new Vector2(0f, 3f);
		_bootPanel = HUDTheme.Rect("Boot", rectTransform);
		RectTransform bootPanel = _bootPanel;
		RectTransform bootPanel2 = _bootPanel;
		vector3 = (_bootPanel.pivot = new Vector2(0f, 1f));
		anchorMin = (bootPanel2.anchorMax = vector3);
		bootPanel.anchorMin = anchorMin;
		_bootPanel.anchoredPosition = new Vector2(90f, -90f);
		_bootPanel.sizeDelta = new Vector2(900f, 420f);
		_boot = DeviceUI.Text(_bootPanel, "", DeviceFonts.Display, 17, new Color(0.45f, 1f, 0.85f), TextAnchor.UpperLeft);
		_boot.rectTransform.FillParent();
		_boot.lineSpacing = 1.35f;
		DeviceUI.Shadow(_boot, 1.5f, 0.9f);
		_bootPanel.gameObject.SetActive(value: false);
		RectTransform rectTransform6 = HUDTheme.Rect("Stamp", rectTransform);
		vector3 = (rectTransform6.pivot = new Vector2(0f, 1f));
		anchorMin = (rectTransform6.anchorMax = vector3);
		rectTransform6.anchorMin = anchorMin;
		rectTransform6.anchoredPosition = new Vector2(70f, -154f);
		rectTransform6.sizeDelta = new Vector2(1100f, 40f);
		_stamp = DeviceUI.Text(rectTransform6, "", DeviceFonts.Display, 18, new Color(0.9f, 0.95f, 1f, 0.85f), TextAnchor.UpperLeft);
		_stamp.rectTransform.FillParent();
		DeviceUI.Shadow(_stamp, 1.5f, 0.9f);
		rectTransform6.gameObject.SetActive(value: false);
		_lidTop = DeviceUI.Img(rectTransform, Color.black, null, "Lid Top");
		_lidTop.rectTransform.anchorMin = new Vector2(0f, 0.5f);
		_lidTop.rectTransform.anchorMax = new Vector2(1f, 1f);
		RectTransform rectTransform7 = _lidTop.rectTransform;
		anchorMin = (_lidTop.rectTransform.offsetMax = Vector2.zero);
		rectTransform7.offsetMin = anchorMin;
		_lidBottom = DeviceUI.Img(rectTransform, Color.black, null, "Lid Bottom");
		_lidBottom.rectTransform.anchorMin = new Vector2(0f, 0f);
		_lidBottom.rectTransform.anchorMax = new Vector2(1f, 0.5f);
		RectTransform rectTransform8 = _lidBottom.rectTransform;
		anchorMin = (_lidBottom.rectTransform.offsetMax = Vector2.zero);
		rectTransform8.offsetMin = anchorMin;
		SetLids(1f);
		Image lidTop = _lidTop;
		bool flag = (_lidBottom.enabled = false);
		lidTop.enabled = flag;
		_white = DeviceUI.Img(rectTransform, new Color(1f, 1f, 1f, 0f), null, "Flash");
		_white.rectTransform.FillParent();
		_black = DeviceUI.Img(rectTransform, Color.black, null, "Black");
		_black.rectTransform.FillParent();
		SetBlack(1f);
	}

	private static RectTransform Bar(RectTransform root, string name, bool top)
	{
		RectTransform rectTransform = DeviceUI.Img(root, Color.black, null, name).rectTransform;
		rectTransform.anchorMin = new Vector2(0f, top ? 1f : 0f);
		rectTransform.anchorMax = new Vector2(1f, top ? 1f : 0f);
		rectTransform.pivot = new Vector2(0.5f, top ? 1f : 0f);
		rectTransform.sizeDelta = new Vector2(0f, 0f);
		return rectTransform;
	}

	private void AnimateUI()
	{
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		_letterbox = Mathf.MoveTowards(_letterbox, _letterboxWant, unscaledDeltaTime * 0.8f);
		float y = 132f * Mathf.SmoothStep(0f, 1f, _letterbox);
		_barTop.sizeDelta = new Vector2(0f, y);
		_barBottom.sizeDelta = new Vector2(0f, y);
		_titleGroup.alpha = Mathf.MoveTowards(_titleGroup.alpha, _titleWant, unscaledDeltaTime * 1.1f);
		_subGroup.alpha = Mathf.MoveTowards(_subGroup.alpha, _subWant, unscaledDeltaTime * 6f);
		_skipGroup.alpha = Mathf.MoveTowards(_skipGroup.alpha, (_tookOver && (_skipShow > 0f || _skipHeld > 0f) && !_skip) ? 1f : 0f, unscaledDeltaTime * 4f);
		_skipFill.rectTransform.sizeDelta = new Vector2(260f * Mathf.Clamp01(_skipHeld / 1f), 3f);
		_flash = Mathf.MoveTowards(_flash, 0f, unscaledDeltaTime * 0.9f);
		if (_stampText.StartsWith("●"))
		{
			_stamp.text = ((Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.7f) ? "●" : "<color=#00000000>●</color>") + _stampText.Substring(1);
		}
		_white.color = new Color(1f, 1f, 1f, Mathf.Clamp01(_flash));
		_white.enabled = _flash > 0.001f;
		if (_music != null)
		{
			_music.volume = Mathf.MoveTowards(_music.volume, _musicWant * Mathf.Clamp01(Voice.Volume + 0.3f), unscaledDeltaTime * 0.25f);
		}
	}

	private void SetBlack(float a)
	{
		_blackAlpha = Mathf.Clamp01(a);
		if (!(_black == null))
		{
			_black.color = new Color(0f, 0f, 0f, _blackAlpha);
			_black.enabled = _blackAlpha > 0.001f;
		}
	}

	private IEnumerator FadeBlack(float to, float seconds, bool evenWhenSkipping = false)
	{
		float from = _blackAlpha;
		for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
		{
			if (_skip && !evenWhenSkipping)
			{
				SetBlack(to);
				yield break;
			}
			SetBlack(Mathf.Lerp(from, to, t / seconds));
			yield return null;
		}
		SetBlack(to);
	}

	private void ShowSubtitle(string who, Color whoColor, string text)
	{
		_subWho.text = DeviceUI.Track((who ?? "").ToUpperInvariant());
		_subWho.color = whoColor;
		_subText.text = (string.IsNullOrEmpty(who) ? ("<i>" + text + "</i>") : text);
		_subWant = 1f;
	}

	private void HideSubtitle()
	{
		_subWant = 0f;
	}

	private void Stamp(string text, Color? color = null)
	{
		if (!(_stamp == null))
		{
			_stampText = text ?? "";
			_stamp.color = color ?? new Color(0.9f, 0.95f, 1f, 0.85f);
			_stamp.transform.parent.gameObject.SetActive(_stampText != "");
			_stamp.text = _stampText;
		}
	}

	private IEnumerator TitleCard(string big, string small, float delay, float hold, bool boom = true)
	{
		for (float t = 0f; t < delay; t += Time.unscaledDeltaTime)
		{
			yield return null;
		}
		_title.text = big;
		_titleSmall.text = DeviceUI.Track(small ?? "");
		_titleWant = 1f;
		if (boom)
		{
			Sfx(CineKit.Boom, 0.8f);
		}
		for (float t = 0f; t < hold; t += Time.unscaledDeltaTime)
		{
			yield return null;
		}
		_titleWant = 0f;
	}

	private void SetLids(float closed)
	{
		closed = Mathf.Clamp01(closed);
		Image lidTop = _lidTop;
		bool flag = (_lidBottom.enabled = closed > 0.001f);
		lidTop.enabled = flag;
		_lidTop.rectTransform.anchorMin = new Vector2(-0.1f, Mathf.Lerp(1f, 0.5f, closed));
		_lidBottom.rectTransform.anchorMax = new Vector2(1.1f, Mathf.Lerp(0f, 0.5f, closed));
	}

	private IEnumerator Lids(float from, float to, float seconds)
	{
		for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
		{
			float num = t / seconds;
			SetLids(Mathf.Lerp(from, to, num * num * (3f - 2f * num)));
			yield return null;
		}
		SetLids(to);
	}

	private IEnumerator Narrate(string text, string spoken = null)
	{
		return Say(VoiceCast.Narrator, "", CNarrator, text, spoken);
	}

	private void PrefetchLines()
	{
		try
		{
			foreach (ScriptedLine item in Script())
			{
				VoiceBank.Prefetch(item.voice, string.IsNullOrEmpty(item.spoken) ? item.text : item.spoken);
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}
}
