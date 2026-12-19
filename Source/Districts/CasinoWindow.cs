using System;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using Progression;
using UnityEngine;
using UnityEngine.UI;

namespace Districts;

public class CasinoWindow : OverlayWindow
{
	private abstract class Game
	{
		public CasinoWindow W;

		public abstract CasinoGame Kind { get; }

		public abstract string Title { get; }

		public abstract bool Busy { get; }

		public abstract void Build(RectTransform area);

		public abstract void Tick(float dt);

		public abstract void Finish();

		public virtual void Refresh()
		{
		}

		protected Button BigButton(RectTransform parent, string label, Color c, Action act, Vector2 pos, Vector2 size)
		{
			Button button = DeviceUI.Button(parent, DeviceUI.Track(label), ButtonLook.Solid(c, new Color(0.04f, 0.02f, 0.03f)), act, DeviceFonts.Heavy, 18);
			((RectTransform)button.transform).Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
			return button;
		}

		protected bool Stake(long amount)
		{
			return W.Stake(amount);
		}

		protected void Payout(long returned, long staked, string what)
		{
			W.Payout(returned, staked, what);
		}
	}

	private sealed class SlotsGame : Game
	{
		private enum Sym
		{
			Cherry,
			Lemon,
			Bell,
			Bar,
			Gem,
			Seven
		}

		private sealed class Cell
		{
			public RectTransform rt;

			public Image shape;

			public Image stem;

			public Text label;
		}

		private sealed class Reel
		{
			public RectTransform root;

			public readonly Cell[] cells = new Cell[4];

			public readonly Sym[] syms = new Sym[4];

			public float offset;

			public float speed;

			public float stopAt;

			public float bounce;

			public bool spinning;
		}

		private static readonly int[] Weights = new int[6] { 6, 5, 4, 4, 2, 1 };

		private static readonly float[] Triple = new float[6] { 5f, 8f, 12f, 15f, 50f, 150f };

		private const float CellH = 130f;

		private const float ReelW = 170f;

		private readonly Reel[] _reels = new Reel[3];

		private Sym[] _result;

		private long _stake;

		private long _return;

		private string _what;

		private bool _spinning;

		private float _t;

		private Button _spin;

		private Image _line;

		public override CasinoGame Kind => CasinoGame.Slots;

		public override string Title => "NEON SEVENS";

		public override bool Busy => _spinning;

		private static Sym Roll()
		{
			int num = 0;
			int[] weights = Weights;
			foreach (int num2 in weights)
			{
				num += num2;
			}
			int num3 = UnityEngine.Random.Range(0, num);
			for (int j = 0; j < Weights.Length; j++)
			{
				if (num3 < Weights[j])
				{
					return (Sym)j;
				}
				num3 -= Weights[j];
			}
			return Sym.Cherry;
		}

