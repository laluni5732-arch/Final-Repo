using CyberpunkCity;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

public class DamageIndicatorHUD : MonoBehaviour
{
	private sealed class Arc
	{
		public RectTransform rt;

		public Image img;

		public Image glow;

		public Vector3 source;

		public float t;

		public float strength;
	}

	private const int Count = 6;

	private const float Life = 1.6f;

	private const float Size = 330f;

	private readonly Arc[] _arcs = new Arc[6];

	private PlayerHealth _health;

	private CityPlayerController _pc;

	private static Sprite _sprite;

	private static Sprite ArcSprite
	{
		get
		{
			if (_sprite != null)
			{
				return _sprite;
			}
			Texture2D texture2D = new Texture2D(256, 256, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Damage Arc",
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.DontSave
			};
			Color32[] array = new Color32[65536];
			for (int i = 0; i < 256; i++)
			{
				for (int j = 0; j < 256; j++)
				{
					float num = ((float)j + 0.5f) / 256f * 2f - 1f;
					float num2 = ((float)i + 0.5f) / 256f * 2f - 1f;
					float num3 = Mathf.Sqrt(num * num + num2 * num2);
					float num4 = Mathf.Abs(Mathf.Atan2(num, num2) * 57.29578f);
					float num5 = Mathf.Clamp01(Mathf.Min(num3 - 0.8f, 0.96f - num3) / 0.035f);
					float t = Mathf.Clamp01(1f - Mathf.Abs(num3 - 0.88f) / 0.07999998f);
					float num6 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((26f - num4) / 14f));
					float value = num5 * num6 * Mathf.Lerp(0.55f, 1f, t);
					array[i * 256 + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(Mathf.Clamp01(value) * 255f));
				}
			}
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			_sprite = Sprite.Create(texture2D, new Rect(0f, 0f, 256f, 256f), new Vector2(0.5f, 0.5f), 100f);
			_sprite.hideFlags = HideFlags.DontSave;
			return _sprite;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_sprite = null;
	}

	public static DamageIndicatorHUD Build(RectTransform screen, PlayerHealth health, CityPlayerController pc)
	{
		RectTransform rectTransform = HUDTheme.Rect("Damage Direction", screen).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
		DamageIndicatorHUD damageIndicatorHUD = rectTransform.gameObject.AddComponent<DamageIndicatorHUD>();
		damageIndicatorHUD._health = health;
		damageIndicatorHUD._pc = pc;
		for (int i = 0; i < 6; i++)
		{
			Arc arc = new Arc
			{
				rt = HUDTheme.Rect("Arc", rectTransform).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(330f, 330f))
			};
			arc.glow = HUDTheme.Img("Glow", arc.rt, ArcSprite, Color.clear);
			arc.glow.rectTransform.Fill(-26f);
			arc.img = HUDTheme.Img("Arc", arc.rt, ArcSprite, Color.clear);
			arc.img.rectTransform.Fill();
			arc.rt.gameObject.SetActive(value: false);
			damageIndicatorHUD._arcs[i] = arc;
		}
		if (health != null)
		{
			health.Hurt += damageIndicatorHUD.OnHurt;
		}
		return damageIndicatorHUD;
	}

	private void OnDestroy()
	{
		if (_health != null)
		{
			_health.Hurt -= OnHurt;
		}
	}

	private void OnHurt(float amount, Vector3 point, Vector3 direction)
	{
		Vector3 position = _health.transform.position;
		Vector3 vector2;
		if (direction.sqrMagnitude > 0.0001f)
		{
			Vector3 vector = -direction.normalized;
			vector.y = 0f;
			if (vector.sqrMagnitude < 0.01f)
			{
				return;
			}
			vector2 = position + vector.normalized * 12f;
		}
		else
		{
			Vector3 vector3 = point - position;
			vector3.y = 0f;
			if (vector3.sqrMagnitude < 0.09f)
			{
				return;
			}
			vector2 = point;
		}
		float b = Mathf.Clamp01(0.55f + amount / 25f);
		Arc arc = null;
		Vector3 to = Flat(vector2 - position);
		Arc[] arcs = _arcs;
		foreach (Arc arc2 in arcs)
		{
			if (arc2.t > 0f && Vector3.Angle(Flat(arc2.source - position), to) < 25f)
			{
				arc = arc2;
				break;
			}
		}
		if (arc == null)
		{
			arc = _arcs[0];
			arcs = _arcs;
			foreach (Arc arc3 in arcs)
			{
				if (arc3.t < arc.t)
				{
					arc = arc3;
				}
			}
		}
		arc.source = vector2;
		arc.strength = Mathf.Max((arc.t > 0f) ? arc.strength : 0f, b);
		arc.t = 1.6f;
		arc.rt.gameObject.SetActive(value: true);
	}

	private static Vector3 Flat(Vector3 v)
	{
		v.y = 0f;
		if (!(v.sqrMagnitude > 0.0001f))
		{
			return Vector3.forward;
		}
		return v.normalized;
	}

	private void LateUpdate()
	{
		if (_pc == null)
		{
			_pc = CityPlayerController.Active;
		}
		Camera camera = ((_pc != null && _pc.playerCamera != null) ? _pc.playerCamera : Camera.main);
		float deltaTime = Time.deltaTime;
		Vector3 vector = ((_health != null) ? _health.transform.position : Vector3.zero);
		Vector3 vector2 = ((camera != null) ? Flat(camera.transform.forward) : Vector3.forward);
		Arc[] arcs = _arcs;
		foreach (Arc arc in arcs)
		{
			if (!(arc.t <= 0f))
			{
				arc.t -= deltaTime;
				if (arc.t <= 0f || _health == null || !_health.IsAlive)
				{
					arc.t = 0f;
					arc.rt.gameObject.SetActive(value: false);
					continue;
				}
				float num = Vector3.SignedAngle(vector2, Flat(arc.source - vector), Vector3.up);
				arc.rt.localRotation = Quaternion.Euler(0f, 0f, 0f - num);
				float num2 = arc.t / 1.6f;
				float num3 = arc.strength * Mathf.Clamp01(num2 * 1.6f) * Mathf.Clamp01((1.6f - arc.t) / 0.06f);
				float num4 = 1f + 0.05f * Mathf.Clamp01((arc.t - 1.6f + 0.25f) / 0.25f);
				arc.rt.localScale = Vector3.one * num4;
				arc.img.color = HUDTheme.Hot.WithAlpha(num3);
				arc.glow.color = new Color(1f, 0.05f, 0.1f, num3 * 0.35f);
			}
		}
	}
}
