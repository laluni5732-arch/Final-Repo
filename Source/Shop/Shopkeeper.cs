using System.Collections.Generic;
using Bounties;
using Characters;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using Voices;

namespace Shop;

public class Shopkeeper : CityInteractable
{
	public ShopKind kind;

	public int index;

	[Tooltip("Stock tier (the city zone: 0 Downtown .. 3 Rich; -1 = everything).")]
	public int tier = -1;

	private VoiceProfile _voice;

	private int _greet;

	private float _lookW;

	private static readonly List<Shopkeeper> _all = new List<Shopkeeper>();

	public ShopDirectory.Profile Profile { get; private set; }

	public BountyRig Rig { get; private set; }

	public ShopHologram Hologram { get; private set; }

	public Vector3 HeadPosition
	{
		get
		{
			if (!(Rig != null) || !(Rig.Head != null))
			{
				return base.transform.position + Vector3.up * 1.6f;
			}
			return Rig.Head.position;
		}
	}

	public Transform Mouth
	{
		get
		{
			if (!(Rig != null) || !(Rig.Head != null))
			{
				return base.transform;
			}
			return Rig.Head;
		}
	}

	public VoiceProfile Voice => _voice ?? (_voice = VoiceCast.Shopkeeper((Profile != null) ? Profile.keeperName : base.name, (Profile != null) ? Profile.keeperTitle : ""));

	public override string Prompt => "Talk to " + ((Profile != null) ? Profile.keeperName : "shopkeeper");

	public static IReadOnlyList<Shopkeeper> All => _all;

	public static Shopkeeper Create(Transform parent, Vector3 floorPosition, Vector3 facing, ShopKind kind, int index, float ceiling = 3.2f, Material deviceMaterial = null)
	{
		facing.y = 0f;
		if (facing.sqrMagnitude < 0.0001f)
		{
			facing = Vector3.forward;
		}
		GameObject gameObject = new GameObject("Shopkeeper");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(floorPosition, Quaternion.LookRotation(facing.normalized, Vector3.up));
		Shopkeeper shopkeeper = gameObject.AddComponent<Shopkeeper>();
		shopkeeper.kind = kind;
		shopkeeper.index = index;
		shopkeeper.tier = ShopDirectory.TierAt(floorPosition);
		shopkeeper.Profile = ShopDirectory.Get(kind, index, shopkeeper.tier);
		gameObject.name = "Shopkeeper (" + shopkeeper.Profile.keeperName + ")";
		Transform transform = new GameObject("Body").transform;
		transform.SetParent(gameObject.transform, worldPositionStays: false);
		GameObject model = ShopHologram.Model;
		if (model != null)
		{
			shopkeeper.Rig = CharacterModels.Spawn(model, float.NaN, transform, 0.6f, 1.78f);
		}
		else
		{
			IReadOnlyList<CharacterDefinition> all = CharacterRoster.All;
			CharacterDefinition def = null;
			if (all != null && all.Count > 0)
			{
				def = all[(int)(index + kind) % all.Count];
			}
			float heightOverride = 1.72f + (float)((index * 37 + (int)kind * 11) % 9) * 0.015f;
			shopkeeper.Rig = CharacterModels.Spawn(def, transform, 0.6f, heightOverride);
		}
		if (shopkeeper.Rig != null)
		{
			shopkeeper.Rig.Hunch = 3f;
			shopkeeper.Rig.ApplyNow();
		}
		if (model != null)
		{
			shopkeeper.Hologram = ShopHologram.Attach(shopkeeper, shopkeeper.Rig, ceiling, deviceMaterial);
		}
		CapsuleCollider capsuleCollider = gameObject.AddComponent<CapsuleCollider>();
		capsuleCollider.center = new Vector3(0f, 1.05f, 0f);
		capsuleCollider.height = 1.9f;
		capsuleCollider.radius = 0.3f;
		MinimapMarker.Add(gameObject, MinimapIcon.Dot, shopkeeper.Profile.accent, "$", shopkeeper.Profile.shopName, clampToEdge: false, 20f, 10).category = MapCategory.Shop;
		return shopkeeper;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_all.Clear();
	}

	private void OnEnable()
	{
		if (!_all.Contains(this))
		{
			_all.Add(this);
		}
	}

	private void OnDisable()
	{
		_all.Remove(this);
	}

	private void Awake()
	{
		if (Profile == null)
		{
			Profile = ShopDirectory.Get(kind, index, tier);
		}
	}

	private void Update()
	{
		if (!(Rig == null))
		{
			CityPlayerController active = CityPlayerController.Active;
			bool flag = false;
			Vector3 vector = Vector3.zero;
			if (active != null && active.playerCamera != null)
			{
				vector = active.playerCamera.transform.position;
				Vector3 vector2 = vector - base.transform.position;
				vector2.y = 0f;
				flag = vector2.magnitude < 7f && Vector3.Dot(vector2.normalized, base.transform.forward) > -0.2f;
			}
			if (ShopDialog.Current != null && ShopDialog.Current.Keeper == this)
			{
				flag = true;
			}
			_lookW = Mathf.MoveTowards(_lookW, flag ? 1f : 0f, Time.deltaTime * 2f);
			Rig.HasLookTarget = _lookW > 0.05f;
			if (Rig.HasLookTarget)
			{
				Vector3 a = ((Rig.Head != null) ? (Rig.Head.position + base.transform.forward * 2f) : (base.transform.position + base.transform.forward * 2f));
				Rig.LookTarget = Vector3.Lerp(a, vector, _lookW);
			}
		}
	}

	public override void Interact()
	{
		if (!ShopWindow.IsOpen && !(ShopDialog.Current != null) && !DeviceScreen.IsOpen && ShopWindow.LastClosedFrame != Time.frameCount && ShopDialog.LastClosedFrame != Time.frameCount)
		{
			ShopDialog.Open(this);
		}
	}

	public string NextGreeting()
	{
		string[] greetings = Profile.greetings;
		string result = greetings[(index + _greet) % greetings.Length];
		_greet++;
		return result;
	}

	public string Pick(string[] lines)
	{
		if (lines != null && lines.Length != 0)
		{
			return lines[Random.Range(0, lines.Length)];
		}
		return "";
	}
}
