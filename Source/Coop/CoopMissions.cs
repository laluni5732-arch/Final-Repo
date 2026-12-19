using System;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using GameMenu;
using Story;
using UnityEngine;

namespace Coop;

internal sealed class CoopMissions
{
	private sealed class Open
	{
		public CrewMissionSpec spec;

		public CrewMissionStatus? status;

		public int version;

		public GameObject beacon;
	}

	private readonly CoopSession _s;

	private readonly NetWriter _w = new NetWriter();

	private readonly Dictionary<int, Open> _open = new Dictionary<int, Open>();

	private bool _active;

	private int _announcedOwn;

	private int _appliedToken;

	private int _appliedVersion;

	private const float FollowRange = 14f;

	public CoopMissions(CoopSession s)
	{
		_s = s;
	}

	public void Begin()
	{
		End();
		_active = true;
		_announcedOwn = 0;
		_appliedToken = (_appliedVersion = 0);
		StoryMissions.CrewOpened += OnOwnOpened;
		StoryMissions.CrewProgress += OnOwnProgress;
		StoryMissions.CrewClosed += OnOwnClosed;
		StoryMissions.CrewUseRequested += OnUseRequested;
		StoryMissions.CrewCount = CountIn;
		StoryMissions.JoinCrewAt = JoinAt;
		BountyHunters.RemoteSpace = SpaceOfHunter;
	}

	public void End()
	{
		if (!_active)
		{
			return;
		}
		_active = false;
		StoryMissions.CrewOpened -= OnOwnOpened;
		StoryMissions.CrewProgress -= OnOwnProgress;
		StoryMissions.CrewClosed -= OnOwnClosed;
		StoryMissions.CrewUseRequested -= OnUseRequested;
		if (StoryMissions.CrewCount == new Func<int, int>(CountIn))
		{
			StoryMissions.CrewCount = null;
		}
		if (StoryMissions.JoinCrewAt == new Func<Vector3, string, bool>(JoinAt))
		{
			StoryMissions.JoinCrewAt = null;
		}
		if (BountyHunters.RemoteSpace == new Func<IBountyHunter, int>(SpaceOfHunter))
		{
			BountyHunters.RemoteSpace = null;
		}
		CrewMissionSpec crewSpec = StoryMissions.CrewSpec;
		if (StoryMissions.Following && crewSpec != null)
		{
			StoryMissions.CrewEnded(crewSpec.token, complete: false);
		}
		foreach (Open value in _open.Values)
		{
			RemoveBeacon(value);
		}
		_open.Clear();
	}

	public void Tick()
	{
		if (!_active)
		{
			return;
		}
		CrewMissionSpec crewMissionSpec = (StoryMissions.OwnsArena ? StoryMissions.CrewSpec : null);
		if (crewMissionSpec != null && _announcedOwn != crewMissionSpec.token)
		{
			OnOwnOpened(crewMissionSpec);
		}
		CrewMissionSpec crewMissionSpec2 = (StoryMissions.Following ? StoryMissions.CrewSpec : null);
		if (crewMissionSpec2 != null && _open.TryGetValue(crewMissionSpec2.token, out var value) && value.status.HasValue && (_appliedToken != crewMissionSpec2.token || _appliedVersion != value.version))
		{
			_appliedToken = crewMissionSpec2.token;
			_appliedVersion = value.version;
			StoryMissions.CrewStatus(value.status.Value);
		}
		bool flag = CityPlayerSpawner.Player != null && GameFlow.InGame;
		foreach (Open value2 in _open.Values)
		{
			bool flag2 = flag && value2.spec != null && value2.spec.owner != CoopSession.LocalId && CoopSession.Find(value2.spec.owner) != null;
			if (flag2 && value2.beacon == null)
			{
				BuildBeacon(value2);
			}
			else if (!flag2 && value2.beacon != null)
			{
				RemoveBeacon(value2);
			}
		}
	}

	public CrewMissionSpec SpecOf(int token)
	{
		if (token == 0 || !_open.TryGetValue(token, out var value))
		{
			return null;
		}
		return value.spec;
	}

	private static int CountIn(int token)
	{
		int num = 1;
		foreach (CoopPlayer player in CoopSession.Players)
		{
			if (!player.isLocal && player.hasState && player.space == token && token != 0)
			{
				num++;
			}
		}
		return num;
	}

	private static int SpaceOfHunter(IBountyHunter h)
	{
		if (!(h is RemotePlayer remotePlayer) || !(remotePlayer != null) || remotePlayer.Player == null)
		{
			return 0;
		}
		return remotePlayer.Player.space;
	}

