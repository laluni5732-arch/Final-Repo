using System.Text;
using UnityEngine;

namespace GameHUD;

[CreateAssetMenu(menuName = "Game HUD/Weapon", fileName = "New Weapon", order = 1)]
public class WeaponDefinition : ItemDefinition
{
	[Header("Weapon")]
	[Tooltip("Melee weapons hit whatever is in front of you, never use ammo and can't aim down sights.")]
	public bool melee;

	public float damage = 20f;

	[Tooltip("Shots (or swings) per second.")]
	public float fireRate = 5f;

	[Tooltip("Hold the button to keep firing.")]
	public bool automatic;

	[Min(1f)]
	[Tooltip("Rays per shot (shotguns use several).")]
	public int pellets = 1;

	[Tooltip("Random cone half-angle when firing from the hip, degrees.")]
	public float spread = 0.5f;

	public float range = 120f;

	[Tooltip("Push given to rigidbodies that get hit.")]
	public float impactForce = 4f;

	[Tooltip("How far the view kicks up per shot, degrees (aiming down sights reduces it).")]
	public float recoil = 1f;

	[Header("Damage over distance")]
	[Tooltip("Full damage out to this distance, metres. 0 = no falloff (full damage out to the weapon's range).")]
	public float falloffStart;

	[Tooltip("From this distance on, a hit does only Falloff Min Damage of its damage (in between it eases down).")]
	public float falloffEnd;

	[Range(0.05f, 1f)]
	[Tooltip("Share of the damage left at Falloff End and beyond (shotgun pellets lose most of theirs).")]
	public float falloffMinDamage = 1f;

	[Header("Aiming (right mouse)")]
	[Tooltip("Guns aim down their sights with the right mouse button. Melee weapons never aim.")]
	public bool canAim = true;

	[Tooltip("Iron sights use the gun's own sights; the others mount that optic on the gun's top rail.")]
	public SightType sight;

	[Tooltip("Zoom while aiming (1.25 = 25% closer). Scopes: their magnification (e.g. 4). 0 = the sight's default.")]
	public float aimZoom;

	[Tooltip("Seconds to bring the sights up to your eye.")]
	public float aimTime = 0.2f;

	[Range(0.05f, 1f)]
	[Tooltip("Spread while aiming, as a fraction of the hip-fire spread.")]
	public float aimSpread = 0.25f;

	[Range(0.1f, 1f)]
	[Tooltip("Recoil while aiming, as a fraction of the hip-fire recoil.")]
	public float aimRecoil = 0.6f;

	[Range(0.2f, 1f)]
	[Tooltip("Walking speed while aiming (sprinting stops you aiming).")]
	public float aimMoveSpeed = 0.65f;

	[Tooltip("Colour of the red dot / holographic / scope reticle.")]
	public Color reticleColor = new Color(1f, 0.12f, 0.08f);

	[Header("Ammo")]
	[Tooltip("Item consumed when reloading. Leave empty for unlimited ammo.")]
	public ItemDefinition ammo;

	[Min(0f)]
	public int magazineSize = 12;

	public float reloadTime = 1.4f;

	[Header("Feel")]
	public Color muzzleColor = new Color(0.4f, 0.9f, 1f);

	public override ItemCategory Category => ItemCategory.Weapon;

	public bool UsesMagazine
	{
		get
		{
			if (!melee)
			{
				return magazineSize > 0;
			}
			return false;
		}
	}

	public bool UsesAmmoItem
	{
		get
		{
			if (UsesMagazine)
			{
				return ammo != null;
			}
			return false;
		}
	}

	public bool Aimable
	{
		get
		{
			if (!melee)
			{
				return canAim;
			}
			return false;
		}
	}

	public bool Scoped
	{
		get
		{
			if (Aimable)
			{
				return sight == SightType.Scope;
			}
			return false;
		}
	}

	public bool HasFalloff
	{
		get
		{
			if (!melee && falloffStart > 0f && falloffEnd > falloffStart)
			{
				return falloffMinDamage < 0.999f;
			}
			return false;
		}
	}

	public float EffectiveZoom
	{
		get
		{
			if (!(aimZoom > 0.01f))
			{
				return DefaultZoom(sight);
			}
			return Mathf.Max(1f, aimZoom);
		}
	}

	public float DamageAt(float distance)
	{
		if (!HasFalloff || distance <= falloffStart)
		{
			return 1f;
		}
		float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(falloffStart, falloffEnd, distance));
		return Mathf.Lerp(1f, Mathf.Clamp(falloffMinDamage, 0.05f, 1f), t);
	}

	public static float DefaultZoom(SightType s)
	{
		return s switch
		{
			SightType.RedDot => 1.35f, 
			SightType.Holographic => 1.45f, 
			SightType.Scope => 4f, 
			_ => 1.2f, 
		};
	}

	public static string SightName(SightType s)
	{
		return s switch
		{
			SightType.RedDot => "Red dot", 
			SightType.Holographic => "Holo sight", 
			SightType.Scope => "Scope", 
			_ => "Iron sights", 
		};
	}

	public override void AppendStats(StringBuilder sb)
	{
		if (melee)
		{
			sb.Append("Damage  ").Append(damage.ToString("0")).Append('\n');
			sb.Append("Swings  ").Append(fireRate.ToString("0.#")).Append(" / s\n");
			sb.Append("Reach  ").Append(range.ToString("0.#")).Append(" m\n");
			return;
		}
		sb.Append("Damage  ").Append(damage.ToString("0"));
		if (pellets > 1)
		{
			sb.Append(" x ").Append(pellets);
		}
		sb.Append('\n');
		sb.Append("Fire rate  ").Append((fireRate * 60f).ToString("0")).Append(" rpm")
			.Append(automatic ? " (auto)" : "")
			.Append('\n');
		if (HasFalloff)
		{
			sb.Append("Effective range  ").Append(falloffStart.ToString("0")).Append(" m\n");
		}
		if (Aimable)
		{
			sb.Append("Sights  ").Append(SightName(sight));
			if (sight == SightType.Scope)
			{
				sb.Append(' ').Append(EffectiveZoom.ToString("0.#")).Append('x');
			}
			sb.Append('\n');
		}
		if (UsesMagazine)
		{
			sb.Append("Magazine  ").Append(magazineSize).Append('\n');
			sb.Append("Reload  ").Append(reloadTime.ToString("0.0")).Append(" s\n");
		}
		if (ammo != null)
		{
			sb.Append("Ammo  ").Append(ammo.DisplayName).Append('\n');
		}
	}

	protected override void OnValidate()
	{
		maxStack = 1;
		category = ItemCategory.Weapon;
		pellets = Mathf.Max(1, pellets);
		fireRate = Mathf.Max(0.05f, fireRate);
		aimTime = Mathf.Max(0.05f, aimTime);
		falloffStart = Mathf.Max(0f, falloffStart);
		falloffEnd = Mathf.Max(0f, falloffEnd);
		if (melee)
		{
			canAim = false;
		}
	}
}
