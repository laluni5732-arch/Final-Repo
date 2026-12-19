using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameHUD;

public sealed class ItemInstance
{
	public readonly ItemDefinition Item;

	public readonly ItemModel Model;

	public readonly Transform Root;

	public readonly Transform Slide;

	public readonly Transform Mag;

	public readonly Transform Muzzle;

	private readonly List<Renderer> _renderers = new List<Renderer>();

	public Transform Optic { get; private set; }

	public SightType Sight { get; private set; }

	public Vector3 SightLocal { get; private set; }

	public float SightRelief { get; private set; } = 0.22f;

	public HandGrip RightGrip => Model.right.World(Root);

	public HandGrip LeftGrip => Model.left.World((Model.pumpAction && Slide != null) ? Slide : Root);

	public HandGrip MagGrip => Model.magGrip.World((Mag != null) ? Mag : Root);

	public Vector3 MuzzlePosition
	{
		get
		{
			if (!(Muzzle != null))
			{
				return Root.position;
			}
			return Muzzle.position;
		}
	}

	private ItemInstance(ItemDefinition item, ItemModel model, Transform root, Transform slide, Transform mag, Transform muzzle)
	{
		Item = item;
		Model = model;
		Root = root;
		Slide = slide;
		Mag = mag;
		Muzzle = muzzle;
		_renderers.AddRange(root.GetComponentsInChildren<Renderer>(includeInactive: true));
	}

	public static ItemInstance Create(ItemDefinition item, Transform parent, int layer, bool castShadows, string name = "Held Item")
	{
		ItemModel itemModel = ItemModels.Get((item != null) ? item.iconShape : ItemIconShape.Crate);
		Transform transform = new GameObject(name).transform;
		transform.gameObject.layer = layer;
		transform.SetParent(parent, worldPositionStays: false);
		if (item != null && item.model != null)
		{
			return CreateCustom(item, itemModel, transform, layer, castShadows);
		}
		Part(transform, "Body", itemModel.body, ItemModels.Materials(item, itemModel.bodySlots), layer, castShadows);
		Transform transform2 = null;
		Transform mag = null;
		Transform transform3 = null;
		if (itemModel.slide != null)
		{
			transform2 = Part(transform, "Slide", itemModel.slide, ItemModels.Materials(item, itemModel.slideSlots), layer, castShadows);
		}
		if (itemModel.mag != null)
		{
			mag = Part(transform, "Magazine", itemModel.mag, ItemModels.Materials(item, itemModel.magSlots), layer, castShadows);
		}
		SightType sightType = ((item is WeaponDefinition { Aimable: not false } weaponDefinition) ? weaponDefinition.sight : SightType.IronSights);
		if (sightType != SightType.IronSights && !itemModel.hasRail)
		{
			sightType = SightType.IronSights;
		}
		OpticModel opticModel = null;
		if (sightType != SightType.IronSights)
		{
			opticModel = ItemOptics.Get(sightType);
			transform3 = Part((itemModel.opticOnSlide && transform2 != null) ? transform2 : transform, "Optic (" + sightType.ToString() + ")", opticModel.mesh, ItemModels.Materials(item, opticModel.slots), layer, castShadows);
			transform3.localPosition = itemModel.opticMount;
		}
		else if (itemModel.irons != null)
		{
			Part(transform, "Iron Sights", itemModel.irons, ItemModels.Materials(item, itemModel.ironSlots), layer, castShadows);
		}
		Transform transform4 = new GameObject("Muzzle").transform;
		transform4.SetParent(transform, worldPositionStays: false);
		transform4.localPosition = itemModel.muzzle;
		ItemInstance itemInstance = new ItemInstance(item, itemModel, transform, transform2, mag, transform4)
		{
			Optic = transform3,
			Sight = sightType
		};
		if (opticModel != null)
		{
			itemInstance.SightLocal = itemModel.opticMount + opticModel.eyePoint;
			itemInstance.SightRelief = opticModel.relief;
		}
		else if (itemModel.hasIrons)
		{
			itemInstance.SightLocal = itemModel.ironSight;
			itemInstance.SightRelief = itemModel.ironRelief;
		}
		else
		{
			itemInstance.SightLocal = new Vector3(0f, itemModel.bounds.max.y + 0.004f, itemModel.right.point.z);
			itemInstance.SightRelief = 0.25f;
		}
		return itemInstance;
	}

