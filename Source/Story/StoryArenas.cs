using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using UnityEngine;
using UnityEngine.Rendering;
using Vehicles;

namespace Story;

public static class StoryArenas
{
	private sealed class Shell
	{
		public StoryArena a;

		public Transform root;

		public float w;

		public float d;

		public float h;

		public Color accent;

		public System.Random rng;

		public Vector3 L(float fx, float fz, float y = 0f)
		{
			return new Vector3(fx * w, y, fz * d);
		}
	}

	private class Pulse : MonoBehaviour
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
				light.intensity = _base * (0.15f + 0.85f * Mathf.Abs(Mathf.Sin(Time.time * 2.6f)));
			}
		}
	}

	private static readonly Vector2[] CoverSlots = new Vector2[5]
	{
		new Vector2(-0.22f, -0.18f),
		new Vector2(0.22f, -0.18f),
		new Vector2(-0.4f, 0.22f),
		new Vector2(0.4f, 0.22f),
		new Vector2(0f, 0.17f)
	};

	private static readonly Color Warm = new Color(1f, 0.84f, 0.64f);

	private static readonly Color Cool = new Color(0.82f, 0.92f, 1f);

	private const float WallMargin = 0.08f;

	private const float TouchSlack = 0.03f;

	private const float FloorBand = 0.12f;

	private static readonly List<Collider> Scratch = new List<Collider>();

	private static readonly Vector2[] Candidates = MakeCandidates();

	public const float InteriorHeight = 1400f;

	internal const string ShellName = "Shell";

	public static StoryArena Build(MissionDef m, Vector3 above, Vector3 outward, Vector3 exit, Quaternion exitRot, string facility)
	{
		StoryArena storyArena = m.arena switch
		{
			ArenaKind.Hospital => Hospital(above, exit, exitRot), 
			ArenaKind.Bar => Bar(above, exit, exitRot), 
			ArenaKind.Penthouse => Penthouse(above, exit, exitRot, facility), 
			ArenaKind.Roof => Roof(above, outward, exit, exitRot, facility), 
			ArenaKind.Garage => Garage(m, above, exit, exitRot), 
			ArenaKind.Warehouse => Warehouse(m, above, exit, exitRot), 
			ArenaKind.Lab => Lab(m, above, exit, exitRot), 
			ArenaKind.Office => Office(m, above, exit, exitRot), 
			ArenaKind.House => House(m, above, exit, exitRot), 
			ArenaKind.Yard => Yard(m, above, exit, exitRot), 
			ArenaKind.Den => Den(m, above, exit, exitRot), 
			ArenaKind.ServerRoom => ServerRoom(m, above, exit, exitRot), 
			ArenaKind.Pawn => Pawn(m, above, exit, exitRot), 
			ArenaKind.Pit => Pit(m, above, exit, exitRot), 
			ArenaKind.Tunnel => Tunnel(m, above, exit, exitRot), 
			ArenaKind.Kitchen => Kitchen(m, above, exit, exitRot), 
			ArenaKind.Scrapyard => Scrapyard(m, above, exit, exitRot), 
			ArenaKind.Club => Club(m, above, exit, exitRot), 
			ArenaKind.Mansion => Mansion(m, above, exit, exitRot), 
			ArenaKind.Vault => Vault(m, above, exit, exitRot), 
			ArenaKind.Lobby => Lobby(m, above, exit, exitRot, facility), 
			_ => Warehouse(m, above, exit, exitRot), 
		};
		if (storyArena == null)
		{
			return null;
		}
		if (!string.IsNullOrEmpty(m.caption))
		{
			storyArena.caption = m.caption;
		}
		if (m.interiorless)
		{
			storyArena.interior = false;
		}
		if (m.hazards)
		{
			Hazards(storyArena);
		}
		if (m.dim < 0.999f)
		{
			Dim(storyArena.root, m.dim);
		}
		Tidy(storyArena);
		return storyArena;
	}

	private static void Dim(Transform root, float k)
	{
		Light[] componentsInChildren = root.GetComponentsInChildren<Light>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].intensity *= Mathf.Clamp(k, 0.2f, 1f);
		}
	}

	private static Shell NewShell(MissionDef m, string name, Vector3 above, Vector3 exit, Quaternion exitRot, float w, float d, float h, Material floor, Material wall, Material ceiling, Color trim, string exitLabel, bool open = false, float yOffset = 0f)
	{
		StoryArena storyArena = new StoryArena
		{
			id = m.id,
			caption = (m.caption ?? name.ToUpperInvariant()),
			exit = exit,
			exitRot = exitRot,
			interior = !open
		};
		Transform transform = (storyArena.root = NewRoot(name, new Vector3(above.x, 1400f + yOffset, above.z), 0f));
		storyArena.floorY = transform.position.y;
		Shell shell = new Shell
		{
			a = storyArena,
			root = transform,
			w = w,
			d = d,
			h = h,
			accent = trim,
			rng = new System.Random(m.id.GetHashCode() ^ m.variant)
		};
		if (open)
		{
			OpenLot(transform, w, d, h, floor, wall);
		}
		else
		{
			Room(transform, w, d, h, floor, wall, ceiling, CineKit.Glow(trim, 2f));
		}
		storyArena.exitDoor = ExitDoor(transform, new Vector3(0f, 0f, (0f - d) * 0.5f + 0.06f), 0f, trim, exitLabel, null, null);
		storyArena.spawn = transform.TransformPoint(new Vector3(0f, 0.05f, (0f - d) * 0.5f + 2.4f));
		storyArena.spawnRot = transform.rotation;
		storyArena.enemySpots.AddRange(new Vector3[8]
		{
			P(transform, -0.3f * w, 0f),
			P(transform, 0.3f * w, 0f),
			P(transform, -0.15f * w, 0.2f * d),
			P(transform, 0.15f * w, 0.2f * d),
			P(transform, 0f, 0.3f * d),
			P(transform, -0.36f * w, 0.33f * d),
			P(transform, 0.36f * w, 0.33f * d),
			P(transform, 0f, 0.06f * d)
		});
		storyArena.waveSpots.AddRange(new Vector3[3]
		{
			P(transform, (0f - w) * 0.5f + 1.2f, 0.1f * d),
			P(transform, w * 0.5f - 1.2f, 0.1f * d),
			P(transform, -0.2f * w, d * 0.5f - 1.2f)
		});
		storyArena.bossSpot = P(transform, 0f, 0.38f * d);
		storyArena.hasLootSpot = true;
		storyArena.lootSpot = Spot(transform, 0.25f * w, d * 0.5f - 0.9f, 180f);
		storyArena.useSpots.Add(Spot(transform, (0f - w) * 0.5f + 0.9f, -0.1f * d, 90f));
		storyArena.useSpots.Add(Spot(transform, w * 0.5f - 0.9f, -0.1f * d, -90f));
		storyArena.useSpots.Add(Spot(transform, -0.3f * w, d * 0.5f - 0.9f, 180f));
		storyArena.useSpots.Add(Spot(transform, (0f - w) * 0.5f + 0.9f, 0.3f * d, 90f));
		storyArena.SetInner(w, d, Mathf.Max(h, 3f));
		KeepDoorClear(storyArena, (0f - d) * 0.5f);
		if (!open)
		{
			WaveDoor(shell, new Vector3((0f - w) * 0.5f + 0.05f, 0f, 0.1f * d), 90f);
			WaveDoor(shell, new Vector3(w * 0.5f - 0.05f, 0f, 0.1f * d), -90f);
			WaveDoor(shell, new Vector3(-0.2f * w, 0f, d * 0.5f - 0.05f), 180f);
			storyArena.keepClear.Add(new Bounds(new Vector3((0f - w) * 0.5f + 1.1f, 1.4f, 0.1f * d), new Vector3(2.2f, 2.8f, 2.6f)));
			storyArena.keepClear.Add(new Bounds(new Vector3(w * 0.5f - 1.1f, 1.4f, 0.1f * d), new Vector3(2.2f, 2.8f, 2.6f)));
			storyArena.keepClear.Add(new Bounds(new Vector3(-0.2f * w, 1.4f, d * 0.5f - 1.1f), new Vector3(2.6f, 2.8f, 2.2f)));
		}
		return shell;
	}

	private static Pose Spot(Transform root, float x, float z, float yaw)
	{
		return new Pose(root.TransformPoint(new Vector3(x, 0f, z)), root.rotation * Quaternion.Euler(0f, yaw, 0f));
	}

	private static void OpenLot(Transform p, float w, float d, float h, Material ground, Material fence)
	{
		ShellPiece(p, new Vector3(0f, -0.15f, 0f), new Vector3(w + 0.6f, 0.3f, d + 0.6f), ground, shadows: false);
		ShellPiece(p, new Vector3(0f, h * 0.5f, d * 0.5f + 0.15f), new Vector3(w + 0.6f, h, 0.3f), fence);
		ShellPiece(p, new Vector3(0f, h * 0.5f, (0f - d) * 0.5f - 0.15f), new Vector3(w + 0.6f, h, 0.3f), fence);
		ShellPiece(p, new Vector3(w * 0.5f + 0.15f, h * 0.5f, 0f), new Vector3(0.3f, h, d), fence);
		ShellPiece(p, new Vector3((0f - w) * 0.5f - 0.15f, h * 0.5f, 0f), new Vector3(0.3f, h, d), fence);
		Block(p, new Vector3(0f, h + 7f, d * 0.5f + 0.2f), new Vector3(w + 1f, 14f, 0.4f));
		Block(p, new Vector3(0f, h + 7f, (0f - d) * 0.5f - 0.2f), new Vector3(w + 1f, 14f, 0.4f));
		Block(p, new Vector3(w * 0.5f + 0.2f, h + 7f, 0f), new Vector3(0.4f, 14f, d + 1f));
		Block(p, new Vector3((0f - w) * 0.5f - 0.2f, h + 7f, 0f), new Vector3(0.4f, 14f, d + 1f));
		System.Random random = new System.Random(77);
		Material m = CineKit.Lit(new Color(0.04f, 0.045f, 0.06f), 0.2f, 0.4f);
		for (int i = 0; i < 4; i++)
		{
			Quaternion quaternion = Quaternion.Euler(0f, (float)i * 90f, 0f);
			float num = ((i % 2 == 0) ? w : d);
			float num2 = ((i % 2 == 0) ? d : w) * 0.5f + 18f;
			for (float num3 = (0f - num) * 0.6f; num3 < num * 0.6f; num3 += 7f + (float)random.NextDouble() * 6f)
			{
				float num4 = 18f + (float)random.NextDouble() * 40f;
				float num5 = 5f + (float)random.NextDouble() * 6f;
				CineKit.Box(p, quaternion * new Vector3(num3, num4 * 0.5f - 6f, num2 + (float)random.NextDouble() * 10f), quaternion * new Vector3(num5, num4, num5), m, null, shadows: false);
				for (int j = 0; j < 6; j++)
				{
					CineKit.Box(p, quaternion * new Vector3(num3 + ((float)random.NextDouble() - 0.5f) * num5 * 0.8f, (float)random.NextDouble() * num4 - 4f, num2 - num5 * 0.5f - 0.05f), new Vector3(0.6f, 0.4f, 0.6f), CineKit.Glow(Color.HSVToRGB(0.05f + (float)random.NextDouble() * 0.6f, 0.4f, 1f), 1.5f), null, shadows: false);
				}
			}
		}
	}

	private static void WaveDoor(Shell s, Vector3 c, float yaw)
	{
		Transform transform = new GameObject("Side Door").transform;
		transform.SetParent(s.root, worldPositionStays: false);
		transform.localPosition = c;
		transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
		CineKit.Box(transform, new Vector3(0f, 1.1f, 0.02f), new Vector3(1.3f, 2.2f, 0.06f), CineKit.Lit(new Color(0.1f, 0.1f, 0.11f), 0.6f, 0.45f));
		CineKit.Box(transform, new Vector3(0f, 2.28f, 0.04f), new Vector3(1.4f, 0.06f, 0.06f), CineKit.Glow(new Color(1f, 0.2f, 0.15f), 2.5f), null, shadows: false);
		CineKit.Box(transform, new Vector3(0.48f, 1.05f, 0.06f), new Vector3(0.06f, 0.2f, 0.04f), CineKit.Lit(new Color(0.6f, 0.6f, 0.62f), 1f, 0.7f), null, shadows: false);
	}

	private static void Lamps(Shell s, Color c, float lux, int nx = 3, int nz = 2, bool panel = true)
	{
		for (int i = 0; i < nx; i++)
		{
			for (int j = 0; j < nz; j++)
			{
				float x = ((nx == 1) ? 0f : (-0.33f + 0.66f * (float)i / (float)(nx - 1))) * s.w;
				float z = ((nz == 1) ? 0f : (-0.25f + 0.55f * (float)j / (float)(nz - 1))) * s.d;
				Vector3 vector = new Vector3(x, s.h - 0.15f, z);
				if (panel)
				{
					CineKit.Box(s.root, vector + Vector3.up * 0.08f, new Vector3(1.8f, 0.04f, 0.5f), CineKit.Glow(c, 2.2f), null, shadows: false);
				}
				else
				{
					CineKit.Ball(s.root, vector, 0.3f, CineKit.Glow(c, 3f));
				}
				CineKit.PointAt(s.root, vector + Vector3.down * 0.2f, c, lux, s.h);
			}
		}
	}

	private static void Hanging(Shell s, Vector3 at, Color c, float lux)
	{
		CineKit.Box(s.root, new Vector3(at.x, (s.h + at.y) * 0.5f, at.z), new Vector3(0.02f, s.h - at.y, 0.02f), CineKit.Lit(new Color(0.05f, 0.05f, 0.05f)), null, shadows: false);
		CineKit.Pillar(s.root, at, 0.55f, 0.25f, CineKit.Lit(new Color(0.15f, 0.16f, 0.14f), 0.7f, 0.5f), shadows: false);
		CineKit.Ball(s.root, at, 0.2f, CineKit.Glow(c, 3.5f));
		CineKit.PointAt(s.root, at + Vector3.down * 0.15f, c, lux, at.y);
	}

	private static GameObject Crate(Shell s, Vector3 pos, Vector3 size, Material m, float yaw = 0f)
	{
		return Solid(s.root, pos + Vector3.up * size.y * 0.5f, size, m, yaw);
	}

	private static void Crates(Shell s, Vector3 pos, Material a, Material b)
	{
		float num = (float)s.rng.NextDouble() * 30f - 15f;
		Transform transform = new GameObject("Crates").transform;
		transform.SetParent(s.root, worldPositionStays: false);
		transform.localPosition = pos;
		float num2 = ((pos.x + 1.65f > s.w * 0.5f - 0.1f) ? (-1f) : 1f);
		Solid(transform, new Vector3(0f, 0.55f, 0f), new Vector3(1.3f, 1.1f, 1.3f), a, num);
		Solid(transform, new Vector3(0.9f * num2, 0.45f, 0.3f), new Vector3(1f, 0.9f, 1f), b, num + 10f);
		if (s.rng.NextDouble() < 0.6)
		{
			Solid(transform, new Vector3(0.1f * num2, 1.5f, 0.05f), new Vector3(1f, 0.8f, 1f), b, num - 8f);
		}
	}

	private static GameObject Drum(Shell s, Vector3 pos, float dia, float height, Material m)
	{
		GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
		gameObject.name = "Drum";
		gameObject.transform.SetParent(s.root, worldPositionStays: false);
		gameObject.transform.localPosition = pos + Vector3.up * height * 0.5f;
		gameObject.transform.localScale = new Vector3(dia, height * 0.5f, dia);
		gameObject.GetComponent<MeshRenderer>().sharedMaterial = m;
		if (height < dia)
		{
			CapsuleCollider component = gameObject.GetComponent<CapsuleCollider>();
			if (component != null)
			{
				component.enabled = false;
				UnityEngine.Object.Destroy(component);
			}
			gameObject.AddComponent<BoxCollider>().size = new Vector3(1f, 2f, 1f);
		}
		return gameObject;
	}

	private static void Car(Shell s, Vector3 pos, float yaw, CityCarFactory.Kind kind, Color paint)
	{
		Transform transform = new GameObject("Parked Car").transform;
		transform.SetParent(s.root, worldPositionStays: false);
		transform.localPosition = pos;
		transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
		try
		{
			CarDisplay.Build(transform, kind, CineKit.Lit(paint, 0.55f, 0.8f), collider: true);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
			Solid(transform, new Vector3(0f, 0.7f, 0f), new Vector3(1.9f, 1.4f, 4.4f), CineKit.Lit(paint, 0.5f, 0.7f));
		}
	}

	private static void Shelf(Shell s, Vector3 pos, float yaw, float len, float height, Material frame, float itemSat = 0.5f)
	{
		Transform transform = new GameObject("Shelf").transform;
		transform.SetParent(s.root, worldPositionStays: false);
		transform.localPosition = pos;
		transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
		Solid(transform, new Vector3(0f, height * 0.5f, 0f), new Vector3(len, height, 0.55f), CineKit.Lit(new Color(0.06f, 0.06f, 0.06f)), 0f, shadows: false);
		int num = Mathf.Max(2, Mathf.RoundToInt(height / 0.55f));
		for (int i = 0; i <= num; i++)
		{
			CineKit.Box(transform, new Vector3(0f, 0.08f + (float)i * (height - 0.1f) / (float)num, 0.02f), new Vector3(len + 0.04f, 0.04f, 0.6f), frame);
		}
		for (int j = 0; j < num; j++)
		{
			for (float num2 = (0f - len) * 0.5f + 0.25f; num2 < len * 0.5f - 0.2f; num2 += 0.3f + (float)s.rng.NextDouble() * 0.4f)
			{
				if (!(s.rng.NextDouble() < 0.25))
				{
					float num3 = 0.15f + (float)s.rng.NextDouble() * 0.3f;
					Color c = Color.HSVToRGB((float)s.rng.NextDouble(), itemSat * (float)s.rng.NextDouble(), 0.3f + (float)s.rng.NextDouble() * 0.5f);
					CineKit.Box(transform, new Vector3(num2, 0.1f + (float)j * (height - 0.1f) / (float)num + num3 * 0.5f, 0.04f), new Vector3(0.22f + (float)s.rng.NextDouble() * 0.2f, num3, 0.35f), CineKit.Lit(c, 0f, 0.3f), null, shadows: false);
				}
			}
		}
	}

	private static void Desk(Shell s, Vector3 pos, float yaw, Material top, Color screen)
	{
		Transform transform = new GameObject("Desk").transform;
		transform.SetParent(s.root, worldPositionStays: false);
		transform.localPosition = pos;
		transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
		Solid(transform, new Vector3(0f, 0.38f, 0f), new Vector3(1.8f, 0.76f, 0.85f), top);
		CineKit.Box(transform, new Vector3(0f, 1.02f, 0.15f), new Vector3(0.62f, 0.38f, 0.04f), CineKit.Lit(new Color(0.05f, 0.05f, 0.06f), 0.4f, 0.6f));
		CineKit.Box(transform, new Vector3(0f, 1.02f, 0.125f), new Vector3(0.56f, 0.32f, 0.01f), CineKit.Glow(screen, 1.6f), null, shadows: false);
		CineKit.Box(transform, new Vector3(0f, 0.8f, 0.15f), new Vector3(0.06f, 0.08f, 0.06f), CineKit.Lit(new Color(0.1f, 0.1f, 0.1f)));
		CineKit.Box(transform, new Vector3(0f, 0.775f, -0.15f), new Vector3(0.45f, 0.02f, 0.15f), CineKit.Lit(new Color(0.1f, 0.1f, 0.11f)), null, shadows: false);
	}

	private static void Plant(Shell s, Vector3 pos, float size = 1f)
	{
		Drum(s, pos, 0.6f * size, 0.6f * size, CineKit.Lit(new Color(0.25f, 0.2f, 0.17f), 0.1f, 0.5f));
		CineKit.Ball(s.root, pos + Vector3.up * 1.05f * size, 0.95f * size, CineKit.Lit(new Color(0.1f, 0.28f, 0.12f), 0f, 0.3f));
		CineKit.Ball(s.root, pos + new Vector3(0.2f, 1.4f, 0.1f) * size, 0.6f * size, CineKit.Lit(new Color(0.12f, 0.32f, 0.14f), 0f, 0.3f));
	}

	private static void Sofa(Shell s, Vector3 pos, float yaw, Color c, float len = 2.4f)
	{
		Material m = CineKit.Lit(c, 0f, 0.45f);
		Transform transform = new GameObject("Sofa").transform;
		transform.SetParent(s.root, worldPositionStays: false);
		transform.localPosition = pos;
		transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
		Solid(transform, new Vector3(0f, 0.25f, 0f), new Vector3(len, 0.5f, 0.95f), m);
		Solid(transform, new Vector3(0f, 0.62f, -0.38f), new Vector3(len, 0.75f, 0.22f), m);
		Solid(transform, new Vector3(len * 0.5f - 0.1f, 0.42f, 0f), new Vector3(0.2f, 0.55f, 0.95f), m);
		Solid(transform, new Vector3((0f - len) * 0.5f + 0.1f, 0.42f, 0f), new Vector3(0.2f, 0.55f, 0.95f), m);
	}

	private static void Table(Shell s, Vector3 pos, float dia, Material top)
	{
		Drum(s, pos, 0.18f, 0.74f, CineKit.Lit(new Color(0.08f, 0.08f, 0.08f), 0.8f, 0.5f));
		Drum(s, pos + Vector3.up * 0.73f, dia, 0.05f, top);
	}

	private static void Sign(Shell s, Vector3 pos, Vector3 facing, string text, float size, Color c, float width = 8f)
	{
		CineKit.Text3D(s.root, pos, facing, text, size, c, DeviceFonts.Heavy, width);
		Vector3 normalized = Vector3.Cross(Vector3.up, facing).normalized;
		CineKit.Box(s.root, pos + Vector3.down * size * 0.8f - facing * 0.01f, normalized * Mathf.Min(width, (float)text.Length * size * 0.62f) + Vector3.up * 0.04f + facing * 0.02f, CineKit.Glow(c, 3f), null, shadows: false);
	}

	private static void Partition(Shell s, Vector3 from, Vector3 to, float height, Material m)
	{
		Vector3 vector = (from + to) * 0.5f;
		Vector3 vector2 = to - from;
		float magnitude = vector2.magnitude;
		float yaw = Mathf.Atan2(vector2.x, vector2.z) * 57.29578f;
		Solid(s.root, vector + Vector3.up * height * 0.5f, new Vector3(0.2f, height, magnitude), m, yaw);
	}

	private static void Hazards(StoryArena a)
	{
		if (!(a.root == null))
		{
			Transform root = a.root;
			float num = 0f;
			float num2 = 0f;
			Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
			Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>();
			foreach (Renderer renderer in componentsInChildren)
			{
				Vector3 point = root.InverseTransformPoint(renderer.bounds.center);
				bounds.Encapsulate(point);
			}
			num = Mathf.Clamp(bounds.size.x, 14f, 34f);
			num2 = Mathf.Clamp(bounds.size.z, 14f, 28f);
			Vector2[] array = new Vector2[5]
			{
				new Vector2(-0.18f, -0.02f),
				new Vector2(0.2f, 0.06f),
				new Vector2(-0.05f, 0.24f),
				new Vector2(0.3f, -0.16f),
				new Vector2(-0.33f, 0.1f)
			};
			for (int j = 0; j < array.Length; j++)
			{
				StoryHazard.ShockPlate(root, new Vector3(array[j].x * num, 0.02f, array[j].y * num2), new Vector2(2.2f, 2.2f), (float)j * 0.9f);
			}
			StoryHazard.Laser(root, new Vector3(-0.22f * num, 0.55f, -0.1f * num2), 0.36f * num, 0f, 1.1f);
			StoryHazard.Laser(root, new Vector3(0.18f * num, 0.95f, 0.13f * num2), 0.4f * num, 0f, 0f);
			StoryHazard.Laser(root, new Vector3(-0.1f * num, 0.4f, 0.36f * num2), 0.3f * num, 0f, 2.2f);
		}
	}

	private static StoryArena Garage(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		int variant = m.variant;
		Material floor = CineKit.Lit((variant == 2) ? new Color(0.32f, 0.31f, 0.3f) : new Color(0.24f, 0.24f, 0.25f), 0f, (variant == 2) ? 0.75f : 0.25f);
		Material wall = CineKit.Lit(variant switch
		{
			2 => new Color(0.14f, 0.13f, 0.12f), 
			1 => new Color(0.3f, 0.3f, 0.28f), 
			_ => new Color(0.38f, 0.38f, 0.37f), 
		}, 0f, 0.2f);
		Material ceiling = CineKit.Lit(new Color(0.16f, 0.16f, 0.17f));
		Color color = variant switch
		{
			1 => new Color(1f, 0.45f, 0.2f), 
			2 => new Color(1f, 0.78f, 0.35f), 
			_ => new Color(1f, 0.85f, 0.2f), 
		};
		Shell shell = NewShell(m, variant switch
		{
			2 => "Members' Garage", 
			1 => "Body Shop", 
			_ => "Parking Level", 
		}, above, exit, exitRot, 30f, 24f, (variant == 1) ? 5f : 3.4f, floor, wall, ceiling, color, (variant == 1) ? "STREET" : "RAMP");
		Transform root = shell.root;
		Material m2 = CineKit.Lit(new Color(0.5f, 0.5f, 0.48f), 0f, 0.2f);
		float[] array = new float[2] { -9f, 9f };
		foreach (float x in array)
		{
			float[] array2 = new float[2] { -1.5f, 7.5f };
			foreach (float z in array2)
			{
				Solid(root, new Vector3(x, shell.h * 0.5f, z), new Vector3(0.7f, shell.h, 0.7f), m2);
				CineKit.Box(root, new Vector3(x, 0.6f, z), new Vector3(0.72f, 0.3f, 0.72f), CineKit.Glow(color * 0.8f, 1.2f), null, shadows: false);
			}
		}
		Material m3 = CineKit.Glow(new Color(0.85f, 0.85f, 0.8f) * 0.5f, 0.8f);
		for (int k = -6; k <= 6; k++)
		{
			CineKit.Box(root, new Vector3((float)k * 2.6f, 0.005f, 9.5f), new Vector3(0.1f, 0.01f, 4f), m3, null, shadows: false);
			CineKit.Box(root, new Vector3((float)k * 2.6f, 0.005f, -8.5f), new Vector3(0.1f, 0.01f, 4f), m3, null, shadows: false);
		}
		Sign(shell, new Vector3(0f, shell.h - 0.6f, shell.d * 0.5f - 0.03f), Vector3.forward, variant switch
		{
			2 => "MEMBERS ONLY  //  VALET", 
			1 => "CUSTOM BODY WORK", 
			_ => "LEVEL B2  //  BAY 9", 
		}, 0.32f, color, 10f);
		CityCarFactory.Kind[] array3 = new CityCarFactory.Kind[5]
		{
			CityCarFactory.Kind.Sedan,
			CityCarFactory.Kind.Suv,
			CityCarFactory.Kind.Van,
			CityCarFactory.Kind.Coupe,
			CityCarFactory.Kind.Hatchback
		};
		for (int l = 0; l < CoverSlots.Length; l++)
		{
			Vector2 vector = CoverSlots[l];
			Color paint = ((variant == 2) ? Color.HSVToRGB((float)shell.rng.NextDouble(), 0.2f, 0.12f + (float)shell.rng.NextDouble() * 0.3f) : Color.HSVToRGB((float)shell.rng.NextDouble(), 0.5f, 0.3f + (float)shell.rng.NextDouble() * 0.4f));
			Car(shell, shell.L(vector.x, vector.y), (l % 2 == 0) ? 90f : (-90f + (float)shell.rng.NextDouble() * 20f), array3[l % array3.Length], paint);
		}
		if (variant == 1)
		{
			Material m4 = CineKit.Lit(new Color(0.4f, 0.42f, 0.45f), 0.9f, 0.5f);
			Solid(root, new Vector3(-11f, 0.5f, -9f), new Vector3(1.6f, 1f, 0.6f), CineKit.Lit(new Color(0.7f, 0.1f, 0.08f), 0.4f, 0.6f));
			Solid(root, new Vector3(11f, 0.5f, -9f), new Vector3(1.6f, 1f, 0.6f), CineKit.Lit(new Color(0.7f, 0.1f, 0.08f), 0.4f, 0.6f));
			CineKit.Box(root, new Vector3(6f, 1.8f, 11f), new Vector3(0.1f, 3.6f, 1.6f), m4);
			CineKit.Box(root, new Vector3(9f, 1.8f, 11f), new Vector3(0.1f, 3.6f, 1.6f), m4);
			CineKit.Box(root, new Vector3(7.5f, 3.6f, 11f), new Vector3(3.1f, 0.1f, 1.6f), m4);
			Hanging(shell, new Vector3(-6f, 3.3f, 2f), Warm, 1.4f);
			Hanging(shell, new Vector3(6f, 3.3f, 2f), Warm, 1.4f);
			Hanging(shell, new Vector3(0f, 3.3f, -6f), Warm, 1.3f);
		}
		else
		{
			Lamps(shell, (variant == 2) ? Warm : Cool, (variant == 2) ? 1.2f : 1f);
		}
		return shell.a;
	}

	private static StoryArena Warehouse(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		bool flag = m.variant == 1;
		Material floor = CineKit.Lit(new Color(0.22f, 0.21f, 0.2f), 0f, 0.3f);
		Material wall = CineKit.Lit(flag ? new Color(0.25f, 0.18f, 0.24f) : new Color(0.3f, 0.32f, 0.33f), 0.3f, 0.3f);
		Color color = (flag ? new Color(0.85f, 0.35f, 1f) : new Color(1f, 0.65f, 0.2f));
		Shell shell = NewShell(m, flag ? "Sugar's Warehouse" : "Depot 4", above, exit, exitRot, 32f, 26f, 7f, floor, wall, CineKit.Lit(new Color(0.1f, 0.1f, 0.11f)), color, "LOADING DOCK");
		Transform root = shell.root;
		Material frame = CineKit.Lit(new Color(0.7f, 0.35f, 0.1f), 0.5f, 0.4f);
		Shelf(shell, new Vector3((0f - shell.w) * 0.5f + 0.4f, 0f, -0.33f * shell.d), 90f, 5f, 3.2f, frame);
		Shelf(shell, new Vector3(shell.w * 0.5f - 0.4f, 0f, -0.33f * shell.d), -90f, 5f, 3.2f, frame);
		Shelf(shell, new Vector3(shell.w * 0.5f - 0.4f, 0f, 0.36f * shell.d), -90f, 5f, 3.2f, frame);
		Shelf(shell, new Vector3(0.42f * shell.w, 0f, shell.d * 0.5f - 0.4f), 180f, 4.5f, 3.2f, frame);
		for (int i = -3; i <= 3; i++)
		{
			CineKit.Box(root, new Vector3((float)i * 4.6f, shell.h - 0.3f, 0f), new Vector3(0.25f, 0.4f, shell.d), CineKit.Lit(new Color(0.2f, 0.2f, 0.22f), 0.7f, 0.4f));
		}
		Material a = CineKit.Lit(new Color(0.42f, 0.3f, 0.18f), 0f, 0.3f);
		Material material = CineKit.Lit(new Color(0.18f, 0.28f, 0.2f), 0.2f);
		Vector2[] coverSlots = CoverSlots;
		for (int j = 0; j < coverSlots.Length; j++)
		{
			Vector2 vector = coverSlots[j];
			Crates(shell, shell.L(vector.x, vector.y), a, flag ? CineKit.Lit(new Color(0.3f, 0.15f, 0.35f), 0.2f, 0.4f) : material);
		}
		Solid(root, new Vector3(-0.3f * shell.w, 0.7f, -0.38f * shell.d), new Vector3(1.3f, 1.4f, 2.2f), CineKit.Lit(new Color(0.9f, 0.7f, 0.1f), 0.3f, 0.5f));
		for (int k = 0; k < 4; k++)
		{
			Drum(shell, new Vector3(0.1f * shell.w + (float)k * 0.7f, 0f, 0.44f * shell.d), 0.6f, 0.9f, CineKit.Lit(new Color(0.15f, 0.3f, 0.6f), 0.5f, 0.5f));
		}
		Sign(shell, new Vector3(0f, 5.2f, (0f - shell.d) * 0.5f + 0.03f), Vector3.back, flag ? "SWEET DREAMS IMPORT CO." : "DEPOT 4  //  HELIX FREIGHT", 0.45f, color, 12f);
		Vector3[] array = new Vector3[5]
		{
			new Vector3(-8f, 5.5f, -5f),
			new Vector3(8f, 5.5f, -5f),
			new Vector3(-8f, 5.5f, 6f),
			new Vector3(8f, 5.5f, 6f),
			new Vector3(0f, 5.5f, 0f)
		};
		foreach (Vector3 at in array)
		{
			Hanging(shell, at, flag ? new Color(1f, 0.75f, 0.95f) : Warm, 1.2f);
		}
		return shell.a;
	}

	private static StoryArena Lab(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		int num = Mathf.Clamp(m.variant, 1, 4);
		Color color = num switch
		{
			1 => new Color(0.4f, 1f, 0.75f), 
			2 => new Color(0.3f, 0.75f, 1f), 
			3 => new Color(0.75f, 1f, 0.25f), 
			_ => new Color(0.3f, 0.9f, 1f), 
		};
		Material floor = CineKit.Lit(num switch
		{
			1 => new Color(0.35f, 0.38f, 0.36f), 
			2 => new Color(0.26f, 0.3f, 0.32f), 
			3 => new Color(0.2f, 0.19f, 0.16f), 
			_ => new Color(0.85f, 0.87f, 0.9f), 
		}, 0f, (num == 4) ? 0.85f : 0.5f);
		Material wall = CineKit.Lit(num switch
		{
			1 => new Color(0.45f, 0.5f, 0.46f), 
			2 => new Color(0.35f, 0.4f, 0.42f), 
			3 => new Color(0.3f, 0.26f, 0.22f), 
			_ => new Color(0.92f, 0.94f, 0.96f), 
		});
		Shell shell = NewShell(m, num switch
		{
			1 => "Back-Room Clinic", 
			2 => "Water Treatment", 
			3 => "Dye Works", 
			_ => "HSC Research", 
		}, above, exit, exitRot, (num == 1) ? 26f : 32f, (num == 1) ? 20f : 26f, (num == 2 || num == 3) ? 6.5f : 3.8f, floor, wall, CineKit.Lit(new Color(0.2f, 0.22f, 0.23f)), color, (num == 4) ? "ELEVATOR" : "EXIT");
		Transform root = shell.root;
		Material material = CineKit.Lit(new Color(0.62f, 0.64f, 0.67f), 0.9f, 0.6f);
		if (num != 1)
		{
			if ((uint)(num - 2) <= 1u)
			{
				Material m2 = ((num == 2) ? CineKit.Lit(new Color(0.55f, 0.6f, 0.62f), 0.8f, 0.55f) : CineKit.Lit(new Color(0.35f, 0.3f, 0.22f), 0.6f, 0.4f));
				Vector2[] coverSlots = CoverSlots;
				for (int i = 0; i < coverSlots.Length; i++)
				{
					Vector2 vector = coverSlots[i];
					Vector3 vector2 = shell.L(vector.x, vector.y);
					Drum(shell, vector2, 2.2f, (num == 2) ? 3.4f : 1.6f, m2);
					if (num == 3)
					{
						CineKit.Pillar(root, vector2 + Vector3.up * 1.58f, 2f, 0.04f, CineKit.Glow(new Color(0.55f, 0.9f, 0.15f), 2f), shadows: false);
					}
					CineKit.Box(root, new Vector3(vector2.x, shell.h - 0.8f, vector2.z * 0.5f), new Vector3(0.25f, 0.25f, Mathf.Abs(vector2.z) + 1f), CineKit.Lit(new Color(0.5f, 0.2f, 0.15f), 0.6f, 0.4f), null, shadows: false);
				}
				for (int j = -2; j <= 2; j++)
				{
					CineKit.Box(root, new Vector3((float)j * 6f, shell.h - 1.2f, 0f), new Vector3(0.3f, 0.3f, shell.d), CineKit.Lit(new Color(0.25f, 0.4f, 0.45f), 0.7f, 0.5f), null, shadows: false);
				}
				Sign(shell, new Vector3(0f, 4.6f, shell.d * 0.5f - 0.03f), Vector3.forward, (num == 2) ? "SUBS UTILITY  //  TREATMENT HALL B" : "CONDEMNED  //  DO NOT ENTER", 0.38f, color, 12f);
				Vector3[] array = new Vector3[5]
				{
					new Vector3(-9f, 5.2f, -6f),
					new Vector3(9f, 5.2f, -6f),
					new Vector3(-9f, 5.2f, 6f),
					new Vector3(9f, 5.2f, 6f),
					new Vector3(0f, 5.2f, 0f)
				};
				foreach (Vector3 at in array)
				{
					Hanging(shell, at, (num == 2) ? Cool : new Color(0.9f, 1f, 0.7f), 1.1f);
				}
			}
			else
			{
				Material m3 = CineKit.Lit(new Color(0.6f, 0.8f, 0.9f), 0.2f, 0.95f);
				Vector2[] coverSlots = CoverSlots;
				for (int i = 0; i < coverSlots.Length; i++)
				{
					Vector2 vector3 = coverSlots[i];
					Vector3 vector4 = shell.L(vector3.x, vector3.y);
					Desk(shell, vector4, 0f, CineKit.Lit(new Color(0.95f, 0.96f, 0.98f), 0.1f, 0.7f), color);
					CineKit.Box(root, vector4 + new Vector3(0f, 1.6f, -0.7f), new Vector3(2.2f, 1.6f, 0.04f), m3, null, shadows: false);
				}
				for (int k = 0; k < 3; k++)
				{
					Vector3 vector5 = new Vector3(0.38f * shell.w, 0f, -0.3f * shell.d + (float)k * 1.6f);
					Drum(shell, vector5, 0.9f, 2.6f, CineKit.Lit(new Color(0.5f, 0.85f, 0.9f), 0.1f, 0.95f));
					CineKit.Ball(root, vector5 + Vector3.up * 1.4f, 0.5f, CineKit.Glow(new Color(1f, 0.5f, 0.75f), 1.2f));
				}
				Sign(shell, new Vector3(0f, 2.9f, shell.d * 0.5f - 0.03f), Vector3.forward, "HSC  //  HERE FOR ALL YOUR NEEDS  //  FLOOR 40", 0.25f, color, 12f);
				Lamps(shell, Cool, 1.4f, 3, 3);
			}
		}
		else
		{
			Material m4 = CineKit.Lit(new Color(0.4f, 0.55f, 0.5f), 0f, 0.2f);
			Vector2[] coverSlots = CoverSlots;
			for (int i = 0; i < coverSlots.Length; i++)
			{
				Vector2 vector6 = coverSlots[i];
				Vector3 vector7 = shell.L(vector6.x, vector6.y);
				Solid(root, vector7 + new Vector3(0f, 0.45f, 0f), new Vector3(0.8f, 0.9f, 2f), material);
				CineKit.Box(root, vector7 + new Vector3(0f, 0.95f, 0.1f), new Vector3(0.75f, 0.12f, 1.8f), CineKit.Lit(new Color(0.2f, 0.25f, 0.3f), 0f, 0.5f));
				Solid(root, vector7 + new Vector3(1.1f, 1.1f, 0f), new Vector3(0.04f, 2.2f, 2.2f), m4);
			}
			for (int l = 0; l < 3; l++)
			{
				Shelf(shell, new Vector3(-0.42f * shell.w + (float)l * 1.6f, 0f, (0f - shell.d) * 0.5f + 0.4f), 0f, 1.4f, 1.8f, material, 0.2f);
			}
			Vector3[] array = new Vector3[3]
			{
				new Vector3(-6f, 3.5f, -3f),
				new Vector3(6f, 3.5f, -3f),
				new Vector3(0f, 3.5f, 4f)
			};
			foreach (Vector3 localPos in array)
			{
				CineKit.Spot(root, localPos, Vector3.down, new Color(0.9f, 1f, 0.95f), 18f, 7f, 70f, shadows: false);
			}
			Lamps(shell, new Color(0.75f, 1f, 0.85f), 0.6f, 2);
			Sign(shell, new Vector3(0f, 2.9f, shell.d * 0.5f - 0.03f), Vector3.forward, "NO QUESTIONS  //  NO RECORDS", 0.25f, color);
		}
		return shell.a;
	}

	private static StoryArena Office(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		int variant = m.variant;
		Color color = variant switch
		{
			1 => new Color(0.3f, 0.7f, 1f), 
			2 => new Color(1f, 0.78f, 0.35f), 
			3 => new Color(1f, 0.3f, 0.2f), 
			4 => new Color(0.5f, 1f, 0.7f), 
			_ => new Color(0.4f, 0.9f, 1f), 
		};
		Material floor = CineKit.Lit(variant switch
		{
			2 => new Color(0.6f, 0.58f, 0.55f), 
			4 => new Color(0.75f, 0.77f, 0.76f), 
			1 => new Color(0.2f, 0.2f, 0.22f), 
			_ => new Color(0.2f, 0.18f, 0.16f), 
		}, 0f, (variant == 2) ? 0.85f : 0.4f);
		Material wall = CineKit.Lit(variant switch
		{
			2 => new Color(0.16f, 0.14f, 0.12f), 
			3 => new Color(0.2f, 0.21f, 0.22f), 
			4 => new Color(0.8f, 0.84f, 0.83f), 
			1 => new Color(0.4f, 0.42f, 0.45f), 
			_ => new Color(0.3f, 0.26f, 0.22f), 
		}, 0f, 0.3f);
		Shell shell = NewShell(m, variant switch
		{
			1 => "Print Shop", 
			2 => "Penthouse Office", 
			3 => "Security HQ", 
			4 => "Private Practice", 
			_ => "Archives", 
		}, above, exit, exitRot, 28f, 22f, 3.6f, floor, wall, CineKit.Lit(new Color(0.12f, 0.12f, 0.13f)), color, (variant == 2 || variant == 4) ? "ELEVATOR" : "EXIT", open: false, 20f);
		Transform root = shell.root;
		Material top = CineKit.Lit((variant == 2) ? new Color(0.2f, 0.1f, 0.05f) : new Color(0.3f, 0.3f, 0.32f), 0.2f, 0.6f);
		Vector2[] coverSlots = CoverSlots;
		for (int i = 0; i < coverSlots.Length; i++)
		{
			Vector2 vector = coverSlots[i];
			Desk(shell, shell.L(vector.x, vector.y), 180f, top, color);
		}
		switch (variant)
		{
		case 0:
		{
			for (int n = 0; n < 4; n++)
			{
				Shelf(shell, new Vector3(-0.42f * shell.w + (float)n * 2.2f, 0f, (0f - shell.d) * 0.5f + 0.4f), 0f, 2f, 2.6f, CineKit.Lit(new Color(0.25f, 0.18f, 0.1f)), 0.3f);
			}
			Shelf(shell, new Vector3(shell.w * 0.5f - 0.4f, 0f, 0.36f * shell.d), -90f, 4f, 2.6f, CineKit.Lit(new Color(0.25f, 0.18f, 0.1f)), 0.3f);
			Sign(shell, new Vector3(0f, 2.8f, shell.d * 0.5f - 0.03f), Vector3.forward, "MOSS ARCHIVES  //  EVERYTHING HAS A PRICE", 0.24f, color, 9f);
			break;
		}
		case 1:
		{
			for (int k = 0; k < 3; k++)
			{
				Solid(root, new Vector3(-0.38f * shell.w + (float)k * 2.4f, 0.65f, -0.4f * shell.d), new Vector3(1.8f, 1.3f, 1.1f), CineKit.Lit(new Color(0.85f, 0.85f, 0.82f), 0.2f, 0.5f));
			}
			for (int l = 0; l < 20; l++)
			{
				CineKit.Box(root, new Vector3(-6f + (float)shell.rng.NextDouble() * 12f, 0.002f, -6f + (float)shell.rng.NextDouble() * 12f), new Vector3(0.21f, 0.002f, 0.3f), CineKit.Lit(new Color(0.9f, 0.9f, 0.88f)), Quaternion.Euler(0f, (float)shell.rng.NextDouble() * 180f, 0f), shadows: false);
			}
			Sign(shell, new Vector3(0f, 2.8f, shell.d * 0.5f - 0.03f), Vector3.forward, "COPIES  //  CARDS  //  NO QUESTIONS", 0.26f, color, 9f);
			break;
		}
		case 2:
		{
			Material m2 = CineKit.Lit(new Color(0.02f, 0.03f, 0.06f), 0.2f, 0.95f);
			CineKit.Box(root, new Vector3(0.38f * shell.w, shell.h * 0.5f, shell.d * 0.5f - 0.02f), new Vector3(0.2f * shell.w, shell.h - 0.4f, 0.03f), m2, null, shadows: false);
			CineKit.Box(root, new Vector3(-0.42f * shell.w, shell.h * 0.5f, shell.d * 0.5f - 0.02f), new Vector3(0.12f * shell.w, shell.h - 0.4f, 0.03f), m2, null, shadows: false);
			for (int num = 0; num < 40; num++)
			{
				float x = (((double)(float)shell.rng.NextDouble() < 0.6) ? (0.3f * shell.w + (float)shell.rng.NextDouble() * 0.16f * shell.w) : (-0.47f * shell.w + (float)shell.rng.NextDouble() * 0.1f * shell.w));
				CineKit.Box(root, new Vector3(x, 0.5f + (float)shell.rng.NextDouble() * 2.5f, shell.d * 0.5f - 0.05f), new Vector3(0.05f, 0.08f, 0.01f), CineKit.Glow(Color.HSVToRGB(0.1f + (float)shell.rng.NextDouble() * 0.5f, 0.4f, 1f), 2.5f), null, shadows: false);
			}
			Sofa(shell, new Vector3(-0.3f * shell.w, 0f, -0.36f * shell.d), 0f, new Color(0.35f, 0.05f, 0.08f));
			Plant(shell, new Vector3(0.44f * shell.w, 0f, -0.42f * shell.d));
			Plant(shell, new Vector3(-0.44f * shell.w, 0f, -0.42f * shell.d));
			break;
		}
		case 3:
		{
			for (int j = 0; j < 6; j++)
			{
				Solid(root, new Vector3(-0.44f * shell.w + (float)j * 0.65f, 1f, (0f - shell.d) * 0.5f + 0.3f), new Vector3(0.6f, 2f, 0.5f), CineKit.Lit(new Color(0.25f, 0.28f, 0.3f), 0.8f, 0.5f));
			}
			Solid(root, new Vector3(0.4f * shell.w, 0.5f, -0.4f * shell.d), new Vector3(2.4f, 1f, 1.2f), CineKit.Lit(new Color(0.15f, 0.18f, 0.12f), 0.5f, 0.4f));
			Sign(shell, new Vector3(0f, 2.8f, shell.d * 0.5f - 0.03f), Vector3.forward, "HALE SECURITY  //  WE HOLD THE LINE", 0.26f, color, 9f);
			break;
		}
		case 4:
			Solid(root, new Vector3(-0.38f * shell.w, 0.45f, -0.36f * shell.d), new Vector3(0.8f, 0.9f, 2f), CineKit.Lit(new Color(0.75f, 0.78f, 0.8f), 0.8f, 0.6f));
			Shelf(shell, new Vector3(-0.42f * shell.w, 0f, shell.d * 0.5f - 0.4f), 180f, 2.2f, 2.2f, CineKit.Lit(new Color(0.8f, 0.82f, 0.82f), 0.5f, 0.6f), 0.15f);
			Plant(shell, new Vector3(0.44f * shell.w, 0f, -0.42f * shell.d));
			Sign(shell, new Vector3(0f, 2.8f, shell.d * 0.5f - 0.03f), Vector3.forward, "DR. KALISKY  //  BY APPOINTMENT", 0.24f, color, 9f);
			break;
		}
		Lamps(shell, variant switch
		{
			3 => new Color(1f, 0.92f, 0.85f), 
			2 => Warm, 
			_ => Cool, 
		}, (variant == 2) ? 1f : 1.3f);
		return shell.a;
	}

	private static StoryArena House(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		int variant = m.variant;
		bool flag = variant >= 3;
		Material floor = CineKit.Lit(flag ? new Color(0.22f, 0.17f, 0.13f) : ((variant == 1) ? new Color(0.62f, 0.55f, 0.45f) : new Color(0.42f, 0.32f, 0.22f)), 0f, flag ? 0.25f : 0.6f);
		Material material = CineKit.Lit(flag ? new Color(0.38f, 0.36f, 0.3f) : ((variant == 2) ? new Color(0.85f, 0.85f, 0.8f) : new Color(0.7f, 0.66f, 0.58f)), 0f, 0.2f);
		Color trim = (flag ? new Color(1f, 0.6f, 0.25f) : ((variant == 2) ? new Color(1f, 0.55f, 0.75f) : new Color(0.55f, 1f, 0.6f)));
		Shell shell = NewShell(m, variant switch
		{
			1 => "Show Home", 
			2 => "Garden Party", 
			3 => "Tenement 4B", 
			4 => "The Old Flat", 
			_ => "Unit 12", 
		}, above, exit, exitRot, (variant == 4) ? 22f : 28f, (variant == 4) ? 18f : 22f, 3f, floor, material, CineKit.Lit(flag ? new Color(0.3f, 0.28f, 0.24f) : new Color(0.85f, 0.85f, 0.82f)), trim, "FRONT DOOR");
		Transform root = shell.root;
		float z = 0.05f * shell.d;
		Partition(shell, new Vector3((0f - shell.w) * 0.5f, 0f, z), new Vector3(-0.3f * shell.w - 1f, 0f, z), shell.h, material);
		Partition(shell, new Vector3(-0.3f * shell.w + 1f, 0f, z), new Vector3(-0.06f * shell.w, 0f, z), shell.h, material);
		Partition(shell, new Vector3(0.06f * shell.w, 0f, z), new Vector3(0.3f * shell.w - 1f, 0f, z), shell.h, material);
		Partition(shell, new Vector3(0.3f * shell.w + 1f, 0f, z), new Vector3(shell.w * 0.5f, 0f, z), shell.h, material);
		Color c = (flag ? new Color(0.3f, 0.25f, 0.18f) : ((variant == 1) ? new Color(0.85f, 0.82f, 0.75f) : new Color(0.25f, 0.35f, 0.5f)));
		Sofa(shell, shell.L(CoverSlots[0].x, CoverSlots[0].y), 0f, c);
		Sofa(shell, shell.L(CoverSlots[1].x, CoverSlots[1].y), 0f, c);
		Table(shell, shell.L(0f, -0.3f), 1.1f, CineKit.Lit(new Color(0.35f, 0.24f, 0.15f), 0f, 0.5f));
		Material m2 = CineKit.Lit(flag ? new Color(0.3f, 0.3f, 0.28f) : new Color(0.9f, 0.9f, 0.88f), 0.1f, 0.6f);
		Solid(root, shell.L(CoverSlots[2].x, CoverSlots[2].y, 0.48f), new Vector3(1.2f, 0.96f, 2.4f), m2);
		Solid(root, shell.L(CoverSlots[3].x, CoverSlots[3].y, 0.3f), new Vector3(1.6f, 0.6f, 2.1f), CineKit.Lit(flag ? new Color(0.45f, 0.4f, 0.35f) : new Color(0.75f, 0.78f, 0.85f), 0f, 0.3f));
		Solid(root, shell.L(CoverSlots[4].x, CoverSlots[4].y, 0.45f), new Vector3(2f, 0.9f, 0.8f), CineKit.Lit(new Color(0.3f, 0.2f, 0.12f), 0f, 0.5f));
		Solid(root, new Vector3(-0.44f * shell.w, 0.9f, 0.38f * shell.d), new Vector3(0.8f, 1.8f, 0.7f), CineKit.Lit(new Color(0.85f, 0.86f, 0.88f), 0.3f, 0.6f));
		CineKit.Box(root, new Vector3(-0.44f * shell.w + 0.41f, 1.2f, 0.38f * shell.d), new Vector3(0.01f, 0.3f, 0.22f), CineKit.Lit(new Color(0.95f, 0.92f, 0.7f)), null, shadows: false);
		for (int i = 0; i < 4; i++)
		{
			CineKit.Box(root, new Vector3(0.3f * shell.w + (float)i * 0.6f, 1.6f, (0f - shell.d) * 0.5f + 0.02f), new Vector3(0.4f, 0.3f, 0.02f), CineKit.Lit(Color.HSVToRGB((float)shell.rng.NextDouble(), 0.3f, 0.5f)), null, shadows: false);
		}
		if (variant == 2)
		{
			for (int j = 0; j < 18; j++)
			{
				CineKit.Ball(root, new Vector3((0f - shell.w) * 0.45f + (float)j * shell.w * 0.9f / 17f, shell.h - 0.35f - Mathf.Sin((float)j * 0.7f) * 0.15f, -0.25f * shell.d), 0.12f, CineKit.Glow(Color.HSVToRGB((float)j * 0.13f % 1f, 0.5f, 1f), 3f));
			}
			Plant(shell, new Vector3(-0.44f * shell.w, 0f, -0.42f * shell.d), 1.2f);
			Plant(shell, new Vector3(0.44f * shell.w, 0f, -0.42f * shell.d), 1.2f);
		}
		if (flag)
		{
			CineKit.Box(root, new Vector3(0.36f * shell.w, 0.1f, -0.38f * shell.d), new Vector3(1.5f, 0.2f, 2f), CineKit.Lit(new Color(0.5f, 0.45f, 0.35f)));
			Drum(shell, new Vector3(-0.42f * shell.w, 0f, -0.4f * shell.d), 0.6f, 0.9f, CineKit.Lit(new Color(0.3f, 0.15f, 0.08f), 0.6f, 0.3f));
			CineKit.Fire(root, new Vector3(-0.42f * shell.w, 0.9f, -0.4f * shell.d), 0.6f, 2f);
		}
		Lamps(shell, Warm, flag ? 0.7f : 1.2f, 3, 2, panel: false);
		return shell.a;
	}

	private static StoryArena Yard(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		bool flag = m.variant == 1;
		Material floor = CineKit.Lit(new Color(0.1f, 0.1f, 0.11f), 0.2f, 0.8f);
		Material wall = CineKit.Lit(flag ? new Color(0.25f, 0.2f, 0.17f) : new Color(0.3f, 0.32f, 0.3f), 0.5f, 0.3f);
		Color color = (flag ? new Color(0.3f, 0.85f, 1f) : new Color(1f, 0.7f, 0.2f));
		Shell shell = NewShell(m, flag ? "Main Street Cordon" : "Freight Yard", above, exit, exitRot, 36f, 30f, flag ? 6f : 3.5f, floor, wall, null, color, flag ? "ALLEY" : "GATE", open: true);
		Transform root = shell.root;
		Vector3[] array2;
		if (!flag)
		{
			Color[] array = new Color[4]
			{
				new Color(0.6f, 0.15f, 0.1f),
				new Color(0.1f, 0.3f, 0.55f),
				new Color(0.2f, 0.45f, 0.25f),
				new Color(0.65f, 0.5f, 0.12f)
			};
			for (int i = 0; i < CoverSlots.Length; i++)
			{
				Vector3 vector = shell.L(CoverSlots[i].x, CoverSlots[i].y);
				Solid(root, vector + Vector3.up * 1.3f, new Vector3(2.4f, 2.6f, 5.4f), CineKit.Lit(array[i % array.Length], 0.5f), (i % 2 == 0) ? 90f : 0f);
			}
			Car(shell, shell.L(0f, -0.3f), 90f, CityCarFactory.Kind.Van, new Color(0.85f, 0.88f, 0.9f));
			CineKit.Text3D(root, shell.L(0f, -0.3f, 1.4f) + new Vector3(0f, 0f, -1.06f), Vector3.back, "HSC MEDICAL COURIER", 0.15f, new Color(0.3f, 0.85f, 1f), DeviceFonts.Display, 3f);
		}
		else
		{
			Material m2 = CineKit.Lit(new Color(0.45f, 0.45f, 0.43f), 0f, 0.3f);
			Vector2[] coverSlots = CoverSlots;
			for (int j = 0; j < coverSlots.Length; j++)
			{
				Vector2 vector2 = coverSlots[j];
				Vector3 vector3 = shell.L(vector2.x, vector2.y);
				Solid(root, vector3 + Vector3.up * 0.5f, new Vector3(2.6f, 1f, 0.7f), m2, (float)shell.rng.NextDouble() * 30f - 15f);
				CineKit.Box(root, vector3 + Vector3.up * 1.02f, new Vector3(2.6f, 0.06f, 0.72f), CineKit.Glow(new Color(1f, 0.25f, 0.2f), 2f), null, shadows: false);
			}
			array2 = new Vector3[3]
			{
				shell.L(-0.3f, -0.35f),
				shell.L(0.3f, 0.4f),
				shell.L(-0.1f, 0.42f)
			};
			foreach (Vector3 vector4 in array2)
			{
				Drum(shell, vector4, 0.6f, 0.9f, CineKit.Lit(new Color(0.3f, 0.15f, 0.08f), 0.6f, 0.3f));
				CineKit.Fire(root, vector4 + Vector3.up * 0.9f, 0.6f, 2.5f);
			}
			for (int k = 0; k < 6; k++)
			{
				float x = (0f - shell.w) * 0.4f + (float)k * shell.w * 0.16f;
				CineKit.Box(root, new Vector3(x, 2.5f, shell.d * 0.5f - 0.05f), new Vector3(4f, 2.6f, 0.05f), CineKit.Glow(Color.HSVToRGB((float)shell.rng.NextDouble(), 0.6f, 0.4f), 0.8f), null, shadows: false);
			}
			Sign(shell, new Vector3(0f, 5.2f, shell.d * 0.5f - 0.08f), Vector3.forward, "HSC CORDON  //  REMAIN CALM", 0.5f, color, 14f);
		}
		array2 = new Vector3[4]
		{
			new Vector3((0f - shell.w) * 0.45f, 0f, (0f - shell.d) * 0.45f),
			new Vector3(shell.w * 0.45f, 0f, (0f - shell.d) * 0.45f),
			new Vector3((0f - shell.w) * 0.45f, 0f, shell.d * 0.45f),
			new Vector3(shell.w * 0.45f, 0f, shell.d * 0.45f)
		};
		for (int j = 0; j < array2.Length; j++)
		{
			Vector3 vector5 = array2[j];
			CineKit.Box(root, vector5 + Vector3.up * 3.5f, new Vector3(0.2f, 7f, 0.2f), CineKit.Lit(new Color(0.2f, 0.2f, 0.2f), 0.7f, 0.4f));
			CineKit.SpotAt(root, vector5 + Vector3.up * 7f, new Vector3(vector5.x * 0.3f, 0f, vector5.z * 0.3f), flag ? new Color(1f, 0.85f, 0.65f) : Cool, 1.6f, 75f);
		}
		return shell.a;
	}

	private static StoryArena Den(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		Color color = new Color(0.3f, 1f, 0.6f);
		Shell shell = NewShell(m, "Vex's Den", above, exit, exitRot, 28f, 22f, 3.4f, CineKit.Lit(new Color(0.08f, 0.09f, 0.09f), 0.3f, 0.6f), CineKit.Lit(new Color(0.12f, 0.13f, 0.13f), 0.2f, 0.3f), CineKit.Lit(new Color(0.05f, 0.05f, 0.05f)), color, "STAIRS", open: false, -40f);
		Transform root = shell.root;
		Material m2 = CineKit.Lit(new Color(0.06f, 0.06f, 0.07f), 0.7f, 0.5f);
		Vector2[] coverSlots = CoverSlots;
		for (int i = 0; i < coverSlots.Length; i++)
		{
			Vector2 vector = coverSlots[i];
			Vector3 vector2 = shell.L(vector.x, vector.y);
			Solid(root, vector2 + Vector3.up * 1f, new Vector3(0.8f, 2f, 1.6f), m2);
			for (int j = 0; j < 8; j++)
			{
				CineKit.Box(root, vector2 + new Vector3(0.41f, 0.25f + (float)j * 0.22f, -0.6f + (float)shell.rng.NextDouble() * 1.2f), new Vector3(0.01f, 0.03f, 0.05f), CineKit.Glow((j % 3 == 0) ? new Color(1f, 0.3f, 0.2f) : color, 3f), null, shadows: false);
			}
		}
		for (int k = 0; k < 4; k++)
		{
			for (int l = 0; l < 2; l++)
			{
				CineKit.Box(root, new Vector3(0.2f * shell.w + ((float)k - 1.5f) * 0.9f, 1.4f + (float)l * 0.6f, shell.d * 0.5f - 0.05f), new Vector3(0.8f, 0.5f, 0.04f), CineKit.Glow(new Color(0.05f, 0.3f, 0.15f) * (0.6f + (float)shell.rng.NextDouble()), 1.6f), null, shadows: false);
			}
		}
		for (int n = 0; n < 14; n++)
		{
			CineKit.Box(root, new Vector3(-0.45f * shell.w + (float)shell.rng.NextDouble() * 0.9f * shell.w, 0.02f, -0.4f * shell.d + (float)shell.rng.NextDouble() * 0.8f * shell.d), new Vector3(0.05f, 0.04f, 2f + (float)shell.rng.NextDouble() * 3f), CineKit.Lit(new Color(0.03f, 0.03f, 0.03f)), Quaternion.Euler(0f, (float)shell.rng.NextDouble() * 180f, 0f), shadows: false);
		}
		Sign(shell, new Vector3(0f, 2.8f, (0f - shell.d) * 0.5f + 0.03f), Vector3.back, "VEX WAS HERE  //  HSC CAN'T SEE YOU", 0.24f, color, 9f);
		Lamps(shell, new Color(0.6f, 1f, 0.75f), 0.6f, 3, 2, panel: false);
		return shell.a;
	}

	private static StoryArena ServerRoom(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		Color color = new Color(0.35f, 0.75f, 1f);
		Shell shell = NewShell(m, "Relay Station", above, exit, exitRot, 30f, 24f, 4f, CineKit.Lit(new Color(0.3f, 0.32f, 0.35f), 0.3f, 0.6f), CineKit.Lit(new Color(0.22f, 0.24f, 0.27f), 0.3f, 0.3f), CineKit.Lit(new Color(0.1f, 0.1f, 0.12f)), color, "EXIT");
		Transform root = shell.root;
		Material m2 = CineKit.Lit(new Color(0.08f, 0.09f, 0.1f), 0.8f, 0.55f);
		Vector2[] coverSlots = CoverSlots;
		for (int i = 0; i < coverSlots.Length; i++)
		{
			Vector2 vector = coverSlots[i];
			Vector3 vector2 = shell.L(vector.x, vector.y);
			Solid(root, vector2 + Vector3.up * 1.1f, new Vector3(2.4f, 2.2f, 0.9f), m2);
			for (int j = 0; j < 10; j++)
			{
				CineKit.Box(root, vector2 + new Vector3(-1f + (float)shell.rng.NextDouble() * 2f, 0.3f + (float)shell.rng.NextDouble() * 1.7f, -0.46f), new Vector3(0.04f, 0.02f, 0.01f), CineKit.Glow(color, 3f), null, shadows: false);
			}
		}
		for (int k = -6; k <= 6; k++)
		{
			CineKit.Box(root, new Vector3((float)k * 2.2f, 0.004f, 0f), new Vector3(0.03f, 0.005f, shell.d), CineKit.Lit(new Color(0.18f, 0.2f, 0.22f)), null, shadows: false);
		}
		for (int l = -2; l <= 2; l++)
		{
			CineKit.Box(root, new Vector3((float)l * 5f, shell.h - 0.4f, 0f), new Vector3(0.5f, 0.1f, shell.d), CineKit.Lit(new Color(0.3f, 0.32f, 0.34f), 0.8f, 0.5f), null, shadows: false);
		}
		Sign(shell, new Vector3(0f, 3.1f, shell.d * 0.5f - 0.03f), Vector3.forward, "RELAY 3  //  BORN, BUILT, AUGMENTED OR ASSEMBLED", 0.24f, new Color(0.8f, 0.5f, 1f), 12f);
		Lamps(shell, Cool, 1.1f);
		return shell.a;
	}

	private static StoryArena Pawn(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		bool flag = m.variant == 1;
		Color color = (flag ? new Color(1f, 0.82f, 0.4f) : new Color(1f, 0.3f, 0.5f));
		Shell shell = NewShell(m, flag ? "Vogel & Daughter" : "Cash 4 Anything", above, exit, exitRot, 24f, 18f, 3.4f, CineKit.Lit(flag ? new Color(0.12f, 0.1f, 0.09f) : new Color(0.3f, 0.26f, 0.2f), 0.1f, flag ? 0.9f : 0.35f), CineKit.Lit(flag ? new Color(0.1f, 0.08f, 0.07f) : new Color(0.42f, 0.38f, 0.3f), 0f, 0.3f), CineKit.Lit(new Color(0.1f, 0.1f, 0.1f)), color, "STREET");
		Transform root = shell.root;
		Material m2 = CineKit.Lit(new Color(0.7f, 0.85f, 0.9f), 0.2f, 0.95f);
		Material m3 = CineKit.Lit(flag ? new Color(0.08f, 0.06f, 0.05f) : new Color(0.25f, 0.17f, 0.1f), 0.3f, 0.6f);
		Vector2[] coverSlots = CoverSlots;
		for (int i = 0; i < coverSlots.Length; i++)
		{
			Vector2 vector = coverSlots[i];
			Vector3 vector2 = shell.L(vector.x, vector.y);
			Solid(root, vector2 + Vector3.up * 0.45f, new Vector3(2f, 0.9f, 0.8f), m3);
			CineKit.Box(root, vector2 + Vector3.up * 1.12f, new Vector3(1.96f, 0.44f, 0.76f), m2, null, shadows: false);
			for (int j = 0; j < 4; j++)
			{
				CineKit.Box(root, vector2 + new Vector3(-0.7f + (float)j * 0.45f, 0.95f, 0f), Vector3.one * 0.1f, CineKit.Lit(flag ? new Color(1f, 0.8f, 0.35f) : Color.HSVToRGB((float)shell.rng.NextDouble(), 0.4f, 0.6f), flag ? 1f : 0.2f, 0.8f), null, shadows: false);
			}
		}
		if (!flag)
		{
			for (int k = 0; k < 3; k++)
			{
				Shelf(shell, new Vector3(-0.38f * shell.w + (float)k * 2.4f, 0f, (0f - shell.d) * 0.5f + 0.4f), 0f, 2.2f, 2.2f, CineKit.Lit(new Color(0.3f, 0.2f, 0.12f)));
			}
			Shelf(shell, new Vector3(shell.w * 0.5f - 0.4f, 0f, 0.34f * shell.d), -90f, 3.5f, 2.2f, CineKit.Lit(new Color(0.3f, 0.2f, 0.12f)));
			Sign(shell, new Vector3(0f, 2.8f, shell.d * 0.5f - 0.03f), Vector3.forward, "CASH 4 ANYTHING  //  WE BUY GOLD  //  WE BUY CHROME", 0.22f, color, 10f);
		}
		else
		{
			for (int l = 0; l < 6; l++)
			{
				CineKit.Box(root, new Vector3(-0.4f * shell.w + (float)l * 1.5f, 1.6f, (0f - shell.d) * 0.5f + 0.03f), new Vector3(0.6f, 0.6f, 0.02f), CineKit.Lit(new Color(0.85f, 0.75f, 0.5f), 1f, 0.8f), null, shadows: false);
			}
			Plant(shell, new Vector3(0.44f * shell.w, 0f, -0.42f * shell.d));
			Sign(shell, new Vector3(0f, 2.8f, shell.d * 0.5f - 0.03f), Vector3.forward, "VOGEL & DAUGHTER  //  FINE WATCHES SINCE 2981", 0.22f, color, 10f);
		}
		Lamps(shell, flag ? Warm : new Color(1f, 0.9f, 0.75f), flag ? 1.3f : 1f, 3, 2, !flag);
		return shell.a;
	}

	private static StoryArena Pit(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		Color color = new Color(1f, 0.25f, 0.2f);
		Material floor = CineKit.Lit(new Color(0.45f, 0.62f, 0.68f), 0f, 0.7f);
		Shell shell = NewShell(m, "The Deep End", above, exit, exitRot, 30f, 24f, 6f, floor, CineKit.Lit(new Color(0.5f, 0.66f, 0.7f), 0f, 0.6f), CineKit.Lit(new Color(0.08f, 0.08f, 0.09f)), color, "LOCKER ROOM");
		Transform root = shell.root;
		for (int i = -5; i <= 5; i++)
		{
			CineKit.Box(root, new Vector3((float)i * 2.5f, 0.004f, 0f), new Vector3(0.25f, 0.005f, shell.d * 0.85f), CineKit.Lit(new Color(0.1f, 0.18f, 0.3f)), null, shadows: false);
		}
		CineKit.Text3D(root, new Vector3(0f, 0.01f, 0.42f * shell.d), Vector3.down, "DEEP END  //  3.5 M", 0.5f, new Color(0.1f, 0.15f, 0.3f), DeviceFonts.Heavy, 10f);
		Material m2 = CineKit.Glow(color, 2f);
		float[] array = new float[2] { 0.6f, 1.1f };
		foreach (float y in array)
		{
			CineKit.Box(root, new Vector3(0f, y, 0.35f * shell.d), new Vector3(0.5f * shell.w, 0.05f, 0.05f), m2, null, shadows: false);
			CineKit.Box(root, new Vector3(0f, y, -0.05f * shell.d), new Vector3(0.5f * shell.w, 0.05f, 0.05f), m2, null, shadows: false);
		}
		Vector3[] array2 = new Vector3[4]
		{
			new Vector3(-0.25f, 0f, 0.35f),
			new Vector3(0.25f, 0f, 0.35f),
			new Vector3(-0.25f, 0f, -0.05f),
			new Vector3(0.25f, 0f, -0.05f)
		};
		for (int j = 0; j < array2.Length; j++)
		{
			Vector3 vector = array2[j];
			Drum(shell, new Vector3(vector.x * shell.w, 0f, vector.z * shell.d), 0.25f, 1.3f, CineKit.Lit(new Color(0.15f, 0.15f, 0.15f), 0.8f, 0.5f));
		}
		Material m3 = CineKit.Lit(new Color(0.55f, 0.4f, 0.25f), 0f, 0.4f);
		for (int k = 0; k < 4; k++)
		{
			Vector2 vector2 = CoverSlots[k];
			Solid(root, shell.L(vector2.x, vector2.y, 0.45f), new Vector3(2.4f, 0.9f, 0.6f), m3, (float)k * 25f - 30f);
		}
		Material m4 = CineKit.Lit(new Color(0.04f, 0.04f, 0.05f));
		for (int l = 0; l < 26; l++)
		{
			float x = (0f - shell.w) * 0.46f + (float)l * shell.w * 0.92f / 25f;
			CineKit.Box(root, new Vector3(x, 4.4f + (float)shell.rng.NextDouble() * 0.3f, shell.d * 0.5f - 0.4f), new Vector3(0.45f, 1.1f, 0.3f), m4, null, shadows: false);
			CineKit.Ball(root, new Vector3(x, 5.15f, shell.d * 0.5f - 0.4f), 0.3f, m4);
		}
		Sign(shell, new Vector3(0f, 3.4f, shell.d * 0.5f - 0.03f), Vector3.forward, "FIGHT NIGHT  //  IRON MOLLY  41-0", 0.4f, color, 12f);
		array2 = new Vector3[4]
		{
			new Vector3(-8f, 5.6f, -4f),
			new Vector3(8f, 5.6f, -4f),
			new Vector3(-8f, 5.6f, 6f),
			new Vector3(8f, 5.6f, 6f)
		};
		for (int j = 0; j < array2.Length; j++)
		{
			Vector3 localPos = array2[j];
			CineKit.SpotAt(root, localPos, new Vector3(localPos.x * 0.3f, 0f, 3f), new Color(1f, 0.92f, 0.8f), 1.7f, 60f);
		}
		CineKit.PointAt(root, new Vector3(0f, 5.5f, 3f), new Color(1f, 0.4f, 0.35f), 0.5f, 5.5f);
		return shell.a;
	}

	private static StoryArena Tunnel(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		bool flag = m.variant == 1;
		Color color = (flag ? new Color(0.4f, 0.9f, 1f) : new Color(1f, 0.8f, 0.3f));
		Shell shell = NewShell(m, flag ? "Lowstreet Station" : "Service Tunnel", above, exit, exitRot, flag ? 26f : 16f, flag ? 30f : 40f, flag ? 5f : 4.2f, CineKit.Lit(new Color(0.16f, 0.16f, 0.15f), 0.1f, 0.6f), CineKit.Lit(new Color(0.24f, 0.24f, 0.22f), 0f, 0.4f), CineKit.Lit(new Color(0.1f, 0.1f, 0.1f)), color, flag ? "STAIRS UP" : "SUBS SIDE", open: false, -20f);
		Transform root = shell.root;
		Material m2 = CineKit.Lit(new Color(0.35f, 0.22f, 0.15f), 0.6f, 0.4f);
		float[] array = new float[2]
		{
			(0f - shell.w) * 0.5f + 0.3f,
			shell.w * 0.5f - 0.3f
		};
		foreach (float x in array)
		{
			CineKit.Box(root, new Vector3(x, shell.h - 0.6f, 0f), new Vector3(0.3f, 0.3f, shell.d), m2, null, shadows: false);
			CineKit.Box(root, new Vector3(x, shell.h - 1.1f, 0f), new Vector3(0.18f, 0.18f, shell.d), CineKit.Lit(new Color(0.3f, 0.32f, 0.33f), 0.8f, 0.5f), null, shadows: false);
		}
		for (int j = 0; j < 8; j++)
		{
			CineKit.Box(root, new Vector3((0f - shell.w) * 0.4f + (float)shell.rng.NextDouble() * shell.w * 0.8f, 0.003f, (0f - shell.d) * 0.4f + (float)shell.rng.NextDouble() * shell.d * 0.8f), new Vector3(1.5f + (float)shell.rng.NextDouble() * 2f, 0.004f, 1f + (float)shell.rng.NextDouble() * 2f), CineKit.Lit(new Color(0.03f, 0.035f, 0.04f), 0.4f, 0.98f), null, shadows: false);
		}
		if (flag)
		{
			Material m3 = CineKit.Lit(new Color(0.45f, 0.42f, 0.4f), 1f, 0.6f);
			array = new float[2] { -0.7f, 0.7f };
			foreach (float x2 in array)
			{
				CineKit.Box(root, new Vector3(x2, 0.06f, 0f), new Vector3(0.1f, 0.12f, shell.d), m3, null, shadows: false);
			}
			for (float num = (0f - shell.d) * 0.48f; num < shell.d * 0.48f; num += 0.9f)
			{
				CineKit.Box(root, new Vector3(0f, 0.02f, num), new Vector3(2.2f, 0.04f, 0.25f), CineKit.Lit(new Color(0.18f, 0.14f, 0.1f)), null, shadows: false);
			}
			Solid(root, new Vector3((0f - shell.w) * 0.5f + 1.6f, 1.6f, 0.36f * shell.d), new Vector3(2.8f, 3.2f, 0.24f * shell.d), CineKit.Lit(new Color(0.55f, 0.58f, 0.6f), 0.7f, 0.45f));
			for (int k = 0; k < 4; k++)
			{
				CineKit.Box(root, new Vector3((0f - shell.w) * 0.5f + 3.02f, 2f, 0.36f * shell.d - 2.5f + (float)k * 1.7f), new Vector3(0.02f, 0.8f, 1.1f), CineKit.Glow(new Color(0.15f, 0.25f, 0.3f), 0.8f), null, shadows: false);
			}
			Vector2[] coverSlots = CoverSlots;
			for (int i = 0; i < coverSlots.Length; i++)
			{
				Vector2 vector = coverSlots[i];
				Solid(root, shell.L(vector.x, vector.y, 0.25f), new Vector3(2.2f, 0.5f, 0.6f), CineKit.Lit(new Color(0.3f, 0.3f, 0.32f), 0.6f, 0.5f));
			}
			Sign(shell, new Vector3(0f, 3.5f, shell.d * 0.5f - 0.03f), Vector3.forward, "LOWSTREET", 0.7f, color, 10f);
		}
		else
		{
			Material a = CineKit.Lit(new Color(0.25f, 0.22f, 0.18f), 0.3f, 0.3f);
			Vector2[] coverSlots = CoverSlots;
			for (int i = 0; i < coverSlots.Length; i++)
			{
				Vector2 vector2 = coverSlots[i];
				Crates(shell, shell.L(vector2.x, vector2.y), a, CineKit.Lit(new Color(0.3f, 0.12f, 0.08f), 0.4f, 0.3f));
			}
			for (int l = -3; l <= 3; l++)
			{
				CineKit.Box(root, new Vector3((float)l * 1.1f, shell.h * 0.5f, shell.d * 0.5f - 0.15f), new Vector3(0.12f, shell.h, 0.12f), CineKit.Lit(new Color(0.4f, 0.4f, 0.38f), 0.9f, 0.4f));
			}
			Sign(shell, new Vector3(0f, 3.4f, shell.d * 0.5f - 0.3f), Vector3.forward, "SLUMS GATE  //  HSC TOLL SUSPENDED", 0.3f, color, 9f);
		}
		for (int n = 0; n < 5; n++)
		{
			float z = (0f - shell.d) * 0.4f + (float)n * shell.d * 0.2f;
			CineKit.Box(root, new Vector3(0f, shell.h - 0.1f, z), new Vector3(0.8f, 0.06f, 0.2f), CineKit.Glow(flag ? Cool : Warm, 2.5f), null, shadows: false);
			CineKit.PointAt(root, new Vector3(0f, shell.h - 0.3f, z), flag ? Cool : Warm, 0.9f, shell.h);
		}
		return shell.a;
	}

	private static StoryArena Kitchen(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		Color color = new Color(1f, 0.75f, 0.4f);
		Shell shell = NewShell(m, "St. Anyone's Kitchen", above, exit, exitRot, 28f, 22f, 3.6f, CineKit.Lit(new Color(0.35f, 0.3f, 0.25f), 0f, 0.4f), CineKit.Lit(new Color(0.55f, 0.5f, 0.42f), 0f, 0.2f), CineKit.Lit(new Color(0.3f, 0.28f, 0.25f)), color, "STREET");
		Transform root = shell.root;
		Material m2 = CineKit.Lit(new Color(0.45f, 0.32f, 0.2f), 0f, 0.4f);
		Vector2[] coverSlots = CoverSlots;
		for (int i = 0; i < coverSlots.Length; i++)
		{
			Vector2 vector = coverSlots[i];
			Vector3 vector2 = shell.L(vector.x, vector.y);
			Solid(root, vector2 + Vector3.up * 0.38f, new Vector3(3f, 0.76f, 0.9f), m2);
			Solid(root, vector2 + new Vector3(0f, 0.22f, 0.75f), new Vector3(3f, 0.44f, 0.35f), m2);
			Solid(root, vector2 + new Vector3(0f, 0.22f, -0.75f), new Vector3(3f, 0.44f, 0.35f), m2);
			for (int j = 0; j < 3; j++)
			{
				CineKit.Pillar(root, vector2 + new Vector3(-1f + (float)j, 0.76f, 0f), 0.22f, 0.08f, CineKit.Lit(new Color(0.85f, 0.85f, 0.82f), 0.3f, 0.6f), shadows: false);
			}
		}
		Material m3 = CineKit.Lit(new Color(0.65f, 0.67f, 0.7f), 0.9f, 0.6f);
		Solid(root, new Vector3(0.08f * shell.w, 0.48f, shell.d * 0.5f - 1.6f), new Vector3(0.18f * shell.w, 0.96f, 0.8f), m3);
		for (int k = 0; k < 3; k++)
		{
			CineKit.Pillar(root, new Vector3(0.08f * shell.w - 1.2f + (float)k * 1.2f, 0.96f, shell.d * 0.5f - 1.6f), 0.5f, 0.4f, m3);
		}
		Sign(shell, new Vector3(0f, 2.9f, shell.d * 0.5f - 0.03f), Vector3.forward, "ST. ANYONE'S  //  EVERYONE EATS  //  SYNTHS WELCOME", 0.24f, color, 11f);
		Sign(shell, new Vector3(0.3f * shell.w, 2.4f, (0f - shell.d) * 0.5f + 0.03f), Vector3.back, "NO WEAPONS PAST THIS POINT", 0.16f, new Color(1f, 0.4f, 0.3f), 4f);
		Lamps(shell, Warm, 1.1f, 3, 2, panel: false);
		return shell.a;
	}

	private static StoryArena Scrapyard(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		Color color = new Color(1f, 0.5f, 0.15f);
		Shell shell = NewShell(m, "The Scrapyard", above, exit, exitRot, 38f, 32f, 4f, CineKit.Lit(new Color(0.14f, 0.12f, 0.1f), 0.1f, 0.5f), CineKit.Lit(new Color(0.3f, 0.2f, 0.14f), 0.6f, 0.3f), null, color, "GATE", open: true);
		Transform root = shell.root;
		Material material = CineKit.Lit(new Color(0.35f, 0.18f, 0.08f), 0.6f, 0.3f);
		Material material2 = CineKit.Lit(new Color(0.35f, 0.36f, 0.38f), 0.8f);
		Vector2[] coverSlots = CoverSlots;
		for (int i = 0; i < coverSlots.Length; i++)
		{
			Vector2 vector = coverSlots[i];
			Vector3 vector2 = shell.L(vector.x, vector.y);
			Solid(root, vector2 + Vector3.up * 0.8f, new Vector3(2.6f, 1.6f, 2.2f), material, (float)shell.rng.NextDouble() * 40f);
			for (int j = 0; j < 7; j++)
			{
				Vector3 vector3 = new Vector3(((float)shell.rng.NextDouble() - 0.5f) * 2.6f, 1.2f + (float)shell.rng.NextDouble() * 0.9f, ((float)shell.rng.NextDouble() - 0.5f) * 2.2f);
				CineKit.Box(root, vector2 + vector3, new Vector3(0.4f + (float)shell.rng.NextDouble() * 0.8f, 0.2f + (float)shell.rng.NextDouble() * 0.4f, 0.3f + (float)shell.rng.NextDouble() * 0.6f), (j % 2 == 0) ? material : material2, Quaternion.Euler((float)shell.rng.NextDouble() * 60f, (float)shell.rng.NextDouble() * 180f, (float)shell.rng.NextDouble() * 60f));
			}
		}
		Car(shell, shell.L(-0.3f, -0.36f), 30f, CityCarFactory.Kind.Sedan, new Color(0.3f, 0.15f, 0.08f));
		Car(shell, shell.L(0.32f, -0.38f), -60f, CityCarFactory.Kind.Pickup, new Color(0.25f, 0.2f, 0.15f));
		Solid(root, new Vector3(-0.42f * shell.w, 1.8f, shell.d * 0.5f - 2.2f), new Vector3(4f, 3.6f, 3.4f), CineKit.Lit(new Color(0.55f, 0.45f, 0.1f), 0.5f, 0.4f));
		CineKit.Text3D(root, new Vector3(-0.42f * shell.w, 2.6f, shell.d * 0.5f - 3.95f), Vector3.back, "CRUSHER 2", 0.3f, new Color(0.1f, 0.1f, 0.1f), DeviceFonts.Heavy, 3f);
		CineKit.Box(root, new Vector3(0.4f * shell.w, 5f, 0.1f * shell.d), new Vector3(0.5f, 10f, 0.5f), material2);
		CineKit.Box(root, new Vector3(0.25f * shell.w, 9.8f, 0.1f * shell.d), new Vector3(12f, 0.4f, 0.4f), material2);
		CineKit.Box(root, new Vector3(0.12f * shell.w, 7.5f, 0.1f * shell.d), new Vector3(0.05f, 4.5f, 0.05f), CineKit.Lit(new Color(0.1f, 0.1f, 0.1f)), null, shadows: false);
		Material m2 = CineKit.Lit(new Color(0.55f, 0.56f, 0.6f), 0.8f, 0.4f);
		for (int k = 0; k < 6; k++)
		{
			CineKit.Box(root, new Vector3(0.38f * shell.w + (float)(k % 3) * 0.6f, 0.2f + (float)(k / 3) * 0.35f, shell.d * 0.5f - 1.4f), new Vector3(0.5f, 0.3f, 1.7f), m2, Quaternion.Euler(0f, (float)k * 17f, 0f));
		}
		CineKit.Fire(root, new Vector3(0.1f * shell.w, 0f, -0.36f * shell.d), 0.8f);
		Sign(shell, new Vector3(0f, 3.4f, shell.d * 0.5f - 0.2f), Vector3.forward, "HELIX DECOMMISSIONING  //  SCRAP QUOTA 400 UNITS", 0.4f, color, 16f);
		Vector3[] array = new Vector3[4]
		{
			new Vector3((0f - shell.w) * 0.45f, 0f, (0f - shell.d) * 0.45f),
			new Vector3(shell.w * 0.45f, 0f, (0f - shell.d) * 0.45f),
			new Vector3((0f - shell.w) * 0.45f, 0f, shell.d * 0.45f),
			new Vector3(shell.w * 0.45f, 0f, shell.d * 0.45f)
		};
		for (int i = 0; i < array.Length; i++)
		{
			Vector3 vector4 = array[i];
			CineKit.Box(root, vector4 + Vector3.up * 4f, new Vector3(0.2f, 8f, 0.2f), material2);
			CineKit.SpotAt(root, vector4 + Vector3.up * 8f, new Vector3(vector4.x * 0.3f, 0f, vector4.z * 0.3f), new Color(1f, 0.85f, 0.6f), 1.5f, 75f);
		}
		return shell.a;
	}

	private static StoryArena Club(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		Color color = new Color(0.8f, 0.3f, 1f);
		Shell shell = NewShell(m, "Club Sugar", above, exit, exitRot, 30f, 24f, 4.6f, CineKit.Lit(new Color(0.06f, 0.05f, 0.07f), 0.3f, 0.8f), CineKit.Lit(new Color(0.1f, 0.06f, 0.12f), 0.2f, 0.4f), CineKit.Lit(new Color(0.03f, 0.03f, 0.04f)), color, "STREET");
		Transform root = shell.root;
		for (int i = -3; i <= 3; i++)
		{
			for (int j = -2; j <= 2; j++)
			{
				CineKit.Box(root, new Vector3((float)i * 1.25f, 0.005f, 0.08f * shell.d + (float)j * 1.25f), new Vector3(1.2f, 0.01f, 1.2f), CineKit.Glow(Color.HSVToRGB((float)((i + 3) * 5 + j + 2) * 0.137f % 1f, 0.8f, 0.5f), 1.2f), null, shadows: false);
			}
		}
		Color c = new Color(0.4f, 0.06f, 0.35f);
		for (int k = 0; k < 4; k++)
		{
			Vector2 vector = CoverSlots[k];
			Sofa(shell, shell.L(vector.x, vector.y), (vector.y < 0f) ? 180f : 0f, c, 2.6f);
		}
		Table(shell, shell.L(CoverSlots[4].x, CoverSlots[4].y), 1.2f, CineKit.Lit(new Color(0.05f, 0.05f, 0.05f), 0.6f, 0.9f));
		Solid(root, new Vector3(0.42f * shell.w, 0.55f, shell.d * 0.5f - 2.2f), new Vector3(0.13f * shell.w, 1.1f, 0.9f), CineKit.Lit(new Color(0.08f, 0.06f, 0.08f), 0.4f, 0.8f));
		CineKit.Box(root, new Vector3(0.42f * shell.w, 1.12f, shell.d * 0.5f - 2.2f), new Vector3(0.13f * shell.w + 0.05f, 0.04f, 0.95f), CineKit.Glow(new Color(1f, 0.8f, 0.3f), 2f), null, shadows: false);
		Solid(root, new Vector3(0f, 0.975f, shell.d * 0.5f - 0.5f), new Vector3(3.6f, 1.95f, 0.8f), CineKit.Lit(new Color(0.08f, 0.08f, 0.1f), 0.6f, 0.7f));
		CineKit.Box(root, new Vector3(0f, 1.96f, shell.d * 0.5f - 0.5f), new Vector3(3.6f, 0.04f, 0.82f), CineKit.Glow(color, 3f), null, shadows: false);
		for (int l = 0; l < 8; l++)
		{
			Vector3 vector2 = new Vector3(0f, shell.h - 0.2f, 0.08f * shell.d);
			Vector3 vector3 = Quaternion.Euler(55f, (float)l * 45f, 0f) * Vector3.forward;
			CineKit.Box(root, vector2 + vector3 * 3f, new Vector3(0.02f, 0.02f, 6f), CineKit.Glow((l % 2 == 0) ? new Color(0.3f, 1f, 0.6f) : color), Quaternion.LookRotation(vector3), shadows: false);
		}
		CineKit.Ball(root, new Vector3(0f, shell.h - 0.6f, 0.08f * shell.d), 0.6f, CineKit.Lit(new Color(0.8f, 0.8f, 0.85f), 1f, 0.95f), shadows: true);
		Sign(shell, new Vector3(0f, 3.4f, shell.d * 0.5f - 0.03f), Vector3.forward, "CLUB SUGAR", 0.8f, new Color(1f, 0.5f, 0.85f), 10f);
		CineKit.PointAt(root, new Vector3(0f, shell.h - 0.3f, 0.08f * shell.d), color, 1.1f, shell.h);
		CineKit.PointAt(root, new Vector3(-8f, shell.h - 0.3f, -5f), new Color(0.3f, 0.6f, 1f), 0.7f, shell.h);
		CineKit.PointAt(root, new Vector3(8f, shell.h - 0.3f, -5f), new Color(1f, 0.3f, 0.6f), 0.7f, shell.h);
		CineKit.PointAt(root, new Vector3(0.42f * shell.w, shell.h - 0.3f, shell.d * 0.5f - 2.5f), new Color(1f, 0.8f, 0.5f), 0.9f, shell.h);
		return shell.a;
	}

	private static StoryArena Mansion(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		bool flag = m.variant == 1;
		Color color = new Color(1f, 0.8f, 0.4f);
		Shell shell = NewShell(m, flag ? "The Auction House" : "Crane Estate", above, exit, exitRot, 34f, 26f, 6f, CineKit.Lit(new Color(0.8f, 0.78f, 0.74f), 0.1f, 0.9f), CineKit.Lit(new Color(0.55f, 0.48f, 0.38f)), CineKit.Lit(new Color(0.85f, 0.8f, 0.7f)), color, "FOYER", open: false, 40f);
		Transform root = shell.root;
		Material m2 = CineKit.Lit(new Color(0.9f, 0.88f, 0.84f), 0.1f, 0.85f);
		for (int i = -2; i <= 2; i++)
		{
			float[] array = new float[2]
			{
				(0f - shell.w) * 0.5f + 1.2f,
				shell.w * 0.5f - 1.2f
			};
			foreach (float x in array)
			{
				float num = (float)i * shell.d * 0.2f;
				if (!(Mathf.Abs(num - 0.1f * shell.d) < 2.2f) && !(Mathf.Abs(num + 0.1f * shell.d) < 2f) && !(Mathf.Abs(num - 0.3f * shell.d) < 2f))
				{
					Drum(shell, new Vector3(x, 0f, num), 0.9f, shell.h, m2);
				}
			}
		}
		CineKit.Box(root, new Vector3(0f, 0.005f, 0f), new Vector3(5f, 0.01f, shell.d - 2f), CineKit.Lit(new Color(0.45f, 0.06f, 0.08f), 0f, 0.2f), null, shadows: false);
		if (!flag)
		{
			Vector2[] coverSlots = CoverSlots;
			for (int j = 0; j < coverSlots.Length; j++)
			{
				Vector2 vector = coverSlots[j];
				Vector3 vector2 = shell.L(vector.x, vector.y);
				Drum(shell, vector2, 1.8f, 0.76f, CineKit.Lit(new Color(0.95f, 0.95f, 0.93f), 0f, 0.3f));
				CineKit.Pillar(root, vector2 + Vector3.up * 0.76f, 0.15f, 0.3f, CineKit.Glow(new Color(1f, 0.85f, 0.6f), 1.5f), shadows: false);
			}
			Sign(shell, new Vector3(0f, 4.4f, shell.d * 0.5f - 0.03f), Vector3.forward, "THE MARCHETTI FOUNDATION  //  CHARITY GALA", 0.36f, color, 14f);
		}
		else
		{
			Material m3 = CineKit.Lit(new Color(0.35f, 0.08f, 0.1f), 0f, 0.4f);
			Vector2[] coverSlots = CoverSlots;
			for (int j = 0; j < coverSlots.Length; j++)
			{
				Vector2 vector3 = coverSlots[j];
				Solid(root, shell.L(vector3.x, vector3.y, 0.45f), new Vector3(3.2f, 0.9f, 0.6f), m3);
			}
			Solid(root, new Vector3(0.1f * shell.w, 0.55f, shell.d * 0.5f - 1.6f), new Vector3(1.2f, 1.1f, 0.7f), CineKit.Lit(new Color(0.25f, 0.15f, 0.08f), 0.1f, 0.7f));
			for (int k = 0; k < 3; k++)
			{
				Vector3 vector4 = new Vector3(shell.w * 0.5f - 2.6f, 0f, -0.42f * shell.d + (float)k * 1.8f);
				Solid(root, vector4 + Vector3.up * 0.5f, new Vector3(0.7f, 1f, 0.7f), m2);
				CineKit.Ball(root, vector4 + Vector3.up * 1.25f, 0.4f, CineKit.Lit(Color.HSVToRGB((float)k * 0.3f, 0.5f, 0.7f), 0.8f, 0.9f), shadows: true);
			}
			Sign(shell, new Vector3(0f, 4.4f, shell.d * 0.5f - 0.03f), Vector3.forward, "PRIVATE SALE  //  LOT 41", 0.42f, color, 12f);
		}
		Vector3[] array2 = new Vector3[3]
		{
			new Vector3(-0.25f * shell.w, shell.h - 1f, -0.1f * shell.d),
			new Vector3(0.25f * shell.w, shell.h - 1f, -0.1f * shell.d),
			new Vector3(0f, shell.h - 1f, 0.22f * shell.d)
		};
		foreach (Vector3 vector5 in array2)
		{
			CineKit.Box(root, vector5 + Vector3.up * 0.5f, new Vector3(0.03f, 1f, 0.03f), CineKit.Lit(new Color(0.6f, 0.5f, 0.3f), 1f, 0.7f), null, shadows: false);
			for (int l = 0; l < 10; l++)
			{
				float f = (float)l * MathF.PI * 0.2f;
				CineKit.Ball(root, vector5 + new Vector3(Mathf.Cos(f) * 0.7f, -0.1f, Mathf.Sin(f) * 0.7f), 0.14f, CineKit.Glow(new Color(1f, 0.9f, 0.7f), 3f));
			}
			CineKit.PointAt(root, vector5 + Vector3.down * 0.3f, Warm, 1.3f, shell.h - 0.5f);
		}
		return shell.a;
	}

	private static StoryArena Vault(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		Color color = new Color(1f, 0.82f, 0.35f);
		Shell shell = NewShell(m, "Casino Vault", above, exit, exitRot, 28f, 22f, 4f, CineKit.Lit(new Color(0.3f, 0.31f, 0.33f), 0.6f, 0.7f), CineKit.Lit(new Color(0.42f, 0.43f, 0.45f), 0.8f, 0.5f), CineKit.Lit(new Color(0.2f, 0.2f, 0.22f), 0.6f, 0.4f), color, "STAFF STAIRS", open: false, -30f);
		Transform root = shell.root;
		Material m2 = CineKit.Lit(new Color(0.55f, 0.5f, 0.38f), 1f, 0.65f);
		float[] array = new float[2] { -1f, 1f };
		foreach (float num in array)
		{
			for (int j = 0; j < 8; j++)
			{
				for (int k = 0; k < 6; k++)
				{
					CineKit.Box(root, new Vector3(num * (0.18f * shell.w + (float)j * 0.55f), 0.4f + (float)k * 0.55f, (0f - shell.d) * 0.5f + 0.04f), new Vector3(0.5f, 0.5f, 0.04f), m2, null, shadows: false);
				}
			}
		}
		Transform transform = new GameObject("Vault Door").transform;
		transform.SetParent(root, worldPositionStays: false);
		transform.localPosition = new Vector3(-0.02f * shell.w, 1.9f, shell.d * 0.5f - 0.2f);
		transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
		CineKit.Pillar(transform, Vector3.zero, 3.4f, 0.35f, CineKit.Lit(new Color(0.6f, 0.62f, 0.65f), 1f, 0.7f));
		CineKit.Pillar(transform, new Vector3(0f, -0.05f, 0f), 1.2f, 0.1f, CineKit.Lit(new Color(0.75f, 0.65f, 0.35f), 1f, 0.8f), shadows: false);
		CineKit.Box(root, new Vector3(-0.02f * shell.w, 1.9f, shell.d * 0.5f - 0.6f), new Vector3(0.7f, 0.5f, 0.3f), CineKit.Lit(new Color(0.1f, 0.12f, 0.14f), 0.6f, 0.5f));
		CineKit.Box(root, new Vector3(-0.02f * shell.w, 1.9f, shell.d * 0.5f - 0.76f), new Vector3(0.5f, 0.3f, 0.01f), CineKit.Glow(new Color(0.3f, 0.85f, 1f), 2.5f), null, shadows: false);
		Material material = CineKit.Lit(new Color(0.25f, 0.4f, 0.25f), 0f, 0.3f);
		Material m3 = CineKit.Lit(color, 1f, 0.85f);
		for (int l = 0; l < CoverSlots.Length; l++)
		{
			Vector3 vector = shell.L(CoverSlots[l].x, CoverSlots[l].y);
			Crate(shell, vector, new Vector3(1.6f, 1f, 1.2f), (l % 2 == 0) ? material : CineKit.Lit(new Color(0.2f, 0.2f, 0.22f), 0.8f, 0.5f));
			if (l % 2 == 1)
			{
				for (int n = 0; n < 6; n++)
				{
					CineKit.Box(root, vector + new Vector3(-0.5f + (float)(n % 3) * 0.5f, 1.08f, -0.25f + (float)(n / 3) * 0.5f), new Vector3(0.4f, 0.15f, 0.2f), m3);
				}
			}
		}
		Sign(shell, new Vector3(0f, 3.4f, (0f - shell.d) * 0.5f + 0.03f), Vector3.back, "THE HOUSE ALWAYS WINS", 0.3f, color);
		Lamps(shell, Cool, 1.2f);
		Light light = CineKit.Point(root, new Vector3(0f, shell.h - 0.3f, 0f), new Color(1f, 0.15f, 0.1f), 2f, 12f);
		light.gameObject.AddComponent<Pulse>().light = light;
		return shell.a;
	}

	private static StoryArena Lobby(MissionDef m, Vector3 above, Vector3 exit, Quaternion exitRot, string hotel)
	{
		Color color = new Color(1f, 0.78f, 0.35f);
		Shell shell = NewShell(m, "Hotel Lobby", above, exit, exitRot, 34f, 26f, 7f, CineKit.Lit(new Color(0.75f, 0.73f, 0.7f), 0.1f, 0.9f), CineKit.Lit(new Color(0.22f, 0.18f, 0.15f), 0.2f, 0.45f), CineKit.Lit(new Color(0.12f, 0.1f, 0.09f)), color, "REVOLVING DOOR", open: false, 30f);
		Transform root = shell.root;
		Material m2 = CineKit.Lit(new Color(0.85f, 0.83f, 0.8f), 0.1f, 0.85f);
		Solid(root, shell.L(0f, 0.17f, 0.55f), new Vector3(6f, 1.1f, 1f), CineKit.Lit(new Color(0.15f, 0.1f, 0.06f), 0.2f, 0.8f));
		CineKit.Box(root, shell.L(0f, 0.17f, 1.12f), new Vector3(6.05f, 0.04f, 1.05f), CineKit.Glow(color, 1.6f), null, shadows: false);
		for (int i = 0; i < 4; i++)
		{
			Plant(shell, shell.L(CoverSlots[i].x, CoverSlots[i].y), 1.3f);
		}
		Vector3[] array = new Vector3[4]
		{
			new Vector3(-0.3f, 0f, -0.36f),
			new Vector3(0.3f, 0f, -0.36f),
			new Vector3(-0.4f, 0f, 0.42f),
			new Vector3(0.36f, 0f, 0.42f)
		};
		for (int j = 0; j < array.Length; j++)
		{
			Vector3 vector = array[j];
			Drum(shell, new Vector3(vector.x * shell.w, 0f, vector.z * shell.d), 1.1f, shell.h, m2);
		}
		for (int k = 0; k < 2; k++)
		{
			float x = -0.05f * shell.w + (float)k * 2.2f;
			CineKit.Box(root, new Vector3(x, 1.3f, shell.d * 0.5f - 0.04f), new Vector3(1.8f, 2.6f, 0.06f), CineKit.Lit(new Color(0.75f, 0.62f, 0.35f), 1f, 0.8f));
			CineKit.Box(root, new Vector3(x, 2.8f, shell.d * 0.5f - 0.06f), new Vector3(0.6f, 0.2f, 0.02f), CineKit.Glow(new Color(1f, 0.2f, 0.15f), 2f), null, shadows: false);
		}
		Material m3 = CineKit.Lit(new Color(0.3f, 0.32f, 0.35f), 0.8f, 0.4f);
		for (int l = 0; l < 10; l++)
		{
			CineKit.Box(root, new Vector3(0f, 3f + (float)l * 0.38f, (0f - shell.d) * 0.5f + 0.05f), new Vector3(shell.w - 6f, 0.3f, 0.06f), m3, null, shadows: false);
		}
		Sign(shell, new Vector3(0f, 6f, shell.d * 0.5f - 0.03f), Vector3.forward, (hotel ?? "THE HOTEL").ToUpperInvariant(), 0.6f, color, 16f);
		Sign(shell, new Vector3(0f, 4.6f, (0f - shell.d) * 0.5f + 0.1f), Vector3.back, "HSC QUARANTINE  //  REMAIN WHERE YOU ARE", 0.36f, new Color(0.3f, 0.85f, 1f), 14f);
		array = new Vector3[3]
		{
			new Vector3(-0.25f * shell.w, shell.h - 1.2f, 0f),
			new Vector3(0.25f * shell.w, shell.h - 1.2f, 0f),
			new Vector3(0f, shell.h - 1.2f, -0.25f * shell.d)
		};
		foreach (Vector3 vector2 in array)
		{
			CineKit.Ball(root, vector2, 1.1f, CineKit.Glow(new Color(1f, 0.88f, 0.7f), 2f));
			CineKit.PointAt(root, vector2 + Vector3.down * 0.7f, Warm, 1.2f, shell.h - 1.2f);
		}
		Light light = CineKit.Point(root, new Vector3(0f, shell.h - 0.3f, (0f - shell.d) * 0.3f), new Color(0.3f, 0.6f, 1f), 3f, 16f);
		light.gameObject.AddComponent<Pulse>().light = light;
		return shell.a;
	}

	private static void Tidy(StoryArena a)
	{
		if (a != null && !(a.root == null) && a.hasInner)
		{
			List<Bounds> obstacles = Obstacles(a, null);
			for (int i = 0; i < a.enemySpots.Count; i++)
			{
				a.enemySpots[i] = FreeSpot(a, a.enemySpots[i], 0.45f, obstacles);
			}
			for (int j = 0; j < a.waveSpots.Count; j++)
			{
				a.waveSpots[j] = FreeSpot(a, a.waveSpots[j], 0.45f, obstacles);
			}
			if (a.bossSpot != Vector3.zero)
			{
				a.bossSpot = FreeSpot(a, a.bossSpot, 0.7f, obstacles);
			}
			a.spawn = FreeSpot(a, a.spawn, 0.4f, obstacles);
		}
	}

	public static Vector3 FreeSpot(StoryArena a, Vector3 world, float radius = 0.45f)
	{
		if (a == null || a.root == null || !a.hasInner)
		{
			return world;
		}
		return FreeSpot(a, world, radius, Obstacles(a, null));
	}

	private static Vector3 FreeSpot(StoryArena a, Vector3 world, float radius, List<Bounds> obstacles)
	{
		Vector3 vector = a.root.InverseTransformPoint(world);
		for (int i = 0; i <= 12; i++)
		{
			int num = ((i == 0) ? 1 : 12);
			for (int j = 0; j < num; j++)
			{
				float f = ((float)j * 30f + (float)(i % 2) * 15f) * (MathF.PI / 180f);
				Vector3 c = vector + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * ((float)i * 0.4f);
				c = ClampInside(a, c, radius);
				if (!Blocked(StandBox(c, radius), obstacles))
				{
					return a.root.TransformPoint(c);
				}
			}
		}
		return a.root.TransformPoint(ClampInside(a, vector, radius));
	}

	private static Bounds StandBox(Vector3 c, float radius)
	{
		return new Bounds(new Vector3(c.x, c.y + 0.95f, c.z), new Vector3(radius * 2f, 1.7f, radius * 2f));
	}

	private static Vector3 ClampInside(StoryArena a, Vector3 c, float radius)
	{
		float num = radius + 0.08f;
		c.x = ClampAxis(c.x, a.inner.min.x + num, a.inner.max.x - num);
		c.z = ClampAxis(c.z, a.inner.min.z + num, a.inner.max.z - num);
		return c;
	}

	private static float ClampAxis(float v, float lo, float hi)
	{
		if (!(lo > hi))
		{
			return Mathf.Clamp(v, lo, hi);
		}
		return (lo + hi) * 0.5f;
	}

	public static Pose UsePose(StoryArena a)
	{
		if (!a.hasLootSpot)
		{
			return new Pose(a.root.TransformPoint(new Vector3(0f, 0f, 4f)), a.root.rotation);
		}
		return a.lootSpot;
	}

	public static Pose MultiPose(StoryArena a, int i)
	{
		List<Pose> useSpots = a.useSpots;
		Pose result = ((useSpots.Count > 0) ? useSpots[i % useSpots.Count] : new Pose(a.root.TransformPoint(new Vector3((float)(i - 1) * 4f, 0f, 3f)), a.root.rotation));
		if (useSpots.Count > 0 && i >= useSpots.Count)
		{
			result.position += result.rotation * Vector3.right * 1.5f;
		}
		return result;
	}

	public static StoryProp PlaceProp(StoryArena a, PropKind kind, Pose pose, out GameObject root)
	{
		StoryProp result = StoryProps.Build(kind, a.root, pose, out root);
		Settle(a, root);
		return result;
	}

	public static void Settle(StoryArena a, GameObject prop)
	{
		if (a != null && !(a.root == null) && a.hasInner && !(prop == null))
		{
			Transform root = a.root;
			Transform transform = prop.transform;
			List<Bounds> obstacles = Obstacles(a, transform);
			Bounds solid;
			Bounds reach;
			bool flag = PropBoxes(root, transform, out solid, out reach);
			Vector3 vector = root.InverseTransformDirection(transform.forward);
			vector.y = 0f;
			vector = ((vector.sqrMagnitude > 0.0001f) ? vector.normalized : Vector3.forward);
			Vector3 right = new Vector3(vector.z, 0f, 0f - vector.x);
			if (!TryFit(a, reach, vector, right, obstacles, out var shift) && (!flag || !TryFit(a, solid, vector, right, obstacles, out shift)))
			{
				shift = InsideShift(a, flag ? solid : reach);
			}
			if (shift.sqrMagnitude > 1E-06f)
			{
				transform.position += root.rotation * shift;
			}
		}
	}

	private static Vector2[] MakeCandidates()
	{
		List<Vector2> list = new List<Vector2>();
		float[] array = new float[7] { 0f, 0.5f, 1f, 1.5f, 2f, 3f, 4f };
		foreach (float y in array)
		{
			for (int j = -12; j <= 12; j++)
			{
				list.Add(new Vector2((float)j * 0.5f, y));
			}
		}
		list.Sort(delegate(Vector2 p, Vector2 q)
		{
			int num = (Mathf.Abs(p.x) + 1.5f * p.y).CompareTo(Mathf.Abs(q.x) + 1.5f * q.y);
			if (num != 0)
			{
				return num;
			}
			num = p.y.CompareTo(q.y);
			return (num == 0) ? q.x.CompareTo(p.x) : num;
		});
		return list.ToArray();
	}

	private static bool TryFit(StoryArena a, Bounds foot, Vector3 fwd, Vector3 right, List<Bounds> obstacles, out Vector3 shift)
	{
		Vector2[] candidates = Candidates;
		for (int i = 0; i < candidates.Length; i++)
		{
			Vector2 vector = candidates[i];
			Vector3 vector2 = right * vector.x + fwd * vector.y;
			Bounds b = foot;
			b.center += vector2;
			vector2 += InsideShift(a, b);
			b = foot;
			b.center += vector2;
			if (!Blocked(b, obstacles) && !Reserved(a, b))
			{
				shift = vector2;
				return true;
			}
		}
		shift = Vector3.zero;
		return false;
	}

	private static bool PropBoxes(Transform root, Transform prop, out Bounds solid, out Bounds reach)
	{
		bool flag = false;
		bool flag2 = false;
		solid = (reach = new Bounds(root.InverseTransformPoint(prop.position), Vector3.zero));
		prop.GetComponentsInChildren(includeInactive: false, Scratch);
		foreach (Collider item in Scratch)
		{
			if (item == null || !item.enabled || item is CharacterController)
			{
				continue;
			}
			bool flag3 = item.isTrigger && item.GetComponent<CityInteractable>() != null;
			if (item.isTrigger && !flag3)
			{
				continue;
			}
			Bounds bounds = LocalBox(root, item);
			if (!item.isTrigger)
			{
				if (flag)
				{
					solid.Encapsulate(bounds);
				}
				else
				{
					solid = bounds;
				}
				flag = true;
			}
			if (flag2)
			{
				reach.Encapsulate(bounds);
			}
			else
			{
				reach = bounds;
			}
			flag2 = true;
		}
		Scratch.Clear();
		solid = AboveFloor(solid);
		reach = AboveFloor(reach);
		return flag;
	}

	private static Bounds AboveFloor(Bounds b)
	{
		float num = Mathf.Max(b.min.y, 0.12f);
		float y = Mathf.Max(b.max.y, num + 0.05f);
		b.SetMinMax(new Vector3(b.min.x, num, b.min.z), new Vector3(b.max.x, y, b.max.z));
		return b;
	}

	private static Vector3 InsideShift(StoryArena a, Bounds b)
	{
		return new Vector3(FitAxis(a.inner.min.x, a.inner.max.x, b.min.x, b.max.x), 0f, FitAxis(a.inner.min.z, a.inner.max.z, b.min.z, b.max.z));
	}

	private static float FitAxis(float lo, float hi, float bmin, float bmax)
	{
		lo += 0.08f;
		hi -= 0.08f;
		if (bmax - bmin > hi - lo)
		{
			return (lo + hi - bmin - bmax) * 0.5f;
		}
		if (bmin < lo)
		{
			return lo - bmin;
		}
		if (bmax > hi)
		{
			return hi - bmax;
		}
		return 0f;
	}

	private static bool Reserved(StoryArena a, Bounds b)
	{
		foreach (Bounds item in a.keepClear)
		{
			if (Overlaps(b, item, 0f))
			{
				return true;
			}
		}
		return false;
	}

	internal static void AuditLayout(StoryArena a, List<string> issues)
	{
		if (a == null || a.root == null)
		{
			return;
		}
		if (!a.hasInner)
		{
			issues.Add("no inside measurements set (SetInner): the tidy-up skips this arena");
			return;
		}
		List<Bounds> obstacles = Obstacles(a, null);
		for (int i = 0; i < a.enemySpots.Count; i++)
		{
			AuditSpot(a, "enemy spot " + i, a.enemySpots[i], 0.45f, obstacles, issues);
		}
		for (int j = 0; j < a.waveSpots.Count; j++)
		{
			AuditSpot(a, "wave spot " + j, a.waveSpots[j], 0.45f, obstacles, issues);
		}
		if (a.bossSpot != Vector3.zero)
		{
			AuditSpot(a, "boss spot", a.bossSpot, 0.7f, obstacles, issues);
		}
		AuditSpot(a, "player spawn", a.spawn, 0.4f, obstacles, issues);
		List<(string, List<Bounds>)> list = new List<(string, List<Bounds>)>();
		foreach (Transform item2 in a.root)
		{
			List<Bounds> list2 = new List<Bounds>();
			item2.GetComponentsInChildren(includeInactive: false, Scratch);
			foreach (Collider item3 in Scratch)
			{
				if (IsObstacle(a, item3))
				{
					Bounds item = LocalBox(a.root, item3);
					if (item.max.y > 0.12f)
					{
						list2.Add(item);
					}
				}
			}
			Scratch.Clear();
			if (list2.Count > 0)
			{
				list.Add((item2.name + " #" + item2.GetSiblingIndex(), list2));
			}
		}
		foreach (var item4 in list)
		{
			var (text, _) = item4;
			foreach (Bounds item5 in item4.Item2)
			{
				float num = OutOfRoom(a, item5);
				if (num > 0.15f)
				{
					issues.Add(text + " at " + Fmt(item5.center) + " sticks " + num.ToString("0.00") + " m into the wall");
					break;
				}
			}
		}
		for (int k = 0; k < list.Count; k++)
		{
			for (int l = k + 1; l < list.Count; l++)
			{
				if (Clash(list[k].Item2, list[l].Item2, 0.15f))
				{
					issues.Add(list[k].Item1 + " and " + list[l].Item1 + " overlap (boxes; a turned piece can be a false alarm)");
				}
			}
		}
	}

	internal static void AuditProp(StoryArena a, GameObject prop, Pose designed, List<string> issues, List<string> notes)
	{
		if (a != null && !(a.root == null) && !(prop == null) && a.hasInner)
		{
			List<Bounds> obstacles = Obstacles(a, prop.transform);
			Bounds solid;
			Bounds reach;
			bool num = PropBoxes(a.root, prop.transform, out solid, out reach);
			string text = prop.name + " at " + Fmt(a.root.InverseTransformPoint(prop.transform.position));
			float num2 = Vector3.Distance(prop.transform.position, designed.position);
			if (num2 > 0.01f)
			{
				notes.Add(text + " moved " + num2.ToString("0.00") + " m from its spot");
			}
			if (num && OutOfRoom(a, solid) > 0.02f)
			{
				issues.Add(text + " is in the wall");
			}
			if (num && Blocked(solid, obstacles))
			{
				issues.Add(text + " is inside " + Which(a, solid, prop.transform));
			}
			else if (Blocked(reach, obstacles))
			{
				issues.Add(text + ": something stands where you use it from (" + Which(a, reach, prop.transform) + ")");
			}
			if (num2 > 3f)
			{
				issues.Add(text + " had to move " + num2.ToString("0.0") + " m (no room at its spot)");
			}
		}
	}

	private static void AuditSpot(StoryArena a, string what, Vector3 world, float r, List<Bounds> obstacles, List<string> issues)
	{
		Vector3 vector = a.root.InverseTransformPoint(world);
		Bounds b = StandBox(vector, r);
		if (OutOfRoom(a, b) > 0.01f)
		{
			issues.Add(what + " at " + Fmt(vector) + " is in the wall");
		}
		else if (Blocked(b, obstacles))
		{
			issues.Add(what + " at " + Fmt(vector) + " is inside " + Which(a, b, null));
		}
	}

	private static float OutOfRoom(StoryArena a, Bounds b)
	{
		return Mathf.Max(0f, Mathf.Max(Mathf.Max(a.inner.min.x - b.min.x, b.max.x - a.inner.max.x), Mathf.Max(a.inner.min.z - b.min.z, b.max.z - a.inner.max.z)));
	}

	private static bool Clash(List<Bounds> p, List<Bounds> q, float tol)
	{
		foreach (Bounds item in p)
		{
			foreach (Bounds item2 in q)
			{
				if (Overlaps(item, item2, tol))
				{
					return true;
				}
			}
		}
		return false;
	}

	private static string Which(StoryArena a, Bounds b, Transform skip)
	{
		a.root.GetComponentsInChildren(includeInactive: false, Scratch);
		string result = "something";
		foreach (Collider item in Scratch)
		{
			if (!IsObstacle(a, item) || (skip != null && item.transform.IsChildOf(skip)))
			{
				continue;
			}
			Bounds b2 = LocalBox(a.root, item);
			if (!(b2.max.y <= 0.12f) && Overlaps(b, b2, 0.03f))
			{
				Transform transform = item.transform;
				while (transform.parent != null && transform.parent != a.root)
				{
					transform = transform.parent;
				}
				result = transform.name + " at " + Fmt(b2.center);
				break;
			}
		}
		Scratch.Clear();
		return result;
	}

	private static string Fmt(Vector3 v)
	{
		return "(" + v.x.ToString("0.0") + ", " + v.z.ToString("0.0") + ")";
	}

	private static List<Bounds> Obstacles(StoryArena a, Transform skip)
	{
		List<Bounds> list = new List<Bounds>();
		a.root.GetComponentsInChildren(includeInactive: false, Scratch);
		foreach (Collider item2 in Scratch)
		{
			if (IsObstacle(a, item2) && (!(skip != null) || !item2.transform.IsChildOf(skip)))
			{
				Bounds item = LocalBox(a.root, item2);
				if (!(item.max.y <= 0.12f))
				{
					list.Add(item);
				}
			}
		}
		Scratch.Clear();
		return list;
	}

	private static bool IsObstacle(StoryArena a, Collider c)
	{
		if (c == null || !c.enabled || c.isTrigger || c is CharacterController)
		{
			return false;
		}
		if (c.attachedRigidbody != null)
		{
			return false;
		}
		GameObject gameObject = c.gameObject;
		if (gameObject.name == "Shell")
		{
			return false;
		}
		if (gameObject.name == "Bound" && c.transform.parent == a.root)
		{
			return false;
		}
		return true;
	}

	internal static Bounds LocalBox(Transform root, Collider c)
	{
		Transform transform = c.transform;
		Vector3 center;
		Vector3 size;
		if (!(c is BoxCollider boxCollider))
		{
			if (!(c is SphereCollider sphereCollider))
			{
				if (!(c is CapsuleCollider capsuleCollider))
				{
					if (!(c is MeshCollider meshCollider) || !(meshCollider.sharedMesh != null))
					{
						Bounds bounds = c.bounds;
						return Corners(root, null, bounds.center, bounds.size);
					}
					center = meshCollider.sharedMesh.bounds.center;
					size = meshCollider.sharedMesh.bounds.size;
				}
				else
				{
					center = capsuleCollider.center;
					Vector3 lossyScale = transform.lossyScale;
					int num = Mathf.Clamp(capsuleCollider.direction, 0, 2);
					float num2 = num switch
					{
						1 => Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.z)), 
						0 => Mathf.Max(Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z)), 
						_ => Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y)), 
					};
					float num3 = capsuleCollider.radius * num2;
					float num4 = Mathf.Max(capsuleCollider.height * Mathf.Abs(lossyScale[num]), num3 * 2f);
					size = new Vector3(num3 * 2f / Mathf.Max(0.0001f, Mathf.Abs(lossyScale.x)), num3 * 2f / Mathf.Max(0.0001f, Mathf.Abs(lossyScale.y)), num3 * 2f / Mathf.Max(0.0001f, Mathf.Abs(lossyScale.z)));
					size[num] = num4 / Mathf.Max(0.0001f, Mathf.Abs(lossyScale[num]));
				}
			}
			else
			{
				Vector3 lossyScale2 = transform.lossyScale;
				float num5 = sphereCollider.radius * 2f * MaxAbs(lossyScale2);
				center = sphereCollider.center;
				size = new Vector3(num5 / Mathf.Max(0.0001f, Mathf.Abs(lossyScale2.x)), num5 / Mathf.Max(0.0001f, Mathf.Abs(lossyScale2.y)), num5 / Mathf.Max(0.0001f, Mathf.Abs(lossyScale2.z)));
			}
		}
		else
		{
			center = boxCollider.center;
			size = boxCollider.size;
		}
		return Corners(root, transform, center, size);
	}

	private static Bounds Corners(Transform root, Transform t, Vector3 center, Vector3 size)
	{
		Vector3 vector = size * 0.5f;
		Bounds result = default(Bounds);
		for (int i = 0; i < 8; i++)
		{
			Vector3 vector2 = center + new Vector3(((i & 1) == 0) ? (0f - vector.x) : vector.x, ((i & 2) == 0) ? (0f - vector.y) : vector.y, ((i & 4) == 0) ? (0f - vector.z) : vector.z);
			Vector3 vector3 = root.InverseTransformPoint((t != null) ? t.TransformPoint(vector2) : vector2);
			if (i == 0)
			{
				result = new Bounds(vector3, Vector3.zero);
			}
			else
			{
				result.Encapsulate(vector3);
			}
		}
		return result;
	}

	private static float MaxAbs(Vector3 v)
	{
		return Mathf.Max(Mathf.Abs(v.x), Mathf.Max(Mathf.Abs(v.y), Mathf.Abs(v.z)));
	}

	private static bool Blocked(Bounds b, List<Bounds> obstacles)
	{
		foreach (Bounds obstacle in obstacles)
		{
			if (Overlaps(b, obstacle, 0.03f))
			{
				return true;
			}
		}
		return false;
	}

	internal static bool Overlaps(Bounds a, Bounds b, float tol)
	{
		if (a.max.x - tol > b.min.x && b.max.x - tol > a.min.x && a.max.z - tol > b.min.z && b.max.z - tol > a.min.z && a.max.y - 0.02f > b.min.y)
		{
			return b.max.y - 0.02f > a.min.y;
		}
		return false;
	}

	private static GameObject Solid(Transform p, Vector3 c, Vector3 size, Material m, float yaw = 0f, bool shadows = true)
	{
		GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
		gameObject.name = "Solid";
		gameObject.transform.SetParent(p, worldPositionStays: false);
		gameObject.transform.localPosition = c;
		gameObject.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
		gameObject.transform.localScale = size;
		MeshRenderer component = gameObject.GetComponent<MeshRenderer>();
		component.sharedMaterial = m;
		component.shadowCastingMode = (shadows ? ShadowCastingMode.On : ShadowCastingMode.Off);
		return gameObject;
	}

	private static void Block(Transform p, Vector3 c, Vector3 size)
	{
		GameObject gameObject = new GameObject("Bound");
		gameObject.transform.SetParent(p, worldPositionStays: false);
		gameObject.transform.localPosition = c;
		gameObject.AddComponent<BoxCollider>().size = size;
	}

	private static GameObject ShellPiece(Transform p, Vector3 c, Vector3 size, Material m, bool shadows = true)
	{
		GameObject gameObject = Solid(p, c, size, m, 0f, shadows);
		gameObject.name = "Shell";
		return gameObject;
	}

	private static void Room(Transform p, float w, float d, float h, Material floor, Material wall, Material ceiling, Material trim = null)
	{
		ShellPiece(p, new Vector3(0f, -0.15f, 0f), new Vector3(w + 0.6f, 0.3f, d + 0.6f), floor, shadows: false);
		ShellPiece(p, new Vector3(0f, h + 0.15f, 0f), new Vector3(w + 0.6f, 0.3f, d + 0.6f), ceiling, shadows: false);
		ShellPiece(p, new Vector3(0f, h * 0.5f, d * 0.5f + 0.15f), new Vector3(w + 0.6f, h, 0.3f), wall);
		ShellPiece(p, new Vector3(0f, h * 0.5f, (0f - d) * 0.5f - 0.15f), new Vector3(w + 0.6f, h, 0.3f), wall);
		ShellPiece(p, new Vector3(w * 0.5f + 0.15f, h * 0.5f, 0f), new Vector3(0.3f, h, d), wall);
		ShellPiece(p, new Vector3((0f - w) * 0.5f - 0.15f, h * 0.5f, 0f), new Vector3(0.3f, h, d), wall);
		if (!(trim == null))
		{
			CineKit.Box(p, new Vector3(0f, 0.12f, d * 0.5f - 0.02f), new Vector3(w, 0.04f, 0.03f), trim, null, shadows: false);
			CineKit.Box(p, new Vector3(0f, 0.12f, (0f - d) * 0.5f + 0.02f), new Vector3(w, 0.04f, 0.03f), trim, null, shadows: false);
			CineKit.Box(p, new Vector3(w * 0.5f - 0.02f, 0.12f, 0f), new Vector3(0.03f, 0.04f, d), trim, null, shadows: false);
			CineKit.Box(p, new Vector3((0f - w) * 0.5f + 0.02f, 0.12f, 0f), new Vector3(0.03f, 0.04f, d), trim, null, shadows: false);
		}
	}

	private static Transform NewRoot(string name, Vector3 pos, float yaw)
	{
		Transform transform = new GameObject("Story Arena - " + name).transform;
		transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
		return transform;
	}

	private static StoryProp Prop(Transform p, Vector3 c, Vector3 colliderSize, string name, Func<string> prompt, Action use, Func<bool> available)
	{
		GameObject gameObject = new GameObject(name);
		gameObject.transform.SetParent(p, worldPositionStays: false);
		gameObject.transform.localPosition = c;
		BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
		boxCollider.size = colliderSize;
		boxCollider.isTrigger = true;
		StoryProp storyProp = gameObject.AddComponent<StoryProp>();
		storyProp.prompt = prompt;
		storyProp.use = use;
		storyProp.available = available;
		return storyProp;
	}

	private static StoryProp ExitDoor(Transform p, Vector3 c, float yaw, Color glow, string label, Func<string> prompt, Action use)
	{
		Transform transform = new GameObject("Exit Door").transform;
		transform.SetParent(p, worldPositionStays: false);
		transform.localPosition = c;
		transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
		CineKit.Box(transform, new Vector3(0f, 1.15f, 0f), new Vector3(1.5f, 2.3f, 0.08f), CineKit.Lit(new Color(0.12f, 0.13f, 0.15f), 0.6f, 0.5f));
		CineKit.Box(transform, new Vector3(0f, 2.36f, 0.03f), new Vector3(1.6f, 0.08f, 0.06f), CineKit.Glow(glow), null, shadows: false);
		CineKit.Text3D(transform, new Vector3(0f, 2.62f, 0.05f), Vector3.back, label, 0.16f, glow, DeviceFonts.Display, 3f);
		CineKit.Point(transform, new Vector3(0f, 2.3f, 0.6f), glow, 1.2f, 4f);
		return Prop(transform, new Vector3(0f, 1.1f, 0.15f), new Vector3(1.6f, 2.2f, 0.4f), "Exit", prompt, use, null);
	}

	public static StoryArena Hospital(Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		StoryArena storyArena = new StoryArena
		{
			id = "hospital",
			caption = "HSC MEDICAL  //  RESTRICTED WING",
			exit = exit,
			exitRot = exitRot
		};
		Transform transform = (storyArena.root = NewRoot("Restricted Wing", new Vector3(above.x, 1400f, above.z), 0f));
		storyArena.floorY = transform.position.y;
		Material floor = CineKit.Lit(new Color(0.55f, 0.62f, 0.63f), 0f, 0.82f);
		Material material = CineKit.Lit(new Color(0.62f, 0.7f, 0.71f), 0f, 0.4f);
		Material ceiling = CineKit.Lit(new Color(0.3f, 0.34f, 0.35f));
		Color color = new Color(0.3f, 0.9f, 0.95f);
		Room(transform, 30f, 22f, 3.7f, floor, material, ceiling, CineKit.Glow(color, 2.5f));
		Solid(transform, new Vector3(-8.5f, 1.85f, 4f), new Vector3(13f, 3.7f, 0.25f), material);
		Solid(transform, new Vector3(8.5f, 1.85f, 4f), new Vector3(13f, 3.7f, 0.25f), material);
		Solid(transform, new Vector3(0f, 3.3f, 4f), new Vector3(4f, 0.8f, 0.25f), material);
		CineKit.Text3D(transform, new Vector3(0f, 3.3f, 3.86f), Vector3.forward, "OR-3", 0.32f, color, DeviceFonts.Display, 3f);
		CineKit.Text3D(transform, new Vector3(0f, 2.7f, -10.98f), Vector3.back, "HSC MEDICAL  //  RESTRICTED WING  //  AUTHORISED STAFF ONLY", 0.2f, color, DeviceFonts.Display, 12f);
		Material m = CineKit.Lit(new Color(0.7f, 0.72f, 0.75f), 0.8f, 0.6f);
		Material m2 = CineKit.Lit(new Color(0.82f, 0.88f, 0.9f), 0f, 0.3f);
		Material m3 = CineKit.Lit(new Color(0.35f, 0.62f, 0.62f), 0f, 0.25f);
		float[] array = new float[4] { -10f, -5f, 5f, 10f };
		foreach (float num in array)
		{
			float[] array2 = new float[2] { -5.5f, 0f };
			foreach (float num2 in array2)
			{
				Solid(transform, new Vector3(num, 0.35f, num2), new Vector3(1f, 0.7f, 2.1f), m);
				CineKit.Box(transform, new Vector3(num, 0.74f, num2), new Vector3(0.92f, 0.12f, 2f), m2);
				CineKit.Box(transform, new Vector3(num, 0.86f, num2 - 0.82f), new Vector3(0.6f, 0.12f, 0.32f), m2);
				Solid(transform, new Vector3(num + 1.2f, 1.1f, num2), new Vector3(0.04f, 2.2f, 2.2f), m3);
			}
		}
		Material m4 = CineKit.Lit(new Color(0.6f, 0.62f, 0.65f), 0.9f, 0.7f);
		Solid(transform, new Vector3(-2.2f, 0.4f, -2.8f), new Vector3(0.6f, 0.8f, 0.6f), m4, 32f);
		Solid(transform, new Vector3(2.6f, 0.25f, -1.5f), new Vector3(1.6f, 0.5f, 0.7f), m4, -18f);
		CineKit.Pillar(transform, new Vector3(0f, 0f, 8f), 0.45f, 0.8f, m4);
		Solid(transform, new Vector3(0f, 0.86f, 8f), new Vector3(0.8f, 0.1f, 2.1f), CineKit.Lit(new Color(0.1f, 0.11f, 0.12f), 0.3f, 0.6f));
		CineKit.Pillar(transform, new Vector3(0f, 2.75f, 7.9f), 1f, 0.14f, m4);
		CineKit.Pillar(transform, new Vector3(0f, 2.7350001f, 7.9f), 0.8f, 0.02f, CineKit.Glow(new Color(1f, 0.98f, 0.94f)), shadows: false);
		CineKit.Spot(transform, new Vector3(0f, 2.7f, 7.9f), Vector3.down, new Color(1f, 0.98f, 0.94f), 6f, 5f, 58f, shadows: false);
		Transform transform2 = new GameObject("Terminal").transform;
		transform2.SetParent(transform, worldPositionStays: false);
		transform2.localPosition = new Vector3(5.5f, 0f, 10.2f);
		Solid(transform2, new Vector3(0f, 0.55f, 0f), new Vector3(1.2f, 1.1f, 0.6f), CineKit.Lit(new Color(0.15f, 0.17f, 0.19f), 0.5f, 0.5f));
		CineKit.Box(transform2, new Vector3(0f, 1.45f, 0.05f), new Vector3(1.1f, 0.7f, 0.05f), CineKit.Glow(new Color(0.08f, 0.25f, 0.28f), 1.2f), null, shadows: false);
		CineKit.Text3D(transform2, new Vector3(0f, 1.5f, -0.03f), Vector3.forward, "HSC MEDICAL ARCHIVE\n<color=#7dffe0>RECORD HSC-MED-0001</color>\nPATIENT  UNKNOWN", 0.07f, new Color(0.7f, 1f, 0.95f), DeviceFonts.Display, 1f, TextAnchor.MiddleCenter, 3);
		CineKit.Point(transform2, new Vector3(0f, 1.6f, -0.6f), color, 1.2f, 3.5f);
		storyArena.loot = Prop(transform2, new Vector3(0f, 1f, -0.2f), new Vector3(1.4f, 2f, 1f), "Terminal Use", null, null, null);
		Color c = new Color(0.86f, 0.95f, 1f);
		Vector3[] array3 = new Vector3[5]
		{
			new Vector3(-9f, 3.4f, -4f),
			new Vector3(9f, 3.4f, -4f),
			new Vector3(0f, 3.4f, -3f),
			new Vector3(-8f, 3.4f, 8f),
			new Vector3(8f, 3.4f, 8f)
		};
		foreach (Vector3 vector in array3)
		{
			CineKit.Box(transform, vector + Vector3.up * 0.25f, new Vector3(2.2f, 0.04f, 0.6f), CineKit.Glow(c, 2.5f), null, shadows: false);
			CineKit.Point(transform, vector, c, 3.2f, 11f);
		}
		Light light = CineKit.Point(transform, new Vector3(0f, 3.4f, -9f), new Color(1f, 0.1f, 0.08f), 4f, 12f);
		light.gameObject.AddComponent<Pulse>().light = light;
		storyArena.exitDoor = ExitDoor(transform, new Vector3(0f, 0f, -10.94f), 0f, color, "EXIT", null, null);
		storyArena.spawn = transform.TransformPoint(new Vector3(0f, 0.05f, -9f));
		storyArena.spawnRot = transform.rotation;
		storyArena.enemySpots.AddRange(new Vector3[5]
		{
			P(transform, -8f, -2.6f),
			P(transform, 8f, -2.6f),
			P(transform, -4f, 2.2f),
			P(transform, 4f, 2.2f),
			P(transform, -3.5f, 7.5f)
		});
		storyArena.SetInner(30f, 22f, 3.7f);
		KeepDoorClear(storyArena, -11f);
		return storyArena;
	}

	public static StoryArena Bar(Vector3 above, Vector3 exit, Quaternion exitRot)
	{
		StoryArena storyArena = new StoryArena
		{
			id = "bar",
			caption = "THE SLUMS  //  THE RUSTY HALO",
			exit = exit,
			exitRot = exitRot
		};
		Transform transform = (storyArena.root = NewRoot("Rusty Halo", new Vector3(above.x, 1340f, above.z), 0f));
		storyArena.floorY = transform.position.y;
		Color color = new Color(1f, 0.5f, 0.15f);
		Color color2 = new Color(0.7f, 0.25f, 1f);
		Material floor = CineKit.Lit(new Color(0.16f, 0.1f, 0.07f), 0f, 0.55f);
		Material wall = CineKit.Lit(new Color(0.22f, 0.12f, 0.1f), 0f, 0.2f);
		Room(transform, 26f, 20f, 4f, floor, wall, CineKit.Lit(new Color(0.05f, 0.05f, 0.06f)), CineKit.Glow(color2, 2f));
		CineKit.Text3D(transform, new Vector3(0f, 2.9f, 9.97f), Vector3.forward, "THE RUSTY HALO", 0.7f, color, DeviceFonts.Heavy, 12f);
		CineKit.Box(transform, new Vector3(0f, 3.55f, 9.95f), new Vector3(5f, 0.06f, 0.05f), CineKit.Glow(color, 6f), null, shadows: false);
		Material m = CineKit.Lit(new Color(0.3f, 0.16f, 0.08f), 0.1f, 0.65f);
		Solid(transform, new Vector3(-9.5f, 0.55f, 0f), new Vector3(1f, 1.1f, 12f), m);
		CineKit.Box(transform, new Vector3(-9.5f, 1.12f, 0f), new Vector3(1.1f, 0.05f, 12.1f), CineKit.Glow(color, 1.5f), null, shadows: false);
		for (int i = 0; i < 3; i++)
		{
			CineKit.Box(transform, new Vector3(-12.75f, 1.4f + (float)i * 0.55f, 0f), new Vector3(0.35f, 0.04f, 10f), m);
		}
		System.Random random = new System.Random(5);
		for (int j = 0; j < 36; j++)
		{
			Color color3 = Color.HSVToRGB((float)random.NextDouble(), 0.7f, 0.8f);
			CineKit.Pillar(transform, new Vector3(-12.75f, 1.42f + (float)(j % 3) * 0.55f, -4.6f + (float)(j / 3) * 0.8f), 0.09f, 0.3f, CineKit.Glow(color3 * 0.6f, 1.4f), shadows: false);
		}
		Vector3[] array = new Vector3[5]
		{
			new Vector3(-3f, 0f, -3f),
			new Vector3(3f, 0f, -4f),
			new Vector3(-2f, 0f, 3f),
			new Vector3(4f, 0f, 2f),
			new Vector3(0f, 0f, 6.5f)
		};
		foreach (Vector3 vector in array)
		{
			CineKit.Pillar(transform, vector, 0.15f, 0.9f, CineKit.Lit(new Color(0.1f, 0.1f, 0.1f), 0.8f, 0.5f));
			Solid(transform, vector + new Vector3(0f, 0.92f, 0f), new Vector3(1.4f, 0.06f, 1.4f), m);
			Solid(transform, vector + new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.9f, 0.5f), m);
		}
		for (int l = -1; l <= 1; l += 2)
		{
			Solid(transform, new Vector3((float)l * 6f, 0.5f, -8.6f), new Vector3(3.5f, 1f, 1.2f), CineKit.Lit(new Color(0.35f, 0.06f, 0.08f), 0f, 0.4f));
		}
		Material m2 = CineKit.Lit(new Color(0.12f, 0.1f, 0.1f), 0f, 0.3f);
		Solid(transform, new Vector3(6.05f, 2f, 4.5f), new Vector3(2.9f, 4f, 0.25f), m2);
		Solid(transform, new Vector3(11.75f, 2f, 4.5f), new Vector3(2.5f, 4f, 0.25f), m2);
		Solid(transform, new Vector3(4.6f, 2f, 7.25f), new Vector3(0.25f, 4f, 5.5f), m2);
		Solid(transform, new Vector3(9f, 3.6f, 4.5f), new Vector3(3f, 0.8f, 0.3f), m2);
		CineKit.Text3D(transform, new Vector3(9f, 3.4f, 4.32f), Vector3.forward, "PRIVATE", 0.2f, new Color(1f, 0.3f, 0.3f), DeviceFonts.Display, 2f);
		Transform transform2 = new GameObject("Safe").transform;
		transform2.SetParent(transform, worldPositionStays: false);
		transform2.localPosition = new Vector3(11.8f, 0f, 8.6f);
		transform2.localRotation = Quaternion.Euler(0f, -90f, 0f);
		Solid(transform2, new Vector3(0f, 0.6f, 0f), new Vector3(1f, 1.2f, 0.9f), CineKit.Lit(new Color(0.25f, 0.26f, 0.28f), 0.9f, 0.55f));
		CineKit.Pillar(transform2, new Vector3(0.2f, 0.6f, 0.46f), 0.18f, 0.04f, CineKit.Lit(new Color(0.8f, 0.7f, 0.3f), 1f, 0.8f));
		CineKit.PointAt(transform2, new Vector3(0f, 2f, 1.2f), new Color(1f, 0.8f, 0.55f), 2.2f, 1.6f);
		storyArena.loot = Prop(transform2, new Vector3(0f, 0.7f, 0.5f), new Vector3(1.3f, 1.5f, 1f), "Safe Use", null, null, null);
		(Vector3, Color)[] array2 = new(Vector3, Color)[6]
		{
			(new Vector3(-9f, 3.4f, -3f), color),
			(new Vector3(-9f, 3.4f, 3f), color),
			(new Vector3(2f, 3.4f, -3f), color2),
			(new Vector3(1f, 3.4f, 4f), color),
			(new Vector3(9f, 3.4f, 7.5f), new Color(1f, 0.85f, 0.6f)),
			(new Vector3(0f, 3.4f, -8f), color2)
		};
		for (int k = 0; k < array2.Length; k++)
		{
			var (vector2, c) = array2[k];
			CineKit.Ball(transform, vector2 + Vector3.up * 0.25f, 0.22f, CineKit.Glow(c, 3f));
			CineKit.PointAt(transform, vector2, c, 1.6f, 3.4f);
		}
		array = new Vector3[4]
		{
			new Vector3(-5f, 3.7f, -4f),
			new Vector3(5f, 3.7f, -4f),
			new Vector3(-5f, 3.7f, 4f),
			new Vector3(2f, 3.7f, 1f)
		};
		foreach (Vector3 localPos in array)
		{
			CineKit.PointAt(transform, localPos, new Color(1f, 0.82f, 0.62f), 0.9f, 3.7f);
		}
		storyArena.exitDoor = ExitDoor(transform, new Vector3(0f, 0f, -9.94f), 0f, color, "STREET", null, null);
		storyArena.spawn = transform.TransformPoint(new Vector3(0f, 0.05f, -8f));
		storyArena.spawnRot = transform.rotation;
		storyArena.enemySpots.AddRange(new Vector3[4]
		{
			P(transform, -6f, 0f),
			P(transform, 6f, 0.5f),
			P(transform, -3f, 5.5f),
			P(transform, 5f, -2.5f)
		});
		storyArena.bossSpot = P(transform, 9f, 6f);
		storyArena.SetInner(26f, 20f, 4f);
		KeepDoorClear(storyArena, -10f);
		return storyArena;
	}

	public static StoryArena Penthouse(Vector3 above, Vector3 exit, Quaternion exitRot, string hotel)
	{
		StoryArena storyArena = new StoryArena
		{
			id = "penthouse",
			caption = (hotel ?? "HOTEL").ToUpperInvariant() + "  //  PENTHOUSE",
			exit = exit,
			exitRot = exitRot
		};
		Transform transform = (storyArena.root = NewRoot("Penthouse", new Vector3(above.x, 1460f, above.z), 0f));
		storyArena.floorY = transform.position.y;
		Color color = new Color(1f, 0.78f, 0.35f);
		Material floor = CineKit.Lit(new Color(0.78f, 0.76f, 0.72f), 0.1f, 0.85f);
		Material wall = CineKit.Lit(new Color(0.18f, 0.15f, 0.13f), 0.2f, 0.5f);
		Room(transform, 34f, 26f, 4.2f, floor, wall, CineKit.Lit(new Color(0.1f, 0.09f, 0.08f)), CineKit.Glow(color, 2f));
		Material m = CineKit.Lit(new Color(0.02f, 0.03f, 0.06f), 0.2f, 0.95f);
		CineKit.Box(transform, new Vector3(0f, 2.1f, 12.98f), new Vector3(32f, 3.6f, 0.03f), m, null, shadows: false);
		System.Random random = new System.Random(11);
		for (int i = 0; i < 90; i++)
		{
			Color c = Color.HSVToRGB(0.08f + (float)random.NextDouble() * 0.6f, 0.5f, 1f);
			CineKit.Box(transform, new Vector3(-15.5f + (float)random.NextDouble() * 31f, 0.6f + (float)random.NextDouble() * 2.6f, 12.95f), new Vector3(0.06f, 0.06f + (float)random.NextDouble() * 0.2f, 0.01f), CineKit.Glow(c, 2.5f), null, shadows: false);
		}
		for (int j = -3; j <= 3; j++)
		{
			CineKit.Box(transform, new Vector3((float)j * 4.5f, 2.1f, 12.94f), new Vector3(0.12f, 4.2f, 0.08f), CineKit.Lit(new Color(0.1f, 0.1f, 0.1f), 0.8f, 0.6f));
		}
		Material m2 = CineKit.Lit(new Color(0.12f, 0.05f, 0.05f), 0f, 0.6f);
		(Vector3, float)[] array = new(Vector3, float)[4]
		{
			(new Vector3(-8f, 0f, -2f), 0f),
			(new Vector3(-8f, 0f, 3f), 180f),
			(new Vector3(8f, 0f, -2f), 0f),
			(new Vector3(8f, 0f, 3f), 180f)
		};
		for (int k = 0; k < array.Length; k++)
		{
			(Vector3, float) tuple = array[k];
			Vector3 item = tuple.Item1;
			float item2 = tuple.Item2;
			Transform transform2 = new GameObject("Sofa").transform;
			transform2.SetParent(transform, worldPositionStays: false);
			transform2.localPosition = item;
			transform2.localRotation = Quaternion.Euler(0f, item2, 0f);
			Solid(transform2, new Vector3(0f, 0.35f, 0f), new Vector3(3.6f, 0.7f, 1.1f), m2);
			Solid(transform2, new Vector3(0f, 0.75f, -0.45f), new Vector3(3.6f, 0.8f, 0.25f), m2);
		}
		Vector3[] array2 = new Vector3[2]
		{
			new Vector3(-8f, 0f, 0.5f),
			new Vector3(8f, 0f, 0.5f)
		};
		foreach (Vector3 vector in array2)
		{
			Solid(transform, vector + new Vector3(0f, 0.25f, 0f), new Vector3(2f, 0.5f, 1f), CineKit.Lit(new Color(0.05f, 0.05f, 0.06f), 0.4f, 0.9f));
		}
		Solid(transform, new Vector3(14f, 0.55f, -6f), new Vector3(1f, 1.1f, 8f), CineKit.Lit(new Color(0.08f, 0.07f, 0.06f), 0.3f, 0.8f));
		CineKit.Box(transform, new Vector3(14f, 1.12f, -6f), new Vector3(1.05f, 0.04f, 8.05f), CineKit.Glow(color, 2f), null, shadows: false);
		array2 = new Vector3[5]
		{
			new Vector3(-15f, 0f, -11f),
			new Vector3(15f, 0f, -11f),
			new Vector3(-15f, 0f, 11f),
			new Vector3(15f, 0f, 11f),
			new Vector3(0f, 0f, -4f)
		};
		foreach (Vector3 vector2 in array2)
		{
			Solid(transform, vector2 + new Vector3(0f, 0.45f, 0f), new Vector3(1f, 0.9f, 1f), CineKit.Lit(new Color(0.2f, 0.2f, 0.21f), 0.5f, 0.7f));
			CineKit.Ball(transform, vector2 + new Vector3(0f, 1.3f, 0f), 1.1f, CineKit.Lit(new Color(0.08f, 0.25f, 0.1f), 0f, 0.3f));
		}
		Solid(transform, new Vector3(0f, 0.4f, 9f), new Vector3(3.6f, 0.8f, 1.4f), CineKit.Lit(new Color(0.2f, 0.12f, 0.06f), 0.2f, 0.85f));
		CineKit.Box(transform, new Vector3(0f, 0.82f, 9f), new Vector3(3.62f, 0.03f, 1.42f), CineKit.Lit(new Color(0.03f, 0.03f, 0.03f), 0.2f, 0.95f));
		Transform transform3 = new GameObject("Component Case").transform;
		transform3.SetParent(transform, worldPositionStays: false);
		transform3.localPosition = new Vector3(0.6f, 0.84f, 8.9f);
		transform3.localRotation = Quaternion.Euler(0f, 192f, 0f);
		CineKit.Box(transform3, new Vector3(0f, 0.07f, 0f), new Vector3(0.6f, 0.14f, 0.42f), CineKit.Lit(new Color(0.75f, 0.76f, 0.78f), 1f, 0.75f));
		CineKit.Box(transform3, new Vector3(0f, 0.145f, 0f), new Vector3(0.5f, 0.01f, 0.3f), CineKit.Glow(new Color(1f, 0.4f, 0.75f), 2.5f), null, shadows: false);
		CineKit.Text3D(transform3, new Vector3(0f, 0.16f, 0.12f), Vector3.down, "HSC  //  0002", 0.04f, new Color(0.1f, 0.1f, 0.12f), DeviceFonts.Display, 0.5f);
		CineKit.Point(transform3, new Vector3(0f, 0.8f, 0f), new Color(1f, 0.5f, 0.8f), 1.2f, 3f);
		storyArena.loot = Prop(transform3, new Vector3(0f, 0.2f, 0f), new Vector3(1f, 0.7f, 0.9f), "Case Use", null, null, null);
		Transform transform4 = new GameObject("Clipping").transform;
		transform4.SetParent(transform, worldPositionStays: false);
		transform4.localPosition = new Vector3(-0.8f, 0.84f, 8.8f);
		transform4.localRotation = Quaternion.Euler(90f, 172f, 0f);
		CineKit.Box(transform4, Vector3.zero, new Vector3(0.42f, 0.56f, 0.004f), CineKit.Lit(new Color(0.85f, 0.82f, 0.72f), 0f, 0.1f), null, shadows: false);
		CineKit.Text3D(transform4, new Vector3(0f, 0.2f, -0.004f), Vector3.forward, "HELIX DAILY", 0.035f, new Color(0.1f, 0.1f, 0.1f), DeviceFonts.Heavy, 0.4f);
		CineKit.Text3D(transform4, new Vector3(0f, 0.12f, -0.004f), Vector3.forward, "ROGUE CYBORG LEVELS\nHSC TEST FACILITY", 0.04f, new Color(0.05f, 0.05f, 0.05f), DeviceFonts.Heavy, 0.4f, TextAnchor.MiddleCenter, 2);
		CineKit.Text3D(transform4, new Vector3(0f, -0.1f, -0.004f), Vector3.forward, "No survivors. HSC urges citizens to stay indoors. \"The unit will be recovered,\" says spokesperson.", 0.018f, new Color(0.15f, 0.15f, 0.15f), DeviceFonts.Body, 0.38f, TextAnchor.UpperLeft, 6);
		transform4.gameObject.SetActive(value: false);
		storyArena.reveal = transform4.gameObject;
		array2 = new Vector3[5]
		{
			new Vector3(-9f, 3.8999999f, 0f),
			new Vector3(9f, 3.8999999f, 0f),
			new Vector3(0f, 3.8999999f, 7f),
			new Vector3(0f, 3.8999999f, -8f),
			new Vector3(14f, 3.8999999f, -6f)
		};
		foreach (Vector3 vector3 in array2)
		{
			CineKit.Pillar(transform, vector3 + Vector3.down * 0.2f, 0.9f, 0.08f, CineKit.Glow(color, 2f), shadows: false);
			CineKit.Point(transform, vector3, new Color(1f, 0.85f, 0.62f), 3.4f, 12f);
		}
		Vector3 vector4 = new Vector3(0f, 0f, -12.94f);
		for (int l = -1; l <= 1; l += 2)
		{
			CineKit.Box(transform, vector4 + new Vector3((float)l * 0.8f, 1.3f, 0.04f), new Vector3(1.55f, 2.6f, 0.06f), CineKit.Lit(new Color(0.75f, 0.62f, 0.35f), 1f, 0.8f));
		}
		storyArena.exitDoor = ExitDoor(transform, vector4 + new Vector3(4f, 0f, 0f), 0f, color, "ELEVATOR", null, null);
		storyArena.spawn = transform.TransformPoint(new Vector3(0f, 0.05f, -11f));
		storyArena.spawnRot = transform.rotation;
		storyArena.enemySpots.AddRange(new Vector3[3]
		{
			P(transform, -8f, 6f),
			P(transform, 8f, 6f),
			P(transform, 12.4f, 0.2f)
		});
		storyArena.waveSpots.AddRange(new Vector3[3]
		{
			P(transform, -1.5f, -11.5f),
			P(transform, 1.5f, -11.5f),
			P(transform, 0f, -10f)
		});
		storyArena.bossSpot = P(transform, 0f, 11f);
		storyArena.SetInner(34f, 26f, 4.2f);
		KeepDoorClear(storyArena, -13f, vector4.x + 4f);
		KeepDoorClear(storyArena, -13f, vector4.x);
		return storyArena;
	}

	public static StoryArena Roof(Vector3 door, Vector3 outward, Vector3 exit, Quaternion exitRot, string hotel)
	{
		StoryArena storyArena = new StoryArena
		{
			id = "roof",
			caption = (hotel ?? "HOTEL").ToUpperInvariant() + "  //  ROOF",
			exit = exit,
			exitRot = exitRot,
			interior = false
		};
		outward.y = 0f;
		outward = ((outward.sqrMagnitude > 0.01f) ? outward.normalized : Vector3.back);
		Vector3 vector = door - outward * 11f;
		float num = door.y + 20f;
		bool flag = false;
		for (int i = -2; i <= 2; i++)
		{
			for (int j = -2; j <= 2; j++)
			{
				Vector3 vector2 = Vector3.Cross(Vector3.up, outward);
				if (Physics.Raycast(vector + vector2 * ((float)i * 4.5f) + outward * ((float)j * 4.5f) + Vector3.up * 600f, Vector3.down, out var hitInfo, 900f, -1, QueryTriggerInteraction.Ignore) && hitInfo.point.y > door.y + 3f)
				{
					num = (flag ? Mathf.Max(num, hitInfo.point.y) : hitInfo.point.y);
					flag = true;
				}
			}
		}
		Transform transform = (storyArena.root = NewRoot("Hotel Roof", new Vector3(vector.x, num + 1.2f, vector.z), Quaternion.LookRotation(-outward).eulerAngles.y));
		storyArena.floorY = transform.position.y;
		Material m = CineKit.Lit(new Color(0.12f, 0.12f, 0.13f), 0.3f, 0.85f);
		ShellPiece(transform, new Vector3(0f, -0.2f, 0f), new Vector3(26f, 0.4f, 26f), m, shadows: false);
		storyArena.SetInner(25.8f, 25.8f, 5f);
		Material m2 = CineKit.Lit(new Color(0.2f, 0.21f, 0.23f), 0.8f, 0.5f);
		for (int k = -1; k <= 1; k += 2)
		{
			for (int l = -1; l <= 1; l += 2)
			{
				CineKit.Box(transform, new Vector3((float)k * 12f, -1.4f, (float)l * 12f), new Vector3(0.5f, 2.4f, 0.5f), m2);
			}
		}
		Material m3 = CineKit.Glow(new Color(1f, 0.3f, 0.35f), 2f);
		for (int n = 0; n < 4; n++)
		{
			Quaternion quaternion = Quaternion.Euler(0f, (float)n * 90f, 0f);
			CineKit.Box(transform, quaternion * new Vector3(0f, 1.05f, 12.9f), quaternion * new Vector3(26f, 0.06f, 0.06f), m3, null, shadows: false);
			CineKit.Box(transform, quaternion * new Vector3(0f, 0.5f, 12.9f), quaternion * new Vector3(26f, 0.04f, 0.04f), m2, null, shadows: false);
			Block(transform, quaternion * new Vector3(0f, 2f, 13f), quaternion * new Vector3(27f, 5f, 0.6f));
		}
		Material m4 = CineKit.Glow(new Color(0.95f, 0.85f, 0.4f), 1.2f);
		CineKit.Pillar(transform, new Vector3(0f, 0.002f, 2f), 11f, 0.01f, CineKit.Lit(new Color(0.16f, 0.16f, 0.17f), 0.2f, 0.9f), shadows: false);
		CineKit.Box(transform, new Vector3(-1.4f, 0.02f, 2f), new Vector3(0.5f, 0.01f, 4f), m4, null, shadows: false);
		CineKit.Box(transform, new Vector3(1.4f, 0.02f, 2f), new Vector3(0.5f, 0.01f, 4f), m4, null, shadows: false);
		CineKit.Box(transform, new Vector3(0f, 0.02f, 2f), new Vector3(2.4f, 0.01f, 0.5f), m4, null, shadows: false);
		(Vector3, Vector3)[] array = new(Vector3, Vector3)[4]
		{
			(new Vector3(-8f, 0.9f, -6f), new Vector3(2.4f, 1.8f, 2.4f)),
			(new Vector3(8.5f, 0.8f, -4f), new Vector3(3f, 1.6f, 1.6f)),
			(new Vector3(-9f, 0.7f, 8f), new Vector3(1.6f, 1.4f, 3f)),
			(new Vector3(9f, 0.9f, 9f), new Vector3(2f, 1.8f, 2f))
		};
		for (int num2 = 0; num2 < array.Length; num2++)
		{
			var (c, size) = array[num2];
			Solid(transform, c, size, m2);
		}
		CineKit.Pillar(transform, new Vector3(9f, 1.8f, 9f), 2.2f, 2.2f, CineKit.Lit(new Color(0.25f, 0.23f, 0.2f), 0.4f, 0.4f));
		Vector3[] array2 = new Vector3[4]
		{
			new Vector3(-12f, 0f, -12f),
			new Vector3(12f, 0f, -12f),
			new Vector3(-12f, 0f, 12f),
			new Vector3(12f, 0f, 12f)
		};
		foreach (Vector3 vector3 in array2)
		{
			CineKit.Box(transform, vector3 + new Vector3(0f, 1.6f, 0f), new Vector3(0.18f, 3.2f, 0.18f), m2);
			CineKit.SpotAt(transform, vector3 + new Vector3(0f, 3.3f, 0f), new Vector3(0f, 0f, 2f), new Color(0.85f, 0.92f, 1f), 3f, 70f);
		}
		CineKit.Text3D(transform, new Vector3(0f, 0.05f, -9f), Vector3.down, (hotel ?? "").ToUpperInvariant(), 0.6f, new Color(1f, 0.3f, 0.35f) * 0.8f, DeviceFonts.Heavy, 14f);
		Vector3 vector4 = new Vector3(0f, 0f, -11.4f);
		Solid(transform, vector4 + new Vector3(0f, 1.4f, -0.4f), new Vector3(3f, 2.8f, 2.2f), m2);
		storyArena.exitDoor = ExitDoor(transform, vector4 + new Vector3(0f, 0f, 0.72f), 0f, new Color(1f, 0.35f, 0.4f), "STAIRS", null, null);
		storyArena.spawn = transform.TransformPoint(vector4 + new Vector3(0f, 0.05f, 2.2f));
		storyArena.spawnRot = transform.rotation;
		storyArena.bossSpot = P(transform, 0f, 9f);
		storyArena.keepClear.Add(new Bounds(vector4 + new Vector3(0f, 1.4f, 1.6f), new Vector3(3.4f, 2.8f, 3.2f)));
		return storyArena;
	}

	private static void KeepDoorClear(StoryArena a, float wallZ, float x = 0f)
	{
		a.keepClear.Add(new Bounds(new Vector3(x, 1.4f, wallZ + 1.1f), new Vector3(2.6f, 2.8f, 2.2f)));
	}

	private static Vector3 P(Transform root, float x, float z)
	{
		return root.TransformPoint(new Vector3(x, 0.05f, z));
	}
}
