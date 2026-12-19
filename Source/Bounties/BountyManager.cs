using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using UnityEngine;

namespace Bounties;

public class BountyManager : MonoBehaviour
{
	public enum TrackKind
	{
		None,
		Subject,
		Body,
		Station
	}

	public enum CrewRole
	{
		Solo,
		Host,
		Guest
	}

	public enum CrewEvent : byte
	{
		Accepted = 1,
		TargetDown,
		Paid,
		Abandoned
	}

	public enum CrewAsk : byte
	{
		Accept = 1,
		Abandon,
		ProofUploaded
	}

	public struct CrewUpdate
	{
		public CrewEvent kind;

		public string bountyId;

		public string by;

		public long reward;

		public Vector3 point;

		public bool quiet;
	}

	private struct CrewEntry
	{
		public ContractState state;

		public string by;

		public long reward;

		public Vector3 point;
	}

	private static BountyManager _instance;

	private static List<BountyDefinition> _catalog;

	private static readonly Dictionary<string, BountyProofItem> Proofs = new Dictionary<string, BountyProofItem>();

	public static float PayoutMultiplier = 1f;

	public static Func<Vector3, Vector3?> NearestStation;

	private readonly Dictionary<string, BountyTarget> _live = new Dictionary<string, BountyTarget>();

	private readonly Dictionary<string, ItemPickup> _drops = new Dictionary<string, ItemPickup>();

	private BountyDefinition _tracked;

	private float _nextBodyCheck;

	public const float BodyHandOverRange = 4f;

	private static readonly Dictionary<string, CrewEntry> Crew = new Dictionary<string, CrewEntry>();

	public static Func<string> HunterName;

	public static BountyManager Instance
	{
		get
		{
			if (_instance == null && Application.isPlaying)
			{
				GameObject obj = new GameObject("HSC Bounty Network");
				_instance = obj.AddComponent<BountyManager>();
				obj.AddComponent<BountyHUD>();
				obj.AddComponent<BountyMinimapTracker>();
			}
			return _instance;
		}
	}

	public static IReadOnlyList<BountyDefinition> Catalog
	{
		get
		{
			if (_catalog == null)
			{
				_catalog = new List<BountyDefinition>(Resources.LoadAll<BountyDefinition>("Bounties"));
				_catalog.Sort((BountyDefinition a, BountyDefinition b) => (a.boardOrder == b.boardOrder) ? b.reward.CompareTo(a.reward) : a.boardOrder.CompareTo(b.boardOrder));
			}
			return _catalog;
		}
	}

	public static int ActiveContractCount
	{
		get
		{
			NetAccount current = NetAccounts.Current;
			if (current == null)
			{
				return 0;
			}
			int num = 0;
			foreach (ContractRecord contract in current.contracts)
			{
				if (contract.state == 1 || contract.state == 2)
				{
					num++;
				}
			}
			return num;
		}
	}

	public BountyDefinition Tracked
	{
		get
		{
			return _tracked;
		}
		set
		{
			_tracked = value;
			BountyManager.Changed?.Invoke();
		}
	}

	public BountyDefinition TrackedNow
	{
		get
		{
			BountyBody carriedByLocal = BountyBody.CarriedByLocal;
			if (carriedByLocal != null && carriedByLocal.Definition != null)
			{
				return carriedByLocal.Definition;
			}
			CityPlayerDriver local = CityPlayerDriver.Local;
			if (local != null && local.InVehicle && local.Vehicle != null)
			{
				foreach (BountyBody value in BountyBody.All.Values)
				{
					if (value != null && value.Mode == BodyMode.Trunk && value.Vehicle == local.Vehicle && value.Definition != null)
					{
						return value.Definition;
					}
				}
			}
			return _tracked;
		}
	}

	public static CrewRole Role { get; private set; }

	private static string MyName
	{
		get
		{
			string text = HunterName?.Invoke();
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
			NetAccount current = NetAccounts.Current;
			if (current == null || string.IsNullOrEmpty(current.displayName))
			{
				return "A hunter";
			}
			return current.displayName;
		}
	}

	public static event Action Changed;

	public static event Action<BountyDefinition, long> Paid;

	public static event Action<CrewUpdate> CrewBroadcast;

	public static event Action<CrewAsk, string> CrewRequest;

