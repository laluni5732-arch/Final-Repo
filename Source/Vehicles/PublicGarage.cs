using System;
using System.Collections;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using Shop;
using UnityEngine;
using UnityEngine.UI;

namespace Vehicles;

public class PublicGarage : MonoBehaviour
{
	public static readonly List<PublicGarage> All = new List<PublicGarage>();

	public static readonly Color Accent = new Color(0.32f, 0.58f, 1f);

	public static long TowFee = 750L;

	private static readonly string[] Names = new string[10] { "Park-Tek Central", "SkyStack Parking", "Undercroft Garage", "Neon Row Parking", "Gridlock Garage", "Park-Tek Eastside", "Low Level Parking", "Harbor Stack", "Blue Line Garage", "Park-Tek West" };

	public int index;

	public string privateOwner = "";

	public static Func<PublicGarage, string> AccessCheck;

	private Transform _lift;

	private Transform _door;

	private Vector3 _liftUp;

	private Vector3 _doorClosed;

	private Vector3 _doorPos;

	private Quaternion _liftRot;

	private float _pitDepth;

	private float _doorH;

	private float _doorT;

	private Vector2 _liftSize;

	public string DisplayName { get; private set; }

	public bool IsPrivate => !string.IsNullOrEmpty(privateOwner);

	public bool Busy { get; private set; }

	public string BusyText { get; private set; }

	public Vector3 DoorPosition => _doorPos;

	public Vector3 Outward => _liftRot * Vector3.forward;

	public Vector3 LiftTop => _liftUp;

	public static event Action<OwnedCarData> CarStored;

