using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using GameMenu;
using Progression;
using Shop;
using UnityEngine;

namespace Districts;

public sealed class DrunkBeerQuest : SideQuest
{
	public const string StageStat = "quest_drunk_beer";

	public const string BeerItemName = "Misc_CaseOfBeer";

	public const long CashReward = 2000L;

	public const long XpReward = 400L;

	public static readonly DrunkBeerQuest Instance = new DrunkBeerQuest();

	public static DrunkNpc Npc;

	private static ItemDefinition _beer;

	private static bool _beerLooked;

	private static Shopkeeper[] _stores;

	private static float _storesAt = -99f;

	internal const string NoBeerReason = "You don't have the beer.";

	internal const string NoBankReason = "Sign in to your bank on your armband first so he can transfer it.";

	public static int Stage => (int)PlayerProgress.Stat("quest_drunk_beer");

	public override string Id => "drunk_beer";

	public override string Title => "One for the Road";

	public override bool Active => Stage == 1;

	public override bool Done => Stage >= 2;

	public override Color Accent => new Color(1f, 0.78f, 0.25f);

	public override string Objective
	{
		get
		{
			if (!HasBeer)
			{
				return "Buy a Case of Beer at a 24/7 store";
			}
			return "Bring the beer to " + NpcFirstName + " on the sidewalk";
		}
	}

	public override Vector3? Target
	{
		get
		{
			if (HasBeer)
			{
				if (!(Npc != null))
				{
					return null;
				}
				return Npc.transform.position;
			}
			Shopkeeper shopkeeper = NearestStore();
			if (!(shopkeeper != null))
			{
				return null;
			}
			return shopkeeper.transform.position;
		}
	}

	public static string NpcFirstName
	{
		get
		{
			if (!(Npc != null))
			{
				return "the drunk";
			}
			return Npc.PersonName.Split(' ')[0];
		}
	}

	public static ItemDefinition Beer
	{
		get
		{
			if (_beer == null && !_beerLooked)
			{
				_beerLooked = true;
				ShopCatalog shopCatalog = ShopCatalog.Default;
				if (shopCatalog != null)
				{
					foreach (ShopCatalog.Entry entry in shopCatalog.entries)
					{
						if (entry?.item != null && entry.item.name == "Misc_CaseOfBeer")
						{
							_beer = entry.item;
							break;
						}
					}
				}
				if (_beer == null)
				{
					ItemDefinition[] array = Resources.FindObjectsOfTypeAll<ItemDefinition>();
					foreach (ItemDefinition itemDefinition in array)
					{
						if (itemDefinition != null && itemDefinition.name == "Misc_CaseOfBeer")
						{
							_beer = itemDefinition;
							break;
						}
					}
				}
			}
			return _beer;
		}
	}