		public override void Build(RectTransform area)
		{
			RectTransform parent = HUDTheme.Img("Machine", area, HUDTheme.Panel, new Color(0.08f, 0.03f, 0.06f, 1f)).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-230f, 10f), new Vector2(590f, 470f));
			HUDTheme.Img("Frame", parent, HUDTheme.Frame, W._accent.WithAlpha(0.8f)).rectTransform.Fill();
			for (int i = 0; i < 3; i++)
			{
				Reel reel = new Reel();
				Image image = DeviceUI.Img(parent, new Color(0.93f, 0.92f, 0.88f), null, "Reel " + i);
				reel.root = image.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((float)(i - 1) * 180f, 0f), new Vector2(170f, 390f));
				reel.root.gameObject.AddComponent<RectMask2D>();
				for (int j = 0; j < 4; j++)
				{
					Cell cell = new Cell
					{
						rt = DeviceUI.Rect(reel.root, "Cell")
					};
					cell.rt.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170f, 130f));
					cell.stem = DeviceUI.Img(cell.rt, new Color(0.15f, 0.55f, 0.2f), CasinoArt.CherryStem, "Stem");
					cell.stem.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
					cell.shape = DeviceUI.Img(cell.rt, Color.white, null, "Shape");
					cell.shape.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
					cell.label = DeviceUI.Text(cell.rt, "", DeviceFonts.Heavy, 64, Color.black, TextAnchor.MiddleCenter, wrap: false, "Label");
					cell.label.rectTransform.FillParent();
					reel.cells[j] = cell;
					reel.syms[j] = Roll();
					Show(cell, reel.syms[j]);
				}
				Layout(reel);
				_reels[i] = reel;
			}
			_line = DeviceUI.Img(parent, W._accent.WithAlpha(0.7f), null, "Payline");
			_line.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 4f));
			_spin = BigButton(area, "SPIN", W._accent, Spin, new Vector2(-230f, -268f), new Vector2(260f, 56f));
			RectTransform parent2 = HUDTheme.Img("Pays", area, HUDTheme.Panel, new Color(0.06f, 0.035f, 0.05f, 1f)).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(370f, 10f), new Vector2(460f, 470f));
			HUDTheme.Img("Frame", parent2, HUDTheme.Frame, W._accent.WithAlpha(0.35f)).rectTransform.Fill();
			DeviceUI.Text(parent2, DeviceUI.Track("PAYS  //  TIMES YOUR BET"), DeviceFonts.Display, 12, W._accent, TextAnchor.UpperLeft).rectTransform.FillParent(24f, 18f, 20f);
			(Sym, string)[] array = new(Sym, string)[8]
			{
				(Sym.Seven, "SEVEN  ×3  ·  150×"),
				(Sym.Gem, "GEM  ×3  ·  50×"),
				(Sym.Bar, "BAR  ×3  ·  15×"),
				(Sym.Bell, "BELL  ×3  ·  12×"),
				(Sym.Lemon, "LEMON  ×3  ·  8×"),
				(Sym.Cherry, "CHERRY  ×3  ·  5×"),
				(Sym.Cherry, "ANY TWO CHERRIES  ·  2×"),
				(Sym.Cherry, "ANY CHERRY  ·  half back")
			};
			for (int k = 0; k < array.Length; k++)
			{
				RectTransform parent3 = DeviceUI.Rect(parent2, "Row").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -56f - (float)k * 50f), new Vector2(420f, 44f));
				Cell obj = new Cell
				{
					rt = DeviceUI.Rect(parent3, "Icon").Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(44f, 44f))
				};
				obj.stem = DeviceUI.Img(obj.rt, new Color(0.3f, 0.8f, 0.35f), CasinoArt.CherryStem, "Stem");
				obj.stem.rectTransform.FillParent();
				obj.shape = DeviceUI.Img(obj.rt, Color.white, null, "Shape");
				obj.shape.rectTransform.FillParent();
				obj.label = DeviceUI.Text(obj.rt, "", DeviceFonts.Heavy, 22, Color.white, TextAnchor.MiddleCenter, wrap: false, "Label");
				obj.label.rectTransform.FillParent();
				Show(obj, array[k].Item1, onDark: true);
				DeviceUI.Text(parent3, array[k].Item2, DeviceFonts.BodyBold, 21, HUDTheme.TextMain).rectTransform.FillParent(60f);
			}
		}

		private static Color SymColor(Sym s, bool dark)
		{
			return s switch
			{
				Sym.Cherry => new Color(0.85f, 0.08f, 0.15f), 
				Sym.Lemon => new Color(1f, 0.85f, 0.15f), 
				Sym.Bell => new Color(0.95f, 0.7f, 0.2f), 
				Sym.Bar => dark ? new Color(0.08f, 0.08f, 0.1f) : Color.white, 
				Sym.Gem => new Color(0.2f, 0.75f, 1f), 
				_ => new Color(0.9f, 0.05f, 0.1f), 
			};
		}

		private static void Show(Cell c, Sym s, bool onDark = false)
		{
			c.stem.enabled = s == Sym.Cherry;
			Sprite sprite = s switch
			{
				Sym.Cherry => CasinoArt.Cherries, 
				Sym.Lemon => CasinoArt.Lemon, 
				Sym.Bell => CasinoArt.Bell, 
				Sym.Gem => CasinoArt.Gem, 
				_ => null, 
			};
			c.shape.enabled = sprite != null;
			c.shape.sprite = sprite;
			c.shape.color = SymColor(s, !onDark);
			c.label.text = s switch
			{
				Sym.Bar => "BAR", 
				Sym.Seven => "7", 
				_ => "", 
			};
			c.label.fontSize = ((s != Sym.Bar) ? (onDark ? 30 : 84) : (onDark ? 14 : 40));
			c.label.color = SymColor(s, !onDark);
		}

		private static void Layout(Reel r)
		{
			for (int i = 0; i < 4; i++)
			{
				r.cells[i].rt.anchoredPosition = new Vector2(0f, (float)(2 - i) * 130f - 130f - r.offset + 130f);
			}
		}

		private void Spin()
		{
			if (_spinning)
			{
				return;
			}
			long bet = W.Bet;
			if (Stake(bet))
			{
				_stake = bet;
				_result = new Sym[3]
				{
					Roll(),
					Roll(),
					Roll()
				};
				(long, string) tuple = Evaluate(_result, bet);
				_return = tuple.Item1;
				_what = tuple.Item2;
				_spinning = true;
				_t = 0f;
				for (int i = 0; i < 3; i++)
				{
					_reels[i].spinning = true;
					_reels[i].speed = 1900f + (float)i * 120f;
					_reels[i].stopAt = 0.95f + (float)i * 0.45f;
				}
				HUDAudio.Play(HUDAudio.Reload, 0.6f, 1.4f);
				W.Refresh();
			}
		}

		private static (long, string) Evaluate(Sym[] r, long bet)
		{
			int num = 0;
			for (int i = 0; i < r.Length; i++)
			{
				if (r[i] == Sym.Cherry)
				{
					num++;
				}
			}
			if (r[0] == r[1] && r[1] == r[2])
			{
				return ((long)Mathf.Round((float)bet * Triple[(int)r[0]]), (r[0] == Sym.Seven) ? "JACKPOT! TRIPLE SEVEN" : ("THREE " + r[0].ToString().ToUpperInvariant() + "S"));
			}
			return num switch
			{
				2 => (bet * 2, "TWO CHERRIES"), 
				1 => (bet / 2, "ONE CHERRY"), 
				_ => (0L, "NO LUCK"), 
			};
		}

		public override void Tick(float dt)
		{
			if (!_spinning)
			{
				return;
			}
			_t += dt;
			bool flag = false;
			for (int i = 0; i < 3; i++)
			{
				Reel reel = _reels[i];
				if (reel.spinning)
				{
					flag = true;
					reel.offset += reel.speed * dt;
					while (reel.offset >= 130f)
					{
						reel.offset -= 130f;
						for (int num = 3; num > 0; num--)
						{
							reel.syms[num] = reel.syms[num - 1];
						}
						reel.syms[0] = Roll();
						for (int j = 0; j < 4; j++)
						{
							Show(reel.cells[j], reel.syms[j]);
						}
					}
					if (_t >= reel.stopAt)
					{
						reel.spinning = false;
						reel.syms[0] = Roll();
						reel.syms[1] = Roll();
						reel.syms[2] = _result[i];
						reel.syms[3] = Roll();
						for (int k = 0; k < 4; k++)
						{
							Show(reel.cells[k], reel.syms[k]);
						}
						reel.offset = 0f;
						reel.bounce = 1f;
						HUDAudio.Play(HUDAudio.UIClick, 0.9f, 0.7f);
					}
					Layout(reel);
				}
				else if (reel.bounce > 0f)
				{
					flag = true;
					reel.bounce = Mathf.Max(0f, reel.bounce - dt * 4f);
					reel.offset = (0f - Mathf.Sin(reel.bounce * MathF.PI)) * 16f * reel.bounce;
					Layout(reel);
				}
			}
			if (!flag)
			{
				Done();
			}
		}

		private void Done()
		{
			if (_spinning)
			{
				_spinning = false;
				Payout(_return, _stake, _what);
				if (_return >= _stake * 10)
				{
					HUDAudio.Play(HUDAudio.HealSound, 1f, 1.3f);
				}
			}
		}

		public override void Finish()
		{
			Done();
		}

		public override void Refresh()
		{
			if (_spin != null)
			{
				_spin.interactable = !_spinning;
			}
		}
	}

	private sealed class RouletteGame : Game
	{
		private enum BetKind
		{
			Red,
			Black,
			Odd,
			Even,
			Low,
			High,
			Dozen1,
			Dozen2,
			Dozen3,
			Number
		}

		private const float R = 230f;

		private const float Dur = 5.2f;

		private RectTransform _wheel;

		private RectTransform _ball;

		private BetKind _kind;

		private int _number = 17;

		private readonly List<(BetKind kind, Button b)> _betButtons = new List<(BetKind, Button)>();

		private Text _numText;

		private Text _betLabel;

		private Button _spin;

		private RectTransform _history;

		private readonly List<int> _last = new List<int>();

		private bool _spinning;

		private float _t;

		private float _wheel0;

		private float _wheelSpin;

		private float _ballEnd;

		private int _result;

		private long _stake;

		private long _return;

		private string _what;

		public override CasinoGame Kind => CasinoGame.Roulette;

		public override string Title => "ROULETTE";

		public override bool Busy => _spinning;

		public override void Build(RectTransform area)
		{
			RectTransform parent = DeviceUI.Rect(area, "Wheel Holder").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-320f, 10f), new Vector2(460f, 460f));
			DeviceUI.Img(parent, new Color(0f, 0f, 0f, 0.5f), CasinoArt.Disc, "Shadow").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(6f, -8f), new Vector2(506f, 506f));
			Image image = DeviceUI.Img(parent, Color.white, CasinoArt.Wheel, "Wheel");
			_wheel = image.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 460f));
			float num = 9.72973f;
			for (int i = 0; i < 37; i++)
			{
				float num2 = (float)i * num;
				RectTransform rectTransform = DeviceUI.Text(_wheel, CasinoArt.WheelOrder[i].ToString(), DeviceFonts.BodyBold, 17, Color.white, TextAnchor.MiddleCenter, wrap: false, "N").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 22f));
				float f = num2 * (MathF.PI / 180f);
				rectTransform.anchoredPosition = new Vector2(Mathf.Sin(f), Mathf.Cos(f)) * 195.5f;
				rectTransform.localEulerAngles = new Vector3(0f, 0f, 0f - num2);
			}
			Image image2 = DeviceUI.Img(parent, Color.white, CasinoArt.Disc, "Ball");
			_ball = image2.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 202.4f), new Vector2(18f, 18f));
			_wheel0 = UnityEngine.Random.Range(0f, 360f);
			_wheel.localEulerAngles = new Vector3(0f, 0f, _wheel0);
			RectTransform parent2 = HUDTheme.Img("Board", area, HUDTheme.Panel, new Color(0.03f, 0.16f, 0.08f, 1f)).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(300f, 30f), new Vector2(600f, 430f));
			HUDTheme.Img("Frame", parent2, HUDTheme.Frame, W._accent.WithAlpha(0.45f)).rectTransform.Fill();
			DeviceUI.Text(parent2, DeviceUI.Track("YOUR BET"), DeviceFonts.Display, 12, W._accent, TextAnchor.UpperLeft).rectTransform.FillParent(24f, 18f, 20f);
			(BetKind, string, Color)[] array = new(BetKind, string, Color)[9]
			{
				(BetKind.Red, "RED  1:1", CasinoArt.RouletteRed),
				(BetKind.Black, "BLACK  1:1", new Color(0.2f, 0.2f, 0.22f)),
				(BetKind.Odd, "ODD  1:1", new Color(0.3f, 0.45f, 0.35f)),
				(BetKind.Even, "EVEN  1:1", new Color(0.3f, 0.45f, 0.35f)),
				(BetKind.Low, "1–18  1:1", new Color(0.3f, 0.45f, 0.35f)),
				(BetKind.High, "19–36  1:1", new Color(0.3f, 0.45f, 0.35f)),
				(BetKind.Dozen1, "1ST 12  2:1", new Color(0.35f, 0.4f, 0.55f)),
				(BetKind.Dozen2, "2ND 12  2:1", new Color(0.35f, 0.4f, 0.55f)),
				(BetKind.Dozen3, "3RD 12  2:1", new Color(0.35f, 0.4f, 0.55f))
			};
			for (int j = 0; j < array.Length; j++)
			{
				(BetKind k, string label, Color c) d = array[j];
				int num3 = ((j < 6) ? (j % 2) : (j - 6));
				int num4 = ((j < 6) ? (j / 2) : 3);
				float x = ((j < 6) ? 270f : 176f);
				float x2 = ((j < 6) ? (24f + (float)num3 * 282f) : (24f + (float)num3 * 188f));
				Button button = DeviceUI.Button(parent2, d.label, ButtonLook.Solid(d.c, Color.white), delegate
				{
					Select(d.k);
				}, DeviceFonts.Display, 14);
				((RectTransform)button.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x2, -52f - (float)num4 * 58f), new Vector2(x, 48f));
				_betButtons.Add((d.k, button));
			}
			Button button2 = DeviceUI.Button(parent2, "NUMBER  35:1", ButtonLook.Solid(CasinoArt.RouletteGreen, Color.white), delegate
			{
				Select(BetKind.Number);
			}, DeviceFonts.Display, 14);
			((RectTransform)button2.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -284f), new Vector2(270f, 48f));
			_betButtons.Add((BetKind.Number, button2));
			((RectTransform)DeviceUI.Button(parent2, "–", ButtonLook.Outline(Color.white, new Color(0.02f, 0.1f, 0.05f)), delegate
			{
				StepNumber(-1);
			}, DeviceFonts.Heavy, 22).transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(306f, -284f), new Vector2(60f, 48f));
			_numText = DeviceUI.Text(parent2, "", DeviceFonts.Heavy, 30, Color.white, TextAnchor.MiddleCenter);
			_numText.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(370f, -284f), new Vector2(100f, 48f));
			((RectTransform)DeviceUI.Button(parent2, "+", ButtonLook.Outline(Color.white, new Color(0.02f, 0.1f, 0.05f)), delegate
			{
				StepNumber(1);
			}, DeviceFonts.Heavy, 22).transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(474f, -284f), new Vector2(60f, 48f));
			_betLabel = DeviceUI.Text(parent2, "", DeviceFonts.BodyBold, 20, HUDTheme.TextMain, TextAnchor.UpperLeft);
			_betLabel.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 18f), new Vector2(560f, 30f));
			_spin = BigButton(area, "SPIN", W._accent, Spin, new Vector2(300f, -230f), new Vector2(260f, 56f));
			_history = DeviceUI.Rect(area, "History").Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-320f, -268f), new Vector2(460f, 34f));
			Refresh();
		}

		private void Select(BetKind k)
		{
			if (!_spinning)
			{
				_kind = k;
				Refresh();
			}
		}

		private void StepNumber(int d)
		{
			if (!_spinning)
			{
				_number = (_number + d + 37) % 37;
				_kind = BetKind.Number;
				Refresh();
			}
		}

		private static string Describe(BetKind k, int n)
		{
			return k switch
			{
				BetKind.Red => "RED", 
				BetKind.Black => "BLACK", 
				BetKind.Odd => "ODD", 
				BetKind.Even => "EVEN", 
				BetKind.Low => "1–18", 
				BetKind.High => "19–36", 
				BetKind.Dozen1 => "1ST DOZEN", 
				BetKind.Dozen2 => "2ND DOZEN", 
				BetKind.Dozen3 => "3RD DOZEN", 
				_ => "NUMBER " + n, 
			};
		}

		private static int Multiplier(BetKind k, int n, int result)
		{
			if (k switch
			{
				BetKind.Red => (result != 0 && CasinoArt.IsRed(result)) ? 1 : 0, 
				BetKind.Black => (result != 0 && !CasinoArt.IsRed(result)) ? 1 : 0, 
				BetKind.Odd => (result != 0 && result % 2 == 1) ? 1 : 0, 
				BetKind.Even => (result != 0 && result % 2 == 0) ? 1 : 0, 
				BetKind.Low => (result >= 1 && result <= 18) ? 1 : 0, 
				BetKind.High => (result >= 19) ? 1 : 0, 
				BetKind.Dozen1 => (result >= 1 && result <= 12) ? 1 : 0, 
				BetKind.Dozen2 => (result >= 13 && result <= 24) ? 1 : 0, 
				BetKind.Dozen3 => (result >= 25) ? 1 : 0, 
				_ => (result == n) ? 1 : 0, 
			} == 0)
			{
				return 0;
			}
			if (k != BetKind.Number)
			{
				if (k < BetKind.Dozen1)
				{
					return 2;
				}
				return 3;
			}
			return 36;
		}

		private void Spin()
		{
			if (!_spinning)
			{
				long bet = W.Bet;
				if (Stake(bet))
				{
					_stake = bet;
					_result = UnityEngine.Random.Range(0, 37);
					_return = bet * Multiplier(_kind, _number, _result);
					_what = Describe(_kind, _number) + "  //  " + _result + ((_result == 0) ? " GREEN" : (CasinoArt.IsRed(_result) ? " RED" : " BLACK"));
					int num = Array.IndexOf(CasinoArt.WheelOrder, _result);
					float num2 = 9.72973f;
					_wheel0 = _wheel.localEulerAngles.z;
					_wheelSpin = 540f + UnityEngine.Random.Range(0f, 360f);
					float num3 = _wheel0 + _wheelSpin;
					_ballEnd = (float)num * num2 - num3;
					_t = 0f;
					_spinning = true;
					HUDAudio.Play(HUDAudio.Swing, 0.7f, 0.6f);
					W.Refresh();
				}
			}
		}

		public override void Tick(float dt)
		{
			if (_spinning)
			{
				_t = Mathf.Min(5.2f, _t + dt);
				float num = _t / 5.2f;
				float num2 = 1f - Mathf.Pow(1f - num, 3f);
				_wheel.localEulerAngles = new Vector3(0f, 0f, _wheel0 + _wheelSpin * num2);
				float num3 = 1f - Mathf.Pow(1f - num, 2.2f);
				float num4 = _ballEnd - (1f - num3) * 360f * 5f;
				float num5 = Mathf.Lerp(223.1f, 151.8f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.92f, num)));
				num5 += Mathf.Sin(num * 50f) * 5f * Mathf.InverseLerp(0.98f, 0.75f, num) * Mathf.InverseLerp(0.6f, 0.75f, num);
				float f = num4 * (MathF.PI / 180f);
				_ball.anchoredPosition = new Vector2(Mathf.Sin(f), Mathf.Cos(f)) * num5;
				if (_t >= 5.2f)
				{
					Done();
				}
			}
		}

		private void Done()
		{
			if (_spinning)
			{
				_spinning = false;
				_last.Insert(0, _result);
				if (_last.Count > 12)
				{
					_last.RemoveAt(_last.Count - 1);
				}
				Payout(_return, _stake, _what);
				RefreshHistory();
			}
		}

		public override void Finish()
		{
			Done();
		}

		private void RefreshHistory()
		{
			for (int num = _history.childCount - 1; num >= 0; num--)
			{
				UnityEngine.Object.Destroy(_history.GetChild(num).gameObject);
			}
			for (int i = 0; i < _last.Count; i++)
			{
				int n = _last[i];
				Image image = DeviceUI.Img(_history, CasinoArt.NumberColor(n), CasinoArt.Disc, "Result");
				image.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2((float)i * 38f, 0f), new Vector2(34f, 34f));
				DeviceUI.Text(image.rectTransform, n.ToString(), DeviceFonts.BodyBold, 16, Color.white, TextAnchor.MiddleCenter).rectTransform.FillParent();
				if (i == 0)
				{
					image.rectTransform.localScale = Vector3.one * 1.15f;
				}
			}
		}

		public override void Refresh()
		{
			foreach (var betButton in _betButtons)
			{
				BetKind item = betButton.kind;
				Button item2 = betButton.b;
				item2.interactable = !_spinning;
				item2.GetComponent<Image>();
				Transform transform = item2.transform.Find("Selected");
				bool flag = item == _kind;
				if (flag && transform == null)
				{
					HUDTheme.Img("Selected", item2.transform, HUDTheme.Frame, Color.white).rectTransform.Fill(-3f);
				}
				else if (!flag && transform != null)
				{
					UnityEngine.Object.Destroy(transform.gameObject);
				}
			}
			if (_numText != null)
			{
				_numText.text = _number.ToString();
			}
			if (_betLabel != null)
			{
				_betLabel.text = Bank.Format(W.Bet) + " on " + Describe(_kind, _number) + "  ·  pays " + Bank.Format(W.Bet * ((_kind == BetKind.Number) ? 36 : ((_kind >= BetKind.Dozen1) ? 3 : 2)));
			}
			if (_spin != null)
			{
				_spin.interactable = !_spinning;
			}
		}
	}

	private sealed class BlackjackGame : Game
	{
		private enum Phase
		{
			Idle,
			Dealing,
			Player,
			Dealer
		}

		private const float CardW = 104f;

		private const float CardH = 148f;

		private const float Step = 0.38f;

		private readonly List<int> _shoe = new List<int>();

		private readonly List<int> _player = new List<int>();

		private readonly List<int> _dealer = new List<int>();

		private readonly List<(bool dealer, int index)> _queue = new List<(bool, int)>();

		private readonly List<RectTransform> _playerCards = new List<RectTransform>();

		private readonly List<RectTransform> _dealerCards = new List<RectTransform>();

		private RectTransform _table;

		private RectTransform _hole;

		private Text _playerLabel;

		private Text _dealerLabel;

		private Button _deal;

		private Button _hit;

		private Button _stand;

		private Button _double;

		private Phase _phase;

		private float _wait;

		private bool _revealHole;

		private bool _holeShown;

		private bool _settlePending;

		private long _stake;

		private long _return;

		private string _what;

		public override CasinoGame Kind => CasinoGame.Blackjack;

		public override string Title => "BLACKJACK";

		public override bool Busy
		{
			get
			{
				if (_phase == Phase.Idle)
				{
					return _settlePending;
				}
				return true;
			}
		}

		public override void Build(RectTransform area)
		{
			RectTransform rectTransform = HUDTheme.Img("Felt", area, HUDTheme.Panel, new Color(0.03f, 0.25f, 0.12f, 1f)).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(1180f, 470f));
			HUDTheme.Img("Frame", rectTransform, HUDTheme.Frame, W._accent.WithAlpha(0.6f)).rectTransform.Fill();
			DeviceUI.Text(rectTransform, DeviceUI.Track("BLACKJACK PAYS 3 TO 2  //  DEALER STANDS ON ALL 17S"), DeviceFonts.Display, 12, W._accent.WithAlpha(0.8f), TextAnchor.MiddleCenter).rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(900f, 24f));
			_table = rectTransform;
			_dealerLabel = DeviceUI.Text(rectTransform, "DEALER", DeviceFonts.Display, 14, HUDTheme.TextMain, TextAnchor.UpperLeft);
			_dealerLabel.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -18f), new Vector2(300f, 22f));
			_playerLabel = DeviceUI.Text(rectTransform, "YOU", DeviceFonts.Display, 14, HUDTheme.TextMain, TextAnchor.LowerLeft);
			_playerLabel.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 18f), new Vector2(300f, 22f));
			_deal = BigButton(area, "DEAL", W._accent, Deal, new Vector2(0f, -248f), new Vector2(220f, 52f));
			_hit = BigButton(area, "HIT", new Color(0.4f, 1f, 0.55f), Hit, new Vector2(-240f, -248f), new Vector2(200f, 52f));
			_stand = BigButton(area, "STAND", new Color(1f, 0.45f, 0.45f), Stand, new Vector2(0f, -248f), new Vector2(200f, 52f));
			_double = BigButton(area, "DOUBLE", new Color(0.45f, 0.75f, 1f), Double, new Vector2(240f, -248f), new Vector2(200f, 52f));
			Refresh();
		}

		private int Draw()
		{
			if (_shoe.Count < 60)
			{
				_shoe.Clear();
				for (int i = 0; i < 6; i++)
				{
					for (int j = 0; j < 52; j++)
					{
						_shoe.Add(j);
					}
				}
				for (int num = _shoe.Count - 1; num > 0; num--)
				{
					int num2 = UnityEngine.Random.Range(0, num + 1);
					List<int> shoe = _shoe;
					int index = num;
					List<int> shoe2 = _shoe;
					int index2 = num2;
					int value = _shoe[num2];
					int value2 = _shoe[num];
					shoe[index] = value;
					shoe2[index2] = value2;
				}
			}
			int result = _shoe[_shoe.Count - 1];
			_shoe.RemoveAt(_shoe.Count - 1);
			return result;
		}

		private static int Rank(int card)
		{
			return card % 13;
		}

		private static int Suit(int card)
		{
			return card / 13;
		}

		private static string RankName(int r)
		{
			return r switch
			{
				0 => "A", 
				10 => "J", 
				11 => "Q", 
				12 => "K", 
				_ => (r + 1).ToString(), 
			};
		}

		private static int Value(List<int> hand, int count, out bool soft)
		{
			int num = 0;
			int num2 = 0;
			for (int i = 0; i < count && i < hand.Count; i++)
			{
				int num3 = Rank(hand[i]);
				if (num3 == 0)
				{
					num2++;
					num += 11;
				}
				else
				{
					num += Mathf.Min(10, num3 + 1);
				}
			}
			while (num > 21 && num2 > 0)
			{
				num -= 10;
				num2--;
			}
			soft = num2 > 0;
			return num;
		}

		private static int Value(List<int> hand)
		{
			bool soft;
			return Value(hand, hand.Count, out soft);
		}

		private static bool Natural(List<int> hand)
		{
			if (hand.Count == 2)
			{
				return Value(hand) == 21;
			}
			return false;
		}

		private void Deal()
		{
			if (!Busy)
			{
				long bet = W.Bet;
				if (Stake(bet))
				{
					_stake = bet;
					Clear();
					_player.Add(Draw());
					_dealer.Add(Draw());
					_player.Add(Draw());
					_dealer.Add(Draw());
					_queue.Add((false, 0));
					_queue.Add((true, 0));
					_queue.Add((false, 1));
					_queue.Add((true, 1));
					_phase = Phase.Dealing;
					_wait = 0.1f;
					HUDAudio.Play(HUDAudio.Swing, 0.5f, 1.6f);
					W.Refresh();
				}
			}
		}

		private void Clear()
		{
			foreach (RectTransform playerCard in _playerCards)
			{
				if (playerCard != null)
				{
					UnityEngine.Object.Destroy(playerCard.gameObject);
				}
			}
			foreach (RectTransform dealerCard in _dealerCards)
			{
				if (dealerCard != null)
				{
					UnityEngine.Object.Destroy(dealerCard.gameObject);
				}
			}
			_playerCards.Clear();
			_dealerCards.Clear();
			_player.Clear();
			_dealer.Clear();
			_queue.Clear();
			_hole = null;
			_revealHole = (_holeShown = false);
		}

		private void AfterDeal()
		{
			bool flag = Natural(_player);
			bool flag2 = Natural(_dealer);
			if (flag || flag2)
			{
				_revealHole = true;
				if (flag && flag2)
				{
					Resolve(_stake, "BOTH BLACKJACK");
				}
				else if (flag)
				{
					Resolve(_stake + _stake * 3 / 2, "BLACKJACK!");
				}
				else
				{
					Resolve(0L, "DEALER BLACKJACK");
				}
			}
			else
			{
				_phase = Phase.Player;
				W.Refresh();
			}
		}

		private void Hit()
		{
			if (_phase == Phase.Player && _queue.Count <= 0)
			{
				_player.Add(Draw());
				_queue.Add((false, _player.Count - 1));
				W.Refresh();
			}
		}

		private void Double()
		{
			if (_phase == Phase.Player && _queue.Count <= 0 && _player.Count == 2 && Stake(_stake))
			{
				_stake *= 2L;
				_player.Add(Draw());
				_queue.Add((false, _player.Count - 1));
				if (Value(_player) > 21)
				{
					_revealHole = true;
					Resolve(0L, "DOUBLED AND BUST");
				}
				else
				{
					DealerPlays();
				}
			}
		}

		private void Stand()
		{
			if (_phase == Phase.Player && _queue.Count <= 0)
			{
				DealerPlays();
			}
		}

		private void DealerPlays()
		{
			_phase = Phase.Dealer;
			_revealHole = true;
			while (Value(_dealer) < 17)
			{
				_dealer.Add(Draw());
				_queue.Add((true, _dealer.Count - 1));
			}
			int num = Value(_player);
			int num2 = Value(_dealer);
			if (num2 > 21)
			{
				Resolve(_stake * 2, $"DEALER BUSTS ({num2})");
			}
			else if (num > num2)
			{
				Resolve(_stake * 2, $"{num} BEATS {num2}");
			}
			else if (num == num2)
			{
				Resolve(_stake, $"PUSH AT {num}");
			}
			else
			{
				Resolve(0L, $"DEALER {num2} BEATS {num}");
			}
		}

		private void Resolve(long returned, string what)
		{
			_return = returned;
			_what = what;
			_settlePending = true;
			if (_phase == Phase.Player || _phase == Phase.Dealing)
			{
				_phase = Phase.Dealer;
			}
			W.Refresh();
		}

		private void PlayerCheck()
		{
			if (_phase == Phase.Player && _queue.Count <= 0)
			{
				int num = Value(_player);
				if (num > 21)
				{
					_revealHole = true;
					Resolve(0L, $"BUST ({num})");
				}
				else if (num == 21)
				{
					DealerPlays();
				}
			}
		}

		public override void Tick(float dt)
		{
			AnimateCards(dt);
			if (_phase == Phase.Idle)
			{
				return;
			}
			_wait -= dt;
			if (_wait > 0f)
			{
				return;
			}
			if (_queue.Count > 0)
			{
				var (flag, num) = _queue[0];
				if (flag && num >= 2 && _revealHole && !_holeShown)
				{
					RevealHole();
					_wait = 0.38f;
					return;
				}
				_queue.RemoveAt(0);
				Spawn(flag, num);
				_wait = 0.38f;
				if (_queue.Count == 0)
				{
					if (_phase == Phase.Dealing)
					{
						AfterDeal();
						_wait = 0.38f;
					}
					else
					{
						PlayerCheck();
					}
				}
				Labels();
				W.Refresh();
			}
			else if (_revealHole && !_holeShown)
			{
				RevealHole();
				_wait = 0.38f;
			}
			else if (_settlePending)
			{
				Settle();
			}
		}

		private void Settle()
		{
			if (_settlePending)
			{
				_settlePending = false;
				_phase = Phase.Idle;
				Labels();
				Payout(_return, _stake, _what);
			}
		}

		public override void Finish()
		{
			if (_phase != Phase.Idle || _settlePending)
			{
				if (_phase == Phase.Dealing)
				{
					_queue.Clear();
					AfterDeal();
				}
				if (_phase == Phase.Player)
				{
					DealerPlays();
				}
				Settle();
			}
		}

		private void Spawn(bool dealer, int index)
		{
			List<int> list = (dealer ? _dealer : _player);
			List<RectTransform> obj = (dealer ? _dealerCards : _playerCards);
			bool flag = dealer && index == 1 && !_holeShown;
			RectTransform rectTransform = MakeCard(list[index], flag);
			rectTransform.anchoredPosition = new Vector2(500f, 180f);
			rectTransform.localEulerAngles = new Vector3(0f, 0f, UnityEngine.Random.Range(-14f, 14f));
			obj.Add(rectTransform);
			if (flag)
			{
				_hole = rectTransform;
			}
			HUDAudio.Play(HUDAudio.UIClick, 0.8f, 1.3f);
		}

		private void RevealHole()
		{
			_holeShown = true;
			if (_hole != null && _dealer.Count > 1)
			{
				Vector2 anchoredPosition = _hole.anchoredPosition;
				int num = _dealerCards.IndexOf(_hole);
				UnityEngine.Object.Destroy(_hole.gameObject);
				RectTransform rectTransform = MakeCard(_dealer[1], faceDown: false);
				rectTransform.anchoredPosition = anchoredPosition;
				if (num >= 0)
				{
					_dealerCards[num] = rectTransform;
				}
				_hole = null;
			}
			HUDAudio.Play(HUDAudio.UIClick, 0.8f, 1.1f);
			Labels();
		}

		private void AnimateCards(float dt)
		{
			for (int i = 0; i < 2; i++)
			{
				List<RectTransform> list = ((i == 0) ? _playerCards : _dealerCards);
				float y = ((i == 0) ? (-90f) : 100f);
				float num = (float)(-(list.Count - 1)) * 64.48f * 0.5f;
				for (int j = 0; j < list.Count; j++)
				{
					RectTransform rectTransform = list[j];
					if (!(rectTransform == null))
					{
						rectTransform.anchoredPosition = Vector2.Lerp(b: new Vector2(num + (float)j * 104f * 0.62f, y), a: rectTransform.anchoredPosition, t: 1f - Mathf.Exp((0f - dt) * 14f));
						rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.LerpAngle(rectTransform.localEulerAngles.z, 0f, 1f - Mathf.Exp((0f - dt) * 10f)));
					}
				}
			}
		}

		private RectTransform MakeCard(int card, bool faceDown)
		{
			RectTransform rectTransform = HUDTheme.Img("Card", _table, HUDTheme.Panel, faceDown ? new Color(0.55f, 0.08f, 0.15f) : new Color(0.97f, 0.96f, 0.93f)).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, 148f));
			HUDTheme.Img("Edge", rectTransform, HUDTheme.Frame, faceDown ? W._accent : new Color(0.7f, 0.68f, 0.62f)).rectTransform.Fill();
			if (faceDown)
			{
				DeviceUI.Img(rectTransform, W._accent.WithAlpha(0.6f), CasinoArt.Diamonds, "Back").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 90f));
				return rectTransform;
			}
			int suit = Suit(card);
			Color color = (CasinoArt.SuitIsRed(suit) ? new Color(0.8f, 0.08f, 0.15f) : new Color(0.08f, 0.08f, 0.1f));
			DeviceUI.Text(rectTransform, RankName(Rank(card)), DeviceFonts.Heavy, 26, color, TextAnchor.UpperLeft).rectTransform.FillParent(10f, 6f);
			DeviceUI.Img(rectTransform, color, CasinoArt.Suit(suit), "Small Suit").rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -40f), new Vector2(24f, 24f));
			DeviceUI.Img(rectTransform, color, CasinoArt.Suit(suit), "Suit").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(6f, -12f), new Vector2(62f, 62f));
			return rectTransform;
		}

		private void Labels()
		{
			int count = _playerCards.Count;
			bool soft;
			int num = Value(_player, count, out soft);
			_playerLabel.text = ((count == 0) ? "YOU" : string.Format("YOU  //  {0}{1}", (soft && num < 21) ? "SOFT " : "", num));
			int count2 = _dealerCards.Count;
			bool soft2;
			if (count2 == 0)
			{
				_dealerLabel.text = "DEALER";
			}
			else if (!_holeShown)
			{
				_dealerLabel.text = $"DEALER  //  {Value(_dealer, 1, out soft2)} + ?";
			}
			else
			{
				_dealerLabel.text = $"DEALER  //  {Value(_dealer, count2, out soft2)}";
			}
		}

		public override void Refresh()
		{
			if (!(_deal == null))
			{
				bool flag = _phase == Phase.Idle && !_settlePending;
				bool flag2 = _phase == Phase.Player && _queue.Count == 0;
				_deal.gameObject.SetActive(flag);
				_hit.gameObject.SetActive(!flag);
				_stand.gameObject.SetActive(!flag);
				_double.gameObject.SetActive(!flag);
				_hit.interactable = flag2;
				_stand.interactable = flag2;
				_double.interactable = flag2 && _player.Count == 2 && W.Available >= _stake;
			}
		}
	}

	public const long MinBet = 100L;

	public const long MaxBet = 250000L;

	private static readonly long[] Chips = new long[5] { 100L, 1000L, 5000L, 25000L, 100000L };

	private static readonly long[] BuyAmounts = new long[5] { 1000L, 5000L, 25000L, 100000L, 250000L };

	private static (CasinoGame game, string place, Color accent, bool buy) _next;

	private const float PW = 1320f;

	private const float PH = 820f;

	private const float Pad = 30f;

	private NetAccount _acc;

	private string _place;

	private Color _accent;

	private long _net;

	private long _bet = 500L;

	private bool _settled;

	private Game _game;

	private RectTransform _panel;

	private RectTransform _area;

	private RectTransform _buy;

	private Text _title;

	private Text _balance;

	private Text _session;

	private Text _betText;

	private Text _result;

	private float _resultT;

	private readonly List<(CasinoGame game, Button button, Text label)> _tabs = new List<(CasinoGame, Button, Text)>();

	private readonly List<Button> _chipButtons = new List<Button>();

	private bool _buyOnTab;

	private long _buyAmount = 5000L;

	private string _buyMsg;

	protected override bool InteractCloses => true;

	private long Available => CasinoChips.Chips(_acc);

	public long Bet => _bet;

	public static void Show(CasinoGame game, string place, Color accent)
	{
		Show(game, place, accent, buyChips: false);
	}

	public static void Show(CasinoGame game, string place, Color accent, bool buyChips)
	{
		if (NetAccounts.Current != null)
		{
			_next = (game: game, place: place, accent: accent, buy: buyChips);
			OverlayWindow.Open<CasinoWindow>();
		}
	}

	protected override void Build(RectTransform screen)
	{
		(CasinoGame game, string place, Color accent, bool buy) next = _next;
		CasinoGame item = next.game;
		string item2 = next.place;
		Color item3 = next.accent;
		bool item4 = next.buy;
		_next = default((CasinoGame, string, Color, bool));
		_acc = NetAccounts.Current;
		_place = (string.IsNullOrEmpty(item2) ? "Casino" : item2);
		_accent = ((item3.a > 0f) ? item3 : new Color(1f, 0.8f, 0.3f));
		DeviceUI.Img(screen, new Color(0.01f, 0.005f, 0.01f, 0.86f), null, "Dim", raycast: true).rectTransform.FillParent();
		_panel = HUDTheme.Img("Casino", screen, HUDTheme.Panel, new Color(0.035f, 0.02f, 0.03f, 1f), raycast: true).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1320f, 820f));
		HUDTheme.Img("Frame", _panel, HUDTheme.Frame, _accent.WithAlpha(0.5f)).rectTransform.Fill();
		HUDTheme.Img("Accent", _panel, null, _accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -1f), new Vector2(200f, 3f));
		DeviceUI.Text(_panel, DeviceUI.Track(_place.ToUpperInvariant()), DeviceFonts.Display, 11, _accent, TextAnchor.UpperLeft).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -20f), new Vector2(600f, 18f));
		_title = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 34, HUDTheme.TextMain, TextAnchor.UpperLeft);
		_title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -40f), new Vector2(520f, 46f));
		DeviceUI.AddGlow(_title, _accent, 0.5f);
		(CasinoGame, string)[] array = new(CasinoGame, string)[3]
		{
			(CasinoGame.Slots, "SLOTS"),
			(CasinoGame.Roulette, "ROULETTE"),
			(CasinoGame.Blackjack, "BLACKJACK")
		};
		for (int i = 0; i < array.Length; i++)
		{
			CasinoGame g = array[i].Item1;
			Button button = DeviceUI.Button(_panel, DeviceUI.Track(array[i].Item2), ButtonLook.Outline(_accent, new Color(0.05f, 0.03f, 0.04f)), delegate
			{
				Switch(g);
			}, DeviceFonts.Display, 13);
			((RectTransform)button.transform).Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-150f + (float)i * 150f, -30f), new Vector2(140f, 40f));
			_tabs.Add((g, button, button.GetComponentInChildren<Text>()));
		}
		_balance = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 28, _accent, TextAnchor.UpperRight);
		_balance.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -22f), new Vector2(380f, 36f));
		_session = DeviceUI.Text(_panel, "", DeviceFonts.Display, 12, HUDTheme.TextDim, TextAnchor.UpperRight);
		_session.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -62f), new Vector2(620f, 20f));
		_area = DeviceUI.Rect(_panel, "Game").Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(1260f, 560f));
		_result = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 30, Color.white, TextAnchor.MiddleCenter);
		_result.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(1260f, 44f));
		DeviceUI.AddGlow(_result, _accent, 0.5f);
		DeviceUI.Text(_panel, DeviceUI.Track("BET"), DeviceFonts.Display, 12, HUDTheme.TextDim).rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(30f, 62f), new Vector2(60f, 40f));
		_betText = DeviceUI.Text(_panel, "", DeviceFonts.Heavy, 26, HUDTheme.TextMain);
		_betText.rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(94f, 62f), new Vector2(200f, 40f));
		for (int num = 0; num < Chips.Length; num++)
		{
			long v = Chips[num];
			Button button2 = DeviceUI.Button(_panel, "+" + Short(v), ButtonLook.Outline(ChipColor(num), new Color(0.05f, 0.03f, 0.04f)), delegate
			{
				AddBet(v);
			}, DeviceFonts.Display, 13);
			((RectTransform)button2.transform).Anchor(Vector2.zero, Vector2.zero, new Vector2(310f + (float)num * 100f, 62f), new Vector2(90f, 40f));
			_chipButtons.Add(button2);
		}
		Button button3 = DeviceUI.Button(_panel, DeviceUI.Track("CLEAR"), ButtonLook.Outline(HUDTheme.TextDim, new Color(0.05f, 0.03f, 0.04f)), delegate
		{
			SetBet(100L);
		}, DeviceFonts.Display, 12);
		((RectTransform)button3.transform).Anchor(Vector2.zero, Vector2.zero, new Vector2(820f, 62f), new Vector2(90f, 40f));
		_chipButtons.Add(button3);
		Button button4 = DeviceUI.Button(_panel, "/2", ButtonLook.Outline(HUDTheme.TextDim, new Color(0.05f, 0.03f, 0.04f)), delegate
		{
			SetBet(_bet / 2);
		}, DeviceFonts.Display, 14);
		((RectTransform)button4.transform).Anchor(Vector2.zero, Vector2.zero, new Vector2(920f, 62f), new Vector2(50f, 40f));
		_chipButtons.Add(button4);
		Button button5 = DeviceUI.Button(_panel, "2×", ButtonLook.Outline(HUDTheme.TextDim, new Color(0.05f, 0.03f, 0.04f)), delegate
		{
			SetBet(_bet * 2);
		}, DeviceFonts.Display, 14);
		((RectTransform)button5.transform).Anchor(Vector2.zero, Vector2.zero, new Vector2(980f, 62f), new Vector2(50f, 40f));
		_chipButtons.Add(button5);
		Button button6 = DeviceUI.Button(_panel, DeviceUI.Track("BUY CHIPS"), ButtonLook.Solid(_accent, new Color(0.04f, 0.02f, 0.03f)), delegate
		{
			ShowBuy(on: true);
		}, DeviceFonts.Heavy);
		((RectTransform)button6.transform).Anchor(Vector2.zero, Vector2.zero, new Vector2(1070f, 62f), new Vector2(220f, 40f));
		_chipButtons.Add(button6);
		string text = HUDTheme.Hex(_accent);
		DeviceUI.Text(_panel, "Limits " + Bank.Format(100L) + " – " + Bank.Format(250000L) + "  ·  cash out your chips with the host at the cashier's desk  ·  <color=#" + text + ">" + Keybinds.Name(GameAction.Interact) + "</color> / <color=#" + text + ">ESC</color>  leave the table", DeviceFonts.Body, 16, HUDTheme.TextDim).rectTransform.Anchor(Vector2.zero, Vector2.zero, new Vector2(30f, 14f), new Vector2(1260f, 30f));
		SetBet(Math.Min(_bet, Math.Max(100L, Available)));
		Switch(item);
		if (item4 || Available < 100)
		{
			ShowBuy(on: true);
		}
	}

	private void ShowBuy(bool on)
	{
		if (on && _game != null && _game.Busy)
		{
			return;
		}
		if (_buy != null)
		{
			UnityEngine.Object.Destroy(_buy.gameObject);
			_buy = null;
		}
		if (!on)
		{
			Refresh();
			return;
		}
		_buy = DeviceUI.Img(_panel, new Color(0.01f, 0.005f, 0.01f, 0.82f), null, "Buy Chips", raycast: true).rectTransform;
		_buy.FillParent();
		RectTransform rectTransform = HUDTheme.Img("Box", _buy, HUDTheme.Panel, new Color(0.05f, 0.025f, 0.04f, 1f), raycast: true).rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(860f, 600f));
		HUDTheme.Img("Frame", rectTransform, HUDTheme.Frame, _accent.WithAlpha(0.8f)).rectTransform.Fill();
		HUDTheme.Img("Accent", rectTransform, null, _accent).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -1f), new Vector2(160f, 3f));
		Text text = DeviceUI.Text(rectTransform, "BUY CHIPS", DeviceFonts.Heavy, 34, HUDTheme.TextMain, TextAnchor.UpperLeft);
		text.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -22f), new Vector2(500f, 44f));
		DeviceUI.AddGlow(text, _accent, 0.5f);
		DeviceUI.Text(rectTransform, "You hold " + Bank.Format(Available) + " in chips", DeviceFonts.BodyBold, 19, _accent, TextAnchor.UpperRight).rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -32f), new Vector2(400f, 28f));
		DeviceUI.Text(rectTransform, DeviceUI.Track("1  //  PAY WITH"), DeviceFonts.Display, 13, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -84f), new Vector2(400f, 22f));
		long amount = HscDebt.Owed(_acc);
		SourceButton(rectTransform, new Vector2(34f, -112f), tab: false, "MY MONEY", "From your VaultLine account  ·  " + Bank.Format((_acc != null) ? _acc.balance : 0));
		SourceButton(rectTransform, new Vector2(438f, -112f), tab: true, "MY HSC TAB", "Added to your HSC debt  ·  " + Bank.Format(amount) + " owed");
		DeviceUI.Text(rectTransform, DeviceUI.Track("2  //  AMOUNT"), DeviceFonts.Display, 13, HUDTheme.TextDim, TextAnchor.UpperLeft).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -238f), new Vector2(400f, 22f));
		for (int i = 0; i < BuyAmounts.Length; i++)
		{
			long v = BuyAmounts[i];
			bool flag = v == _buyAmount;
			((RectTransform)DeviceUI.Button(rectTransform, Bank.Format(v), flag ? ButtonLook.Solid(ChipColor(i), new Color(0.04f, 0.02f, 0.03f)) : ButtonLook.Outline(ChipColor(i), new Color(0.05f, 0.03f, 0.04f)), delegate
			{
				_buyAmount = v;
				_buyMsg = null;
				ShowBuy(on: true);
			}, DeviceFonts.Heavy, 18).transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f + (float)i * 160f, -266f), new Vector2(148f, 54f));
		}
		string text2 = (_buyOnTab ? ("Chips on your HSC tab add " + Bank.Format(_buyAmount) + " to your HSC debt now. When you cash out, tab chips go back to HSC first; anything you win above them can go to your bank.") : (Bank.Format(_buyAmount) + " comes out of your VaultLine account now. Cash out any time at the cashier's desk: to your bank, or to HSC against your debt."));
		DeviceUI.Text(rectTransform, text2, DeviceFonts.Body, 18, HUDTheme.TextMain, TextAnchor.UpperLeft, wrap: true).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -340f), new Vector2(792f, 76f));
		if (!string.IsNullOrEmpty(_buyMsg))
		{
			DeviceUI.Text(rectTransform, _buyMsg, DeviceFonts.BodyBold, 19, HUDTheme.Hot, TextAnchor.UpperLeft, wrap: true).rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -420f), new Vector2(792f, 56f));
		}
		string s = "BUY " + Bank.Format(_buyAmount) + (_buyOnTab ? " ON MY TAB" : "");
		((RectTransform)DeviceUI.Button(rectTransform, DeviceUI.Track(s), ButtonLook.Solid(_accent, new Color(0.04f, 0.02f, 0.03f)), Buy, DeviceFonts.Heavy, 19).transform).Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(34f, 30f), new Vector2(440f, 60f));
		((RectTransform)DeviceUI.Button(rectTransform, DeviceUI.Track((Available >= 100) ? "BACK TO THE TABLE" : "NOT NOW"), ButtonLook.Outline(HUDTheme.TextDim, new Color(0.05f, 0.03f, 0.04f)), delegate
		{
			_buyMsg = null;
			ShowBuy(on: false);
		}, DeviceFonts.Display, 14).transform).Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 30f), new Vector2(300f, 60f));
		Refresh();
	}

	private void SourceButton(RectTransform box, Vector2 pos, bool tab, string label, string sub)
	{
		bool flag = _buyOnTab == tab;
		Color color = (tab ? HscDebt.Cyan : HUDTheme.Heal);
		Button button = DeviceUI.Button(box, "", flag ? ButtonLook.Solid(color.WithAlpha(0.32f), Color.white) : ButtonLook.Outline(color.WithAlpha(0.7f), new Color(0.05f, 0.03f, 0.04f)), delegate
		{
			_buyOnTab = tab;
			_buyMsg = null;
			ShowBuy(on: true);
		}, DeviceFonts.Heavy, 18);
		((RectTransform)button.transform).Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), pos, new Vector2(388f, 104f));
		if (flag)
		{
			HUDTheme.Img("Selected", button.transform, HUDTheme.Frame, color).rectTransform.Fill(-3f);
		}
		DeviceUI.Text(button.transform, (flag ? "●  " : "○  ") + label, DeviceFonts.Heavy, 24, flag ? Color.white : color, TextAnchor.UpperLeft).rectTransform.FillParent(22f, 16f, 12f);
		DeviceUI.Text(button.transform, sub, DeviceFonts.Body, 17, flag ? Color.white : HUDTheme.TextDim, TextAnchor.UpperLeft, wrap: true).rectTransform.FillParent(22f, 56f, 12f);
	}

	private void Buy()
	{
		if (!(_buyOnTab ? CasinoChips.BuyOnTab(_acc, _buyAmount, _place, out var error) : CasinoChips.BuyWithBank(_acc, _buyAmount, _place, out error)))
		{
			DeviceSounds.Deny();
			_buyMsg = error;
			ShowBuy(on: true);
		}
		else
		{
			DeviceSounds.Cash();
			_buyMsg = null;
			ShowResult("+" + Bank.Format(_buyAmount) + " IN CHIPS" + (_buyOnTab ? "  //  ON YOUR HSC TAB" : ""), _buyOnTab ? HscDebt.Cyan : HUDTheme.Heal);
			ShowBuy(on: false);
			SetBet(_bet);
		}
	}

	private static Color ChipColor(int i)
	{
		return i switch
		{
			0 => new Color(0.85f, 0.88f, 0.92f), 
			1 => new Color(1f, 0.3f, 0.35f), 
			2 => new Color(0.35f, 0.75f, 1f), 
			3 => new Color(0.4f, 1f, 0.55f), 
			_ => new Color(1f, 0.8f, 0.3f), 
		};
	}

	private static string Short(long v)
	{
		if (v < 1000)
		{
			return v.ToString();
		}
		return v / 1000 + "K";
	}

	private void Switch(CasinoGame g)
	{
		if ((_game == null || !_game.Busy) && (_game == null || _game.Kind != g))
		{
			for (int num = _area.childCount - 1; num >= 0; num--)
			{
				UnityEngine.Object.Destroy(_area.GetChild(num).gameObject);
			}
			_game = g switch
			{
				CasinoGame.Slots => new SlotsGame(), 
				CasinoGame.Roulette => new RouletteGame(), 
				_ => new BlackjackGame(), 
			};
			_game.W = this;
			_game.Build(_area);
			_title.text = _game.Title;
			Refresh();
		}
	}

	private void AddBet(long v)
	{
		SetBet(_bet + v);
	}

	private void SetBet(long v)
	{
		if (_game == null || !_game.Busy)
		{
			_bet = Math.Max(100L, Math.Min(Math.Min(250000L, Math.Max(100L, Available)), v));
			Refresh();
		}
	}

	private bool Stake(long amount)
	{
		if (_buy != null)
		{
			return false;
		}
		if (!CasinoChips.Stake(_acc, amount))
		{
			DeviceSounds.Deny();
			ShowResult("Not enough chips for that bet. Buy more, or lower the bet.", HUDTheme.Hot);
			_buyMsg = "You need " + Bank.Format(amount) + " in chips for that bet; you hold " + Bank.Format(Available) + ".";
			ShowBuy(on: true);
			return false;
		}
		_net -= amount;
		Refresh();
		return true;
	}

	private void Payout(long returned, long staked, string what)
	{
		CasinoChips.Win(_acc, returned);
		CasinoChips.Commit(_acc);
		_net += returned;
		long num = returned - staked;
		if (num > 0)
		{
			DeviceSounds.Cash();
			ShowResult(what + "  //  WIN " + Bank.FormatSigned(num), HUDTheme.Heal);
			PlayerProgress.AddStat("casino_wins", 1.0);
		}
		else if (num == 0L)
		{
			ShowResult(what + "  //  PUSH (bet returned)", HUDTheme.TextMain);
		}
		else if (returned > 0)
		{
			ShowResult(what + "  //  " + Bank.FormatSigned(num), HUDTheme.Warn);
		}
		else
		{
			ShowResult(what + "  //  LOSE " + Bank.Format(staked), HUDTheme.Hot);
		}
		Refresh();
	}

	private void ShowResult(string text, Color c)
	{
		_result.text = text;
		_result.color = c;
		_resultT = Time.unscaledTime + 6f;
	}

	private void Refresh()
	{
		if (_balance == null)
		{
			return;
		}
		_balance.text = "CHIPS  " + Bank.Format(Available);
		long num = CasinoChips.TabHeld(_acc);
		_session.text = DeviceUI.Track("SESSION  " + Bank.FormatSigned(_net)) + ((num > 0) ? ("   ·   " + DeviceUI.Track(Bank.Format(num) + " ON HSC TAB")) : "");
		_session.color = ((_net > 0) ? HUDTheme.Heal : ((_net < 0) ? HUDTheme.Hot : HUDTheme.TextDim));
		_betText.text = Bank.Format(_bet);
		bool flag = (_game != null && _game.Busy) || _buy != null;
		foreach (Button chipButton in _chipButtons)
		{
			chipButton.interactable = !flag;
		}
		foreach (var tab in _tabs)
		{
			CasinoGame item = tab.game;
			Button item2 = tab.button;
			Text item3 = tab.label;
			bool flag2 = _game != null && _game.Kind == item;
			item2.interactable = !flag || flag2;
			if (item3 != null)
			{
				item3.color = (flag2 ? Color.white : HUDTheme.TextDim);
			}
			if (item2.GetComponent<Image>() != null)
			{
				item2.colors = DeviceUI.Tints(flag2 ? _accent.WithAlpha(0.35f) : new Color(0.05f, 0.03f, 0.04f), Color.Lerp(new Color(0.05f, 0.03f, 0.04f), _accent, 0.25f), _accent.WithAlpha(0.5f));
			}
		}
		_game?.Refresh();
	}

	protected override void Update()
	{
		base.Update();
		if (!base.Closing)
		{
			_game?.Tick(Time.unscaledDeltaTime);
			if (_resultT > 0f && Time.unscaledTime > _resultT)
			{
				_resultT = 0f;
				_result.text = "";
			}
		}
	}

	protected override void OnClosing()
	{
		try
		{
			_game?.Finish();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		Settle();
	}

	private void Settle()
	{
		if (_settled)
		{
			return;
		}
		_settled = true;
		if (_acc != null)
		{
			CasinoChips.Commit(_acc, notify: true);
			if (_net != 0L)
			{
				PlayerProgress.AddStat("casino_net", _net);
			}
			long available = Available;
			if (_net != 0L || available > 0)
			{
				HUDMessages.Show("Casino: " + Bank.FormatSigned(_net) + " this session  —  you hold " + Bank.Format(available) + " in chips" + ((available > 0) ? ". Cash out with the host at the cashier's desk." : "."), (_net > 0) ? HUDTheme.Heal : ((_net < 0) ? HUDTheme.Warn : HUDTheme.TextMain));
			}
		}
	}
}
