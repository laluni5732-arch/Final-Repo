using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bounties;

[DefaultExecutionOrder(450)]
public sealed class CarTrunk : CityInteractable
{
	private static readonly Dictionary<CityVehicle, CarTrunk> Trunks = new Dictionary<CityVehicle, CarTrunk>();

	private BoxCollider _box;

	private Transform _hinge;

	private Transform _lid;

	private Transform _cavity;

	private float _lidAngle;

	private float _closeAt = -1f;

	private bool _open;

	private Vector3 _boxCenter;

	private const float OpenAngle = 68f;

	private const float Swing = 0.35f;

	private static Mesh _cube;

	public CityVehicle Car { get; private set; }

	public BountyBody Body
	{
		get
		{
			if (Car == null)
			{
				return null;
			}
			foreach (BountyBody value in BountyBody.All.Values)
			{
				if (value != null && value.Mode == BodyMode.Trunk && value.Vehicle == Car)
				{
					return value;
				}
			}
			return null;
		}
	}

	public bool IsOpen => _open;

	public bool IsIdle
	{
		get
		{
			if (!_open && _lidAngle <= 0.01f)
			{
				return _closeAt < 0f;
			}
			return false;
		}
	}

	public override string Prompt
	{
		get
		{
			if (Car == null || !Car.gameObject.activeInHierarchy)
			{
				return null;
			}
			BodyCarrier local = BodyCarrier.Local;
			if (local == null || local.Busy)
			{
				return null;
			}
			BountyBody body = Body;
			BountyBody holding = local.Holding;
			if (holding != null && holding.CarriedOnFootByLocal)
			{
				if (!Usable(Car))
				{
					return null;
				}
				if (!(body != null))
				{
					return "Put " + holding.Definition.subjectName + "'s body in the trunk";
				}
				return "There's already a body in this trunk";
			}
			if (holding == null && body != null && Car.Speed < 1f)
			{
				if (body.GrabPending)
				{
					return "...";
				}
				return "Take " + body.Definition.subjectName + "'s body out of the trunk";
			}
			return null;
		}
	}

