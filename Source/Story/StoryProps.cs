using System;
using CyberpunkCity;
using Devices;
using UnityEngine;
using Vehicles;

namespace Story;

public static class StoryProps
{
	private sealed class OnUse : MonoBehaviour
	{
		public Func<GameObject> make;

		public GameObject made;
	}

	private sealed class Blink : MonoBehaviour
	{
		public Light light;

		private float _base = -1f;

		private void Update()
		{
			if (!(light == null))
			{
				if (_base < 0f)
				{
					_base = light.intensity;
				}
				light.intensity = ((Mathf.Repeat(Time.time, 0.8f) < 0.15f) ? _base : 0f);
			}
		}
	}

	private static readonly Color Ready = new Color(1f, 0.75f, 0.25f);

	private static readonly Color Done = new Color(0.35f, 1f, 0.5f);

	public static StoryProp Build(PropKind kind, Transform parent, Pose pose, out GameObject root)
	{
		Transform t = new GameObject("Prop - " + kind).transform;
		t.SetParent(parent, worldPositionStays: true);
		t.SetPositionAndRotation(pose.position, pose.rotation);
		root = t.gameObject;
		float num = 1f;
		switch (kind)
		{
		case PropKind.Terminal:
			Body(t, new Vector3(0f, 0.55f, -0.1f), new Vector3(1.1f, 1.1f, 0.6f), new Color(0.15f, 0.17f, 0.19f), 0.5f);
			CineKit.Box(t, new Vector3(0f, 1.45f, -0.15f), new Vector3(1f, 0.65f, 0.05f), CineKit.Lit(new Color(0.08f, 0.09f, 0.1f), 0.5f, 0.6f));
			Screen(t, new Vector3(0f, 1.45f, -0.12f), new Vector2(0.9f, 0.55f), new Color(0.08f, 0.28f, 0.3f));
			CineKit.Text3D(t, new Vector3(0f, 1.5f, -0.11f), Vector3.back, "ACCESS PORT\n<color=#7dffe0>STANDING BY</color>", 0.06f, new Color(0.7f, 1f, 0.95f), DeviceFonts.Display, 0.85f, TextAnchor.MiddleCenter, 2);
			break;
		case PropKind.Safe:
			Body(t, new Vector3(0f, 0.6f, -0.1f), new Vector3(1f, 1.2f, 0.9f), new Color(0.25f, 0.26f, 0.28f), 0.9f);
			CineKit.Pillar(t, new Vector3(0.2f, 0.6f, 0.36f), 0.18f, 0.04f, CineKit.Lit(new Color(0.8f, 0.7f, 0.3f), 1f, 0.8f));
			CineKit.Box(t, new Vector3(0.2f, 0.65f, 0.36f), new Vector3(0.18f, 0.18f, 0.04f), CineKit.Lit(new Color(0.8f, 0.7f, 0.3f), 1f, 0.8f), Quaternion.Euler(90f, 0f, 0f));
			num = 0.7f;
			break;
		case PropKind.Case:
		case PropKind.Files:
		case PropKind.Tape:
			Body(t, new Vector3(0f, 0.45f, -0.05f), new Vector3(1f, 0.9f, 0.7f), new Color(0.2f, 0.13f, 0.08f), 0.1f, 0.7f);
			switch (kind)
			{
			case PropKind.Case:
				CineKit.Box(t, new Vector3(0f, 0.97f, -0.05f), new Vector3(0.6f, 0.14f, 0.42f), CineKit.Lit(new Color(0.75f, 0.76f, 0.78f), 1f, 0.75f));
				CineKit.Box(t, new Vector3(0f, 0.97f, 0.165f), new Vector3(0.14f, 0.04f, 0.02f), CineKit.Lit(new Color(0.2f, 0.2f, 0.2f), 0.8f, 0.6f));
				break;
			case PropKind.Files:
			{
				for (int i = 0; i < 4; i++)
				{
					CineKit.Box(t, new Vector3(-0.15f + (float)i * 0.1f, 0.93f + (float)i * 0.03f, -0.05f), new Vector3(0.32f, 0.05f, 0.42f), CineKit.Lit((i % 2 == 0) ? new Color(0.85f, 0.75f, 0.45f) : new Color(0.6f, 0.2f, 0.15f)), Quaternion.Euler(0f, (float)i * 9f, 0f));
				}
				break;
			}
			default:
				CineKit.Box(t, new Vector3(0f, 0.95f, -0.05f), new Vector3(0.4f, 0.1f, 0.3f), CineKit.Lit(new Color(0.08f, 0.08f, 0.09f), 0.4f, 0.8f));
				CineKit.Pillar(t, new Vector3(-0.08f, 1f, -0.05f), 0.14f, 0.02f, CineKit.Lit(new Color(0.15f, 0.12f, 0.1f), 0.2f, 0.4f), shadows: false);
				CineKit.Pillar(t, new Vector3(0.08f, 1f, -0.05f), 0.14f, 0.02f, CineKit.Lit(new Color(0.15f, 0.12f, 0.1f), 0.2f, 0.4f), shadows: false);
				CineKit.Text3D(t, new Vector3(0f, 1.03f, -0.05f), Vector3.down, "RALLY // NOV 3026", 0.025f, new Color(1f, 0.8f, 0.4f), DeviceFonts.Display, 0.4f);
				break;
			}
			break;
		case PropKind.Crate:
			Body(t, new Vector3(0f, 0.5f, -0.1f), new Vector3(1.2f, 1f, 1f), new Color(0.35f, 0.27f, 0.16f), 0f, 0.3f);
			CineKit.Text3D(t, new Vector3(0f, 0.6f, 0.41f), Vector3.back, "HSC", 0.25f, new Color(0.15f, 0.12f, 0.08f), DeviceFonts.Heavy, 1f);
			break;
		case PropKind.Display:
			Body(t, new Vector3(0f, 0.45f, -0.1f), new Vector3(1.4f, 0.9f, 0.7f), new Color(0.12f, 0.08f, 0.06f), 0.3f, 0.6f);
			CineKit.Box(t, new Vector3(0f, 1.15f, -0.1f), new Vector3(1.36f, 0.5f, 0.66f), CineKit.Lit(new Color(0.7f, 0.85f, 0.9f), 0.2f, 0.95f), null, shadows: false);
			CineKit.TeddyBear(t, new Vector3(-0.3f, 0.92f, -0.1f), Quaternion.Euler(0f, 180f, 0f), 0.3f);
			CineKit.Pillar(t, new Vector3(0.3f, 0.92f, -0.1f), 0.12f, 0.03f, CineKit.Lit(new Color(1f, 0.82f, 0.35f), 1f, 0.85f), shadows: false);
			num = 1f;
			break;
		case PropKind.Charge:
			Body(t, new Vector3(0f, 1.6f, -0.35f), new Vector3(0.6f, 3.2f, 0.6f), new Color(0.4f, 0.4f, 0.38f), 0f, 0.25f);
			Used(t, delegate
			{
				GameObject gameObject2 = new GameObject("Charge");
				gameObject2.transform.SetParent(t, worldPositionStays: false);
				CineKit.Box(gameObject2.transform, new Vector3(0f, 1.1f, -0.03f), new Vector3(0.35f, 0.25f, 0.12f), CineKit.Lit(new Color(0.3f, 0.3f, 0.2f), 0.2f, 0.4f));
				Light light = CineKit.Point(gameObject2.transform, new Vector3(0f, 1.25f, 0.1f), new Color(1f, 0.1f, 0.05f), 1.5f, 1.5f);
				light.gameObject.AddComponent<Blink>().light = light;
				return gameObject2;
			});
			num = 1.1f;
			break;
		case PropKind.Valve:
			Body(t, new Vector3(0f, 1f, -0.3f), new Vector3(0.5f, 2f, 0.5f), new Color(0.3f, 0.35f, 0.38f), 0.8f, 0.45f);
			CineKit.Box(t, new Vector3(0f, 1.1f, 0f), new Vector3(0.12f, 0.12f, 0.4f), CineKit.Lit(new Color(0.4f, 0.42f, 0.45f), 0.9f, 0.5f));
			CineKit.Pillar(t, new Vector3(0f, 1.1f, 0.2f), 0.55f, 0.06f, CineKit.Lit(new Color(0.75f, 0.12f, 0.08f), 0.5f, 0.5f)).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
			break;
		case PropKind.Freezer:
		{
			Body(t, new Vector3(0f, 0.95f, -0.15f), new Vector3(1f, 1.9f, 0.8f), new Color(0.82f, 0.85f, 0.88f), 0.3f, 0.6f);
			CineKit.Box(t, new Vector3(0f, 1.2f, 0.26f), new Vector3(0.7f, 1f, 0.02f), CineKit.Lit(new Color(0.5f, 0.75f, 0.85f), 0.2f, 0.95f), null, shadows: false);
			for (int j = 0; j < 6; j++)
			{
				CineKit.Box(t, new Vector3(-0.2f + (float)(j % 3) * 0.2f, 0.95f + (float)(j / 3) * 0.4f, 0.1f), new Vector3(0.12f, 0.2f, 0.12f), CineKit.Lit(new Color(0.6f, 0.62f, 0.65f), 0.9f, 0.6f), null, shadows: false);
			}
			num = 1.1f;
			break;
		}
		case PropKind.Transmitter:
			Body(t, new Vector3(0f, 0.6f, -0.2f), new Vector3(0.9f, 1.2f, 0.7f), new Color(0.12f, 0.13f, 0.15f), 0.6f);
			CineKit.Box(t, new Vector3(0f, 2f, -0.2f), new Vector3(0.06f, 1.8f, 0.06f), CineKit.Lit(new Color(0.6f, 0.6f, 0.62f), 1f, 0.6f));
			CineKit.Ball(t, new Vector3(0f, 2.95f, -0.2f), 0.14f, CineKit.Glow(new Color(0.8f, 0.5f, 1f), 3f));
			break;
		case PropKind.Pylon:
			Body(t, new Vector3(0f, 1.4f, -0.3f), new Vector3(0.7f, 2.8f, 0.7f), new Color(0.85f, 0.88f, 0.92f), 0.4f, 0.6f);
			CineKit.Box(t, new Vector3(0f, 2.9f, -0.3f), new Vector3(0.9f, 0.15f, 0.9f), CineKit.Glow(new Color(0.3f, 0.85f, 1f), 3f), null, shadows: false);
			CineKit.Text3D(t, new Vector3(0f, 2f, 0.06f), Vector3.back, "HSC", 0.2f, new Color(0.2f, 0.5f, 0.8f), DeviceFonts.Heavy, 0.7f);
			break;
		case PropKind.Car:
		{
			Transform transform = new GameObject("Car").transform;
			transform.SetParent(t, worldPositionStays: false);
			transform.localPosition = new Vector3(0f, 0f, -1.3f);
			transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
			try
			{
				CarDisplay.Build(transform, CityCarFactory.Kind.Suv, CineKit.Lit(new Color(0.08f, 0.08f, 0.09f), 0.6f, 0.85f), collider: true);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
				Body(transform, new Vector3(0f, 0.75f, 0f), new Vector3(1.9f, 1.5f, 4.5f), new Color(0.1f, 0.1f, 0.1f), 0.6f);
			}
			num = 1f;
			break;
		}
		case PropKind.Locker:
			CineKit.Box(t, new Vector3(0f, 0.01f, -0.2f), new Vector3(1.4f, 0.02f, 0.9f), CineKit.Lit(new Color(0.25f, 0.18f, 0.12f), 0f, 0.3f), null, shadows: false);
			CineKit.Box(t, new Vector3(0.1f, 0.03f, -0.2f), new Vector3(0.22f, 0.03f, 0.85f), CineKit.Lit(new Color(0.32f, 0.22f, 0.14f), 0f, 0.3f), Quaternion.Euler(0f, 0f, 4f), shadows: false);
			num = 0.4f;
			break;
		case PropKind.Body:
		{
			Material m = CineKit.Lit(new Color(0.5f, 0.52f, 0.56f), 0.8f, 0.4f);
			Material m2 = CineKit.Lit(new Color(0.12f, 0.12f, 0.13f), 0.4f, 0.4f);
			CineKit.Box(t, new Vector3(0f, 0.35f, -0.35f), new Vector3(0.5f, 0.7f, 0.3f), m2, Quaternion.Euler(-15f, 0f, 0f));
			CineKit.Ball(t, new Vector3(0.05f, 0.85f, -0.4f), 0.25f, m, shadows: true);
			CineKit.Box(t, new Vector3(-0.12f, 0.1f, 0.05f), new Vector3(0.16f, 0.16f, 0.8f), m2);
			CineKit.Box(t, new Vector3(0.12f, 0.1f, 0.05f), new Vector3(0.16f, 0.16f, 0.8f), m2, Quaternion.Euler(0f, 12f, 0f));
			CineKit.Box(t, new Vector3(-0.32f, 0.3f, -0.25f), new Vector3(0.12f, 0.5f, 0.12f), m, Quaternion.Euler(0f, 0f, 20f));
			CineKit.Ball(t, new Vector3(0.08f, 0.9f, -0.27f), 0.06f, CineKit.Glow(new Color(0.3f, 0.9f, 1f), 2f));
			Block(t, new Vector3(0f, 0.4f, -0.25f), new Vector3(0.7f, 0.8f, 0.8f));
			num = 0.5f;
			break;
		}
		}
		CineKit.Box(t, new Vector3(0.38f, num + 0.55f, 0.05f), new Vector3(0.08f, 0.08f, 0.08f), CineKit.Glow(Ready), null, shadows: false).name = "Status";
		CineKit.PointAt(t, new Vector3(0f, num + 0.8f, 0.7f), Ready, 0.8f, 1.2f).name = "Status Light";
		GameObject gameObject = new GameObject("Use");
		gameObject.transform.SetParent(t, worldPositionStays: false);
		gameObject.transform.localPosition = new Vector3(0f, Mathf.Max(0.6f, num), 0.35f);
		BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
		boxCollider.size = new Vector3(1.4f, 1.8f, 1.2f);
		boxCollider.isTrigger = true;
		return gameObject.AddComponent<StoryProp>();
	}

