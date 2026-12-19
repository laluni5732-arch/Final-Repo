using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity;

public static class CitySignAtlas
{
	public struct Entry
	{
		public RectInt cells;

		public bool vertical;

		public int length;

		public int index;
	}

	public const int Cells = 16;

	public const int HorizontalColumns = 10;

	private static readonly int[][] RowLayout = new int[16][]
	{
		new int[5] { 2, 2, 2, 2, 2 },
		new int[3] { 3, 3, 4 },
		new int[3] { 3, 3, 4 },
		new int[2] { 4, 6 },
		new int[2] { 5, 5 },
		new int[2] { 5, 5 },
		new int[2] { 6, 4 },
		new int[2] { 7, 3 },
		new int[2] { 7, 3 },
		new int[2] { 8, 2 },
		new int[2] { 8, 2 },
		new int[1] { 9 },
		new int[1] { 10 },
		new int[1] { 10 },
		new int[2] { 6, 4 },
		new int[2] { 7, 3 }
	};

	private static readonly int[][] ColumnLayout = new int[6][]
	{
		new int[6] { 2, 2, 2, 2, 3, 5 },
		new int[4] { 3, 3, 4, 6 },
		new int[3] { 4, 5, 7 },
		new int[2] { 8, 8 },
		new int[2] { 9, 7 },
		new int[2] { 12, 4 }
	};

	public static readonly Dictionary<int, string[]> HorizontalWords = new Dictionary<int, string[]>
	{
		{
			2,
			new string[7] { "BAR", "ATM", "24/7", "GYM", "TAXI", "PAWN", "VR" }
		},
		{
			3,
			new string[7] { "CAFE", "SUSHI", "HOTEL", "PIZZA", "RAMEN", "TACOS", "DELI" }
		},
		{
			4,
			new string[5] { "NOODLES", "LIQUOR", "KARAOKE", "ARCADE", "BAKERY" }
		},
		{
			5,
			new string[4] { "PHARMACY", "LAUNDRY", "PAWN SHOP", "TATTOO" }
		},
		{
			6,
			new string[3] { "ELECTRONICS", "NET CAFE 24H", "CYBER CLINIC" }
		},
		{
			7,
			new string[3] { "NOVA NOODLE BAR", "VOLT CHARGING", "HELIX PHARMACY" }
		},
		{
			8,
			new string[2] { "ORBIT TELECOM 9G", "ZENITH BANK" }
		},
		{
			9,
			new string[1] { "MIRAI ELECTRONICS" }
		},
		{
			10,
			new string[2] { "AURORA GRAND HOTEL", "SKYLINE RESIDENCES" }
		}
	};

	public static readonly Dictionary<int, string[]> VerticalWords = new Dictionary<int, string[]>
	{
		{
			2,
			new string[4] { "24", "VR", "AI", "OK" }
		},
		{
			3,
			new string[3] { "BAR", "GYM", "ATM" }
		},
		{
			4,
			new string[3] { "CAFE", "CLUB", "PAWN" }
		},
		{
			5,
			new string[2] { "HOTEL", "SUSHI" }
		},
		{
			6,
			new string[1] { "RAMEN" }
		},
		{
			7,
			new string[2] { "NOODLES", "KARAOKE" }
		},
		{
			8,
			new string[2] { "PHARMACY", "TATTOOS" }
		},
		{
			9,
			new string[1] { "NIGHTCLUB" }
		},
		{
			12,
			new string[1] { "APARTMENTS" }
		}
	};

	private static List<Entry> _entries;

	public static readonly string[] TickerLines = new string[16]
	{
		"NOVA +4.2%   HELIX -1.3%   ORBIT +0.8%   ", "MAGLEV LINE 3 DELAYED 6 MIN   ", "RAIN TONIGHT 80%   LOW 11C   ", "ZENITH BANK RATE 2.4%   ", "AURORA AIR: TOKYO IN 41 MIN   ", "CITY COUNCIL VOTES ON DRONE LANES   ", "VOLT GT SOLD OUT   ", "KAIJU ENERGY - UNLEASH IT   ", "MIRAI +2.9%   LUMEN +0.4%   ", "BOUNTY BOARD UPDATED   ",
		"OPEN 24 HOURS   ", "SKYLINE RESIDENCES NOW LEASING   ", "HSC: STAY ALERT, STAY ALIVE   ", "PULSE FITNESS - FIRST MONTH FREE   ", "STORM WARNING AFTER 2 AM   ", "ORBIT 9G - FASTER THAN THOUGHT   "
	};

	public static List<Entry> Entries
	{
		get
		{
			if (_entries != null)
			{
				return _entries;
			}
			_entries = new List<Entry>();
			Dictionary<(bool, int), int> counts = new Dictionary<(bool, int), int>();
			for (int i = 0; i < RowLayout.Length; i++)
			{
				int num = 0;
				int[] array = RowLayout[i];
				foreach (int num2 in array)
				{
					_entries.Add(new Entry
					{
						cells = new RectInt(num, 15 - i, num2, 1),
						vertical = false,
						length = num2,
						index = Next(v: false, num2)
					});
					num += num2;
				}
			}
			for (int k = 0; k < ColumnLayout.Length; k++)
			{
				int num3 = 16;
				int[] array = ColumnLayout[k];
				foreach (int num4 in array)
				{
					_entries.Add(new Entry
					{
						cells = new RectInt(10 + k, num3 - num4, 1, num4),
						vertical = true,
						length = num4,
						index = Next(v: true, num4)
					});
					num3 -= num4;
				}
			}
			return _entries;
			int Next(bool v, int n)
			{
				counts.TryGetValue((v, n), out var value);
				counts[(v, n)] = value + 1;
				return value;
			}
		}
	}

	public static string WordFor(Entry e)
	{
		if (!(e.vertical ? VerticalWords : HorizontalWords).TryGetValue(e.length, out var value) || value.Length == 0)
		{
			return "";
		}
		return value[e.index % value.Length];
	}

	public static bool Inverted(Entry e)
	{
		return (e.cells.x * 7 + e.cells.y * 13) % 5 == 0;
	}

	public static (Vector2 min, Vector2 max) Pick(int n, bool vertical, int pick)
	{
		List<Entry> entries = Entries;
		int num = int.MaxValue;
		foreach (Entry item in entries)
		{
			if (item.vertical == vertical)
			{
				num = Mathf.Min(num, Mathf.Abs(item.length - n));
			}
		}
		int num2 = 0;
		foreach (Entry item2 in entries)
		{
			if (item2.vertical == vertical && Mathf.Abs(item2.length - n) == num)
			{
				num2++;
			}
		}
		int num3 = ((num2 > 0) ? (Mathf.Abs(pick) % num2) : 0);
		foreach (Entry item3 in entries)
		{
			if (item3.vertical == vertical && Mathf.Abs(item3.length - n) == num && num3-- <= 0)
			{
				return (min: new Vector2((float)item3.cells.xMin * 0.0625f + 0.0015f, (float)item3.cells.yMin * 0.0625f + 0.0015f), max: new Vector2((float)item3.cells.xMax * 0.0625f - 0.0015f, (float)item3.cells.yMax * 0.0625f - 0.0015f));
			}
		}
		return (min: Vector2.zero, max: Vector2.one * 0.0625f);
	}
}