	public static event Action<OwnedCarData> CarRetrieved;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		All.Clear();
		PublicGarage.CarStored = null;
		PublicGarage.CarRetrieved = null;
	}

	public static PublicGarage Create(Transform parent, int index, int seed, Transform lift, float pitDepth, Vector2 liftSize, Transform rollDoor, float doorH, Vector3 terminalPos, Quaternion terminalRot, Vector3 door, Vector3 outward, float signWidth, string privateOwner = null, string privateName = null)
	{
		bool num = !string.IsNullOrEmpty(privateOwner);
		string text = (num ? (privateName ?? "Private Garage") : Names[(index + seed) % Names.Length]);
		GameObject gameObject = new GameObject((num ? "Private Garage (" : "Public Garage (") + text + ")");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.position = door;
		PublicGarage publicGarage = gameObject.AddComponent<PublicGarage>();
		publicGarage.index = index;
		publicGarage.DisplayName = text;
		publicGarage._lift = lift;
		publicGarage._liftUp = lift.position;
		publicGarage._liftRot = lift.rotation;
		publicGarage._pitDepth = pitDepth;
		publicGarage._liftSize = liftSize;
		publicGarage._door = rollDoor;
		publicGarage._doorClosed = rollDoor.localPosition;
		publicGarage._doorH = doorH;
		publicGarage._doorPos = door;
		publicGarage.privateOwner = privateOwner ?? "";
		if (!num)
		{
			VehicleSigns.Sign(gameObject.transform, door + Vector3.up * (doorH + 1.15f), outward, signWidth, text, "PUBLIC PARKING  ·  P", Accent);
			BladeSign(gameObject.transform, door + outward * 0.1f + Vector3.Cross(Vector3.up, outward) * (signWidth * 0.5f + 0.9f) + Vector3.up * (doorH + 1f), outward);
		}
		GameObject obj = new GameObject("Parking Terminal");
		obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
		obj.transform.SetPositionAndRotation(terminalPos, terminalRot);
		BoxCollider boxCollider = obj.AddComponent<BoxCollider>();
		boxCollider.center = new Vector3(0f, 0.8f, 0f);
		boxCollider.size = new Vector3(0.6f, 1.6f, 0.6f);
		obj.AddComponent<GarageTerminal>().Garage = publicGarage;
		if (!num)
		{
			MinimapMarker.Add(gameObject, MinimapIcon.Square, Accent, "P", text, clampToEdge: false, 21f, 11).category = MapCategory.Garage;
		}
		return publicGarage;
	}

	private static void BladeSign(Transform parent, Vector3 pos, Vector3 outward)
	{
		GameObject obj = new GameObject("P Sign", typeof(RectTransform));
		obj.transform.SetParent(parent, worldPositionStays: false);
		Vector3 vector = Vector3.Cross(Vector3.up, outward);
		Vector3 vector2 = pos + outward * 0.55f;
		GameObject obj2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
		obj2.name = "P Blade";
		UnityEngine.Object.DestroyImmediate(obj2.GetComponent<Collider>());
		obj2.transform.SetParent(parent, worldPositionStays: false);
		obj2.transform.SetPositionAndRotation(vector2, Quaternion.LookRotation(vector, Vector3.up));
		obj2.transform.localScale = new Vector3(0.94f, 0.94f, 0.05f);
		CityRuntimeMaterials.Ensure();
		obj2.GetComponent<Renderer>().sharedMaterial = CityRuntimeMaterials.TrimBlack;
		GameObject obj3 = GameObject.CreatePrimitive(PrimitiveType.Cube);
		obj3.name = "P Arm";
		UnityEngine.Object.DestroyImmediate(obj3.GetComponent<Collider>());
		obj3.transform.SetParent(parent, worldPositionStays: false);
		obj3.transform.SetPositionAndRotation(pos + outward * 0.05f + Vector3.up * 0.5f, Quaternion.LookRotation(outward, Vector3.up));
		obj3.transform.localScale = new Vector3(0.06f, 0.06f, 1.1f);
		obj3.GetComponent<Renderer>().sharedMaterial = CityRuntimeMaterials.TrimBlack;
		obj.transform.SetPositionAndRotation(vector2 - vector * 0.03f, Quaternion.LookRotation(vector, Vector3.up));
		RectTransform rectTransform = (RectTransform)obj.transform;
		rectTransform.sizeDelta = new Vector2(90f, 90f);
		rectTransform.localScale = Vector3.one * 0.01f;
		obj.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
		obj.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
		DeviceUI.Img(rectTransform, new Color(0.06f, 0.18f, 0.55f, 1f), DeviceUI.Round, "Back").rectTransform.FillParent();
		DeviceUI.Img(rectTransform, Color.white, DeviceUI.RoundBorder, "Frame").rectTransform.FillParent(4f, 4f, 4f, 4f);
		Text text = DeviceUI.Text(rectTransform, "P", DeviceFonts.Heavy, 64, Color.white, TextAnchor.MiddleCenter, wrap: false, "P");
		text.rectTransform.FillParent();
		DeviceUI.AddGlow(text, Accent, 0.8f);
		GameObject obj4 = UnityEngine.Object.Instantiate(obj, parent);
		obj4.name = "P Sign (back)";
		obj4.transform.SetPositionAndRotation(vector2 + vector * 0.03f, Quaternion.LookRotation(-vector, Vector3.up));
	}

	private bool OwnerNear()
	{
		if (AccessCheck != null && AccessCheck(this) != null)
		{
			return false;
		}
		CityPlayerController active = CityPlayerController.Active;
		if (active != null)
		{
			return (active.transform.position - _doorPos).sqrMagnitude < 56.25f;
		}
		return false;
	}

	private void OnEnable()
	{
		if (!All.Contains(this))
		{
			All.Add(this);
		}
	}

	private void OnDisable()
	{
		All.Remove(this);
	}

	private void Update()
	{
		if (!(_door == null))
		{
			bool flag = Busy || (IsPrivate ? OwnerNear() : CityNet.AnyoneNear(_doorPos, 7.5f)) || CarNearDoor(11f);
			_doorT = Mathf.MoveTowards(_doorT, flag ? 1f : 0f, Time.deltaTime * (flag ? 0.9f : 0.6f));
			float num = Mathf.SmoothStep(0f, 1f, _doorT);
			_door.localPosition = _doorClosed + Vector3.up * ((_doorH - 0.15f) * num);
		}
	}

	private bool CarNearDoor(float r)
	{
		if (IsPrivate && AccessCheck != null && AccessCheck(this) != null)
		{
			return false;
		}
		float num = r * r;
		foreach (CityVehicle item in CityVehicle.All)
		{
			if (!(item == null) && item.State != CityVehicle.Mode.Traffic && (item.transform.position - _doorPos).sqrMagnitude < num)
			{
				return true;
			}
		}
		return false;
	}

	private Vector3 LiftLocal(Vector3 world)
	{
		return Quaternion.Inverse(_liftRot) * (world - _liftUp);
	}

	private bool OnLift(Vector3 world, float margin)
	{
		Vector3 vector = LiftLocal(world);
		if (Mathf.Abs(vector.x) < _liftSize.x * 0.5f + margin && Mathf.Abs(vector.z) < _liftSize.y * 0.5f + margin)
		{
			return Mathf.Abs(vector.y) < 1.5f;
		}
		return false;
	}

	public CityVehicle CarOnLift()
	{
		foreach (CityVehicle item in CityVehicle.All)
		{
			if (item != null && item.State != CityVehicle.Mode.Traffic && OnLift(item.transform.position, 0.6f))
			{
				return item;
			}
		}
		return null;
	}

	public bool PersonOnLift()
	{
		CityPlayerController active = CityPlayerController.Active;
		if (active != null && !active.InVehicle && OnLift(active.transform.position, 0.3f))
		{
			return true;
		}
		foreach (Transform otherPlayer in CityNet.OtherPlayers)
		{
			if (otherPlayer != null && OnLift(otherPlayer.position, 0.3f))
			{
				return true;
			}
		}
		return false;
	}

	public string CheckStore(OwnedCarData c)
	{
		if (Busy)
		{
			return "The lift is busy.";
		}
		CityVehicle cityVehicle = OwnedCars.VehicleOf(c);
		if (cityVehicle == null)
		{
			return "That car is already in storage.";
		}
		if (CarOnLift() != cityVehicle)
		{
			return "Park it on the lift first.";
		}
		if (cityVehicle.Driven || cityVehicle.HasPassengers)
		{
			return "Everyone has to get out first.";
		}
		if (PersonOnLift())
		{
			return "Step off the lift.";
		}
		return null;
	}

	public string CheckRetrieve(OwnedCarData c)
	{
		if (Busy)
		{
			return "The lift is busy.";
		}
		if (c == null || !c.stored)
		{
			return "That car isn't in storage.";
		}
		if (CarOnLift() != null)
		{
			return "The lift is occupied. Move that car off it first.";
		}
		if (PersonOnLift())
		{
			return "Step off the lift.";
		}
		return null;
	}

	public string CheckTow(OwnedCarData c)
	{
		CityVehicle cityVehicle = OwnedCars.VehicleOf(c);
		if (cityVehicle == null)
		{
			return "That car is already in storage.";
		}
		if (cityVehicle.Driven || cityVehicle.HasPassengers)
		{
			return "Someone's in it.";
		}
		NetAccount current = NetAccounts.Current;
		long num = ShopService.Discounted(TowFee);
		if (current == null)
		{
			return "Sign in to VaultLine to pay the tow fee.";
		}
		if (current.balance < num)
		{
			return "The tow costs " + Bank.Format(num) + ".";
		}
		return null;
	}

	public bool Store(OwnedCarData c, out string message)
	{
		message = CheckStore(c);
		if (message != null)
		{
			return false;
		}
		StartCoroutine(StoreRoutine(c, OwnedCars.VehicleOf(c)));
		message = "Storing your " + c.DisplayName + "...";
		return true;
	}

	public bool Retrieve(OwnedCarData c, out string message)
	{
		message = CheckRetrieve(c);
		if (message != null)
		{
			return false;
		}
		StartCoroutine(RetrieveRoutine(c));
		message = "Bringing up your " + c.DisplayName + "...";
		return true;
	}

	public bool Tow(OwnedCarData c, out string message)
	{
		message = CheckTow(c);
		if (message != null)
		{
			return false;
		}
		long amount = ShopService.Discounted(TowFee);
		if (!Bank.TryWithdraw(NetAccounts.Current, amount, DisplayName + ": tow " + c.DisplayName + " [" + c.plate + "]", out message))
		{
			return false;
		}
		OwnedCars.Store(c, DisplayName);
		message = "Your " + c.DisplayName + " was towed into storage for " + Bank.Format(amount) + ".";
		DeviceSounds.Cash();
		Raise(PublicGarage.CarStored, c);
		return true;
	}

	private static void Raise(Action<OwnedCarData> e, OwnedCarData c)
	{
		try
		{
			e?.Invoke(c);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private void Hold(CityVehicle v, Vector3 pos, Quaternion rot)
	{
		if (!(v == null))
		{
			v.transform.SetPositionAndRotation(pos, rot);
			if (v.Body != null)
			{
				v.Body.position = pos;
				v.Body.rotation = rot;
			}
		}
	}

	private static void Freeze(CityVehicle v)
	{
		v.scriptedPose = true;
		if (!(v.Body == null))
		{
			if (!v.Body.isKinematic)
			{
				v.Body.linearVelocity = Vector3.zero;
				v.Body.angularVelocity = Vector3.zero;
			}
			v.Body.isKinematic = true;
			v.Body.interpolation = RigidbodyInterpolation.None;
		}
	}

	private static void Release(CityVehicle v)
	{
		if (!(v == null))
		{
			v.scriptedPose = false;
			if (!(v.Body == null))
			{
				v.Body.isKinematic = false;
				v.Body.interpolation = RigidbodyInterpolation.Interpolate;
				v.Body.WakeUp();
			}
		}
	}

	private Quaternion ParkRotation(Quaternion current)
	{
		Quaternion quaternion = _liftRot * Quaternion.Euler(0f, 180f, 0f);
		if (!(Quaternion.Angle(current, _liftRot) <= Quaternion.Angle(current, quaternion)))
		{
			return quaternion;
		}
		return _liftRot;
	}

	private IEnumerator StoreRoutine(OwnedCarData c, CityVehicle v)
	{
		Busy = true;
		BusyText = "Storing your " + c.DisplayName + "...";
		Freeze(v);
		Vector3 p0 = v.transform.position;
		Quaternion r0 = v.transform.rotation;
		Quaternion r1 = ParkRotation(Quaternion.Euler(0f, r0.eulerAngles.y, 0f));
		for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
		{
			if (v == null)
			{
				break;
			}
			float t2 = Mathf.SmoothStep(0f, 1f, t);
			Hold(v, Vector3.Lerp(p0, _liftUp, t2), Quaternion.Slerp(r0, r1, t2));
			yield return null;
		}
		for (float t = 0f; t < 1f; t += Time.deltaTime / 3.2f)
		{
			float num = Mathf.SmoothStep(0f, 1f, t);
			Vector3 vector = _liftUp + Vector3.down * ((_pitDepth + 0.3f) * num);
			_lift.position = vector;
			Hold(v, vector, r1);
			yield return null;
		}
		OwnedCars.Store(c, DisplayName);
		Raise(PublicGarage.CarStored, c);
		HUDMessages.Show(c.DisplayName.ToUpperInvariant() + " STORED AT " + DisplayName.ToUpperInvariant(), Accent);
		HUDAudio.Play(HUDAudio.Pickup, 0.6f, 0.9f);
		yield return RaiseLift(2.4f, null, Quaternion.identity);
		Busy = false;
		BusyText = null;
	}

	private IEnumerator RetrieveRoutine(OwnedCarData c)
	{
		Busy = true;
		BusyText = "Bringing up your " + c.DisplayName + "...";
		Vector3 down = _liftUp + Vector3.down * (_pitDepth + 0.3f);
		for (float t = 0f; t < 1f; t += Time.deltaTime / 1.8f)
		{
			_lift.position = Vector3.Lerp(_liftUp, down, Mathf.SmoothStep(0f, 1f, t));
			yield return null;
		}
		_lift.position = down;
		CityVehicle v = OwnedCars.Spawn(c, down, _liftRot, scripted: true);
		if (v != null)
		{
			Freeze(v);
		}
		yield return RaiseLift(3.2f, v, _liftRot);
		Release(v);
		Busy = false;
		BusyText = null;
		Raise(PublicGarage.CarRetrieved, c);
		HUDMessages.Show("YOUR " + c.DisplayName.ToUpperInvariant() + " IS READY", Accent);
		HUDAudio.Play(HUDAudio.Pickup, 0.7f, 1.2f);
	}

	private IEnumerator RaiseLift(float seconds, CityVehicle carry, Quaternion carryRot)
	{
		Vector3 from = _lift.position;
		for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
		{
			Vector3 vector = Vector3.Lerp(from, _liftUp, Mathf.SmoothStep(0f, 1f, t));
			_lift.position = vector;
			if (carry != null)
			{
				Hold(carry, vector, carryRot);
			}
			yield return null;
		}
		_lift.position = _liftUp;
		if (carry != null)
		{
			Hold(carry, _liftUp + Vector3.up * 0.02f, carryRot);
		}
	}

	private void OnDestroy()
	{
		if (!Busy)
		{
			return;
		}
		foreach (CityVehicle item in CityVehicle.All)
		{
			if (item != null && item.scriptedPose && OnLift(item.transform.position, 1f))
			{
				Release(item);
			}
		}
	}
}
