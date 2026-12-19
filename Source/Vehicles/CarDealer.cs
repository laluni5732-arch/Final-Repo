using Bounties;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using UnityEngine;
using Voices;

namespace Vehicles;

public class CarDealer : CityInteractable
{
	public bool female;

	private float _lookW;

	private VoiceProfile _voice;

	public CarDealership Dealership { get; private set; }

	public BountyRig Rig { get; private set; }

	public VoiceProfile Voice => _voice ?? (_voice = VoiceCast.Staff((Dealership != null) ? Dealership.DealerName : "Dealer", female, StaffRole.Sales));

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

	public override string Prompt => "Talk to " + ((Dealership != null) ? Dealership.DealerName : "the dealer");

	public static CarDealer Create(Transform parent, Vector3 floor, Vector3 facing, CarDealership d, int variant)
	{
		facing.y = 0f;
		if (facing.sqrMagnitude < 0.0001f)
		{
			facing = Vector3.forward;
		}
		GameObject gameObject = new GameObject("Car Dealer (" + d.DealerName + ")");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(floor, Quaternion.LookRotation(facing.normalized, Vector3.up));
		CarDealer carDealer = gameObject.AddComponent<CarDealer>();
		carDealer.Dealership = d;
		carDealer.female = d.DealerFemale;
		HumanLook humanLook = HumanFactory.Staff(Outfit.Suit, 4100 + variant * 17);
		for (int i = 0; i < 12; i++)
		{
			if (humanLook.build == HumanBuild.Female == carDealer.female)
			{
				break;
			}
			humanLook = HumanFactory.Staff(Outfit.Suit, 4100 + variant * 17 + (i + 1) * 101);
		}
		humanLook.build = (carDealer.female ? HumanBuild.Female : ((humanLook.build == HumanBuild.Heavy) ? HumanBuild.Heavy : HumanBuild.Male));
		humanLook.accent = d.Accent;
		carDealer.Rig = HumanFactory.Create(humanLook, gameObject.transform);
		if (carDealer.Rig != null)
		{
			carDealer.Rig.ApplyNow();
		}
		CapsuleCollider capsuleCollider = gameObject.AddComponent<CapsuleCollider>();
		capsuleCollider.center = new Vector3(0f, 1.05f, 0f);
		capsuleCollider.height = 1.9f;
		capsuleCollider.radius = 0.3f;
		return carDealer;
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
			if (DealershipWindow.CurrentDealer == this)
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
		if (!OverlayWindow.IsOpen && !DeviceScreen.IsOpen && Time.frameCount - OverlayWindow.LastClosedFrame > 1)
		{
			DealershipWindow.Open(Dealership);
		}
	}
}