	private bool JoinAt(Vector3 door, string missionId)
	{
		foreach (Open value in _open.Values)
		{
			CrewMissionSpec spec = value.spec;
			if (spec != null && !spec.gig && spec.owner != CoopSession.LocalId && !(spec.missionId != missionId))
			{
				Vector3 vector = spec.doorPos - door;
				vector.y = 0f;
				if (!(vector.sqrMagnitude > 100f))
				{
					return StoryMissions.JoinCrew(spec, value.status);
				}
			}
		}
		return false;
	}

	private void OnOwnOpened(CrewMissionSpec spec)
	{
		if (_active && spec != null)
		{
			spec.owner = CoopSession.LocalId;
			spec.ownerName = CoopProfile.Local().DisplayName;
			_announcedOwn = spec.token;
			Open open = Get(spec.token);
			open.spec = spec;
			open.status = StoryMissions.OwnStatus;
			open.version++;
			WriteOpen(spec);
			_s.SendWorld(_w, reliable: true);
			if (open.status.HasValue)
			{
				WriteStatus(open.status.Value);
				_s.SendWorld(_w, reliable: true);
			}
		}
	}

	private void OnOwnProgress(CrewMissionStatus st)
	{
		if (_active && _open.TryGetValue(st.token, out var value) && value.spec != null && value.spec.owner == CoopSession.LocalId)
		{
			value.status = st;
			value.version++;
			WriteStatus(st);
			_s.SendWorld(_w, reliable: true);
		}
	}

	private void OnOwnClosed(int token, bool complete)
	{
		if (_active)
		{
			if (_open.TryGetValue(token, out var value))
			{
				RemoveBeacon(value);
				_open.Remove(token);
			}
			if (_announcedOwn == token)
			{
				_announcedOwn = 0;
			}
			_w.Reset(Msg.MissionClose).Int(token).Bool(complete);
			_s.SendWorld(_w, reliable: true);
		}
	}

	private void OnUseRequested(int token, int step, int prop)
	{
		if (!_active || !_open.TryGetValue(token, out var value) || value.spec == null)
		{
			return;
		}
		_w.Reset(Msg.MissionUse).Int(token).Int(step)
			.Int(prop);
		if (CoopSession.IsHost)
		{
			CoopPlayer coopPlayer = CoopSession.Find(value.spec.owner);
			if (coopPlayer != null && !coopPlayer.isLocal)
			{
				_s.SendTo(coopPlayer.peer, _w, reliable: true);
			}
		}
		else
		{
			_s.SendWorld(_w, reliable: true);
		}
	}

	public static bool IsMissionMessage(Msg type)
	{
		if ((int)type >= 35)
		{
			return (int)type <= 38;
		}
		return false;
	}

	public void OnHostMessage(CoopPlayer from, Msg type, NetReader r, byte[] raw)
	{
		if (!_active)
		{
			return;
		}
		switch (type)
		{
		case Msg.MissionOpen:
		{
			CrewMissionSpec crewMissionSpec = ReadOpen(r);
			crewMissionSpec.owner = from.id;
			if (string.IsNullOrEmpty(crewMissionSpec.ownerName))
			{
				crewMissionSpec.ownerName = from.profile.DisplayName;
			}
			WriteOpen(crewMissionSpec);
			_s.RelayFrom(from.peer, _w, reliable: true);
			RemoteOpened(crewMissionSpec);
			break;
		}
		case Msg.MissionStatus:
		{
			CrewMissionStatus st = ReadStatus(r);
			if (_open.TryGetValue(st.token, out var value2) && value2.spec != null && value2.spec.owner == from.id)
			{
				_s.RelayRaw(raw, from.peer, reliable: true);
				RemoteStatus(value2, st);
			}
			break;
		}
		case Msg.MissionClose:
		{
			int num2 = r.Int();
			bool complete = r.Bool();
			if (_open.TryGetValue(num2, out var value3) && value3.spec != null && value3.spec.owner == from.id)
			{
				_s.RelayRaw(raw, from.peer, reliable: true);
				RemoteClosed(num2, complete);
			}
			break;
		}
		case Msg.MissionUse:
		{
			int num = r.Int();
			int step = r.Int();
			int prop = r.Int();
			if (!_open.TryGetValue(num, out var value) || value.spec == null)
			{
				break;
			}
			if (value.spec.owner == CoopSession.LocalId)
			{
				StoryMissions.CrewUse(num, step, prop);
				break;
			}
			CoopPlayer coopPlayer = CoopSession.Find(value.spec.owner);
			if (coopPlayer != null && !coopPlayer.isLocal && coopPlayer.peer != from.peer)
			{
				_s.SendRawTo(coopPlayer.peer, raw, reliable: true);
			}
			break;
		}
		}
	}