	public static void MarkUsed(StoryProp p)
	{
		if (!(p == null))
		{
			Transform obj = ((p.transform.parent != null) ? p.transform.parent : p.transform);
			Transform transform = obj.Find("Status");
			if (transform != null)
			{
				transform.GetComponent<MeshRenderer>().sharedMaterial = CineKit.Glow(Done);
			}
			Transform transform2 = obj.Find("Status Light");
			if (transform2 != null)
			{
				transform2.GetComponent<Light>().color = Done;
			}
			OnUse component = obj.GetComponent<OnUse>();
			if (component != null && component.make != null && component.made == null)
			{
				component.made = component.make();
			}
			Transform transform3 = obj.Find("Screen");
			if (transform3 != null)
			{
				transform3.GetComponent<MeshRenderer>().sharedMaterial = CineKit.Glow(new Color(0.1f, 0.35f, 0.15f), 1.6f);
			}
		}
	}

	private static GameObject Body(Transform t, Vector3 c, Vector3 size, Color col, float metallic, float smooth = 0.5f)
	{
		GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
		gameObject.name = "Body";
		gameObject.transform.SetParent(t, worldPositionStays: false);
		gameObject.transform.localPosition = c;
		gameObject.transform.localScale = size;
		gameObject.GetComponent<MeshRenderer>().sharedMaterial = CineKit.Lit(col, metallic, smooth);
		return gameObject;
	}

	private static void Screen(Transform t, Vector3 c, Vector2 size, Color col)
	{
		CineKit.Box(t, c, new Vector3(size.x, size.y, 0.01f), CineKit.Glow(col, 1.4f), null, shadows: false).name = "Screen";
	}

	private static void Block(Transform t, Vector3 c, Vector3 size)
	{
		GameObject gameObject = new GameObject("Bound");
		gameObject.transform.SetParent(t, worldPositionStays: false);
		gameObject.transform.localPosition = c;
		gameObject.AddComponent<BoxCollider>().size = size;
	}

	private static void Used(Transform t, Func<GameObject> make)
	{
		t.gameObject.AddComponent<OnUse>().make = make;
	}
}
