using CyberpunkCity;
using Districts;
using UnityEngine;
using UnityEngine.Rendering;

namespace Vehicles;

public class CarUnderglow : MonoBehaviour
{
	private Light _light;

	private Renderer[] _tubes;

	private Color _color;

	private float _phase;

	public static void Set(GameObject car, CityCarFactory.Model model, GlowKit kit, int layer)
	{
		CarUnderglow componentInChildren = car.GetComponentInChildren<CarUnderglow>(includeInactive: true);
		if (kit == null || string.IsNullOrEmpty(kit.id) || model == null)
		{
			if (componentInChildren != null)
			{
				Object.Destroy(componentInChildren.gameObject);
			}
		}
		else
		{
			if (componentInChildren != null && componentInChildren._color == kit.color)
			{
				return;
			}
			if (componentInChildren != null)
			{
				Object.Destroy(componentInChildren.gameObject);
			}
			GameObject gameObject = new GameObject("Underglow");
			Transform parent = car.transform;
			if (model.twoWheeler)
			{
				CityVehicle component = car.GetComponent<CityVehicle>();
				if (component != null)
				{
					parent = component.RideFrame;
				}
				else
				{
					Transform transform = car.transform.Find("Side Stand Lean");
					if (transform != null)
					{
						parent = transform;
					}
				}
			}
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.layer = layer;
			CarUnderglow carUnderglow = gameObject.AddComponent<CarUnderglow>();
			carUnderglow._color = kit.color;
			carUnderglow._phase = Random.value * 10f;
			Material m = DistrictMaterials.Glow(kit.color, 6f);
			float y = Mathf.Max(0.08f, model.wheelRadius * 0.45f);
			float z = model.length * 0.62f;
			float num = model.width * 0.5f - 0.18f;
			if (model.twoWheeler)
			{
				y = model.wheelRadius * 0.8f;
				num = 0.09f;
				z = Mathf.Max(0.3f, model.wheelBase - model.wheelRadius * 2f - 0.1f);
				carUnderglow._tubes = new Renderer[2];
			}
			else
			{
				carUnderglow._tubes = new Renderer[4];
			}
			int num2 = -1;
			int num3 = 0;
			while (num2 <= 1)
			{
				carUnderglow._tubes[num3] = Tube(gameObject.transform, new Vector3((float)num2 * num, y, (model.frontAxleZ + model.rearAxleZ) * 0.5f), model.twoWheeler ? new Vector3(0.035f, 0.03f, z) : new Vector3(0.05f, 0.04f, z), m, layer);
				num2 += 2;
				num3++;
			}
			if (!model.twoWheeler)
			{
				carUnderglow._tubes[2] = Tube(gameObject.transform, new Vector3(0f, y, model.frontAxleZ + model.wheelRadius + 0.1f), new Vector3(model.width * 0.62f, 0.04f, 0.05f), m, layer);
				carUnderglow._tubes[3] = Tube(gameObject.transform, new Vector3(0f, y, model.rearAxleZ - model.wheelRadius - 0.1f), new Vector3(model.width * 0.62f, 0.04f, 0.05f), m, layer);
			}
			GameObject gameObject2 = new GameObject("Underglow Light");
			gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
			gameObject2.transform.localPosition = new Vector3(0f, y, (model.frontAxleZ + model.rearAxleZ) * 0.5f);
			gameObject2.layer = layer;
			carUnderglow._light = gameObject2.AddComponent<Light>();
			carUnderglow._light.type = LightType.Point;
			carUnderglow._light.color = kit.color;
			carUnderglow._light.range = Mathf.Max(3.5f, model.length * 0.85f);
			carUnderglow._light.intensity = 3.2f;
			carUnderglow._light.shadows = LightShadows.None;
			if (layer == 29)
			{
				carUnderglow._light.cullingMask = 536870912;
			}
		}
	}

	private static Renderer Tube(Transform parent, Vector3 pos, Vector3 size, Material m, int layer)
	{
		GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
		obj.name = "Tube";
		Object.Destroy(obj.GetComponent<Collider>());
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.localPosition = pos;
		obj.transform.localScale = size;
		obj.layer = layer;
		Renderer component = obj.GetComponent<Renderer>();
		component.sharedMaterial = m;
		component.shadowCastingMode = ShadowCastingMode.Off;
		return component;
	}

	private void Update()
	{
		if (!(_light == null))
		{
			_light.intensity = 3.2f * (0.85f + 0.15f * Mathf.Sin(Time.time * 2.2f + _phase));
		}
	}
}
