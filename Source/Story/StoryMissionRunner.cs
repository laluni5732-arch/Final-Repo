using System;
using System.Collections;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using GameMenu;
using Progression;
using UnityEngine;
using Voices;

namespace Story;

public class StoryMissionRunner : MonoBehaviour
{
	internal StoryArena arena;

	internal StoryProp door;

	internal float callAt = -1f;

	private bool _calling;

	private bool _moving;

	private int _doorIndex = -1;

	private bool _doorAccepted;

	private float _nextDoorCheck;

	private bool _finale;

	private bool _gig;

	private int _errors;

	private MissionDef _m;

	private int _step;

	private bool _stepStarted;

	private bool _allDone;

	private readonly List<BountyTarget> _enemies = new List<BountyTarget>();

	private BountyTarget _boss;

	private bool _bossYielded;

	private float _yieldAt;

	private readonly List<StoryProp> _props = new List<StoryProp>();

	private readonly HashSet<StoryProp> _used = new HashSet<StoryProp>();

	private StoryProp _useProp;

	private float _surviveEnd;

	private float _nextWave;

	private float _nextHolo;

	private int _stepTotal;

	private int _stepBase;

	private int _stepCrew;

	private int _room;

	private readonly List<GameObject> _hiddenRain = new List<GameObject>();

	private Func<PlayerHealth, bool> _prevDeath;

	private int _token;

	private CrewMissionSpec _spec;

	private bool _follower;

	private bool _sameStory;

	private bool _crewDone;

	private bool? _crewEndPending;

	private int _builtStep = -1;

	private CrewMissionStatus _crew;

	private CrewMissionStatus _sent;

	private bool _sentAny;

	private readonly List<BountyTarget> _copies = new List<BountyTarget>();

	private float _nextCopyScan;

	private static readonly System.Random TokenRng = new System.Random();

	private readonly List<(List<StoryRadio.Line> lines, string header, Color? accent, Action done, bool inArena)> _lines = new List<(List<StoryRadio.Line>, string, Color?, Action, bool)>();

	private bool _playingArenaLines;

	internal static readonly string[] RecallLines = new string[2] { "I know this street. The laundromat on the corner. The stairs with the broken rail.", "I grew up here. I raised someone here... Who?" };

	private static readonly Vector2[] WayOutTries = new Vector2[15]
	{
		new Vector2(0f, 1.6f),
		new Vector2(0f, 2.3f),
		new Vector2(-1.2f, 1.6f),
		new Vector2(1.2f, 1.6f),
		new Vector2(0f, 1.1f),
		new Vector2(-1.2f, 2.5f),
		new Vector2(1.2f, 2.5f),
		new Vector2(0f, 3.2f),
		new Vector2(-2.3f, 1.4f),
		new Vector2(2.3f, 1.4f),
		new Vector2(-2.3f, 2.6f),
		new Vector2(2.3f, 2.6f),
		new Vector2(-1.2f, 3.4f),
		new Vector2(1.2f, 3.4f),
		new Vector2(0f, 4.2f)
	};

	internal CrewMissionSpec Spec
	{
		get
		{
			if (arena == null)
			{
				return null;
			}
			return _spec;
		}
	}

	internal bool Following
	{
		get
		{
			if (arena != null)
			{
				return _follower;
			}
			return false;
		}
	}

	private static MissionDef Next => StoryMissions.Mission;

	public bool InFight
	{
		get
		{
			if (arena == null)
			{
				return false;
			}
			if (_follower)
			{
				foreach (BountyTarget item in Copies())
				{
					if (item != null && item.IsAlive && item.Engaged)
					{
						return true;
					}
				}
				return false;
			}
			foreach (BountyTarget enemy in _enemies)
			{
				if (enemy != null && enemy.IsAlive && enemy.Engaged)
				{
					return true;
				}
			}
			if (_boss != null && _boss.IsAlive && _boss.Engaged)
			{
				return !FinaleGuardAbility.HasYielded(_boss);
			}
			return false;
		}
	}

	public string Title
	{
		get
		{
			if (_m != null)
			{
				return _m.title;
			}
			if (StoryMissions.Finished)
			{
				if (!StoryState.PlaysDaughter)
				{
					return "Bring Her Back";
				}
				return "Bring Him Back";
			}
			MissionDef missionDef = _m ?? Next;
			if (missionDef == null)
			{
				return "Main Story";
			}
			if (!StoryMissions.Accepted && _m == null)
			{
				return "Main Story";
			}
			return missionDef.title;
		}
	}

	public string Kicker
	{
		get
		{
			if (_m != null && _follower && _spec != null)
			{
				return "CREW  //  " + (string.IsNullOrEmpty(_spec.ownerName) ? "YOUR CREWMATE" : _spec.ownerName.ToUpperInvariant()) + "'S " + (_gig ? "GIG" : "MISSION");
			}
			if (_m != null)
			{
				return _m.Kicker;
			}
			if (StoryMissions.Finished)
			{
				return "MAIN STORY";
			}
			MissionDef missionDef = _m ?? Next;
			if (missionDef == null)
			{
				return "MAIN STORY";
			}
			return missionDef.Kicker;
		}
	}

	public string ObjectiveText
	{
		get
		{
			if (arena != null)
			{
				return ArenaObjective();
			}
			if (StoryMissions.Finished)
			{
				if (!StoryState.PlaysDaughter)
				{
					return "Keep her memory chip safe. Find a way to restore her. Bring down HSC.";
				}
				return "Keep his memory chip safe. Find a way to restore him. Bring down HSC.";
			}
			MissionDef next = Next;
			if (next == null || !StoryState.TutorialDone)
			{
				return "";
			}
			if (!StoryMissions.Accepted)
			{
				if (_calling)
				{
					if (next.giver != Giver.None)
					{
						return "Answer your armband (" + Keybinds.Name(GameAction.Armband) + ")";
					}
					return "";
				}
				if (!StoryMissions.LevelOk(next))
				{
					return "Reach level " + next.level + " for the next mission (you're level " + StoryMissions.PlayerLevel() + "): hunt bounties or take HSC gigs";
				}
				return "";
			}
			ZoneDefinition zoneDefinition = (CityZones.HasLayout ? CityZones.Get(next.zone) : null);
			if (zoneDefinition != null && CityZones.IsLocked(next.zone))
			{
				return "Reach level " + zoneDefinition.requiredLevel + " to get into " + ZoneName(next.zone) + " (you're level " + StoryMissions.PlayerLevel() + ")";
			}
			return next.door switch
			{
				DoorKind.Hospital => "Go to " + FacilityName(Hospital(), "HSC Medical") + ": " + Cap(next.doorTitle), 
				DoorKind.Hotel => "Go to " + FacilityName(Hotel(), "the hotel") + ": " + Cap(next.doorTitle), 
				DoorKind.Bar => "Find the Rusty Halo bar in the Slums", 
				_ => "Go to " + Cap(next.doorTitle) + " in " + ZoneName(next.zone), 
			};
		}
	}

	public Vector3? ObjectiveTarget
	{
		get
		{
			if (arena != null)
			{
				return ArenaTarget();
			}
			if (StoryMissions.Finished)
			{
				if (!HscHeadquarters.Exists)
				{
					return null;
				}
				return HscHeadquarters.Entrance;
			}
			if (!StoryMissions.Accepted || !(door != null))
			{
				return null;
			}
			return door.transform.position;
		}
	}

	internal bool DoorCurrent
	{
		get
		{
			if (door != null && _doorIndex >= 0 && StoryMissions.Accepted)
			{
				return _doorIndex == StoryMissions.Index;
			}
			return false;
		}
	}

	internal bool InGig
	{
		get
		{
			if (arena != null)
			{
				return _gig;
			}
			return false;
		}
	}

	private MissionStep Step
	{
		get
		{
			if (_m == null || _step >= _m.steps.Count)
			{
				return null;
			}
			return _m.steps[_step];
		}
	}

	private static string ZoneName(ZoneId z)
	{
		return z switch
		{
			ZoneId.Subs => "the Subs", 
			ZoneId.Slums => "the Slums", 
			ZoneId.Rich => "the Rich district", 
			_ => "Downtown", 
		};
	}