	private static void RaisePaid(BountyDefinition def, long amount)
	{
		try
		{
			BountyManager.Paid?.Invoke(def, amount);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_instance = null;
		_catalog = null;
		Proofs.Clear();
		BountyManager.Changed = null;
		BountyManager.Paid = null;
		Role = CrewRole.Solo;
		Crew.Clear();
		BountyManager.CrewBroadcast = null;
		BountyManager.CrewRequest = null;
		HunterName = null;
		PayoutMultiplier = 1f;
	}

	private static long WithBonus(long reward)
	{
		return (long)Math.Round((double)reward * (double)Mathf.Max(0f, PayoutMultiplier));
	}

	private static string BonusNote(long baseReward, long reward)
	{
		if (reward <= baseReward)
		{
			return "";
		}
		return " That includes a " + Bank.Format(reward - baseReward) + " bonus.";
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Hook()
	{
		NetAccounts.SessionChanged += delegate
		{
			if (NetAccounts.LoggedIn)
			{
				_ = Instance;
			}
		};
	}

	public static BountyDefinition Find(string id)
	{
		return ((List<BountyDefinition>)Catalog).Find((BountyDefinition d) => d.Id == id);
	}

	public static bool Accessible(BountyDefinition def)
	{
		if (def == null)
		{
			return false;
		}
		if (CityZones.LocalLevel >= def.RequiredLevel)
		{
			return true;
		}
		ContractState contractState = StateOf(def);
		if (contractState != ContractState.Active && contractState != ContractState.TargetDown)
		{
			return IsCrewOpen(def.Id);
		}
		return true;
	}

	public static bool LevelLocked(BountyDefinition def)
	{
		if (def == null || CityZones.LocalLevel >= def.RecommendedLevel)
		{
			return false;
		}
		ContractState contractState = StateOf(def);
		if (contractState != ContractState.Active && contractState != ContractState.TargetDown)
		{
			return !IsCrewOpen(def.Id);
		}
		return false;
	}

	public static string LevelLockReason(BountyDefinition def)
	{
		if (!(def == null))
		{
			return $"Level {def.RecommendedLevel} contract. You're level {CityZones.LocalLevel}: hunt lower contracts, play missions or take HSC gigs to level up.";
		}
		return "";
	}

	public static List<BountyDefinition> AccessibleCatalog()
	{
		List<BountyDefinition> list = new List<BountyDefinition>();
		foreach (BountyDefinition item in Catalog)
		{
			if (Accessible(item))
			{
				list.Add(item);
			}
		}
		return list;
	}

	public static BountyProofItem ProofItem(BountyDefinition def)
	{
		if (!Proofs.TryGetValue(def.Id, out var value) || value == null)
		{
			value = (Proofs[def.Id] = BountyProofItem.Create(def));
		}
		return value;
	}

	public static ContractRecord RecordOf(BountyDefinition def)
	{
		return NetAccounts.Current?.Contract(def.Id);
	}

	public static ContractState StateOf(BountyDefinition def)
	{
		return (ContractState)(RecordOf(def)?.state ?? 0);
	}

	public static bool CanAccept(BountyDefinition def)
	{
		switch (StateOf(def))
		{
		case ContractState.Paid:
			return def.repeatable;
		default:
			return false;
		case ContractState.None:
		case ContractState.Abandoned:
			return true;
		}
	}

	public static int ProofCount(BountyDefinition def)
	{
		PlayerInventory local = PlayerInventory.Local;
		if (!(local != null))
		{
			return 0;
		}
		return local.Count(ProofItem(def));
	}

	public static bool BodySecured(BountyDefinition def)
	{
		BountyBody bountyBody = BountyBody.Find(def);
		if (bountyBody == null)
		{
			return false;
		}
		if (bountyBody.HeldByLocal)
		{
			return true;
		}
		if (bountyBody.Mode != BodyMode.Trunk || bountyBody.Vehicle == null)
		{
			return false;
		}
		CityPlayerDriver local = CityPlayerDriver.Local;
		if (local != null && local.InVehicle)
		{
			return local.Vehicle == bountyBody.Vehicle;
		}
		return false;
	}

	public static bool ReadyForStation(BountyDefinition def)
	{
		if (def == null)
		{
			return false;
		}
		ContractState contractState = StateOf(def);
		if (contractState != ContractState.Active && contractState != ContractState.TargetDown && !IsCrewOpen(def.Id))
		{
			return false;
		}
		BountyBody bountyBody = BountyBody.Find(def);
		if (!(bountyBody != null) || !bountyBody.CarriedOnFootByLocal)
		{
			return ProofCount(def) > 0;
		}
		return true;
	}

	public static bool AwaitingTurnIn(BountyDefinition def)
	{
		if (def != null)
		{
			if (!(BountyBody.Find(def) != null))
			{
				return ProofCount(def) > 0;
			}
			return true;
		}
		return false;
	}

	private void Awake()
	{
		if (_instance != null && _instance != this)
		{
			UnityEngine.Object.Destroy(base.gameObject);
			return;
		}
		_instance = this;
		NetAccounts.SessionChanged += OnSession;
		BountyTarget.Killed += OnKilled;
		OnSession();
	}

	private void Update()
	{
		if (Time.unscaledTime < _nextBodyCheck)
		{
			return;
		}
		_nextBodyCheck = Time.unscaledTime + 2f;
		NetAccount current = NetAccounts.Current;
		if (current == null || CityPlayerController.Active == null)
		{
			return;
		}
		foreach (ContractRecord contract in current.contracts)
		{
			if (contract.state != 2)
			{
				continue;
			}
			BountyDefinition bountyDefinition = Find(contract.bountyId);
			if (!(bountyDefinition == null) && !(BountyBody.Find(bountyDefinition) != null) && (Role != CrewRole.Guest || !IsCrewOpen(bountyDefinition.Id)) && ProofCount(bountyDefinition) <= 0 && !(ProofDrop(bountyDefinition) != null))
			{
				BountyTarget bountyTarget = LiveTarget(bountyDefinition);
				if (bountyTarget != null && !bountyTarget.IsAlive && bountyTarget.Model != null && bountyTarget.Model.gameObject.activeSelf)
				{
					BountyBody.FromCorpse(bountyTarget);
				}
				else
				{
					RestoreBody(bountyDefinition);
				}
			}
		}
	}

	private void OnDestroy()
	{
		NetAccounts.SessionChanged -= OnSession;
		BountyTarget.Killed -= OnKilled;
		if (_instance == this)
		{
			_instance = null;
		}
	}

	public BountyTarget LiveTarget(BountyDefinition def)
	{
		if (!(def != null) || !_live.TryGetValue(def.Id, out var value) || !(value != null))
		{
			return null;
		}
		return value;
	}

	public ItemPickup ProofDrop(BountyDefinition def)
	{
		if (!(def != null) || !_drops.TryGetValue(def.Id, out var value) || !(value != null))
		{
			return null;
		}
		return value;
	}

	public bool TrackPosition(BountyDefinition def, out Vector3 position, out bool isProof)
	{
		TrackKind kind;
		bool result = TrackPosition(def, out position, out kind);
		isProof = kind == TrackKind.Body || kind == TrackKind.Station;
		return result;
	}

	public bool TrackPosition(BountyDefinition def, out Vector3 position, out TrackKind kind)
	{
		kind = TrackKind.None;
		position = default(Vector3);
		if (def == null)
		{
			return false;
		}
		BountyTarget bountyTarget = LiveTarget(def);
		if (bountyTarget != null && bountyTarget.IsAlive)
		{
			position = bountyTarget.transform.position + Vector3.up * bountyTarget.Height;
			kind = TrackKind.Subject;
			return true;
		}
		BountyBody bountyBody = BountyBody.Find(def);
		if (((bountyBody != null) ? BodySecured(def) : (ProofCount(def) > 0)) && NearestStation != null)
		{
			CityPlayerController active = CityPlayerController.Active;
			Vector3? vector = NearestStation((active != null) ? active.transform.position : ((bountyBody != null) ? bountyBody.Position : Vector3.zero));
			if (vector.HasValue)
			{
				position = vector.Value + Vector3.up * 1.2f;
				kind = TrackKind.Station;
				return true;
			}
		}
		if (bountyBody != null)
		{
			position = bountyBody.Position + Vector3.up * 0.6f;
			kind = TrackKind.Body;
			return true;
		}
		ItemPickup itemPickup = ProofDrop(def);
		if (itemPickup != null)
		{
			position = itemPickup.transform.position + Vector3.up * 0.6f;
			kind = TrackKind.Body;
			return true;
		}
		if (bountyTarget != null)
		{
			position = bountyTarget.transform.position + Vector3.up;
			kind = TrackKind.Body;
			return true;
		}
		return false;
	}

	public bool Accept(BountyDefinition def, out string message)
	{
		NetAccount netAccount = NetAccounts.Current;
		if (netAccount == null)
		{
			netAccount = NetAccounts.EnsureSignedIn();
		}
		if (netAccount == null)
		{
			message = "Not connected to the HSC network.";
			return false;
		}
		if (!CanAccept(def))
		{
			message = "You already hold this contract.";
			return false;
		}
		if (!Accessible(def))
		{
			message = $"HSC clearance denied: {def.subjectName} hides out in {def.ZoneName}. Reach level {def.RequiredLevel} to take this contract.";
			return false;
		}
		if (LevelLocked(def))
		{
			message = $"HSC clearance denied: {def.subjectName} is a level {def.RecommendedLevel} contract. Reach level {def.RecommendedLevel} to take it (you're level {CityZones.LocalLevel}).";
			return false;
		}
		ContractRecord contractRecord = netAccount.Contract(def.Id);
		if (contractRecord == null)
		{
			contractRecord = new ContractRecord
			{
				bountyId = def.Id
			};
			netAccount.contracts.Add(contractRecord);
		}
		contractRecord.state = 1;
		contractRecord.accepted = (contractRecord.updated = DateTime.Now.Ticks);
		contractRecord.reward = def.reward;
		NetAccounts.MarkChanged();
		_tracked = def;
		if (Role == CrewRole.Guest)
		{
			Crew[def.Id] = new CrewEntry
			{
				state = ContractState.Active,
				by = MyName,
				reward = def.reward
			};
			BountyManager.CrewRequest?.Invoke(CrewAsk.Accept, def.Id);
			message = "Crew contract posted. HSC is locating " + def.subjectName + " - every hunter in this world gets paid when the body is turned in.";
			BountyManager.Changed?.Invoke();
			return true;
		}
		BountyTarget bountyTarget = Spawn(def);
		message = ((bountyTarget != null) ? $"Contract accepted. {def.subjectName} located {Mathf.RoundToInt(HorizontalDistance(bountyTarget.transform.position))} m away - waypoint set." : "Contract accepted.");
		if (Role == CrewRole.Host)
		{
			Crew[def.Id] = new CrewEntry
			{
				state = ContractState.Active,
				by = MyName,
				reward = def.reward
			};
			Broadcast(CrewEvent.Accepted, def, MyName);
			if (BountyHunters.PartySize > 1)
			{
				message += " Shared with your crew.";
			}
		}
		HUDMessages.Show("HSC CONTRACT ACCEPTED: " + def.subjectName.ToUpperInvariant() + ((BountyHunters.PartySize > 1) ? "  //  CREW CONTRACT" : ""), HUDTheme.Hot);
		BountyManager.Changed?.Invoke();
		return true;
	}

	public void Abandon(BountyDefinition def)
	{
		ContractRecord contractRecord = RecordOf(def);
		bool flag = IsCrewOpen(def.Id);
		if (contractRecord == null && !flag)
		{
			return;
		}
		if (contractRecord != null)
		{
			contractRecord.state = 4;
			contractRecord.updated = DateTime.Now.Ticks;
			NetAccounts.MarkChanged();
		}
		if (flag)
		{
			Crew.Remove(def.Id);
			if (Role == CrewRole.Guest)
			{
				BountyManager.CrewRequest?.Invoke(CrewAsk.Abandon, def.Id);
			}
			else
			{
				Broadcast(CrewEvent.Abandoned, def, MyName);
			}
			RemoveDrop(def);
		}
		RemoveBody(def);
		Despawn(def);
		if (_tracked == def)
		{
			_tracked = null;
		}
		BountyManager.Changed?.Invoke();
	}

	private static void RemoveBody(BountyDefinition def)
	{
		BountyBody bountyBody = BountyBody.Find(def);
		if (bountyBody != null)
		{
			bountyBody.Remove();
		}
		else
		{
			BountyBody.ClearSave(def);
		}
	}

	public bool SubmitProof(BountyDefinition def, out string message, bool atStation = false, BountyBody handed = null)
	{
		NetAccount current = NetAccounts.Current;
		if (current == null)
		{
			message = "Log in to HSC first: the desk pays into your linked bank account.";
			return false;
		}
		if (!atStation)
		{
			message = "Bring " + def.subjectName + "'s body to a police station front desk to turn them in and get paid.";
			return false;
		}
		ContractRecord contractRecord = current.Contract(def.Id);
		ContractState contractState = (ContractState)(contractRecord?.state ?? 0);
		if (contractState != ContractState.Active && contractState != ContractState.TargetDown)
		{
			message = "You don't hold an open contract for this subject.";
			return false;
		}
		BountyBody bountyBody = BountyBody.Find(def);
		bool flag = bountyBody != null && BodyAtHand(bountyBody, handed);
		PlayerInventory local = PlayerInventory.Local;
		if (!flag && (local == null || local.Consume(ProofItem(def), 1) < 1))
		{
			message = ((bountyBody != null && bountyBody.Mode == BodyMode.Trunk) ? (def.subjectName + "'s body is still in the trunk. Carry it in to the desk.") : ("No body. Bring " + def.subjectName + "'s body in: carry it to the desk, or put it down right here."));
			return false;
		}
		if (flag)
		{
			bountyBody.Remove();
		}
		long num = ((contractRecord.reward > 0) ? contractRecord.reward : def.reward);
		long num2 = WithBonus(num);
		Bank.Deposit(current, num2, "HSC bounty payout // case " + def.caseNumber + " // " + def.subjectName, save: false);
		RaisePaid(def, num2);
		contractRecord.state = 3;
		contractRecord.claims++;
		contractRecord.updated = DateTime.Now.Ticks;
		current.totalEarned += num2;
		current.bountiesClaimed++;
		NetAccounts.MarkChanged();
		if (_tracked == def)
		{
			_tracked = null;
		}
		Despawn(def);
		_drops.Remove(def.Id);
		bool flag2 = IsCrewOpen(def.Id);
		if (flag2)
		{
			Crew[def.Id] = new CrewEntry
			{
				state = ContractState.Paid,
				by = MyName,
				reward = num
			};
			if (Role == CrewRole.Guest)
			{
				BountyManager.CrewRequest?.Invoke(CrewAsk.ProofUploaded, def.Id);
			}
			else
			{
				Broadcast(CrewEvent.Paid, def, MyName);
			}
		}
		message = def.subjectName + " is booked. " + Bank.Format(num2) + " deposited to VaultLine account " + current.accountNumber + "." + BonusNote(num, num2) + ((flag2 && BountyHunters.PartySize > 1) ? " Your crew has been paid too." : "");
		HUDMessages.Show("BOUNTY PAID  +" + Bank.Format(num2), HUDTheme.Heal);
		DeviceSounds.Cash();
		BountyManager.Changed?.Invoke();
		return true;
	}

	private static bool BodyAtHand(BountyBody body, BountyBody handed)
	{
		if (body == null || body.Mode == BodyMode.Gone)
		{
			return false;
		}
		if (body == handed)
		{
			return true;
		}
		if (body.CarriedOnFootByLocal)
		{
			return true;
		}
		if (body.Mode != BodyMode.Ground)
		{
			return false;
		}
		CityPlayerController active = CityPlayerController.Active;
		if (active != null)
		{
			return (body.Position - active.transform.position).sqrMagnitude <= 16f;
		}
		return false;
	}

	private void OnKilled(BountyTarget t)
	{
		BountyDefinition definition = t.Definition;
		if (definition == null || definition.storyEncounter || (Role == CrewRole.Guest && IsCrewOpen(definition.Id)))
		{
			return;
		}
		ContractRecord contractRecord = RecordOf(definition);
		if (IsCrewOpen(definition.Id) || (contractRecord != null && (contractRecord.state == 1 || contractRecord.state == 2)))
		{
			BountyBody bountyBody = BountyBody.FromCorpse(t);
			if (contractRecord != null && contractRecord.state == 1)
			{
				contractRecord.state = 2;
				contractRecord.updated = DateTime.Now.Ticks;
				NetAccounts.MarkChanged();
			}
			if (Role == CrewRole.Host && Crew.TryGetValue(definition.Id, out var value) && value.state == ContractState.Active)
			{
				value.state = ContractState.TargetDown;
				value.point = ((bountyBody != null) ? bountyBody.GroundPoint : t.transform.position);
				Crew[definition.Id] = value;
				Broadcast(CrewEvent.TargetDown, definition, value.by, value.point);
			}
			HUDMessages.Show("TARGET NEUTRALIZED - pick up " + definition.subjectName + "'s body and take it to a police station", HUDTheme.Warn);
			FirstBountyGuide.OnBountyDown(definition);
			BountyManager.Changed?.Invoke();
		}
	}

	private void OnSession()
	{
		foreach (KeyValuePair<string, BountyTarget> item in new List<KeyValuePair<string, BountyTarget>>(_live))
		{
			BountyTarget value = item.Value;
			if (!(value != null) || (!value.IsRemote && !IsCrewOpen(item.Key)))
			{
				if (value != null && value.IsAlive)
				{
					UnityEngine.Object.Destroy(value.gameObject);
				}
				_live.Remove(item.Key);
			}
		}
		_tracked = null;
		NetAccount current2 = NetAccounts.Current;
		foreach (BountyBody item2 in new List<BountyBody>(BountyBody.All.Values))
		{
			if (!(item2 == null) && !(item2.Definition == null) && !IsCrewOpen(item2.Id))
			{
				ContractState contractState = ((current2 != null) ? StateOf(item2.Definition) : ContractState.None);
				if (contractState != ContractState.TargetDown && contractState != ContractState.Active)
				{
					item2.Unload();
				}
			}
		}
		if (current2 != null)
		{
			bool flag = ApplyCrewTo(current2);
			foreach (ContractRecord item3 in new List<ContractRecord>(current2.contracts))
			{
				BountyDefinition bountyDefinition = Find(item3.bountyId);
				if (bountyDefinition == null)
				{
					continue;
				}
				ContractState contractState2 = (ContractState)item3.state;
				if (IsCrewOpen(bountyDefinition.Id))
				{
					if (_tracked == null && contractState2 == ContractState.Active)
					{
						_tracked = bountyDefinition;
					}
					continue;
				}
				if (contractState2 == ContractState.TargetDown && BountyBody.Find(bountyDefinition) == null && ProofCount(bountyDefinition) == 0 && ProofDrop(bountyDefinition) == null)
				{
					if (RestoreBody(bountyDefinition))
					{
						if (_tracked == null)
						{
							_tracked = bountyDefinition;
						}
						continue;
					}
					item3.state = 1;
					contractState2 = ContractState.Active;
					flag = true;
				}
				if (contractState2 == ContractState.TargetDown && _tracked == null)
				{
					_tracked = bountyDefinition;
				}
				if (contractState2 == ContractState.Active)
				{
					OpenOwnContract(bountyDefinition);
					if (_tracked == null)
					{
						_tracked = bountyDefinition;
					}
				}
			}
			if (flag)
			{
				NetAccounts.MarkChanged();
			}
		}
		BountyManager.Changed?.Invoke();
	}

	private static bool RestoreBody(BountyDefinition def)
	{
		if (!BountyBody.Saved(def, out var mode, out var point) || mode == BodyMode.Gone)
		{
			return false;
		}
		if (float.IsNaN(point.x) || float.IsNaN(point.y) || float.IsNaN(point.z))
		{
			return false;
		}
		return BountyBody.Lying(def, point) != null;
	}

	private BountyTarget Spawn(BountyDefinition def, Vector3? near = null)
	{
		Despawn(def);
		Vector3 position = FindSpawnPoint(def, near);
		Quaternion rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
		BountyTarget bountyTarget = BountyTarget.Create(def, position, rotation);
		_live[def.Id] = bountyTarget;
		return bountyTarget;
	}

	private void Despawn(BountyDefinition def)
	{
		if (_live.TryGetValue(def.Id, out var value) && value != null && !value.IsRemote)
		{
			UnityEngine.Object.Destroy(value.gameObject);
		}
		_live.Remove(def.Id);
	}

	public BountyTarget SpawnNearPlayer(BountyDefinition def, float distance = 12f)
	{
		CityPlayerController active = CityPlayerController.Active;
		Vector3 obj = ((active != null) ? active.transform.position : Vector3.zero);
		Vector3 vector = ((active != null) ? active.transform.forward : Vector3.forward);
		Vector3 vector2 = obj + vector * distance;
		if (Physics.Raycast(vector2 + Vector3.up * 3f, Vector3.down, out var hitInfo, 10f, -1, QueryTriggerInteraction.Ignore))
		{
			vector2 = hitInfo.point;
		}
		Despawn(def);
		BountyTarget bountyTarget = BountyTarget.Create(def, vector2, Quaternion.LookRotation(-vector, Vector3.up));
		_live[def.Id] = bountyTarget;
		BountyManager.Changed?.Invoke();
		return bountyTarget;
	}

	private static float HorizontalDistance(Vector3 p)
	{
		CityPlayerController active = CityPlayerController.Active;
		if (active == null)
		{
			return 0f;
		}
		Vector3 vector = p - active.transform.position;
		vector.y = 0f;
		return vector.magnitude;
	}

	private Vector3 FindSpawnPoint(BountyDefinition def, Vector3? near = null)
	{
		CityPlayerController active = CityPlayerController.Active;
		Vector3 vector = near ?? ((active != null) ? active.transform.position : Vector3.zero);
		float radius = Mathf.Clamp(def.height * 0.17f, 0.3f, 0.75f);
		CyberpunkCityGenerator cyberpunkCityGenerator = UnityEngine.Object.FindAnyObjectByType<CyberpunkCityGenerator>();
		List<Vector3> list;
		if (CityZones.HasLayout)
		{
			ZoneId zoneId = ((def.zone == ZoneId.Downtown) ? ZoneId.Subs : def.zone);
			list = new List<Vector3>(CityZones.SidewalkPoints(zoneId));
			if (!near.HasValue && active != null && CityZones.ZoneAt(vector) != zoneId && list.Count > 0)
			{
				vector = Nearest(list, vector);
			}
		}
		else
		{
			list = ((cyberpunkCityGenerator != null) ? cyberpunkCityGenerator.GetSidewalkPoints() : new List<Vector3>());
		}
		for (int num = list.Count - 1; num > 0; num--)
		{
			int num2 = UnityEngine.Random.Range(0, num + 1);
			List<Vector3> list2 = list;
			int index = num;
			List<Vector3> list3 = list;
			int index2 = num2;
			Vector3 value = list[num2];
			Vector3 value2 = list[num];
			list2[index] = value;
			list3[index2] = value2;
		}
		Vector3? vector2 = null;
		float num3 = float.MaxValue;
		foreach (Vector3 item in list)
		{
			Vector3 vector3 = item - vector;
			vector3.y = 0f;
			float magnitude = vector3.magnitude;
			bool flag = magnitude >= def.minSpawnDistance && magnitude <= def.maxSpawnDistance;
			float num4 = (flag ? 0f : Mathf.Min(Mathf.Abs(magnitude - def.minSpawnDistance), Mathf.Abs(magnitude - def.maxSpawnDistance)));
			if ((flag || !(num4 >= num3)) && TryClear(item, def.height, radius, out var result))
			{
				if (flag)
				{
					return result;
				}
				vector2 = result;
				num3 = num4;
			}
		}
		if (vector2.HasValue)
		{
			return vector2.Value;
		}
		for (int i = 0; i < 40; i++)
		{
			Vector3 vector4 = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
			if (Physics.Raycast(vector + vector4 * UnityEngine.Random.Range(def.minSpawnDistance, def.maxSpawnDistance) + Vector3.up * 200f, Vector3.down, out var hitInfo, 400f, -1, QueryTriggerInteraction.Ignore) && TryClear(hitInfo.point, def.height, radius, out var result2))
			{
				return result2;
			}
		}
		return vector + Vector3.forward * 10f;
	}

	private static Vector3 Nearest(List<Vector3> points, Vector3 from)
	{
		Vector3 result = from;
		float num = float.MaxValue;
		foreach (Vector3 point in points)
		{
			float sqrMagnitude = (point - from).sqrMagnitude;
			if (sqrMagnitude < num)
			{
				num = sqrMagnitude;
				result = point;
			}
		}
		return result;
	}

	private static bool TryClear(Vector3 p, float height, float radius, out Vector3 result)
	{
		result = p;
		for (int i = 0; i < 5; i++)
		{
			if (Physics.Raycast(p + ((i == 0) ? Vector3.zero : (Quaternion.Euler(0f, (float)i * 72f, 0f) * Vector3.forward * 1.6f)) + Vector3.up * 1.5f, Vector3.down, out var hitInfo, 4f, -1, QueryTriggerInteraction.Ignore))
			{
				Vector3 point = hitInfo.point;
				Vector3 start = point + Vector3.up * (radius + 0.12f);
				Vector3 end = point + Vector3.up * Mathf.Max(radius + 0.13f, height - radius);
				if (!Physics.CheckCapsule(start, end, radius, -1, QueryTriggerInteraction.Ignore))
				{
					result = point + Vector3.up * 0.02f;
					return true;
				}
			}
		}
		return false;
	}

	private static string Who(string by)
	{
		if (!string.IsNullOrEmpty(by))
		{
			if (!(by == MyName))
			{
				return by;
			}
			return "you";
		}
		return "a hunter";
	}

	public static bool IsCrewOpen(string bountyId)
	{
		if (Role != CrewRole.Solo && bountyId != null && Crew.TryGetValue(bountyId, out var value))
		{
			if (value.state != ContractState.Active)
			{
				return value.state == ContractState.TargetDown;
			}
			return true;
		}
		return false;
	}

	public static bool IsCrewOpen(BountyDefinition def)
	{
		if (def != null)
		{
			return IsCrewOpen(def.Id);
		}
		return false;
	}

	public static string CrewNote(BountyDefinition def)
	{
		if (Role == CrewRole.Solo)
		{
			return null;
		}
		int partySize = BountyHunters.PartySize;
		string text = "CREW CONTRACT: whoever takes it, it's on every hunter's ledger in this world, and when anyone turns the body in at a police station everyone gets the full payout.";
		if (partySize > 1 && def != null)
		{
			text += $" Threat scaled for {partySize} hunters: {def.CoopHealthScale(partySize):0.##}x health, +{Mathf.RoundToInt((def.CoopDamageScale(partySize) - 1f) * 100f)}% damage, faster attacks.";
		}
		return text;
	}

	private static void Broadcast(CrewEvent kind, BountyDefinition def, string by, Vector3 point = default(Vector3), bool quiet = false)
	{
		if (Role == CrewRole.Host)
		{
			CrewEntry value;
			long reward = ((Crew.TryGetValue(def.Id, out value) && value.reward > 0) ? value.reward : def.reward);
			BountyManager.CrewBroadcast?.Invoke(new CrewUpdate
			{
				kind = kind,
				bountyId = def.Id,
				by = by,
				reward = reward,
				point = point,
				quiet = quiet
			});
		}
	}

	public static void BeginHosting()
	{
		Role = CrewRole.Host;
		Crew.Clear();
		NetAccount current = NetAccounts.Current;
		if (current == null)
		{
			return;
		}
		foreach (ContractRecord contract in current.contracts)
		{
			ContractState state = (ContractState)contract.state;
			if (state == ContractState.Active || state == ContractState.TargetDown)
			{
				BountyDefinition bountyDefinition = Find(contract.bountyId);
				if (!(bountyDefinition == null))
				{
					BountyBody bountyBody = BountyBody.Find(bountyDefinition);
					Crew[bountyDefinition.Id] = new CrewEntry
					{
						state = state,
						by = MyName,
						reward = ((contract.reward > 0) ? contract.reward : bountyDefinition.reward),
						point = ((bountyBody != null) ? bountyBody.GroundPoint : default(Vector3))
					};
				}
			}
		}
		BountyManager.Changed?.Invoke();
	}

	public static List<CrewUpdate> CrewSnapshot()
	{
		List<CrewUpdate> list = new List<CrewUpdate>();
		if (Role != CrewRole.Host)
		{
			return list;
		}
		foreach (KeyValuePair<string, CrewEntry> item in Crew)
		{
			if (item.Value.state == ContractState.Active)
			{
				list.Add(new CrewUpdate
				{
					kind = CrewEvent.Accepted,
					bountyId = item.Key,
					by = item.Value.by,
					reward = item.Value.reward,
					quiet = true
				});
			}
			else if (item.Value.state == ContractState.TargetDown)
			{
				BountyBody bountyBody = BountyBody.Find(item.Key);
				Vector3 point = ((!(bountyBody != null)) ? item.Value.point : ((bountyBody.Mode == BodyMode.Ground) ? bountyBody.GroundPoint : bountyBody.Position));
				list.Add(new CrewUpdate
				{
					kind = CrewEvent.TargetDown,
					bountyId = item.Key,
					by = item.Value.by,
					reward = item.Value.reward,
					point = point,
					quiet = true
				});
			}
		}
		return list;
	}

	public static void JoinAsGuest(List<CrewUpdate> hostContracts)
	{
		Role = CrewRole.Guest;
		Crew.Clear();
		if (_instance != null)
		{
			_instance.RemoveOwnTargets();
		}
		int num = 0;
		foreach (CrewUpdate hostContract in hostContracts)
		{
			if (!(Find(hostContract.bountyId) == null))
			{
				bool flag = hostContract.kind == CrewEvent.TargetDown;
				Crew[hostContract.bountyId] = new CrewEntry
				{
					state = ((!flag) ? ContractState.Active : ContractState.TargetDown),
					by = hostContract.by,
					reward = hostContract.reward,
					point = hostContract.point
				};
				num++;
			}
		}
		foreach (CrewUpdate hostContract2 in hostContracts)
		{
			BountyDefinition bountyDefinition = Find(hostContract2.bountyId);
			if (!(bountyDefinition == null) && hostContract2.kind == CrewEvent.TargetDown)
			{
				BountyBody bountyBody = BountyBody.Find(bountyDefinition);
				if (bountyBody != null)
				{
					bountyBody.Unload();
				}
				BountyBody.Lying(bountyDefinition, hostContract2.point);
			}
		}
		if (_instance != null)
		{
			_instance.OnSession();
		}
		else
		{
			NetAccount current3 = NetAccounts.Current;
			if (current3 != null && ApplyCrewTo(current3))
			{
				NetAccounts.MarkChanged();
			}
		}
		if (num > 0)
		{
			HUDMessages.Show($"CREW CONTRACTS: {num} active in this world - you're on all of them", HUDTheme.Accent);
		}
		BountyManager.Changed?.Invoke();
	}

	public static void LeaveCrew(bool resumeOwnBounties = true)
	{
		CrewRole role = Role;
		Role = CrewRole.Solo;
		Crew.Clear();
		if (_instance != null)
		{
			_instance.AfterCrew(role, resumeOwnBounties);
		}
		BountyManager.Changed?.Invoke();
	}

	public static void LinkCrewTarget(BountyTarget copy)
	{
		if (Role == CrewRole.Guest && !(copy == null) && !(copy.Definition == null))
		{
			BountyManager instance = Instance;
			if (!(instance == null))
			{
				instance._live[copy.Definition.Id] = copy;
				BountyManager.Changed?.Invoke();
			}
		}
	}

	public static void HostHandleRequest(CrewAsk ask, string bountyId, string from, Vector3? near)
	{
		if (Role != CrewRole.Host)
		{
			return;
		}
		BountyDefinition bountyDefinition = Find(bountyId);
		BountyManager instance = Instance;
		if (bountyDefinition == null || instance == null)
		{
			return;
		}
		switch (ask)
		{
		case CrewAsk.Accept:
			instance.HostAccept(bountyDefinition, from, near);
			break;
		case CrewAsk.Abandon:
			if (IsCrewOpen(bountyDefinition.Id))
			{
				instance.EndCrewContract(bountyDefinition, from);
				Broadcast(CrewEvent.Abandoned, bountyDefinition, from);
			}
			break;
		case CrewAsk.ProofUploaded:
			if (IsCrewOpen(bountyDefinition.Id))
			{
				instance.PayCrewShare(bountyDefinition, from);
				Broadcast(CrewEvent.Paid, bountyDefinition, from);
			}
			break;
		}
	}

	public static void GuestApply(CrewUpdate u)
	{
		if (Role != CrewRole.Guest)
		{
			return;
		}
		BountyDefinition bountyDefinition = Find(u.bountyId);
		if (bountyDefinition == null)
		{
			return;
		}
		BountyManager instance = _instance;
		Crew.TryGetValue(bountyDefinition.Id, out var value);
		bool flag = Crew.ContainsKey(bountyDefinition.Id);
		switch (u.kind)
		{
		case CrewEvent.Accepted:
		{
			Crew[bountyDefinition.Id] = new CrewEntry
			{
				state = ContractState.Active,
				by = u.by,
				reward = u.reward
			};
			NetAccount current = NetAccounts.Current;
			if (current != null && SetRecord(current, bountyDefinition, ContractState.Active, u.reward))
			{
				NetAccounts.MarkChanged();
			}
			if (instance != null && instance._tracked == null)
			{
				instance._tracked = bountyDefinition;
			}
			if (!u.quiet)
			{
				HUDMessages.Show((u.by == MyName) ? ("HSC CONTRACT ACCEPTED: " + bountyDefinition.subjectName.ToUpperInvariant() + "  //  CREW CONTRACT") : ("CREW CONTRACT: " + bountyDefinition.subjectName.ToUpperInvariant() + "  //  taken by " + Who(u.by)), HUDTheme.Hot);
			}
			break;
		}
		case CrewEvent.TargetDown:
		{
			if (flag && value.state != ContractState.Active)
			{
				return;
			}
			Crew[bountyDefinition.Id] = new CrewEntry
			{
				state = ContractState.TargetDown,
				by = u.by,
				reward = u.reward,
				point = u.point
			};
			NetAccount current2 = NetAccounts.Current;
			if (current2 != null && SetRecord(current2, bountyDefinition, ContractState.TargetDown, u.reward))
			{
				NetAccounts.MarkChanged();
			}
			if (BountyBody.Find(bountyDefinition) == null)
			{
				BountyTarget bountyTarget = ((instance != null) ? instance.LiveTarget(bountyDefinition) : null);
				if (bountyTarget != null)
				{
					BountyBody.FromCorpse(bountyTarget);
				}
				else
				{
					BountyBody.Lying(bountyDefinition, u.point);
				}
			}
			if (!u.quiet)
			{
				HUDMessages.Show("TARGET NEUTRALIZED - pick up " + bountyDefinition.subjectName + "'s body and take it to a police station", HUDTheme.Warn);
				FirstBountyGuide.OnBountyDown(bountyDefinition);
			}
			break;
		}
		case CrewEvent.Paid:
			if (!flag || value.state == ContractState.Paid || value.state == ContractState.Abandoned)
			{
				return;
			}
			if (instance != null)
			{
				instance.PayCrewShare(bountyDefinition, u.by);
				break;
			}
			Crew[bountyDefinition.Id] = new CrewEntry
			{
				state = ContractState.Paid,
				by = u.by,
				reward = u.reward
			};
			break;
		case CrewEvent.Abandoned:
			if (!flag)
			{
				return;
			}
			if (instance != null)
			{
				instance.EndCrewContract(bountyDefinition, u.by);
			}
			else
			{
				Crew.Remove(bountyDefinition.Id);
			}
			break;
		}
		BountyManager.Changed?.Invoke();
	}

	private static bool ApplyCrewTo(NetAccount acc)
	{
		if (Role == CrewRole.Solo)
		{
			return false;
		}
		bool result = false;
		foreach (KeyValuePair<string, CrewEntry> item in Crew)
		{
			if (item.Value.state == ContractState.Active || item.Value.state == ContractState.TargetDown)
			{
				BountyDefinition bountyDefinition = Find(item.Key);
				if (bountyDefinition != null && SetRecord(acc, bountyDefinition, item.Value.state, item.Value.reward))
				{
					result = true;
				}
			}
		}
		return result;
	}

	private static bool SetRecord(NetAccount acc, BountyDefinition def, ContractState state, long reward)
	{
		ContractRecord contractRecord = acc.Contract(def.Id);
		if (contractRecord != null && contractRecord.state == (int)state)
		{
			return false;
		}
		if (contractRecord == null)
		{
			contractRecord = new ContractRecord
			{
				bountyId = def.Id
			};
			acc.contracts.Add(contractRecord);
		}
		if (state == ContractState.Active)
		{
			contractRecord.accepted = DateTime.Now.Ticks;
		}
		contractRecord.state = (int)state;
		contractRecord.updated = DateTime.Now.Ticks;
		contractRecord.reward = ((reward > 0) ? reward : def.reward);
		return true;
	}

	private void OpenOwnContract(BountyDefinition def)
	{
		switch (Role)
		{
		case CrewRole.Solo:
			Spawn(def);
			break;
		case CrewRole.Host:
		{
			BountyTarget bountyTarget = LiveTarget(def);
			if (bountyTarget == null || !bountyTarget.IsAlive)
			{
				Spawn(def);
			}
			ContractRecord contractRecord = RecordOf(def);
			Crew[def.Id] = new CrewEntry
			{
				state = ContractState.Active,
				by = MyName,
				reward = ((contractRecord != null && contractRecord.reward > 0) ? contractRecord.reward : def.reward)
			};
			Broadcast(CrewEvent.Accepted, def, MyName);
			break;
		}
		case CrewRole.Guest:
			Crew[def.Id] = new CrewEntry
			{
				state = ContractState.Active,
				by = MyName,
				reward = def.reward
			};
			BountyManager.CrewRequest?.Invoke(CrewAsk.Accept, def.Id);
			break;
		}
	}

	private void HostAccept(BountyDefinition def, string from, Vector3? near)
	{
		if (Crew.TryGetValue(def.Id, out var value) && (value.state == ContractState.Active || value.state == ContractState.TargetDown))
		{
			if (value.state == ContractState.Active)
			{
				Broadcast(CrewEvent.Accepted, def, value.by, default(Vector3), quiet: true);
			}
			else
			{
				Broadcast(CrewEvent.TargetDown, def, value.by, value.point);
			}
			return;
		}
		NetAccount current = NetAccounts.Current;
		if (current != null && SetRecord(current, def, ContractState.Active, def.reward))
		{
			NetAccounts.MarkChanged();
		}
		BountyTarget bountyTarget = LiveTarget(def);
		if (bountyTarget == null || !bountyTarget.IsAlive)
		{
			Spawn(def, near);
		}
		Crew[def.Id] = new CrewEntry
		{
			state = ContractState.Active,
			by = from,
			reward = def.reward
		};
		if (_tracked == null)
		{
			_tracked = def;
		}
		HUDMessages.Show("CREW CONTRACT: " + def.subjectName.ToUpperInvariant() + "  //  taken by " + Who(from), HUDTheme.Hot);
		Broadcast(CrewEvent.Accepted, def, from);
		BountyManager.Changed?.Invoke();
	}

	private void PayCrewShare(BountyDefinition def, string by)
	{
		Crew.TryGetValue(def.Id, out var value);
		Crew[def.Id] = new CrewEntry
		{
			state = ContractState.Paid,
			by = by,
			reward = value.reward
		};
		RemoveBody(def);
		if (_drops.TryGetValue(def.Id, out var value2))
		{
			PlayerInventory local = PlayerInventory.Local;
			if (value2 != null)
			{
				UnityEngine.Object.Destroy(value2.gameObject);
			}
			else if (local != null)
			{
				local.Consume(ProofItem(def), 1);
			}
			_drops.Remove(def.Id);
		}
		if (_tracked == def)
		{
			_tracked = null;
		}
		Despawn(def);
		NetAccount current = NetAccounts.Current;
		if (current == null)
		{
			HUDMessages.Show("CREW BOUNTY PAID by " + Who(by) + " - sign in to the HSC network to get your share next time", HUDTheme.Warn);
			return;
		}
		ContractRecord contractRecord = current.Contract(def.Id);
		if (contractRecord != null && (contractRecord.state == 1 || contractRecord.state == 2))
		{
			long num = WithBonus((contractRecord.reward > 0) ? contractRecord.reward : ((value.reward > 0) ? value.reward : def.reward));
			Bank.Deposit(current, num, "HSC crew bounty payout // case " + def.caseNumber + " // " + def.subjectName + " // turned in by " + by, save: false);
			RaisePaid(def, num);
			contractRecord.state = 3;
			contractRecord.claims++;
			contractRecord.updated = DateTime.Now.Ticks;
			current.totalEarned += num;
			current.bountiesClaimed++;
			NetAccounts.MarkChanged();
			HUDMessages.Show("CREW BOUNTY PAID  +" + Bank.Format(num) + "  //  turned in by " + Who(by), HUDTheme.Heal);
			DeviceSounds.Cash();
			BountyManager.Changed?.Invoke();
		}
	}

	private void EndCrewContract(BountyDefinition def, string by)
	{
		Crew.Remove(def.Id);
		ContractRecord contractRecord = RecordOf(def);
		if (contractRecord != null && (contractRecord.state == 1 || contractRecord.state == 2))
		{
			contractRecord.state = 4;
			contractRecord.updated = DateTime.Now.Ticks;
			NetAccounts.MarkChanged();
		}
		RemoveDrop(def);
		RemoveBody(def);
		Despawn(def);
		if (_tracked == def)
		{
			_tracked = null;
		}
		HUDMessages.Show("CREW CONTRACT CALLED OFF: " + def.subjectName.ToUpperInvariant() + "  //  by " + Who(by), HUDTheme.Warn);
		BountyManager.Changed?.Invoke();
	}

	private void RemoveDrop(BountyDefinition def)
	{
		ItemPickup itemPickup = ProofDrop(def);
		if (itemPickup != null)
		{
			UnityEngine.Object.Destroy(itemPickup.gameObject);
		}
		_drops.Remove(def.Id);
	}

	private void RemoveOwnTargets()
	{
		foreach (KeyValuePair<string, BountyTarget> item in new List<KeyValuePair<string, BountyTarget>>(_live))
		{
			BountyTarget value = item.Value;
			if (value != null && !value.IsRemote)
			{
				value.gameObject.SetActive(value: false);
				UnityEngine.Object.Destroy(value.gameObject);
			}
			_live.Remove(item.Key);
		}
		_tracked = null;
	}

	private void AfterCrew(CrewRole was, bool resumeOwnBounties)
	{
		foreach (KeyValuePair<string, BountyTarget> item in new List<KeyValuePair<string, BountyTarget>>(_live))
		{
			if (item.Value == null || item.Value.IsRemote)
			{
				_live.Remove(item.Key);
			}
		}
		NetAccount current2 = NetAccounts.Current;
		if (was == CrewRole.Guest && resumeOwnBounties && current2 != null)
		{
			bool flag = false;
			foreach (ContractRecord contract in current2.contracts)
			{
				BountyDefinition bountyDefinition = Find(contract.bountyId);
				if (bountyDefinition == null)
				{
					continue;
				}
				if (contract.state == 2 && BountyBody.Find(bountyDefinition) == null && ProofCount(bountyDefinition) == 0 && !RestoreBody(bountyDefinition))
				{
					contract.state = 1;
					flag = true;
				}
				if (contract.state == 1 && !(LiveTarget(bountyDefinition) != null))
				{
					Spawn(bountyDefinition);
					if (_tracked == null)
					{
						_tracked = bountyDefinition;
					}
				}
			}
			if (flag)
			{
				NetAccounts.MarkChanged();
			}
		}
		else
		{
			if (was != CrewRole.Host)
			{
				return;
			}
			foreach (KeyValuePair<string, BountyTarget> item2 in new List<KeyValuePair<string, BountyTarget>>(_live))
			{
				BountyDefinition bountyDefinition2 = Find(item2.Key);
				ContractState contractState = ((bountyDefinition2 != null) ? StateOf(bountyDefinition2) : ContractState.None);
				if (contractState != ContractState.Active && contractState != ContractState.TargetDown)
				{
					if (item2.Value != null && item2.Value.IsAlive)
					{
						UnityEngine.Object.Destroy(item2.Value.gameObject);
					}
					_live.Remove(item2.Key);
					if (_tracked == bountyDefinition2)
					{
						_tracked = null;
					}
				}
			}
		}
	}
}