	public static bool HasBeer
	{
		get
		{
			PlayerInventory local = PlayerInventory.Local;
			if (local != null && Beer != null)
			{
				return local.Count(Beer) > 0;
			}
			return false;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Install()
	{
		SideQuests.Register(Instance);
		Npc = null;
		_beer = null;
		_beerLooked = false;
	}

	public static Shopkeeper NearestStore()
	{
		if (_stores == null || Time.unscaledTime - _storesAt > 10f || Array.Exists(_stores, (Shopkeeper s) => s == null))
		{
			List<Shopkeeper> list = new List<Shopkeeper>();
			foreach (Shopkeeper item in Shopkeeper.All)
			{
				if (item != null && item.kind == ShopKind.General)
				{
					list.Add(item);
				}
			}
			_stores = list.ToArray();
			_storesAt = Time.unscaledTime;
		}
		CityPlayerController active = CityPlayerController.Active;
		Vector3 vector = ((active != null) ? active.transform.position : ((Npc != null) ? Npc.transform.position : Vector3.zero));
		Shopkeeper result = null;
		float num = float.MaxValue;
		Shopkeeper[] stores = _stores;
		foreach (Shopkeeper shopkeeper in stores)
		{
			if (!(shopkeeper == null))
			{
				float sqrMagnitude = (shopkeeper.transform.position - vector).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					result = shopkeeper;
				}
			}
		}
		return result;
	}

	public static void Accept()
	{
		if (Stage < 1)
		{
			PlayerProgress.SetStatAtLeast("quest_drunk_beer", 1.0);
			SideQuests.Notify(Instance, "accepted");
			HUDFeed.Post("SIDE QUEST", Instance.Title, Instance.Accent);
			PointToNextStep();
			GameFlow.Save(manual: false);
		}
	}

	public static void PointToNextStep()
	{
		if (Stage != 1)
		{
			return;
		}
		if (HasBeer)
		{
			if (Npc != null)
			{
				MapWaypoint.Set(Npc.transform.position, "Thirsty " + NpcFirstName);
			}
			return;
		}
		Shopkeeper shopkeeper = NearestStore();
		if (shopkeeper != null)
		{
			MapWaypoint.Set(shopkeeper.transform.position, (shopkeeper.Profile != null) ? shopkeeper.Profile.shopName : "24/7 store");
		}
	}

	public static bool TurnIn(bool cash, out string why)
	{
		why = null;
		PlayerInventory local = PlayerInventory.Local;
		if (Stage != 1 || local == null || Beer == null || local.Count(Beer) <= 0)
		{
			why = "You don't have the beer.";
			return false;
		}
		if (cash && NetAccounts.Current == null)
		{
			why = "Sign in to your bank on your armband first so he can transfer it.";
			return false;
		}
		if (local.Consume(Beer, 1) < 1)
		{
			why = "You don't have the beer.";
			return false;
		}
		if (cash)
		{
			Bank.Deposit(NetAccounts.Current, 2000L, "Side quest: " + Instance.Title);
			DeviceSounds.Cash();
		}
		else
		{
			PlayerProgress.AddSkillPoints(1);
		}
		PlayerProgress.AddXp(400L, "Side quest: " + Instance.Title);
		PlayerProgress.SetStatAtLeast("quest_drunk_beer", 2.0);
		PlayerProgress.AddStat("side_quests_done", 1.0);
		if (MapWaypoint.Current != null && Npc != null && (MapWaypoint.Position - Npc.transform.position).sqrMagnitude < 9f)
		{
			MapWaypoint.Clear();
		}
		HUDFeed.Post("QUEST COMPLETE", cash ? (Instance.Title + "  +" + Bank.Format(2000L)) : (Instance.Title + "  +1 SKILL POINT"), HUDTheme.Heal);
		SideQuests.Notify(Instance, "done");
		GameFlow.Save(manual: false);
		return true;
	}

	public static bool FindSpot(CyberpunkCityGenerator city, out Vector3 floor, out Vector3 facing)
	{
		floor = (facing = Vector3.zero);
		if (city == null || !CityZones.HasLayout)
		{
			return false;
		}
		Vector3 home = ((city.SpawnPoint != null) ? city.SpawnPoint.transform.position : city.FallbackSpawnPosition);
		List<(Vector3 p, Vector3 n, float d)> spots = new List<(Vector3, Vector3, float)>();
		foreach (Vector2Int item in CityZones.BlocksOf(ZoneId.Downtown))
		{
			Rect rect = CityZones.BlockRect(item);
			Rect rect2 = Rect.MinMaxRect(rect.xMin + 3.6f, rect.yMin + 3.6f, rect.xMax - 3.6f, rect.yMax - 3.6f);
			float[] array = new float[2] { 0.28f, 0.72f };
			foreach (float t in array)
			{
				Add(new Vector3(Mathf.Lerp(rect2.xMin, rect2.xMax, t), 0f, rect2.yMin), Vector3.back);
				Add(new Vector3(Mathf.Lerp(rect2.xMin, rect2.xMax, t), 0f, rect2.yMax), Vector3.forward);
				Add(new Vector3(rect2.xMin, 0f, Mathf.Lerp(rect2.yMin, rect2.yMax, t)), Vector3.left);
				Add(new Vector3(rect2.xMax, 0f, Mathf.Lerp(rect2.yMin, rect2.yMax, t)), Vector3.right);
			}
		}
		spots.Sort(((Vector3 p, Vector3 n, float d) a, (Vector3 p, Vector3 n, float d) c) => a.d.CompareTo(c.d));
		int num = 0;
		int num2 = -517;
		foreach (var (vector, vector2, _) in spots)
		{
			if (++num > 40)
			{
				break;
			}
			if (Physics.Raycast(vector + Vector3.up * 6f, Vector3.down, out var hitInfo, 12f, num2, QueryTriggerInteraction.Ignore) && !(hitInfo.normal.y < 0.9f))
			{
				Vector3 point = hitInfo.point;
				if (!Physics.CheckCapsule(point + Vector3.up * 0.7f, point + Vector3.up * 1.7f, 0.55f, num2, QueryTriggerInteraction.Ignore) && !Physics.CheckBox(point + Vector3.up * 0.4f + vector2 * 0.9f, new Vector3(0.7f, 0.3f, 0.7f), Quaternion.identity, num2, QueryTriggerInteraction.Ignore))
				{
					floor = point;
					facing = vector2;
					return true;
				}
			}
		}
		return false;
		void Add(Vector3 p, Vector3 n)
		{
			float num3 = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(home.x, home.z));
			if (num3 >= 22f)
			{
				spots.Add((p, n, num3));
			}
		}
	}
}