	public void OnClientMessage(Msg type, NetReader r)
	{
		if (!_active)
		{
			return;
		}
		switch (type)
		{
		case Msg.MissionOpen:
		{
			CrewMissionSpec crewMissionSpec = ReadOpen(r);
			if (crewMissionSpec.owner != CoopSession.LocalId)
			{
				RemoteOpened(crewMissionSpec);
			}
			break;
		}
		case Msg.MissionStatus:
		{
			CrewMissionStatus st = ReadStatus(r);
			if (_open.TryGetValue(st.token, out var value3) && value3.spec != null && value3.spec.owner != CoopSession.LocalId)
			{
				RemoteStatus(value3, st);
			}
			break;
		}
		case Msg.MissionClose:
		{
			int num2 = r.Int();
			bool complete = r.Bool();
			if (_open.TryGetValue(num2, out var value2) && value2.spec != null && value2.spec.owner != CoopSession.LocalId)
			{
				RemoteClosed(num2, complete);
			}
			break;
		}
		case Msg.MissionUse:
		{
			int num = r.Int();
			int step = r.Int();
			int prop = r.Int();
			if (_open.TryGetValue(num, out var value) && value.spec != null && value.spec.owner == CoopSession.LocalId)
			{
				StoryMissions.CrewUse(num, step, prop);
			}
			break;
		}
		}
	}

	private void RemoteOpened(CrewMissionSpec spec)
	{
		if (spec == null || spec.token == 0)
		{
			return;
		}
		Open open = Get(spec.token);
		bool num = open.spec == null;
		open.spec = spec;
		if (num)
		{
			string text = (string.IsNullOrEmpty(spec.ownerName) ? "Your crewmate" : spec.ownerName);
			string text2 = (spec.gig ? "an HSC gig" : "a mission");
			if (NearDoor(spec) && StoryMissions.CanJoinCrew)
			{
				Toast("You follow " + text + " in: " + spec.title + ".");
				StoryMissions.JoinCrew(spec, open.status);
			}
			else
			{
				Toast(text + " started " + text2 + ": " + spec.title + ". Join them at the CREW beacon on your map.");
			}
		}
	}

	private void RemoteStatus(Open o, CrewMissionStatus st)
	{
		o.status = st;
		o.version++;
		CrewMissionSpec crewMissionSpec = (StoryMissions.Following ? StoryMissions.CrewSpec : null);
		if (crewMissionSpec != null && crewMissionSpec.token == st.token)
		{
			_appliedToken = st.token;
			_appliedVersion = o.version;
			StoryMissions.CrewStatus(st);
		}
	}

	private void RemoteClosed(int token, bool complete)
	{
		if (_open.TryGetValue(token, out var value))
		{
			RemoveBeacon(value);
			_open.Remove(token);
		}
		StoryMissions.CrewEnded(token, complete);
	}

	public void SendAllTo(ulong peer)
	{
		if (!_active)
		{
			return;
		}
		CrewMissionSpec crewMissionSpec = (StoryMissions.OwnsArena ? StoryMissions.CrewSpec : null);
		if (crewMissionSpec != null)
		{
			crewMissionSpec.owner = CoopSession.LocalId;
			crewMissionSpec.ownerName = CoopProfile.Local().DisplayName;
			Open open = Get(crewMissionSpec.token);
			open.spec = crewMissionSpec;
			open.status = StoryMissions.OwnStatus;
			_announcedOwn = crewMissionSpec.token;
		}
		foreach (Open value in _open.Values)
		{
			if (value.spec != null)
			{
				WriteOpen(value.spec);
				_s.SendTo(peer, _w, reliable: true);
				if (value.status.HasValue)
				{
					WriteStatus(value.status.Value);
					_s.SendTo(peer, _w, reliable: true);
				}
			}
		}
	}

	public void OnPlayerLeft(byte id)
	{
		if (!_active)
		{
			return;
		}
		List<int> list = new List<int>();
		foreach (KeyValuePair<int, Open> item in _open)
		{
			if (item.Value.spec != null && item.Value.spec.owner == id)
			{
				list.Add(item.Key);
			}
		}
		foreach (int item2 in list)
		{
			RemoteClosed(item2, complete: false);
		}
	}