	private static ItemInstance CreateCustom(ItemDefinition item, ItemModel shape, Transform root, int layer, bool shadows)
	{
		GameObject go = UnityEngine.Object.Instantiate(item.model, root);
		go.name = "Model";
		go.transform.localPosition = Vector3.zero;
		go.transform.localRotation = Quaternion.identity;
		Collider[] componentsInChildren = go.GetComponentsInChildren<Collider>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			UnityEngine.Object.Destroy(componentsInChildren[i]);
		}
		Rigidbody[] componentsInChildren2 = go.GetComponentsInChildren<Rigidbody>(includeInactive: true);
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			UnityEngine.Object.Destroy(componentsInChildren2[i]);
		}
		Transform[] componentsInChildren3 = go.GetComponentsInChildren<Transform>(includeInactive: true);
		for (int i = 0; i < componentsInChildren3.Length; i++)
		{
			componentsInChildren3[i].gameObject.layer = layer;
		}
		Renderer[] componentsInChildren4 = go.GetComponentsInChildren<Renderer>(includeInactive: true);
		Renderer[] array = componentsInChildren4;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].shadowCastingMode = (shadows ? ShadowCastingMode.On : ShadowCastingMode.Off);
		}
		ItemModel itemModel = new ItemModel
		{
			style = shape.style,
			muzzle = shape.muzzle,
			stock = shape.stock,
			loadPort = shape.loadPort,
			right = shape.right,
			left = shape.left,
			magEject = shape.magEject,
			magGrip = shape.magGrip,
			bounds = shape.bounds
		};
		if (componentsInChildren4.Length != 0)
		{
			Bounds bounds = new Bounds(root.InverseTransformPoint(componentsInChildren4[0].bounds.center), Vector3.zero);
			array = componentsInChildren4;
			for (int i = 0; i < array.Length; i++)
			{
				Bounds bounds2 = array[i].bounds;
				bounds.Encapsulate(root.InverseTransformPoint(bounds2.min));
				bounds.Encapsulate(root.InverseTransformPoint(bounds2.max));
			}
			itemModel.bounds = bounds;
		}
		itemModel.right = FromMarker(Marker("RightHand"), shape.right);
		Transform transform = Marker("LeftHand");
		itemModel.left = ((transform != null) ? FromMarker(transform, shape.left) : shape.left);
		Transform transform2 = Marker("MagGrip");
		if (transform2 != null)
		{
			itemModel.magGrip = FromMarker(transform2, shape.magGrip);
		}
		Transform transform3 = Marker("Muzzle");
		if (transform3 != null)
		{
			itemModel.muzzle = root.InverseTransformPoint(transform3.position);
		}
		Transform transform4 = Marker("Stock");
		if (transform4 != null)
		{
			itemModel.stock = root.InverseTransformPoint(transform4.position);
		}
		itemModel.pumpAction = false;
		Transform transform5 = new GameObject("Muzzle").transform;
		transform5.SetParent(root, worldPositionStays: false);
		transform5.localPosition = itemModel.muzzle;
		ItemInstance itemInstance = new ItemInstance(item, itemModel, root, null, null, transform5);
		SightType sightType = ((item is WeaponDefinition { Aimable: not false } weaponDefinition) ? weaponDefinition.sight : SightType.IronSights);
		Transform transform6 = Marker("OpticMount");
		Transform transform7 = Marker("Sight");
		if (sightType != SightType.IronSights && transform6 != null)
		{
			OpticModel opticModel = ItemOptics.Get(sightType);
			Transform transform8 = Part(root, "Optic (" + sightType.ToString() + ")", opticModel.mesh, ItemModels.Materials(item, opticModel.slots), layer, shadows);
			Vector3 vector = (transform8.localPosition = root.InverseTransformPoint(transform6.position));
			itemInstance.Optic = transform8;
			itemInstance.Sight = sightType;
			itemInstance.SightLocal = vector + opticModel.eyePoint;
			itemInstance.SightRelief = opticModel.relief;
			itemInstance._renderers.AddRange(transform8.GetComponentsInChildren<Renderer>(includeInactive: true));
		}
		else if (transform7 != null)
		{
			ItemModelInfo component = go.GetComponent<ItemModelInfo>();
			itemInstance.SightLocal = root.InverseTransformPoint(transform7.position);
			itemInstance.SightRelief = ((component != null) ? Mathf.Max(0.03f, component.sightRelief) : 0.2f);
			itemInstance.Sight = sightType;
		}
		else if (shape.hasIrons)
		{
			itemInstance.SightLocal = shape.ironSight;
			itemInstance.SightRelief = shape.ironRelief;
		}
		else
		{
			itemInstance.SightLocal = new Vector3(0f, itemModel.bounds.max.y + 0.004f, itemModel.right.point.z);
			itemInstance.SightRelief = 0.25f;
		}
		return itemInstance;
		HandGrip FromMarker(Transform t, HandGrip fallback)
		{
			if (t == null)
			{
				return fallback;
			}
			HandGrip result = (fallback.valid ? fallback : HandGrip.Rod(Vector3.zero, Vector3.up, Vector3.right));
			result.valid = true;
			result.kind = (fallback.valid ? fallback.kind : GripKind.Rod);
			ItemGripMarker component2 = t.GetComponent<ItemGripMarker>();
			if (component2 != null)
			{
				result.kind = component2.kind;
				result.fingers = component2.fingers;
				result.index = ((component2.index < 0f) ? component2.fingers : component2.index);
				result.thumb = component2.thumb;
			}
			result.point = root.InverseTransformPoint(t.position);
			result.axis = root.InverseTransformDirection(t.up).normalized;
			result.back = root.InverseTransformDirection(t.forward).normalized;
			return result;
		}
		Transform Marker(string n)
		{
			Transform[] componentsInChildren5 = go.GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform9 in componentsInChildren5)
			{
				if (string.Equals(transform9.name, n, StringComparison.OrdinalIgnoreCase))
				{
					return transform9;
				}
			}
			return null;
		}
	}

	private static Transform Part(Transform root, string name, Mesh mesh, Material[] mats, int layer, bool shadows)
	{
		GameObject gameObject = new GameObject(name);
		gameObject.layer = layer;
		gameObject.transform.SetParent(root, worldPositionStays: false);
		gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterials = mats;
		meshRenderer.shadowCastingMode = (shadows ? ShadowCastingMode.On : ShadowCastingMode.Off);
		meshRenderer.receiveShadows = shadows;
		meshRenderer.lightProbeUsage = LightProbeUsage.BlendProbes;
		return gameObject.transform;
	}

	public void SetSlide(float t)
	{
		if (Slide != null)
		{
			Slide.localPosition = Model.slideTravel * Mathf.Clamp01(t);
		}
	}

	public void SetMag(float outBy, float tilt = 0f)
	{
		if (!(Mag == null))
		{
			Mag.localPosition = Model.magEject * outBy;
			Mag.localRotation = Quaternion.Euler(tilt, 0f, 0f);
		}
	}

	public void SetVisible(bool on)
	{
		foreach (Renderer renderer in _renderers)
		{
			if (renderer != null)
			{
				renderer.enabled = on;
			}
		}
	}

	public void SetShadows(bool on)
	{
		foreach (Renderer renderer in _renderers)
		{
			if (renderer != null)
			{
				renderer.shadowCastingMode = (on ? ShadowCastingMode.On : ShadowCastingMode.Off);
			}
		}
	}

	public void Destroy()
	{
		if (Root != null)
		{
			UnityEngine.Object.Destroy(Root.gameObject);
		}
	}
}