	private static string Cap(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "the mission door";
		}
		string[] array = s.ToLowerInvariant().Split(' ');
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].Length > 0)
			{
				array[i] = char.ToUpperInvariant(array[i][0]) + array[i].Substring(1);
			}
		}
		return string.Join(" ", array).Replace("Hsc", "HSC").Replace("Dr.", "Dr.");
	}

	private static string FacilityName(Facility f, string fallback)
	{
		if (f == null || string.IsNullOrEmpty(f.name))
		{
			return fallback;
		}
		return f.name;
	}

	internal void Changed()
	{
		callAt = Time.time + StoryMissions.CallDelay;
		_calling = false;
		_doorIndex = -2;
	}

	internal void DoorNow()
	{
		_nextDoorCheck = 0f;
		try
		{
			if (GameFlow.InGame)
			{
				EnsureDoor();
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private void Update()
	{
		try
		{
			if (GameFlow.InGame)
			{
				PumpLines();
				if (StoryState.TutorialDone && !StoryMissions.Finished && !StoryMissions.Accepted)
				{
					TickHandout();
				}
				if (Time.time >= _nextDoorCheck)
				{
					_nextDoorCheck = Time.time + 1f;
					EnsureDoor();
					TickRecall();
				}
				if (arena != null && _m != null)
				{
					TickArena();
				}
			}
		}
		catch (Exception exception)
		{
			if (_errors++ < 5)
			{
				Debug.LogException(exception);
			}
		}
	}

	private bool Calm()
	{
		PlayerHealth health = LocalPlayer.Health;
		if (StoryState.TutorialDone && !Tutorial.Running && !IntroCinematic.Playing && !PhoneCall.Busy && arena == null && !_moving && !MemoryChooser.IsOpen && !StoryFinale.Choosing && !StoryRadio.Playing && health != null && health.IsAlive && !ScreenFade.Busy)
		{
			return !StoryGigs.InGig;
		}
		return false;
	}

	private void TickHandout()
	{
		MissionDef m = Next;
		if (m == null || _calling || callAt < 0f || Time.time < callAt || !StoryMissions.LevelOk(m) || !Calm())
		{
			return;
		}
		if (m.giver == Giver.None)
		{
			_calling = true;
			ContactLookHeader(m, out var header, out var accent);
			StoryMissions.Say(m.thought, header, accent, delegate
			{
				_calling = false;
				Accept(m);
			});
			return;
		}
		string giverContact = m.GiverContact;
		if (ContactsBook.Get(giverContact) == null)
		{
			StoryMissionList.RegisterContacts();
		}
		bool flag = ContactsBook.IsKnown(giverContact);
		string id = giverContact;
		Giver giver = m.giver;
		bool flag2 = (uint)(giver - 1) <= 1u;
		ContactsBook.Reveal(id, flag2 || flag);
		IEnumerable<CallLine> enumerable;
		if (m.callFactory == null)
		{
			IEnumerable<CallLine> call = m.call;
			enumerable = call;
		}
		else
		{
			enumerable = m.callFactory(FacilityName(Hotel(), "the hotel"));
		}
		IEnumerable<CallLine> lines = enumerable;
		_calling = ContactsBook.Call(giverContact, lines, delegate
		{
			_calling = false;
			Accept(m);
		}, 20f);
		if (!_calling)
		{
			callAt = Time.time + 8f;
		}
	}

	private static void ContactLookHeader(MissionDef m, out string header, out Color accent)
	{
		header = m.Kicker;
		accent = m.color;
	}

	private void Accept(MissionDef m)
	{
		if (m == Next)
		{
			StoryMissions.SetMission(StoryMissions.Index, active: true);
			HUDFeed.Post("NEW MISSION", m.title + "  //  " + ZoneName(m.zone), m.color);
			if (GameFlow.InGame)
			{
				GameFlow.Save(manual: false);
			}
			if (!string.IsNullOrEmpty(m.chapter) && !StoryState.HasFlag("chapter:" + m.chapter))
			{
				StoryState.SetFlag("chapter:" + m.chapter);
				StartCoroutine(PlayChapterSoon(m.chapter));
			}
		}
	}

	private IEnumerator PlayChapterSoon(string chapter)
	{
		float t = 0f;
		while ((PhoneCall.Busy || StoryRadio.Playing || ScreenFade.Busy) && t < 20f)
		{
			t += Time.unscaledDeltaTime;
			yield return null;
		}
		yield return new WaitForSeconds(0.6f);
		if (arena != null || _moving)
		{
			yield break;
		}
		try
		{
			if (!IntroCinematic.PlayChapter(chapter, null))
			{
				Debug.Log("[Story] No chapter film for " + chapter);
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private void TickRecall()
	{
		if (StoryState.PlaysDaughter || StoryState.HasFlag("slums-recall") || arena != null || !Calm())
		{
			return;
		}
		GameObject player = CityPlayerSpawner.Player;
		if (!(player == null) && CityZones.HasLayout && CityZones.ZoneAt(player.transform.position) == ZoneId.Slums)
		{
			StoryState.SetFlag("slums-recall");
			VoiceProfile me = MemoryLibrary.HunterVoice;
			Color c = MemoryLibrary.ColorOf(Speaker.FatherCyborg);
			StoryRadio.Play(Array.ConvertAll(RecallLines, (string t) => new StoryRadio.Line(me, "You", c, t)), "THE SLUMS", c);
		}
	}

	internal void Queue(List<StoryRadio.Line> lines, string header, Color? accent, Action done)
	{
		_lines.Add((lines, header, accent, done, arena != null));
		PumpLines();
	}

	private void PumpLines()
	{
		if (_lines.Count != 0 && !StoryRadio.Playing && !PhoneCall.Busy && !IntroCinematic.Playing)
		{
			var (lines, header, accent, done, playingArenaLines) = _lines[0];
			_lines.RemoveAt(0);
			_playingArenaLines = playingArenaLines;
			StoryRadio.Play(lines, header, accent, delegate
			{
				_playingArenaLines = false;
				done?.Invoke();
			});
		}
	}

	private void DropArenaLines(bool keepNewest)
	{
		int num = -1;
		if (keepNewest)
		{
			for (int num2 = _lines.Count - 1; num2 >= 0; num2--)
			{
				if (_lines[num2].inArena)
				{
					num = num2;
					break;
				}
			}
		}
		for (int num3 = _lines.Count - 1; num3 >= 0; num3--)
		{
			if (_lines[num3].inArena && num3 != num)
			{
				Action item = _lines[num3].done;
				_lines.RemoveAt(num3);
				try
				{
					item?.Invoke();
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
			}
		}
		if (!keepNewest && _playingArenaLines && StoryRadio.Playing)
		{
			StoryRadio.Stop();
		}
	}

	internal void Hush()
	{
		(List<StoryRadio.Line> lines, string header, Color? accent, Action done, bool inArena)[] array = _lines.ToArray();
		_lines.Clear();
		(List<StoryRadio.Line>, string, Color?, Action, bool)[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			(List<StoryRadio.Line>, string, Color?, Action, bool) tuple = array2[i];
			try
			{
				tuple.Item4?.Invoke();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
		if (StoryRadio.Playing)
		{
			StoryRadio.Stop();
		}
	}

	private Facility Hospital()
	{
		return Chosen(FacilityKind.Hospital, "story-hospital:", null);
	}

	private Facility Hotel()
	{
		return Chosen(FacilityKind.Hotel, "story-hotel:", ZoneId.Rich);
	}

	private static Facility Chosen(FacilityKind kind, string flag, ZoneId? prefer)
	{
		foreach (Facility item in CityFacilities.OfKind(kind))
		{
			if (StoryState.HasFlag(flag + item.id))
			{
				return item;
			}
		}
		Vector3 vector = ((RestBed.Apartment != null) ? RestBed.Apartment.transform.position : LocalPlayer.Position);
		Facility facility = null;
		float num = float.MaxValue;
		if (prefer.HasValue)
		{
			foreach (Facility item2 in CityFacilities.OfKind(kind))
			{
				if (item2.zone == prefer.Value)
				{
					float sqrMagnitude = (item2.door - vector).sqrMagnitude;
					if (sqrMagnitude < num)
					{
						num = sqrMagnitude;
						facility = item2;
					}
				}
			}
		}
		if (facility == null)
		{
			foreach (Facility item3 in CityFacilities.OfKind(kind))
			{
				if (!CityZones.HasLayout || !CityZones.IsLocked(item3.zone))
				{
					float sqrMagnitude2 = (item3.door - vector).sqrMagnitude;
					if (sqrMagnitude2 < num)
					{
						num = sqrMagnitude2;
						facility = item3;
					}
				}
			}
		}
		if (facility == null)
		{
			facility = CityFacilities.Nearest(kind, vector);
		}
		if (facility != null && (!prefer.HasValue || facility.zone == prefer.Value))
		{
			StoryState.SetFlag(flag + facility.id);
		}
		return facility;
	}

	private void EnsureDoor()
	{
		int num = (StoryMissions.Accepted ? StoryMissions.Index : (-1));
		if (arena != null || _moving || (num == _doorIndex && ((num < 0) ? (door == null) : (door != null))))
		{
			return;
		}
		if (door != null)
		{
			GameObject obj = door.transform.root.gameObject;
			obj.SetActive(value: false);
			UnityEngine.Object.Destroy(obj);
		}
		door = null;
		_doorIndex = num;
		if (num < 0)
		{
			return;
		}
		if (CityFacilities.All.Count == 0 || !CityZones.HasLayout)
		{
			_doorIndex = -1;
			return;
		}
		MissionDef missionDef = StoryMissionList.Get(num);
		switch (missionDef.door)
		{
		case DoorKind.Hospital:
		{
			Facility facility2 = Hospital();
			if (facility2 != null)
			{
				Vector3 vector2 = Vector3.Cross(Vector3.up, Flat(facility2.outward));
				door = BuildDoor(facility2.door + Flat(facility2.outward) * 1.4f + vector2 * 3.4f, Flat(facility2.outward), missionDef.doorTitle, "HSC MEDICAL", missionDef);
			}
			break;
		}
		case DoorKind.Bar:
		{
			if (BarSpot(out var pos2, out var facing2))
			{
				door = BuildBar(pos2, facing2, missionDef);
			}
			break;
		}
		case DoorKind.Hotel:
		{
			Facility facility = Hotel();
			if (facility != null)
			{
				Vector3 vector = Vector3.Cross(Vector3.up, Flat(facility.outward));
				door = BuildDoor(facility.door + Flat(facility.outward) * 1.4f - vector * 3.4f, Flat(facility.outward), missionDef.doorTitle, facility.name ?? "HOTEL", missionDef);
			}
			break;
		}
		default:
		{
			if (SidewalkSpot(missionDef, out var pos, out var facing))
			{
				door = BuildDoor(pos, facing, missionDef.doorTitle, missionDef.doorSub ?? "", missionDef);
			}
			break;
		}
		}
		if (door == null)
		{
			_doorIndex = -1;
		}
	}

	internal static Vector3 Flat(Vector3 v)
	{
		v.y = 0f;
		if (!(v.sqrMagnitude > 0.0001f))
		{
			return Vector3.forward;
		}
		return v.normalized;
	}

	internal static Vector3 Ground(Vector3 p)
	{
		float num = float.MaxValue;
		Vector3 result = p;
		RaycastHit[] array = Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 10f, -1, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < array.Length; i++)
		{
			RaycastHit raycastHit = array[i];
			if (!(raycastHit.distance >= num) && !IsDoorPost(raycastHit.collider))
			{
				num = raycastHit.distance;
				result = raycastHit.point;
			}
		}
		return result;
	}

	private static bool IsDoorPost(Collider c)
	{
		if (c != null)
		{
			return c.transform.root.name.StartsWith("Story Door", StringComparison.Ordinal);
		}
		return false;
	}

	internal static Vector3 WayOut(Transform door, GameObject player)
	{
		Vector3 vector = Flat(door.forward);
		Vector3 vector2 = Vector3.Cross(Vector3.up, vector);
		Vector3 vector3 = door.position + vector * 0.3f + Vector3.up * 1.1f;
		Vector2[] wayOutTries = WayOutTries;
		for (int i = 0; i < wayOutTries.Length; i++)
		{
			Vector2 vector4 = wayOutTries[i];
			Vector3 vector5 = Ground(door.position + vector * vector4.y + vector2 * vector4.x);
			if (!(Mathf.Abs(vector5.y - door.position.y) > 0.35f) && Fits(vector5, player) && !Blocked(vector3, vector5 + Vector3.up * 1.1f, player))
			{
				return vector5 + Vector3.up * 0.05f;
			}
		}
		return Ground(door.position + vector * 1.6f) + Vector3.up * 0.05f;
	}

	private static bool Blocked(Vector3 from, Vector3 to, GameObject player)
	{
		Vector3 direction = to - from;
		RaycastHit[] array = Physics.RaycastAll(from, direction, direction.magnitude, -1, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < array.Length; i++)
		{
			RaycastHit raycastHit = array[i];
			if (raycastHit.collider != null && (player == null || !raycastHit.collider.transform.IsChildOf(player.transform)))
			{
				return true;
			}
		}
		return false;
	}

	private static bool Fits(Vector3 feet, GameObject player)
	{
		Collider[] array = Physics.OverlapCapsule(feet + Vector3.up * 0.46f, feet + Vector3.up * 1.4399999f, 0.36f, -1, QueryTriggerInteraction.Ignore);
		foreach (Collider collider in array)
		{
			if (collider != null && (player == null || !collider.transform.IsChildOf(player.transform)))
			{
				return false;
			}
		}
		return true;
	}

	internal static bool SidewalkSpot(MissionDef m, out Vector3 pos, out Vector3 facing)
	{
		return SidewalkSpot(m.zone, m.id, out pos, out facing);
	}

	internal static bool SidewalkSpot(ZoneId zone, string key, out Vector3 pos, out Vector3 facing)
	{
		pos = Vector3.zero;
		facing = Vector3.forward;
		List<Vector3> list = CityZones.SidewalkPoints(zone);
		if (list.Count == 0)
		{
			return false;
		}
		Vector3 mid = CityZones.LabelPoint(zone);
		List<Vector3> list2 = new List<Vector3>(list);
		list2.Sort((Vector3 a, Vector3 b) => (a - mid).sqrMagnitude.CompareTo((b - mid).sqrMagnitude));
		int num = Mathf.Max(1, Mathf.RoundToInt((float)list2.Count * 0.75f));
		int num2 = ((zone == ZoneId.Slums && num > 4) ? 3 : 0);
		int num3 = StableHash(key);
		pos = list2[num2 + (int)((uint)num3 % (uint)Mathf.Max(1, num - num2))];
		Vector3 vector = CityZones.BlockCenter(CityZones.BlockAt(pos));
		facing = Flat(pos - vector);
		return true;
	}

	private static int StableHash(string s)
	{
		int num = 23;
		if (s != null)
		{
			foreach (char c in s)
			{
				num = num * 31 + c;
			}
		}
		return num & 0x7FFFFFFF;
	}

	private StoryProp BuildDoor(Vector3 pos, Vector3 facing, string title, string sub, MissionDef m)
	{
		Color color = m.color;
		Transform root;
		StoryProp storyProp = BuildPost(pos, facing, title, sub, "MISSION " + m.number, color, new Color(1f, 0.45f, 0.55f), out root);
		storyProp.prompt = () => DoorPrompt(m);
		storyProp.use = delegate
		{
			TryEnter(m);
		};
		MinimapMarker.Add(root.gameObject, MinimapIcon.Diamond, MissionWaypoint.Red, "!", "Mission: " + Cap(title), clampToEdge: true, 26f, 95).category = MapCategory.Quest;
		return storyProp;
	}

	internal static StoryProp BuildPost(Vector3 pos, Vector3 facing, string title, string sub, string kicker, Color color, Color kickerColor, out Transform root)
	{
		pos = Ground(pos);
		root = new GameObject("Story Door - " + title).transform;
		root.SetPositionAndRotation(pos, Quaternion.LookRotation(facing, Vector3.up));
		GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
		obj.name = "Post";
		obj.transform.SetParent(root, worldPositionStays: false);
		obj.transform.localPosition = new Vector3(0f, 1.15f, 0f);
		obj.transform.localScale = new Vector3(0.6f, 2.3f, 0.3f);
		obj.GetComponent<MeshRenderer>().sharedMaterial = CineKit.Lit(new Color(0.08f, 0.09f, 0.1f), 0.7f, 0.6f);
		CineKit.Box(root, new Vector3(0f, 1.55f, 0.16f), new Vector3(0.5f, 0.7f, 0.02f), CineKit.Glow(color * 0.3f, 1.4f), null, shadows: false);
		int num = 1;
		string[] array = (title ?? "").Split(' ');
		foreach (string text in array)
		{
			num = Mathf.Max(num, text.Length);
		}
		float height = Mathf.Max(0.03f, Mathf.Floor(Mathf.Min(0.07f, 0.48f / ((float)num * 0.78f)) * 100f) / 100f);
		CineKit.Text3D(root, new Vector3(0f, 1.66f, 0.18f), Vector3.back, title ?? "", height, color, DeviceFonts.Display, 0.48f, TextAnchor.MiddleCenter, 2);
		CineKit.Text3D(root, new Vector3(0f, 1.5f, 0.18f), Vector3.back, (sub ?? "").ToUpperInvariant(), 0.035f, Color.white, DeviceFonts.Display, 0.48f);
		CineKit.Text3D(root, new Vector3(0f, 1.32f, 0.18f), Vector3.back, kicker, 0.03f, kickerColor, DeviceFonts.Display, 0.48f);
		CineKit.Box(root, new Vector3(0f, 2.33f, 0f), new Vector3(0.62f, 0.05f, 0.32f), CineKit.Glow(color, 5f), null, shadows: false);
		CineKit.Box(root, new Vector3(0f, 18f, 0f), new Vector3(0.12f, 31f, 0.12f), CineKit.Holo(color, 1.2f), null, shadows: false);
		CineKit.Point(root, new Vector3(0f, 2.2f, 0.8f), color, 2.5f, 6f);
		GameObject obj2 = new GameObject("Use");
		obj2.transform.SetParent(root, worldPositionStays: false);
		obj2.transform.localPosition = new Vector3(0f, 1.2f, 0.25f);
		BoxCollider boxCollider = obj2.AddComponent<BoxCollider>();
		boxCollider.size = new Vector3(1.1f, 2.2f, 0.7f);
		boxCollider.isTrigger = true;
		return obj2.AddComponent<StoryProp>();
	}

	private string DoorPrompt(MissionDef m)
	{
		if (!StoryMissions.LevelOk(m))
		{
			return Cap(m.doorTitle) + " (level " + m.level + " needed)";
		}
		switch (m.door)
		{
		case DoorKind.Bar:
			return "Go down to the Rusty Halo";
		case DoorKind.Hospital:
			return "Enter the " + Cap(m.doorTitle).ToLowerInvariant();
		case DoorKind.Hotel:
			if (m.arena == ArenaKind.Roof)
			{
				return "Take the stairs to the roof";
			}
			if (m.arena == ArenaKind.Penthouse)
			{
				return "Take the penthouse elevator";
			}
			return "Go into the hotel lobby";
		default:
			return "Go in: " + m.title;
		}
	}

	private void TryEnter(MissionDef m)
	{
		if (!StoryMissions.LevelOk(m))
		{
			HUDMessages.Show("You're not ready for this one: reach level " + m.level + " first.", HUDTheme.Warn);
			DeviceSounds.Deny();
		}
		else
		{
			if (StoryGigs.InGig || door == null)
			{
				return;
			}
			if (m != StoryMissions.Mission || !StoryMissions.Accepted || !DoorCurrent)
			{
				DoorNow();
				return;
			}
			if (StoryMissions.JoinCrewAt != null)
			{
				try
				{
					if (StoryMissions.JoinCrewAt(door.transform.position, m.id))
					{
						return;
					}
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
			}
			Enter(m, door.transform, gig: false);
		}
	}

	private static bool BarSpot(out Vector3 pos, out Vector3 facing)
	{
		pos = Vector3.zero;
		facing = Vector3.forward;
		List<Vector3> list = CityZones.SidewalkPoints(ZoneId.Slums);
		if (list.Count == 0)
		{
			return false;
		}
		Vector3 vector = CityZones.LabelPoint(ZoneId.Slums);
		float num = float.MaxValue;
		foreach (Vector3 item in list)
		{
			float sqrMagnitude = (item - vector).sqrMagnitude;
			if (sqrMagnitude < num)
			{
				num = sqrMagnitude;
				pos = item;
			}
		}
		Vector3 vector2 = CityZones.BlockCenter(CityZones.BlockAt(pos));
		facing = Flat(pos - vector2);
		return true;
	}

	private StoryProp BuildBar(Vector3 pos, Vector3 facing, MissionDef m)
	{
		pos = Ground(pos);
		Color color = new Color(1f, 0.5f, 0.15f);
		Transform transform = new GameObject("Story Door - Rusty Halo").transform;
		transform.SetPositionAndRotation(pos, Quaternion.LookRotation(facing, Vector3.up));
		Material material = CineKit.Lit(new Color(0.1f, 0.08f, 0.07f), 0.4f, 0.4f);
		float[] array = new float[2] { -1.05f, 1.05f };
		foreach (float x in array)
		{
			GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
			obj.transform.SetParent(transform, worldPositionStays: false);
			obj.transform.localPosition = new Vector3(x, 1.3f, 0f);
			obj.transform.localScale = new Vector3(0.18f, 2.6f, 1.4f);
			obj.GetComponent<MeshRenderer>().sharedMaterial = material;
		}
		CineKit.Box(transform, new Vector3(0f, 2.68f, 0f), new Vector3(2.3f, 0.16f, 1.5f), material);
		CineKit.Box(transform, new Vector3(0f, 1.15f, -0.55f), new Vector3(1.92f, 2.3f, 0.08f), CineKit.Lit(new Color(0.04f, 0.03f, 0.03f), 0.2f, 0.3f));
		CineKit.Text3D(transform, new Vector3(0f, 3.15f, 0.1f), Vector3.back, "THE RUSTY HALO", 0.34f, color, DeviceFonts.Heavy, 3.4f);
		Transform transform2 = new GameObject("Halo").transform;
		transform2.SetParent(transform, worldPositionStays: false);
		transform2.localPosition = new Vector3(0f, 3.95f, 0.1f);
		transform2.localRotation = Quaternion.Euler(-22f, 0f, 0f);
		Material m2 = CineKit.Glow(color);
		for (int j = 0; j < 28; j++)
		{
			float num = (float)j * MathF.PI * 2f / 28f;
			Vector3 localPos = new Vector3(Mathf.Cos(num) * 0.75f, 0f, Mathf.Sin(num) * 0.75f);
			CineKit.Box(transform2, localPos, new Vector3(0.19f, 0.05f, 0.05f), m2, null, shadows: false).transform.localRotation = Quaternion.Euler(0f, num * 57.29578f + 90f, 0f);
		}
		CineKit.Box(transform, new Vector3(0f, 18f, 0f), new Vector3(0.12f, 30f, 0.12f), CineKit.Holo(color, 1.2f), null, shadows: false);
		CineKit.Point(transform, new Vector3(0f, 2.4f, 1.2f), color, 3f, 7f);
		CineKit.Text3D(transform, new Vector3(0f, 1.9f, -0.5f), Vector3.back, "BAR  //  DOWNSTAIRS", 0.1f, new Color(1f, 0.85f, 0.6f), DeviceFonts.Display, 1.8f);
		GameObject obj2 = new GameObject("Use");
		obj2.transform.SetParent(transform, worldPositionStays: false);
		obj2.transform.localPosition = new Vector3(0f, 1.2f, -0.2f);
		BoxCollider boxCollider = obj2.AddComponent<BoxCollider>();
		boxCollider.size = new Vector3(1.9f, 2.3f, 1f);
		boxCollider.isTrigger = true;
		StoryProp storyProp = obj2.AddComponent<StoryProp>();
		storyProp.prompt = () => DoorPrompt(m);
		storyProp.use = delegate
		{
			TryEnter(m);
		};
		MinimapMarker.Add(transform.gameObject, MinimapIcon.Diamond, MissionWaypoint.Red, "!", "Mission: The Rusty Halo", clampToEdge: true, 26f, 95).category = MapCategory.Quest;
		return storyProp;
	}

	internal bool EnterGig(MissionDef m, Transform doorT)
	{
		if (arena != null || _moving || doorT == null)
		{
			return false;
		}
		Enter(m, doorT, gig: true);
		return true;
	}

	private void Enter(MissionDef m, Transform doorT, bool gig)
	{
		if (arena != null || _moving || doorT == null)
		{
			return;
		}
		CityPlayerController controller = LocalPlayer.Controller;
		if (controller == null)
		{
			return;
		}
		CityPlayerDriver component = controller.GetComponent<CityPlayerDriver>();
		if (component != null && component.InVehicle)
		{
			return;
		}
		Transform d = ((doorT.parent != null) ? doorT.parent : doorT);
		Vector3 outside = WayOut(d, controller.gameObject);
		Quaternion outRot = Quaternion.LookRotation(Flat(d.forward), Vector3.up);
		Facility f = ((m.door == DoorKind.Hospital) ? Hospital() : ((m.door == DoorKind.Hotel) ? Hotel() : null));
		_moving = true;
		ScreenFade.Run(0.6f, 0.4f, 0.9f, delegate
		{
			try
			{
				Vector3 above = ((f != null) ? f.door : d.position);
				Vector3 outward = ((f != null) ? f.outward : d.forward);
				arena = StoryArenas.Build(m, above, outward, outside, outRot, f?.name);
				if (arena != null)
				{
					_m = m;
					_gig = gig;
					_follower = false;
					_sameStory = false;
					_crewDone = false;
					_crewEndPending = null;
					_sentAny = false;
					_token = NewToken();
					_spec = new CrewMissionSpec
					{
						token = _token,
						gig = gig,
						missionId = (gig ? "" : m.id),
						zone = (int)m.zone,
						seed = m.gigSeed,
						level = m.level,
						above = above,
						outward = outward,
						exit = outside,
						exitRot = outRot,
						facility = (f?.name ?? ""),
						doorPos = d.position,
						doorForward = Flat(d.forward),
						title = m.title,
						color = m.color
					};
					BountyHunters.LocalSpace = _token;
					LocalPlayer.Controller.Teleport(arena.spawn, arena.spawnRot);
					_prevDeath = PlayerHealth.DeathHandler;
					PlayerHealth.DeathHandler = OnDeath;
					Downed.ArenaGiveUp = GiveUp;
					_finale = false;
					_allDone = false;
					_step = 0;
					_stepStarted = false;
					WireArena();
					Debug.Log("[Story] Entered mission " + m.number + " (" + m.id + ", arena " + arena.id + ")");
					if (arena.interior)
					{
						HideRain(hide: true);
					}
					if (m.onEnter != null)
					{
						StoryMissions.Say(m.onEnter, m.Kicker, m.color);
					}
					StoryMissions.RaiseOpened(_spec);
				}
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}, m.caption ?? m.title.ToUpperInvariant(), delegate
		{
			_moving = false;
		});
	}

	private static int NewToken()
	{
		lock (TokenRng)
		{
			int num;
			do
			{
				num = TokenRng.Next(1, int.MaxValue);
			}
			while (num == 0);
			return num;
		}
	}

	internal bool CanJoin(out string why)
	{
		why = null;
		if (arena != null || _moving)
		{
			why = "You're already in a mission.";
			return false;
		}
		CityPlayerController controller = LocalPlayer.Controller;
		PlayerHealth health = LocalPlayer.Health;
		if (controller == null || health == null)
		{
			why = "Not in the city.";
			return false;
		}
		if (!health.IsAlive || Downed.IsDown)
		{
			why = "You're down.";
			return false;
		}
		CityPlayerDriver component = controller.GetComponent<CityPlayerDriver>();
		if (component != null && component.InVehicle)
		{
			why = "Get out of the car first.";
			return false;
		}
		if (Tutorial.Running || IntroCinematic.Playing || StoryFinale.Choosing || ScreenFade.Busy || MemoryChooser.IsOpen)
		{
			why = "Not right now.";
			return false;
		}
		return true;
	}

	internal bool JoinCrew(CrewMissionSpec spec, CrewMissionStatus? status)
	{
		if (spec == null || spec.token == 0)
		{
			return false;
		}
		if (!CanJoin(out var why))
		{
			if (why != null)
			{
				HUDMessages.Show("Can't join the crew's mission: " + why, HUDTheme.Warn);
			}
			return false;
		}
		MissionDef m;
		if (spec.gig)
		{
			m = StoryGigs.Make((ZoneId)spec.zone, spec.seed, spec.level);
		}
		else
		{
			int num = StoryMissionList.IndexOf(spec.missionId);
			m = ((num >= 0) ? StoryMissionList.Get(num) : null);
		}
		if (m == null)
		{
			Debug.LogWarning("[Story] Crew mission " + spec.missionId + " isn't in this build.");
			return false;
		}
		_moving = true;
		ScreenFade.Run(0.6f, 0.4f, 0.9f, delegate
		{
			try
			{
				arena = StoryArenas.Build(m, spec.above, spec.outward, spec.exit, spec.exitRot, string.IsNullOrEmpty(spec.facility) ? null : spec.facility);
				if (arena != null)
				{
					_m = m;
					_gig = spec.gig;
					_follower = true;
					_spec = spec;
					_token = spec.token;
					int num2 = (spec.gig ? (-1) : StoryMissionList.IndexOf(m.id));
					_sameStory = !spec.gig && !m.finale && num2 >= 0 && num2 == StoryMissions.Index && StoryState.TutorialDone;
					_crewDone = false;
					_crewEndPending = null;
					_builtStep = -1;
					_crew = new CrewMissionStatus
					{
						token = spec.token,
						objective = ""
					};
					_finale = false;
					_allDone = false;
					_step = 0;
					_stepStarted = false;
					BountyHunters.LocalSpace = _token;
					Vector3 vector = arena.spawnRot * Vector3.right * ((TokenRng.Next(2) == 0) ? (-1.3f) : 1.3f);
					LocalPlayer.Controller.Teleport(arena.spawn + vector, arena.spawnRot);
					_prevDeath = PlayerHealth.DeathHandler;
					PlayerHealth.DeathHandler = OnDeath;
					Downed.ArenaGiveUp = GiveUp;
					WireArena();
					Debug.Log("[Story] Joined " + spec.ownerName + "'s " + (spec.gig ? "gig" : ("mission " + m.number)) + " (" + m.id + ", arena " + arena.id + ")" + (_sameStory ? " (counts for us)" : ""));
					if (arena.interior)
					{
						HideRain(hide: true);
					}
					if (m.onEnter != null)
					{
						StoryMissions.Say(m.onEnter, Kicker, m.color);
					}
					HUDMessages.Show(_sameStory ? "Crew mission: it's your mission too, it counts for you." : ("Crew " + (spec.gig ? "gig" : "mission") + ": " + m.title + ". Everyone inside gets paid."), m.color);
					if (status.HasValue)
					{
						ApplyCrew(status.Value, catchingUp: true);
					}
				}
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}, "CREW  //  " + (m.caption ?? m.title.ToUpperInvariant()), delegate
		{
			_moving = false;
		});
		return true;
	}

	internal void ApplyCrew(CrewMissionStatus s, bool catchingUp)
	{
		if (!_follower || arena == null || _m == null || s.token != _token)
		{
			return;
		}
		CrewMissionStatus crew = _crew;
		_crew = s;
		for (int i = Mathf.Max(0, crew.step); i < Mathf.Min(s.step, _m.steps.Count); i++)
		{
			MissionStep missionStep = _m.steps[i];
			if (_sameStory && missionStep.chips != null)
			{
				string[] chips = missionStep.chips;
				for (int j = 0; j < chips.Length; j++)
				{
					StoryMissions.GiveChip(chips[j]);
				}
			}
			if (!catchingUp && missionStep.onDone != null && missionStep.onDone.Length != 0)
			{
				StoryMissions.Say(missionStep.onDone, Kicker, _m.color);
			}
			if (missionStep.kind == StepKind.Use && arena.reveal != null && _m.arena == ArenaKind.Penthouse)
			{
				arena.reveal.SetActive(value: true);
			}
		}
		if (s.step != _step || s.stepStarted != _stepStarted)
		{
			_step = s.step;
			_stepStarted = s.stepStarted;
			if (_stepStarted && _builtStep != _step)
			{
				_builtStep = _step;
				MissionStep step = Step;
				if (step != null)
				{
					if (!catchingUp && step.onStart != null && step.onStart.Length != 0)
					{
						StoryMissions.Say(step.onStart, Kicker, _m.color);
					}
					if (step.kind == StepKind.Use)
					{
						_useProp = UseProp(step);
					}
					else if (step.kind == StepKind.Multi)
					{
						BuildMulti(step);
					}
					else if (step.kind == StepKind.Wave && !catchingUp)
					{
						HUDMessages.Show("More of them are coming in.", HUDTheme.Hot);
					}
				}
			}
		}
		for (int k = 0; k < _props.Count && k < 31; k++)
		{
			StoryProp storyProp = _props[k];
			if (!(storyProp == null) && (s.used & (1 << k)) != 0 && !_used.Contains(storyProp))
			{
				_used.Add(storyProp);
				StoryProps.MarkUsed(storyProp);
			}
		}
		if (s.allDone && !_crewDone)
		{
			_crewDone = true;
			_allDone = true;
			DeviceSounds.Success();
			HUDMessages.Show("Crew objectives complete. Head for the exit" + (_sameStory ? ": this mission counts for you." : " to get paid."), _m.color);
		}
		if (s.finale && !crew.finale)
		{
			HUDMessages.Show("She stops fighting. It's " + (string.IsNullOrEmpty(_spec?.ownerName) ? "your crewmate" : _spec.ownerName) + "'s choice now.", new Color(1f, 0.55f, 0.8f));
		}
	}

	internal void CrewEnded(int token, bool complete)
	{
		if (_follower && arena != null && token == _token)
		{
			if (_moving)
			{
				_crewEndPending = complete;
				return;
			}
			HUDMessages.Show((complete || _crewDone) ? "The crew's job is done: back to the street." : ((string.IsNullOrEmpty(_spec?.ownerName) ? "Your crewmate" : _spec.ownerName) + " left the mission: back to the street."), HUDTheme.Accent);
			ExitArena(complete || _crewDone);
		}
	}

	internal void CrewUse(int token, int step, int prop)
	{
		if (_follower || arena == null || token != _token || step != _step || !_stepStarted || _allDone)
		{
			return;
		}
		MissionStep step2 = Step;
		if (step2 != null)
		{
			if (step2.kind == StepKind.Use)
			{
				_useProp?.Interact();
			}
			else if (step2.kind == StepKind.Multi && prop >= 0 && prop < _props.Count)
			{
				_props[prop]?.Interact();
			}
		}
	}

	internal CrewMissionStatus OwnStatusNow()
	{
		int num = 0;
		for (int i = 0; i < _props.Count && i < 31; i++)
		{
			if (_props[i] != null && _used.Contains(_props[i]))
			{
				num |= 1 << i;
			}
		}
		return new CrewMissionStatus
		{
			token = _token,
			step = _step,
			stepStarted = _stepStarted,
			allDone = _allDone,
			finale = _finale,
			used = num,
			objective = ArenaObjective()
		};
	}

	private void SendCrewStatus()
	{
		if (!_follower && _token != 0)
		{
			CrewMissionStatus crewMissionStatus = OwnStatusNow();
			if (!_sentAny || !crewMissionStatus.SameAs(_sent))
			{
				_sent = crewMissionStatus;
				_sentAny = true;
				StoryMissions.RaiseProgress(crewMissionStatus);
			}
		}
	}

	private int CrewHere()
	{
		return StoryMissions.Crew(_token);
	}

	private static int CrewScaled(int count, int crew)
	{
		return count + Mathf.RoundToInt((float)count * 0.35f * (float)(Mathf.Max(1, crew) - 1));
	}

	private void TopUpForCrew(MissionStep s)
	{
		int num = CrewHere();
		if (num > _stepCrew)
		{
			int num2 = CrewScaled(s.count, num) - CrewScaled(s.count, _stepCrew);
			_stepCrew = num;
			if (num2 > 0 && AliveCount() != 0)
			{
				SpawnGroup(s.faction, num2, (arena.waveSpots.Count > 0) ? arena.waveSpots : arena.enemySpots, wave: true);
			}
		}
	}

	private void GiveUp()
	{
		if (arena != null)
		{
			HUDMessages.Show(_follower ? "You were dragged out of the crew's mission. They carry on without you." : "Mission failed: you were dragged back out. Try again when you're ready.", HUDTheme.Hot);
			StartCoroutine(PullOut());
		}
	}

	private List<BountyTarget> Copies()
	{
		if (Time.time < _nextCopyScan)
		{
			return _copies;
		}
		_nextCopyScan = Time.time + 0.5f;
		_copies.Clear();
		BountyTarget[] array = UnityEngine.Object.FindObjectsByType<BountyTarget>();
		foreach (BountyTarget bountyTarget in array)
		{
			if (bountyTarget != null && bountyTarget.IsRemote && bountyTarget.Space == _token && bountyTarget.Space != 0)
			{
				_copies.Add(bountyTarget);
			}
		}
		return _copies;
	}

	private void WireArena()
	{
		if (arena.exitDoor != null)
		{
			arena.exitDoor.prompt = delegate
			{
				if (!_follower)
				{
					if (!_allDone)
					{
						return "Leave (the mission isn't done)";
					}
					return "Leave";
				}
				return (!_crewDone) ? "Leave the crew (you won't get paid)" : "Leave (job done)";
			};
			arena.exitDoor.use = delegate
			{
				ExitArena(_follower ? _crewDone : _allDone);
			};
			arena.exitDoor.available = () => !_finale && (!_follower || !_crew.finale);
		}
		if (arena.loot != null)
		{
			arena.loot.available = () => false;
			arena.loot.prompt = () => "";
		}
	}

	internal void ExitArena(bool complete, Action then = null, float healthFraction = -1f)
	{
		if (arena == null || _moving)
		{
			return;
		}
		_moving = true;
		StoryArena a = arena;
		MissionDef m = _m;
		bool gig = _gig;
		bool follower = _follower;
		bool same = _sameStory;
		if (!follower)
		{
			StoryMissions.RaiseClosed(_token, complete);
		}
		ScreenFade.Run(0.6f, 0.3f, 0.9f, delegate
		{
			try
			{
				PlayerHealth health = LocalPlayer.Health;
				if (health != null && !health.IsAlive)
				{
					health.ReviveAt(a.exit, a.exitRot, health.Max * Mathf.Clamp(healthFraction, 0.2f, 1f));
				}
				else
				{
					LocalPlayer.Controller?.Teleport(a.exit, a.exitRot);
				}
				DropArenaLines(complete);
				TearDown();
				if (complete && m != null)
				{
					if (follower)
					{
						CrewReward(m, gig, same);
					}
					else if (gig)
					{
						StoryGigs.Completed(m);
					}
					else
					{
						Complete(m);
					}
				}
				then?.Invoke();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}, null, delegate
		{
			_moving = false;
		});
	}

	private void CrewReward(MissionDef m, bool gig, bool sameStory)
	{
		if (gig)
		{
			StoryGigs.CrewCompleted(m);
			return;
		}
		if (sameStory && m == StoryMissions.Mission)
		{
			Complete(m);
			return;
		}
		long xp = m.Xp;
		if (xp > 0)
		{
			PlayerProgress.AddXp(xp, "Crew: " + m.title);
		}
		if (m.cash > 0)
		{
			NetAccount current = NetAccounts.Current;
			if (current != null)
			{
				Bank.Deposit(current, m.cash, "Crew job // " + m.title);
				HscDebt.WorkPaid(current, m.cash, DebtSource.Mission, "Crew mission: " + m.title);
			}
		}
		HUDFeed.Post("CREW MISSION COMPLETE", m.title + "  //  +" + xp.ToString("N0") + " XP" + ((m.cash > 0) ? ("  //  $" + m.cash.ToString("N0")) : ""), new Color(1f, 0.38f, 0.5f));
		if (GameFlow.InGame)
		{
			GameFlow.Save(manual: false);
		}
	}

	internal void TearDown()
	{
		foreach (BountyTarget enemy in _enemies)
		{
			if (enemy != null)
			{
				UnityEngine.Object.Destroy(enemy.gameObject);
			}
		}
		_enemies.Clear();
		if (_boss != null)
		{
			UnityEngine.Object.Destroy(_boss.gameObject);
		}
		_boss = null;
		_props.Clear();
		_used.Clear();
		_useProp = null;
		BountyHUD.Featured = null;
		if (arena != null && arena.root != null)
		{
			UnityEngine.Object.Destroy(arena.root.gameObject);
		}
		arena = null;
		_m = null;
		_gig = false;
		HideRain(hide: false);
		if (PlayerHealth.DeathHandler == new Func<PlayerHealth, bool>(OnDeath))
		{
			PlayerHealth.DeathHandler = _prevDeath;
		}
		_prevDeath = null;
		_finale = false;
		FinaleGuardAbility.Yielded -= OnYield;
		if (BountyHunters.LocalSpace == _token)
		{
			BountyHunters.LocalSpace = 0;
		}
		if (Downed.ArenaGiveUp == new Action(GiveUp))
		{
			Downed.ArenaGiveUp = null;
		}
		_token = 0;
		_spec = null;
		_follower = false;
		_sameStory = false;
		_crewDone = false;
		_crewEndPending = null;
		_builtStep = -1;
		_crew = default(CrewMissionStatus);
		_sentAny = false;
		_copies.Clear();
	}

	private void Complete(MissionDef m)
	{
		long xp = m.Xp;
		if (xp > 0)
		{
			PlayerProgress.AddXp(xp, "Story: " + m.title);
		}
		if (m.cash > 0)
		{
			NetAccount current = NetAccounts.Current;
			if (current != null)
			{
				Bank.Deposit(current, m.cash, PayMemo(m));
				HscDebt.WorkPaid(current, m.cash, DebtSource.Mission, "Mission: " + m.title);
			}
		}
		if (m.items != null)
		{
			string[] items = m.items;
			foreach (string text in items)
			{
				ItemDefinition itemDefinition = SaveSystem.FindItem(text);
				if (itemDefinition != null)
				{
					StoryMissions.GiveItem(itemDefinition, 1);
					HUDFeed.Post("REWARD", itemDefinition.DisplayName, m.color);
				}
				else
				{
					Debug.LogWarning("[Story] Reward item " + text + " is missing.");
				}
			}
		}
		HUDFeed.Post("MISSION COMPLETE", m.title + "  //  +" + xp.ToString("N0") + " XP" + ((m.cash > 0) ? ("  //  $" + m.cash.ToString("N0")) : ""), new Color(1f, 0.38f, 0.5f));
		if (m.onComplete != null)
		{
			StoryMissions.Say(m.onComplete, m.Kicker, m.color);
		}
		StoryMissions.SetMission(m.number, active: false);
		MissionDef mission = StoryMissions.Mission;
		if (mission != null && !StoryMissions.LevelOk(mission))
		{
			HUDMessages.Show("Next mission at level " + mission.level + ". Hunt bounties or take HSC gigs to get there.", HUDTheme.Accent);
		}
		if (GameFlow.InGame)
		{
			GameFlow.Save(manual: false);
		}
	}

	private static string PayMemo(MissionDef m)
	{
		return m.giver switch
		{
			Giver.Collector => "HSC // contract: " + m.title, 
			Giver.Kalisky => "HSC Medical // services: " + m.title, 
			Giver.Reyes => "Helix PD // bounty: " + m.title, 
			Giver.Juno => "Juno // the block chipped in", 
			Giver.Unknown => "Untraceable transfer", 
			_ => "Found: " + m.title, 
		};
	}

	private bool OnDeath(PlayerHealth hp)
	{
		if (hp == null || hp.gameObject != CityPlayerSpawner.Player || arena == null)
		{
			if (_prevDeath != null)
			{
				return _prevDeath(hp);
			}
			return false;
		}
		if (_finale)
		{
			return true;
		}
		if (CrewHere() > 1 && Downed.HandleDeath(hp))
		{
			return true;
		}
		GiveUp();
		return true;
	}

	private IEnumerator PullOut()
	{
		float wait = 0f;
		while (_moving && wait < 5f)
		{
			wait += Time.unscaledDeltaTime;
			yield return null;
		}
		_moving = false;
		yield return new WaitForSeconds(0.8f);
		ExitArena(complete: false, null, 0.35f);
	}

	private void HideRain(bool hide)
	{
		if (hide)
		{
			foreach (CityRain item in new List<CityRain>(CityRain.All))
			{
				if (item != null && item.gameObject.activeSelf)
				{
					item.gameObject.SetActive(value: false);
					_hiddenRain.Add(item.gameObject);
				}
			}
			return;
		}
		foreach (GameObject item2 in _hiddenRain)
		{
			if (item2 != null)
			{
				item2.SetActive(value: true);
			}
		}
		_hiddenRain.Clear();
	}

	private void TickArena()
	{
		GameObject player = CityPlayerSpawner.Player;
		if (player != null && !_moving && player.transform.position.y < arena.floorY - 12f)
		{
			LocalPlayer.Controller?.Teleport(arena.spawn, arena.spawnRot);
		}
		if (arena.interior && Time.frameCount % 15 == 0)
		{
			HideRain(hide: true);
		}
		if (_follower)
		{
			if (!_moving && _crewEndPending.HasValue)
			{
				bool value = _crewEndPending.Value;
				_crewEndPending = null;
				CrewEnded(_token, value);
			}
			return;
		}
		SendCrewStatus();
		if (_moving || _allDone || _finale)
		{
			return;
		}
		MissionStep step = Step;
		if (step == null)
		{
			FinishMission();
			return;
		}
		if (!_stepStarted)
		{
			StartStep(step);
			return;
		}
		switch (step.kind)
		{
		case StepKind.Kill:
		case StepKind.Wave:
			TopUpForCrew(step);
			if (AliveCount() == 0)
			{
				StepDone(step);
			}
			break;
		case StepKind.Boss:
			TickBoss(step);
			break;
		case StepKind.Survive:
			TickSurvive(step);
			break;
		case StepKind.Use:
		case StepKind.Multi:
			break;
		}
	}

	private void StartStep(MissionStep s)
	{
		_stepStarted = true;
		_stepBase = DeadCount();
		_stepTotal = 0;
		_stepCrew = CrewHere();
		_room = ((s.kind == StepKind.Survive) ? (4 + Mathf.Min(3, _m.level / 10)) : Mathf.Max(0, s.count));
		if (s.onStart != null && s.onStart.Length != 0)
		{
			StoryMissions.Say(s.onStart, _m.Kicker, _m.color);
		}
		switch (s.kind)
		{
		case StepKind.Kill:
			SpawnGroup(s.faction, CrewScaled(s.count, _stepCrew), (arena.enemySpots.Count > 0) ? arena.enemySpots : arena.waveSpots, wave: false);
			break;
		case StepKind.Wave:
			SpawnGroup(s.faction, CrewScaled(s.count, _stepCrew), (arena.waveSpots.Count > 0) ? arena.waveSpots : arena.enemySpots, wave: true);
			HUDMessages.Show("More of them are coming in.", HUDTheme.Hot);
			break;
		case StepKind.Boss:
		{
			BountyDefinition bountyDefinition = StoryEnemies.Boss(s.boss, _m.level);
			Vector3 world = ((arena.bossSpot != Vector3.zero) ? arena.bossSpot : ((arena.enemySpots.Count > 0) ? arena.enemySpots[0] : (arena.spawn + arena.spawnRot * Vector3.forward * 8f)));
			world = StoryArenas.FreeSpot(arena, world, 0.7f);
			_boss = BountyTarget.Create(bountyDefinition, world, Quaternion.LookRotation(Flat(arena.spawn - world), Vector3.up), _token, CrewHere);
			_bossYielded = false;
			BountyHUD.Featured = _boss;
			_nextHolo = Time.time + 6f;
			if (_m.finale || s.yieldMessage != null)
			{
				FinaleGuardAbility.Yielded -= OnYield;
				FinaleGuardAbility.Yielded += OnYield;
			}
			if (!_m.finale)
			{
				HUDMessages.Show(bountyDefinition.subjectName + (string.IsNullOrEmpty(bountyDefinition.alias) ? "" : (", " + bountyDefinition.alias + ".")), HUDTheme.Hot);
			}
			break;
		}
		case StepKind.Use:
			_useProp = UseProp(s);
			break;
		case StepKind.Multi:
			BuildMulti(s);
			break;
		case StepKind.Survive:
			_surviveEnd = Time.time + s.seconds;
			_nextWave = Time.time + 1.5f;
			break;
		}
	}

	private void StepDone(MissionStep s)
	{
		if (s.chips != null)
		{
			string[] chips = s.chips;
			for (int i = 0; i < chips.Length; i++)
			{
				StoryMissions.GiveChip(chips[i]);
			}
		}
		if (s.onDone != null && s.onDone.Length != 0)
		{
			StoryMissions.Say(s.onDone, _m.Kicker, _m.color);
		}
		if (s.kind == StepKind.Boss)
		{
			BountyHUD.Featured = null;
		}
		_step++;
		_stepStarted = false;
		if (Step == null)
		{
			FinishMission();
		}
	}

	private void FinishMission()
	{
		if (!_allDone)
		{
			_allDone = true;
			DeviceSounds.Success();
			HUDMessages.Show("Mission objectives complete. Head for the exit.", (_m != null) ? _m.color : HUDTheme.Accent);
		}
	}

	private void SpawnGroup(Faction f, int count, List<Vector3> spots, bool wave)
	{
		if (spots == null || spots.Count == 0)
		{
			spots = new List<Vector3> { arena.spawn + arena.spawnRot * Vector3.forward * 8f };
		}
		for (int i = 0; i < count; i++)
		{
			Vector3 at = spots[i % spots.Count];
			int num = i / spots.Count;
			if (num > 0)
			{
				float f2 = (float)i * 137.5f * (MathF.PI / 180f);
				at += new Vector3(Mathf.Cos(f2), 0f, Mathf.Sin(f2)) * (0.9f + 0.5f * (float)num);
			}
			Spawn(StoryEnemies.Grunt(f, _m.level, _enemies.Count + i, _room), at);
		}
		_stepTotal += count;
		if (wave && spots.Count > 0)
		{
			BountyFX.Sound(BountyFX.Thud, spots[0], 1f, 2.2f);
		}
	}

	private BountyTarget Spawn(BountyDefinition def, Vector3 at)
	{
		at = StoryArenas.FreeSpot(arena, at);
		Vector3 forward = Flat(((arena != null) ? arena.spawn : at) - at);
		BountyTarget bountyTarget = BountyTarget.Create(def, at, Quaternion.LookRotation(forward, Vector3.up), _token, CrewHere);
		_enemies.Add(bountyTarget);
		return bountyTarget;
	}

	private int AliveCount()
	{
		int num = 0;
		foreach (BountyTarget enemy in _enemies)
		{
			if (enemy != null && enemy.IsAlive)
			{
				num++;
			}
		}
		return num;
	}

	private int DeadCount()
	{
		int num = 0;
		foreach (BountyTarget enemy in _enemies)
		{
			if (enemy != null && !enemy.IsAlive)
			{
				num++;
			}
		}
		return num;
	}

	private void TickBoss(MissionStep s)
	{
		if (_boss == null)
		{
			StepDone(s);
		}
		else if (_boss.IsAlive && !FinaleGuardAbility.HasYielded(_boss))
		{
			if (!(s.boss == "ronin") || !(Time.time >= _nextHolo))
			{
				return;
			}
			_nextHolo = Time.time + 11f;
			if (CountFaction("storyhologram") < 3)
			{
				for (int i = 0; i < 2; i++)
				{
					Vector3 vector = _boss.transform.position + Quaternion.Euler(0f, (float)i * 180f + UnityEngine.Random.Range(-40f, 40f), 0f) * Vector3.right * 2.5f;
					BountyDefinition bountyDefinition = StoryEnemies.Grunt(Faction.Hologram, _m.level, i);
					bountyDefinition.maxHealth = HologramHealth();
					Spawn(bountyDefinition, vector);
					BountyFX.Sound(BountyFX.Thud, vector, 0.6f, 2.6f);
				}
			}
		}
		else
		{
			if (_m.finale)
			{
				return;
			}
			if (!_bossYielded && FinaleGuardAbility.HasYielded(_boss))
			{
				_bossYielded = true;
				_yieldAt = Time.time;
				_boss.Stun(60f);
				if (!string.IsNullOrEmpty(s.yieldMessage))
				{
					HUDMessages.Show(s.yieldMessage, new Color(1f, 0.85f, 0.6f));
				}
				foreach (BountyTarget enemy in _enemies)
				{
					if (enemy != null && enemy.IsAlive)
					{
						enemy.Stun(60f);
					}
				}
			}
			if (_bossYielded && Time.time < _yieldAt + 2.5f)
			{
				return;
			}
			foreach (BountyTarget enemy2 in _enemies)
			{
				if (enemy2 != null && enemy2.IsAlive && enemy2.Definition != null && enemy2.Definition.bountyId == "storyhologram")
				{
					UnityEngine.Object.Destroy(enemy2.gameObject);
				}
			}
			if (_bossYielded && _boss != null)
			{
				UnityEngine.Object.Destroy(_boss.gameObject);
			}
			_boss = null;
			StepDone(s);
		}
	}

	private int CountFaction(string id)
	{
		int num = 0;
		foreach (BountyTarget enemy in _enemies)
		{
			if (enemy != null && enemy.IsAlive && enemy.Definition != null && enemy.Definition.bountyId == id)
			{
				num++;
			}
		}
		return num;
	}

	private static float HologramHealth()
	{
		float num = 25f;
		PlayerInventory local = PlayerInventory.Local;
		WeaponDefinition weaponDefinition = ((local != null && local.SelectedStack != null) ? (local.SelectedStack.Item as WeaponDefinition) : null);
		if (weaponDefinition != null)
		{
			num = Mathf.Max(5f, weaponDefinition.damage * (float)Mathf.Max(1, weaponDefinition.pellets) * 0.7f);
		}
		return num * 5f;
	}

	private void TickSurvive(MissionStep s)
	{
		if (Time.time < _surviveEnd)
		{
			if (Time.time >= _nextWave)
			{
				int num = AliveCount();
				int num2 = CrewHere() - 1;
				int num3 = 4 + Mathf.Min(3, _m.level / 10) + num2 * 2;
				int num4 = Mathf.Min(2 + _m.level / 12 + num2, num3 - num);
				if (num4 > 0)
				{
					SpawnGroup(s.faction, num4, (arena.waveSpots.Count > 0) ? arena.waveSpots : arena.enemySpots, wave: true);
				}
				_nextWave = Time.time + Mathf.Lerp(11f, 8f, Mathf.InverseLerp(1f, 30f, _m.level));
			}
		}
		else if (AliveCount() == 0)
		{
			StepDone(s);
		}
	}

	private StoryProp UseProp(MissionStep s)
	{
		StoryProp p = arena.loot;
		if (p == null)
		{
			p = StoryArenas.PlaceProp(arena, s.prop, StoryArenas.UsePose(arena), out var _);
		}
		MissionStep step = s;
		p.available = () => Step == step && _stepStarted;
		p.prompt = () => step.prompt;
		p.use = delegate
		{
			if (Step == step)
			{
				if (_follower)
				{
					RequestUse(0, p, markNow: false);
				}
				else
				{
					DeviceSounds.Success();
					StoryProps.MarkUsed(p);
					if (arena.reveal != null && _m.arena == ArenaKind.Penthouse)
					{
						arena.reveal.SetActive(value: true);
					}
					StepDone(step);
				}
			}
		};
		return p;
	}

	private void BuildMulti(MissionStep s)
	{
		_props.Clear();
		_used.Clear();
		int n = Mathf.Max(1, s.count);
		MissionStep step = s;
		for (int i = 0; i < n; i++)
		{
			GameObject root;
			StoryProp p = StoryArenas.PlaceProp(arena, s.prop, StoryArenas.MultiPose(arena, i), out root);
			int index = i;
			p.available = () => Step == step && _stepStarted && !_used.Contains(p);
			p.prompt = () => step.prompt + " (" + (_used.Count + 1) + " / " + n + ")";
			p.use = delegate
			{
				if (Step == step && !_used.Contains(p))
				{
					if (_follower)
					{
						RequestUse(index, p, markNow: true);
					}
					else
					{
						_used.Add(p);
						StoryProps.MarkUsed(p);
						DeviceSounds.Click();
						if (_used.Count >= n)
						{
							StepDone(step);
						}
					}
				}
			};
			_props.Add(p);
		}
	}

	private void RequestUse(int index, StoryProp p, bool markNow)
	{
		StoryMissions.RaiseUse(_token, _step, index);
		DeviceSounds.Click();
		if (markNow && p != null && _used.Add(p))
		{
			StoryProps.MarkUsed(p);
		}
	}

	private string ArenaObjective()
	{
		if (_m == null)
		{
			return "";
		}
		if (_follower)
		{
			if (_crewDone)
			{
				return "Leave: back out the way you came" + (_sameStory ? "" : " (you get paid on the way out)");
			}
			object obj;
			if (!_crew.finale)
			{
				obj = _crew.objective;
				if (obj == null)
				{
					return "";
				}
			}
			else
			{
				obj = "";
			}
			return (string)obj;
		}
		if (_finale)
		{
			return "";
		}
		if (_allDone)
		{
			return "Leave: " + ((arena.exitDoor != null) ? "back out the way you came" : "the mission is done");
		}
		MissionStep step = Step;
		if (step == null)
		{
			return "";
		}
		switch (step.kind)
		{
		case StepKind.Kill:
		case StepKind.Wave:
		{
			int num2 = Mathf.Clamp(DeadCount() - _stepBase, 0, Mathf.Max(1, _stepTotal));
			return step.text + " (" + num2 + " / " + Mathf.Max(_stepTotal, step.count) + ")";
		}
		case StepKind.Boss:
			return step.text;
		case StepKind.Use:
			return step.text;
		case StepKind.Multi:
			return step.text + " (" + _used.Count + " / " + Mathf.Max(1, step.count) + ")";
		case StepKind.Survive:
		{
			float num = _surviveEnd - Time.time;
			if (num > 0f)
			{
				return step.text + " (" + Mathf.FloorToInt(num / 60f) + ":" + Mathf.FloorToInt(num % 60f).ToString("00") + ")";
			}
			return "Finish off the rest (" + AliveCount() + " left)";
		}
		default:
			return step.text;
		}
	}

	private Vector3? ArenaTarget()
	{
		if (arena == null || _m == null)
		{
			return null;
		}
		if (_allDone && arena.exitDoor != null)
		{
			return arena.exitDoor.transform.position;
		}
		MissionStep step = Step;
		if (step != null && step.kind == StepKind.Use && _useProp != null)
		{
			return _useProp.transform.position;
		}
		if (step != null && step.kind == StepKind.Multi)
		{
			Vector3 position = LocalPlayer.Position;
			StoryProp storyProp = null;
			float num = float.MaxValue;
			foreach (StoryProp prop in _props)
			{
				if (!(prop == null) && !_used.Contains(prop))
				{
					float sqrMagnitude = (prop.transform.position - position).sqrMagnitude;
					if (sqrMagnitude < num)
					{
						num = sqrMagnitude;
						storyProp = prop;
					}
				}
			}
			if (storyProp != null)
			{
				return storyProp.transform.position;
			}
		}
		if (_follower)
		{
			Vector3 position2 = LocalPlayer.Position;
			BountyTarget bountyTarget = null;
			float num2 = float.MaxValue;
			foreach (BountyTarget item in Copies())
			{
				if (!(item == null) && item.IsAlive)
				{
					if (item.Definition != null && item.Definition.threat >= ThreatLevel.High)
					{
						return item.transform.position;
					}
					float sqrMagnitude2 = (item.transform.position - position2).sqrMagnitude;
					if (sqrMagnitude2 < num2)
					{
						num2 = sqrMagnitude2;
						bountyTarget = item;
					}
				}
			}
			if (!(bountyTarget != null))
			{
				return null;
			}
			return bountyTarget.transform.position;
		}
		if (_boss != null && _boss.IsAlive)
		{
			return _boss.transform.position;
		}
		foreach (BountyTarget enemy in _enemies)
		{
			if (enemy != null && enemy.IsAlive)
			{
				return enemy.transform.position;
			}
		}
		return null;
	}

	internal bool ForceStep()
	{
		MissionStep step = Step;
		if (arena == null || step == null || _allDone || !_stepStarted || _follower)
		{
			return false;
		}
		switch (step.kind)
		{
		case StepKind.Kill:
		case StepKind.Wave:
			foreach (BountyTarget enemy in _enemies)
			{
				if (enemy != null && enemy.IsAlive)
				{
					enemy.TakeDamage(10000000f, enemy.transform.position, Vector3.forward);
				}
			}
			return true;
		case StepKind.Survive:
			_surviveEnd = Time.time;
			foreach (BountyTarget enemy2 in _enemies)
			{
				if (enemy2 != null && enemy2.IsAlive)
				{
					enemy2.TakeDamage(10000000f, enemy2.transform.position, Vector3.forward);
				}
			}
			return true;
		case StepKind.Boss:
			if (_boss != null && _boss.IsAlive)
			{
				_boss.TakeDamage((_m.finale || step.yieldMessage != null) ? (_boss.Health * 0.95f) : 10000000f, _boss.transform.position, Vector3.forward);
			}
			foreach (BountyTarget enemy3 in _enemies)
			{
				if (enemy3 != null && enemy3.IsAlive)
				{
					enemy3.TakeDamage(10000000f, enemy3.transform.position, Vector3.forward);
				}
			}
			return true;
		case StepKind.Use:
			_useProp?.Interact();
			return true;
		case StepKind.Multi:
			foreach (StoryProp item in new List<StoryProp>(_props))
			{
				item?.Interact();
			}
			return true;
		default:
			return false;
		}
	}

	private void OnYield(BountyTarget t)
	{
		if (!(t == null) && !(t != _boss) && !_finale && _m != null && _m.finale)
		{
			_finale = true;
			FinaleGuardAbility.Yielded -= OnYield;
			StartCoroutine(Finale());
		}
	}

	private IEnumerator Finale()
	{
		if (_boss != null)
		{
			_boss.Stun(60f);
		}
		HUDMessages.Show("She stops fighting.", new Color(1f, 0.55f, 0.8f));
		yield return new WaitForSeconds(1.6f);
		PlayerHealth health = LocalPlayer.Health;
		if (health != null && !health.IsAlive)
		{
			health.Revive(health.Max * 0.5f);
		}
		if (_boss != null)
		{
			UnityEngine.Object.Destroy(_boss.gameObject);
		}
		_boss = null;
		BountyHUD.Featured = null;
		StoryRadio.Stop();
		_lines.Clear();
		StoryFinale.Run((arena != null) ? arena.root : null, this);
	}

	internal void EndFinale(bool backOutside)
	{
		StoryArena storyArena = arena;
		if (!_follower && storyArena != null)
		{
			StoryMissions.RaiseClosed(_token, complete: true);
		}
		if (backOutside && storyArena != null)
		{
			LocalPlayer.Controller?.Teleport(storyArena.exit, storyArena.exitRot);
		}
		TearDown();
	}

	private void OnDestroy()
	{
		FinaleGuardAbility.Yielded -= OnYield;
		if (PlayerHealth.DeathHandler == new Func<PlayerHealth, bool>(OnDeath))
		{
			PlayerHealth.DeathHandler = _prevDeath;
		}
		HideRain(hide: false);
		if (_token != 0 && BountyHunters.LocalSpace == _token)
		{
			BountyHunters.LocalSpace = 0;
		}
		if (Downed.ArenaGiveUp == new Action(GiveUp))
		{
			Downed.ArenaGiveUp = null;
		}
	}
}