	private static bool NearDoor(CrewMissionSpec s)
	{
		if (BountyHunters.LocalSpace != 0)
		{
			return false;
		}
		GameObject player = CityPlayerSpawner.Player;
		if (player == null)
		{
			return false;
		}
		Vector3 vector = player.transform.position - s.doorPos;
		if (Mathf.Abs(vector.y) > 4f)
		{
			return false;
		}
		vector.y = 0f;
		return vector.sqrMagnitude < 196f;
	}

	private void BuildBeacon(Open o)
	{
		CrewMissionSpec spec = o.spec;
		try
		{
			Vector3 vector = ((spec.doorForward.sqrMagnitude > 0.01f) ? spec.doorForward.normalized : Vector3.forward);
			Vector3 vector2 = Vector3.Cross(Vector3.up, vector);
			Vector3 pos = spec.doorPos + vector2 * 2.2f + vector * 0.4f;
			string text = (string.IsNullOrEmpty(spec.ownerName) ? "CREWMATE" : spec.ownerName.ToUpperInvariant());
			Color color = new Color(0.35f, 1f, 0.6f);
			Transform root;
			StoryProp storyProp = StoryMissionRunner.BuildPost(pos, vector, "CREW " + (spec.gig ? "GIG" : "MISSION"), spec.title, text + " IS INSIDE", color, spec.color, out root);
			root.name = "Story Door - Crew " + spec.token;
			CrewMissionSpec spec2 = spec;
			storyProp.prompt = () => "Join " + (string.IsNullOrEmpty(spec2.ownerName) ? "your crewmate" : spec2.ownerName) + ": " + spec2.title;
			storyProp.use = delegate
			{
				if (_open.TryGetValue(spec2.token, out var value))
				{
					StoryMissions.JoinCrew(spec2, value.status);
				}
			};
			MinimapMarker.Add(root.gameObject, MinimapIcon.Diamond, color, "+", "Crew: " + spec.title, clampToEdge: true, 24f, 32).category = MapCategory.Quest;
			o.beacon = root.gameObject;
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private static void RemoveBeacon(Open o)
	{
		if (!(o.beacon == null))
		{
			o.beacon.SetActive(value: false);
			UnityEngine.Object.Destroy(o.beacon);
			o.beacon = null;
		}
	}

	private Open Get(int token)
	{
		if (!_open.TryGetValue(token, out var value))
		{
			value = (_open[token] = new Open());
		}
		return value;
	}

	private static void Toast(string text)
	{
		Debug.Log("[Coop] " + text);
		HUDMessages.Show(text, HUDTheme.Accent);
	}

	private void WriteOpen(CrewMissionSpec s)
	{
		_w.Reset(Msg.MissionOpen).Int(s.token).Byte(s.owner)
			.String(s.ownerName ?? "")
			.Bool(s.gig)
			.String(s.missionId ?? "")
			.Int(s.zone)
			.Int(s.seed)
			.Int(s.level)
			.Vec3(s.above)
			.Vec3(s.outward)
			.Vec3(s.exit)
			.Quat(s.exitRot)
			.String(s.facility ?? "")
			.Vec3(s.doorPos)
			.Vec3(s.doorForward)
			.String(s.title ?? "")
			.Color(s.color);
	}

	private static CrewMissionSpec ReadOpen(NetReader r)
	{
		return new CrewMissionSpec
		{
			token = r.Int(),
			owner = r.Byte(),
			ownerName = r.String(),
			gig = r.Bool(),
			missionId = r.String(),
			zone = r.Int(),
			seed = r.Int(),
			level = r.Int(),
			above = r.Vec3(),
			outward = r.Vec3(),
			exit = r.Vec3(),
			exitRot = r.Quat(),
			facility = r.String(),
			doorPos = r.Vec3(),
			doorForward = r.Vec3(),
			title = r.String(),
			color = r.Color()
		};
	}

	private void WriteStatus(CrewMissionStatus s)
	{
		byte v = (byte)((s.stepStarted ? 1u : 0u) | (uint)(s.allDone ? 2 : 0) | (uint)(s.finale ? 4 : 0));
		_w.Reset(Msg.MissionStatus).Int(s.token).Int(s.step)
			.Byte(v)
			.Int(s.used)
			.String(s.objective ?? "");
	}

	private static CrewMissionStatus ReadStatus(NetReader r)
	{
		CrewMissionStatus result = new CrewMissionStatus
		{
			token = r.Int(),
			step = r.Int()
		};
		byte b = r.Byte();
		result.stepStarted = (b & 1) != 0;
		result.allDone = (b & 2) != 0;
		result.finale = (b & 4) != 0;
		result.used = r.Int();
		result.objective = r.String();
		return result;
	}
}
