using CyberpunkCity;
using UnityEngine;
using UnityEngine.Rendering;

namespace Vehicles;

public static class CarDisplay
{
	private static Material _filmCabin;

	private static Material _filmSeat;

	private static Material _filmCarpet;

	public static GameObject Build(Transform parent, CityCarFactory.Kind kind, Material paint, bool collider, string name = null, Material rim = null, Material glass = null)
	{
		CityRuntimeMaterials.Ensure();
		CityCarFactory.Model model = CityCarFactory.Get(kind);
		GameObject gameObject = new GameObject(name ?? ("Display Car (" + kind.ToString() + ")"));
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		if (model == null)
		{
			return gameObject;
		}
		Material[] array = CityCarFactory.SlotMaterials(paint, null, lightsOn: true, darkRims: false);
		if (rim != null)
		{
			array[13] = rim;
		}
		if (glass != null)
		{
			array[2] = glass;
		}
		return Assemble(gameObject, model, array, collider);
	}

	public static GameObject BuildFilm(Transform parent, CityCarFactory.Kind kind, Material paint, string name = null)
	{
		CityRuntimeMaterials.Ensure();
		CityCarFactory.Model film = CityCarFactory.GetFilm(kind);
		GameObject gameObject = new GameObject(name ?? ("Film Car (" + kind.ToString() + ")"));
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		if (film == null)
		{
			return gameObject;
		}
		Material[] array = CityCarFactory.SlotMaterials(paint, null, lightsOn: true, darkRims: false);
		if (_filmCabin == null)
		{
			_filmCabin = Tint(CityRuntimeMaterials.CabinPlastic, "Film Car Cabin", new Color(0.11f, 0.105f, 0.1f), 0.35f);
		}
		if (_filmSeat == null)
		{
			_filmSeat = Tint(CityRuntimeMaterials.SeatFabric, "Film Car Seat", new Color(0.26f, 0.23f, 0.19f), 0.12f);
		}
		if (_filmCarpet == null)
		{
			_filmCarpet = Tint(CityRuntimeMaterials.SeatFabric, "Film Car Carpet", new Color(0.065f, 0.06f, 0.055f), 0.05f);
		}
		array[16] = _filmCabin;
		array[17] = _filmSeat;
		array[6] = _filmCarpet;
		return Assemble(gameObject, film, array, collider: false);
	}

	private static Material Tint(Material from, string name, Color c, float smooth)
	{
		Material material = ((from != null) ? new Material(from) : new Material(Shader.Find("Universal Render Pipeline/Lit")));
		material.name = name;
		material.hideFlags = HideFlags.DontSave;
		if (material.HasProperty("_BaseColor"))
		{
			material.SetColor("_BaseColor", c);
		}
		if (material.HasProperty("_Color"))
		{
			material.SetColor("_Color", c);
		}
		if (material.HasProperty("_Smoothness"))
		{
			material.SetFloat("_Smoothness", smooth);
		}
		return material;
	}

	private static GameObject Assemble(GameObject go, CityCarFactory.Model model, Material[] slots, bool collider)
	{
		Transform transform = go.transform;
		if (model.twoWheeler)
		{
			transform = new GameObject("Side Stand Lean").transform;
			transform.SetParent(go.transform, worldPositionStays: false);
			transform.localRotation = Quaternion.Euler(0f, 0f, 9f);
		}
		Part(transform, "Body", model.body, CityCarFactory.Model.Materials(model.bodySlots, slots), (!model.twoWheeler) ? ShadowCastingMode.On : ShadowCastingMode.TwoSided);
		for (int i = 0; i < 4; i++)
		{
			if (model.HasWheel(i))
			{
				CityCarFactory.Slot[] slots2;
				Mesh mesh = model.WheelMesh(i, out slots2);
				MeshRenderer meshRenderer = Part(transform, "Wheel " + i, mesh, CityCarFactory.Model.Materials(slots2, slots), model.twoWheeler ? ShadowCastingMode.On : ShadowCastingMode.Off);
				meshRenderer.transform.localPosition = model.WheelVisualPosition(i);
				meshRenderer.transform.localRotation = Quaternion.Euler(0f, (i % 2 == 0) ? 180f : 0f, 0f);
			}
		}
		if (model.steeringWheel != null)
		{
			MeshRenderer meshRenderer2 = Part(transform, model.twoWheeler ? "Handlebars" : "Steering Wheel", model.steeringWheel, CityCarFactory.Model.Materials(model.steeringSlots, slots), ShadowCastingMode.Off);
			meshRenderer2.transform.localPosition = model.wheelCenter;
			meshRenderer2.transform.localRotation = model.wheelRotation;
		}
		Part(go.transform, "Contact Shadow", model.shadow, new Material[1] { CityRuntimeMaterials.ContactShadow }, ShadowCastingMode.Off).receiveShadows = false;
		if (collider)
		{
			BoxCollider boxCollider = go.AddComponent<BoxCollider>();
			boxCollider.center = model.lowerBox.center;
			boxCollider.size = model.lowerBox.size;
			BoxCollider boxCollider2 = go.AddComponent<BoxCollider>();
			boxCollider2.center = model.cabinBox.center;
			boxCollider2.size = model.cabinBox.size;
		}
		return go;
	}

	private static MeshRenderer Part(Transform parent, string name, Mesh mesh, Material[] mats, ShadowCastingMode shadows)
	{
		GameObject gameObject = new GameObject(name);
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterials = mats;
		meshRenderer.shadowCastingMode = shadows;
		return meshRenderer;
	}

	public static void SetLayer(GameObject go, int layer)
	{
		Transform[] componentsInChildren = go.GetComponentsInChildren<Transform>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].gameObject.layer = layer;
		}
	}
}
