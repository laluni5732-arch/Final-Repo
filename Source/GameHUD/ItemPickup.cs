using System;
using System.Collections.Generic;
using CyberpunkCity;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameHUD;

public class ItemPickup : CityInteractable
{
	[Tooltip("Item placed from the editor (ignored for items dropped at runtime).")]
	public ItemDefinition item;

	[Min(1f)]
	public int count = 1;

	private ItemStack _stack;

	private Transform _iconTf;

	private SpriteRenderer _iconSr;

	private float _bobSeed;

	private static Material _crateMat;

	private static readonly Dictionary<Color, Material> BandMats = new Dictionary<Color, Material>();

	public static Func<ItemPickup, bool> NetworkTake;

	public static bool IconsHidden;

	private float _iconHeight = 0.45f;

	public ItemStack Stack
	{
		get
		{
			if (_stack == null && item != null)
			{
				_stack = new ItemStack(item, count);
			}
			return _stack;
		}
	}

	public override string Prompt
	{
		get
		{
			ItemStack stack = Stack;
			if (stack == null)
			{
				return "Empty";
			}
			string text = ((stack.Count > 1) ? $" x{stack.Count}" : "");
			if (stack.Contents != null && stack.Contents.UsedSlots > 0)
			{
				text = $" ({stack.Contents.UsedSlots} items inside)";
			}
			return "Pick up " + stack.Item.DisplayName + text;
		}
	}

	public int NetId { get; set; }