	public float LidAngle => _lidAngle;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Trunks.Clear();
	}

	public static CarTrunk For(CityVehicle car)
	{
		if (!(car != null) || !Trunks.TryGetValue(car, out var value) || !(value != null))
		{
			return null;
		}
		return value;
	}

	public static CarTrunk Ensure(CityVehicle car)
	{
		if (car == null || car.Model == null || car.Model.twoWheeler)
		{
			return null;
		}
		CarTrunk carTrunk = For(car);
		if (carTrunk != null)
		{
			return carTrunk;
		}
		carTrunk = new GameObject("Trunk - " + car.name)
		{
			layer = 2
		}.AddComponent<CarTrunk>();
		carTrunk.Init(car);
		Trunks[car] = carTrunk;
		return carTrunk;
	}

	public static void Collect(List<CarTrunk> into)
	{
		into.Clear();
		foreach (CarTrunk value in Trunks.Values)
		{
			into.Add(value);
		}
	}

	private void Init(CityVehicle car)
	{
		Car = car;
		CityCarFactory.Model model = car.Model;
		Bounds lowerBox = model.lowerBox;
		_boxCenter = new Vector3(0f, lowerBox.max.y + 0.05f, lowerBox.min.z + 0.35f);
		_box = base.gameObject.AddComponent<BoxCollider>();
		_box.isTrigger = true;
		_box.size = new Vector3(Mathf.Max(0.8f, model.width * 0.8f), 0.7f, 1f);
		Follow();
	}

	private void LateUpdate()
	{
		if (Car == null)
		{
			Remove();
			return;
		}
		Follow();
		if (_closeAt >= 0f && Time.time >= _closeAt)
		{
			_closeAt = -1f;
			Close();
		}
		float num = (_open ? 68f : 0f);
		if (!Mathf.Approximately(_lidAngle, num))
		{
			_lidAngle = Mathf.MoveTowards(_lidAngle, num, 194.28572f * Time.deltaTime);
			PoseLid();
		}
	}

	private void Follow()
	{
		Transform transform = Car.transform;
		base.transform.SetPositionAndRotation(transform.TransformPoint(_boxCenter), transform.rotation);
		bool flag = Car.gameObject.activeInHierarchy && !Car.DistantTraffic;
		if (_box.enabled != flag)
		{
			_box.enabled = flag;
		}
	}

	private static bool Usable(CityVehicle car)
	{
		if (car.Model == null || car.Model.twoWheeler)
		{
			return false;
		}
		if (car.interactionProxy != null)
		{
			return false;
		}
		if (car.Speed > 1f)
		{
			return false;
		}
		if (car.State == CityVehicle.Mode.Traffic && car.Occupant != null)
		{
			return false;
		}
		return true;
	}

	public override void Interact()
	{
		BodyCarrier local = BodyCarrier.Local;
		if (!(local == null) && !(Car == null))
		{
			BountyBody holding = local.Holding;
			if ((!(holding != null) || !holding.CarriedOnFootByLocal || !(Body != null)) && (!(holding != null) || !holding.CarriedOnFootByLocal || Usable(Car)))
			{
				local.UseTrunk(this);
			}
		}
	}

	public void Open()
	{
		_open = true;
		_closeAt = -1f;
		EnsureLid();
		BountyFX.Sound(BountyFX.Thud, base.transform.position, 0.35f, 1.7f);
	}

	public void Close()
	{
		_open = false;
		_closeAt = -1f;
	}

	public void CloseSoon(float seconds)
	{
		if (!_open)
		{
			Open();
		}
		_closeAt = Time.time + Mathf.Max(0f, seconds);
	}

	public void Remove()
	{
		if (Car != null && Trunks.TryGetValue(Car, out var value) && value == this)
		{
			Trunks.Remove(Car);
		}
		if (_hinge != null)
		{
			Object.Destroy(_hinge.gameObject);
		}
		if (_cavity != null)
		{
			Object.Destroy(_cavity.gameObject);
		}
		Object.Destroy(base.gameObject);
	}

	private void OnDestroy()
	{
		if (Car != null && Trunks.TryGetValue(Car, out var value) && value == this)
		{
			Trunks.Remove(Car);
		}
		if (_hinge != null)
		{
			Object.Destroy(_hinge.gameObject);
		}
		if (_cavity != null)
		{
			Object.Destroy(_cavity.gameObject);
		}
	}

	private void EnsureLid()
	{
		if (!(_hinge != null) && !(Car == null))
		{
			if (_cube == null)
			{
				GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
				_cube = obj.GetComponent<MeshFilter>().sharedMesh;
				Object.DestroyImmediate(obj);
			}
			Bounds lowerBox = Car.Model.lowerBox;
			float num = Mathf.Min(0.95f, lowerBox.size.z * 0.24f);
			float num2 = lowerBox.size.x * 0.84f;
			Transform rideFrame = Car.RideFrame;
			_hinge = new GameObject("Trunk Lid Hinge").transform;
			_hinge.SetParent(rideFrame, worldPositionStays: false);
			_hinge.localPosition = new Vector3(0f, lowerBox.max.y + 0.014f, lowerBox.min.z + num);
			_lid = Panel("Trunk Lid", _hinge, new Vector3(0f, 0.012f, (0f - num) * 0.5f), new Vector3(num2, 0.035f, num), PaintOf(Car));
			_cavity = Panel("Trunk Opening", rideFrame, new Vector3(0f, lowerBox.max.y + 0.006f, lowerBox.min.z + num * 0.5f + 0.02f), new Vector3(num2 * 0.94f, 0.01f, num * 0.9f), CityRuntimeMaterials.Underbody);
			PoseLid();
		}
	}

	private static Transform Panel(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
	{
		GameObject obj = new GameObject(name);
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.localPosition = pos;
		obj.transform.localScale = size;
		obj.AddComponent<MeshFilter>().sharedMesh = _cube;
		MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
		if (mat != null)
		{
			meshRenderer.sharedMaterial = mat;
		}
		meshRenderer.shadowCastingMode = ShadowCastingMode.On;
		return obj.transform;
	}

	private static Material PaintOf(CityVehicle car)
	{
		CityCarFactory.Model model = car.Model;
		MeshRenderer[] componentsInChildren = car.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
		foreach (MeshRenderer meshRenderer in componentsInChildren)
		{
			if (meshRenderer.name != "Body")
			{
				continue;
			}
			Material[] sharedMaterials = meshRenderer.sharedMaterials;
			if (model.bodySlots != null)
			{
				for (int j = 0; j < model.bodySlots.Length && j < sharedMaterials.Length; j++)
				{
					if (model.bodySlots[j] == CityCarFactory.Slot.Paint && sharedMaterials[j] != null)
					{
						return sharedMaterials[j];
					}
				}
			}
			if (sharedMaterials.Length != 0)
			{
				return sharedMaterials[0];
			}
		}
		return CityRuntimeMaterials.TrimBlack;
	}

	private void PoseLid()
	{
		if (!(_hinge == null))
		{
			bool flag = _lidAngle > 0.5f;
			_hinge.localRotation = Quaternion.Euler(_lidAngle, 0f, 0f);
			if (_hinge.gameObject.activeSelf != flag)
			{
				_hinge.gameObject.SetActive(flag);
			}
			if (_cavity != null && _cavity.gameObject.activeSelf != flag)
			{
				_cavity.gameObject.SetActive(flag);
			}
		}
	}
}
