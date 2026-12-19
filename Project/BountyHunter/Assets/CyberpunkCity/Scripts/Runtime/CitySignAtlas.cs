using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Layout of the lettered sign atlas (HD city): real words instead of glyphs. The atlas is the same 16 x 16 cell
    /// grid as the old glyph texture. Columns 0-9 hold horizontal signs (an entry of n cells is an n:1 sign);
    /// columns 10-15 hold vertical signs with stacked letters (an entry of n cells is a 1:n blade sign).
    /// The generator still draws the same random numbers for a sign and only maps them to a whole entry, so the
    /// city stays identical (and identical between co-op players).
    /// </summary>
    public static class CitySignAtlas
    {
        public const int Cells = CityTextures.GlyphCells;
        public const int HorizontalColumns = 10;

        // Entry widths per row (horizontal region).
        static readonly int[][] RowLayout =
        {
            new[] { 2, 2, 2, 2, 2 }, new[] { 3, 3, 4 }, new[] { 3, 3, 4 }, new[] { 4, 6 }, new[] { 5, 5 }, new[] { 5, 5 },
            new[] { 6, 4 }, new[] { 7, 3 }, new[] { 7, 3 }, new[] { 8, 2 }, new[] { 8, 2 }, new[] { 9 }, new[] { 10 },
            new[] { 10 }, new[] { 6, 4 }, new[] { 7, 3 },
        };

        // Entry heights per column (vertical region, columns 10..15), stacked from the top of the atlas down.
        static readonly int[][] ColumnLayout =
        {
            new[] { 2, 2, 2, 2, 3, 5 }, new[] { 3, 3, 4, 6 }, new[] { 4, 5, 7 }, new[] { 8, 8 }, new[] { 9, 7 }, new[] { 12, 4 },
        };

        /// <summary>Words for horizontal entries, by entry width (cells). Fictional businesses only.</summary>
        public static readonly Dictionary<int, string[]> HorizontalWords = new Dictionary<int, string[]>
        {
            { 2, new[] { "BAR", "ATM", "24/7", "GYM", "TAXI", "PAWN", "VR" } },
            { 3, new[] { "CAFE", "SUSHI", "HOTEL", "PIZZA", "RAMEN", "TACOS", "DELI" } },
            { 4, new[] { "NOODLES", "LIQUOR", "KARAOKE", "ARCADE", "BAKERY" } },
            { 5, new[] { "PHARMACY", "LAUNDRY", "PAWN SHOP", "TATTOO" } },
            { 6, new[] { "ELECTRONICS", "NET CAFE 24H", "CYBER CLINIC" } },
            { 7, new[] { "NOVA NOODLE BAR", "VOLT CHARGING", "HELIX PHARMACY" } },
            { 8, new[] { "ORBIT TELECOM 9G", "ZENITH BANK" } },
            { 9, new[] { "MIRAI ELECTRONICS" } },
            { 10, new[] { "AURORA GRAND HOTEL", "SKYLINE RESIDENCES" } },
        };

        /// <summary>Words for vertical (stacked) entries, by entry height (cells).</summary>
        public static readonly Dictionary<int, string[]> VerticalWords = new Dictionary<int, string[]>
        {
            { 2, new[] { "24", "VR", "AI", "OK" } },
            { 3, new[] { "BAR", "GYM", "ATM" } },
            { 4, new[] { "CAFE", "CLUB", "PAWN" } },
            { 5, new[] { "HOTEL", "SUSHI" } },
            { 6, new[] { "RAMEN" } },
            { 7, new[] { "NOODLES", "KARAOKE" } },
            { 8, new[] { "PHARMACY", "TATTOOS" } },
            { 9, new[] { "NIGHTCLUB" } },
            { 12, new[] { "APARTMENTS" } },
        };

        public struct Entry
        {
            public RectInt cells;        // in atlas cells (y = 0 at the bottom, like UVs)
            public bool vertical;
            public int length;           // cells along the reading direction
            public int index;            // nth entry of this length and direction
        }

        static List<Entry> _entries;

        /// <summary>Every entry of the atlas, horizontal then vertical.</summary>
        public static List<Entry> Entries
        {
            get
            {
                if (_entries != null) return _entries;
                _entries = new List<Entry>();
                var counts = new Dictionary<(bool, int), int>();
                int Next(bool v, int n) { counts.TryGetValue((v, n), out int c); counts[(v, n)] = c + 1; return c; }
                for (int row = 0; row < RowLayout.Length; row++)
                {
                    int x = 0;
                    foreach (int n in RowLayout[row])
                    {
                        _entries.Add(new Entry { cells = new RectInt(x, Cells - 1 - row, n, 1), vertical = false, length = n, index = Next(false, n) });
                        x += n;
                    }
                }
                for (int col = 0; col < ColumnLayout.Length; col++)
                {
                    int top = Cells;
                    foreach (int n in ColumnLayout[col])
                    {
                        _entries.Add(new Entry { cells = new RectInt(HorizontalColumns + col, top - n, 1, n), vertical = true, length = n, index = Next(true, n) });
                        top -= n;
                    }
                }
                return _entries;
            }
        }

        /// <summary>The word drawn in an entry.</summary>
        public static string WordFor(Entry e)
        {
            var table = e.vertical ? VerticalWords : HorizontalWords;
            if (!table.TryGetValue(e.length, out var words) || words.Length == 0) return "";
            return words[e.index % words.Length];
        }

        /// <summary>Lightbox signs (glowing panel, dark letters) instead of lit letters on a dark sign.</summary>
        public static bool Inverted(Entry e) => (e.cells.x * 7 + e.cells.y * 13) % 5 == 0;

        /// <summary>UV rectangle of a sign n cells long, chosen by <paramref name="pick"/> (any non-negative number).</summary>
        public static (Vector2 min, Vector2 max) Pick(int n, bool vertical, int pick)
        {
            var list = Entries;
            int best = int.MaxValue;
            foreach (var e in list)
                if (e.vertical == vertical) best = Mathf.Min(best, Mathf.Abs(e.length - n));
            int count = 0;
            foreach (var e in list)
                if (e.vertical == vertical && Mathf.Abs(e.length - n) == best) count++;
            int k = count > 0 ? Mathf.Abs(pick) % count : 0;
            foreach (var e in list)
            {
                if (e.vertical != vertical || Mathf.Abs(e.length - n) != best) continue;
                if (k-- > 0) continue;
                const float g = 1f / Cells, inset = 0.0015f;
                return (new Vector2(e.cells.xMin * g + inset, e.cells.yMin * g + inset), new Vector2(e.cells.xMax * g - inset, e.cells.yMax * g - inset));
            }
            return (Vector2.zero, Vector2.one * (1f / Cells));
        }

        /// <summary>News / market lines for the scrolling tickers (one per atlas row, each tiles sideways).</summary>
        public static readonly string[] TickerLines =
        {
            "NOVA +4.2%   HELIX -1.3%   ORBIT +0.8%   ",
            "MAGLEV LINE 3 DELAYED 6 MIN   ",
            "RAIN TONIGHT 80%   LOW 11C   ",
            "ZENITH BANK RATE 2.4%   ",
            "AURORA AIR: TOKYO IN 41 MIN   ",
            "CITY COUNCIL VOTES ON DRONE LANES   ",
            "VOLT GT SOLD OUT   ",
            "KAIJU ENERGY - UNLEASH IT   ",
            "MIRAI +2.9%   LUMEN +0.4%   ",
            "BOUNTY BOARD UPDATED   ",
            "OPEN 24 HOURS   ",
            "SKYLINE RESIDENCES NOW LEASING   ",
            "HSC: STAY ALERT, STAY ALIVE   ",
            "PULSE FITNESS - FIRST MONTH FREE   ",
            "STORM WARNING AFTER 2 AM   ",
            "ORBIT 9G - FASTER THAN THOUGHT   ",
        };
    }
}