	public static event Action<ItemPickup> Dropped;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		ItemPickup.Dropped = null;
		NetworkTake = null;
		IconsHidden = false;
	}

	public override void Interact()
	{
		if (NetworkTake == null || !NetworkTake(this))
		{
			GiveTo(PlayerInventory.Local);
		}
	}

	public int GiveTo(PlayerInventory inv)
	{
		ItemStack stack = Stack;
		if (inv == null || stack == null)
		{
			return stack?.Count ?? 0;
		}
		int num = stack.Count;
		string text = stack.ToString();
		if (inv.TryAdd(stack))
		{
			HUDAudio.Play(HUDAudio.Pickup);
			HUDMessages.Show("+ " + text, HUDTheme.RarityColor(stack.Item.rarity));
			UnityEngine.Object.Destroy(base.gameObject);
			return 0;
		}
		if (stack.Count < num)
		{
			HUDAudio.Play(HUDAudio.Pickup);
			HUDMessages.Show($"+ {stack.Item.DisplayName} x{num - stack.Count} (inventory full)", HUDTheme.Warn);
			count = stack.Count;
		}
		else
		{
			HUDAudio.Play(HUDAudio.Deny);
			HUDMessages.Show("Inventory full", HUDTheme.Hot);
		}
		return stack.Count;
	}

	public static ItemPickup Spawn(ItemStack stack, Vector3 position, Vector3 velocity)
	{
		ItemPickup itemPickup = Create(stack, position, velocity);
		ItemPickup.Dropped?.Invoke(itemPickup);
		return itemPickup;
	}

	public static ItemPickup SpawnLocal(ItemStack stack, Vector3 position, Vector3 velocity)
	{
		return Create(stack, position, velocity);
	}

	public static ItemPickup SpawnNetworked(ItemStack stack, Vector3 position, Vector3 velocity, int netId)
	{
		ItemPickup itemPickup = Create(stack, position, velocity);
		itemPickup.NetId = netId;
		return itemPickup;
	}

	private static ItemPickup Create(ItemStack stack, Vector3 position, Vector3 velocity)
	{
		GameObject obj = new GameObject("Pickup - " + stack.Item.DisplayName);
		obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
		ItemPickup itemPickup = obj.AddComponent<ItemPickup>();
		itemPickup._stack = stack;
		itemPickup.item = stack.Item;
		itemPickup.count = stack.Count;
		obj.AddComponent<BoxCollider>().size = Vector3.one * 0.34f;
		Rigidbody rigidbody = obj.AddComponent<Rigidbody>();
		rigidbody.mass = 2f;
		rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
		rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
		rigidbody.linearVelocity = velocity;
		rigidbody.angularVelocity = UnityEngine.Random.insideUnitSphere * 4f;
		return itemPickup;
	}

	private void Start()
	{
		if (Stack == null)
		{
			Debug.LogWarning("[GameHUD] ItemPickup without an item.", this);
			return;
		}
		if (GetComponent<Collider>() == null)
		{
			base.gameObject.AddComponent<BoxCollider>().size = Vector3.one * 0.34f;
		}
		BuildVisual();
		_bobSeed = UnityEngine.Random.value * 10f;
	}

	private void BuildVisual()
	{
		if (Stack.Item.iconShape != ItemIconShape.Crate)
		{
			ItemInstance itemInstance = ItemInstance.Create(Stack.Item, base.transform, base.gameObject.layer, castShadows: true, "Model");
			Bounds bounds = itemInstance.Model.bounds;
			bool flag = bounds.size.z > bounds.size.y * 1.4f && bounds.size.z > bounds.size.x * 1.4f;
			itemInstance.Root.localRotation = (flag ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity);
			Vector3 vector = itemInstance.Root.localRotation * bounds.size;
			vector = new Vector3(Mathf.Max(0.16f, Mathf.Abs(vector.x)), Mathf.Max(0.08f, Mathf.Abs(vector.y)), Mathf.Max(0.16f, Mathf.Abs(vector.z)));
			itemInstance.Root.localPosition = -(itemInstance.Root.localRotation * bounds.center);
			BoxCollider component = GetComponent<BoxCollider>();
			if (component != null)
			{
				component.center = Vector3.zero;
				component.size = vector;
			}
			IconAbove(Mathf.Max(0.3f, vector.y * 0.5f + 0.25f));
		}
		else
		{
			BuildCrate();
			IconAbove(0.45f);
		}
	}

	private void IconAbove(float height)
	{
		_iconHeight = height;
		GameObject gameObject = new GameObject("Icon");
		_iconTf = gameObject.transform;
		_iconTf.position = base.transform.position + Vector3.up * height;
		_iconTf.localScale = Vector3.one * 0.36f;
		SpriteRenderer spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
		spriteRenderer.sprite = Stack.Item.Icon;
		spriteRenderer.enabled = !IconsHidden;
		_iconSr = spriteRenderer;
		gameObject.transform.SetParent(base.transform, worldPositionStays: true);
	}

	private void BuildCrate()
	{
		Mesh builtinResource = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
		if (_crateMat == null)
		{
			_crateMat = MakeMat(new Color(0.08f, 0.09f, 0.11f), Color.black, 0.7f);
		}
		Color color = HUDTheme.RarityColor(Stack.Item.rarity);
		if (!BandMats.TryGetValue(color, out var value) || value == null)
		{
			value = (BandMats[color] = MakeMat(color * 0.3f, color * 1.3f, 0.4f));
		}
		Part("Crate", builtinResource, Vector3.zero, Vector3.one * 0.32f, _crateMat);
		Part("Band", builtinResource, Vector3.zero, new Vector3(0.335f, 0.05f, 0.335f), value);
		Part("BandV", builtinResource, Vector3.zero, new Vector3(0.05f, 0.335f, 0.335f), value);
	}

	private void Part(string name, Mesh mesh, Vector3 pos, Vector3 scale, Material mat)
	{
		GameObject obj = new GameObject(name);
		obj.transform.SetParent(base.transform, worldPositionStays: false);
		obj.transform.localPosition = pos;
		obj.transform.localScale = scale;
		obj.AddComponent<MeshFilter>().sharedMesh = mesh;
		MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterial = mat;
		meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
	}

	internal static Material MakeMat(Color baseColor, Color emission, float smoothness, float metallic = 0.6f)
	{
		Shader shader = Shader.Find("Universal Render Pipeline/Lit");
		if (shader == null)
		{
			shader = Shader.Find("Standard");
		}
		Material material = new Material(shader)
		{
			hideFlags = HideFlags.DontSave
		};
		material.SetColor("_BaseColor", baseColor);
		material.color = baseColor;
		material.SetFloat("_Metallic", metallic);
		material.SetFloat("_Smoothness", smoothness);
		if (emission.maxColorComponent > 0.001f)
		{
			material.EnableKeyword("_EMISSION");
			material.SetColor("_EmissionColor", emission);
			material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
		}
		return material;
	}

	private void LateUpdate()
	{
		if (_iconTf == null)
		{
			return;
		}
		if (_iconSr != null && _iconSr.enabled == IconsHidden)
		{
			_iconSr.enabled = !IconsHidden;
		}
		_iconTf.position = base.transform.position + Vector3.up * (_iconHeight + Mathf.Sin(Time.time * 2f + _bobSeed) * 0.04f);
		Camera main = Camera.main;
		if (main != null)
		{
			Vector3 vector = _iconTf.position - main.transform.position;
			vector.y = 0f;
			if (vector.sqrMagnitude > 0.0001f)
			{
				_iconTf.rotation = Quaternion.LookRotation(vector.normalized, Vector3.up);
			}
		}
	}

	private void OnDrawGizmos()
	{
		Gizmos.color = ((item != null) ? HUDTheme.RarityColor(item.rarity) : Color.gray);
		Gizmos.DrawWireCube(base.transform.position, Vector3.one * 0.34f);
	}
}
