using System;
using System.Collections.Generic;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

public class InfoHUD : MonoBehaviour
{
	private sealed class Entry
	{
		public RectTransform rt;

		public CanvasGroup group;

		public float age;
	}

	private const float Right = -28f;

	private const float WalletY = -392f;

	private const float ChipW = 250f;

	private const float ChipH = 40f;

	private const float FeedW = 300f;

	private const float FeedH = 38f;

	private const float FeedGap = 5f;

	private const float FeedLife = 6f;

	private const float DeltaLife = 2.6f;

	private const int MaxFeed = 5;

	private const int MaxDeltas = 4;

	private CanvasGroup _group;

	private CanvasGroup _walletGroup;

	private RectTransform _root;

	private RectTransform _wallet;

	private RectTransform _feed;

	private Text _amount;

	private Text _label;

	private Image _bar;

	private Image _flash;

	private double _shown;

	private long _target;

	private bool _known;

	private float _flashT;

	private Color _flashColor;

	private readonly List<Entry> _entries = new List<Entry>();

	private readonly List<(Text text, float age)> _deltas = new List<(Text, float)>();

	public float Alpha
	{
		get
		{
			return _group.alpha;
		}
		set
		{
			_group.alpha = value;
		}
	}

	public static InfoHUD Build(RectTransform screen)
	{
		RectTransform rectTransform = HUDTheme.Rect("Info Column", screen).Fill();
		InfoHUD infoHUD = rectTransform.gameObject.AddComponent<InfoHUD>();
		infoHUD._root = rectTransform;
		infoHUD._group = rectTransform.gameObject.AddComponent<CanvasGroup>();
		infoHUD._group.blocksRaycasts = false;
		infoHUD._group.interactable = false;
		infoHUD.BuildWallet();
		infoHUD._feed = HUDTheme.Rect("Feed", rectTransform).Place(Vector2.one, Vector2.one, new Vector2(-28f, -446f), new Vector2(300f, 300f));
		HUDWallet.Changed += infoHUD.OnMoney;
		HUDFeed.Posted += infoHUD.OnFeed;
		return infoHUD;
	}

	private void OnDestroy()
	{
		HUDWallet.Changed -= OnMoney;
		HUDFeed.Posted -= OnFeed;
	}

	private void BuildWallet()
	{
		_wallet = HUDTheme.Rect("Wallet", _root).Place(Vector2.one, Vector2.one, new Vector2(-28f, -392f), new Vector2(250f, 40f));
		_walletGroup = _wallet.gameObject.AddComponent<CanvasGroup>();
		HUDTheme.Img("Bg", _wallet, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.94f)).rectTransform.Fill();
		_flash = HUDTheme.Img("Flash", _wallet, HUDTheme.Panel, Color.clear);
		_flash.rectTransform.Fill();
		_bar = HUDTheme.Img("Bar", _wallet, null, HUDTheme.Heal);
		_bar.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, 40f));
		_label = DeviceUI.Text(_wallet, DeviceUI.Track("BALANCE"), DeviceFonts.Display, 10, Color.Lerp(HUDTheme.TextDim, HUDTheme.TextMain, 0.35f), TextAnchor.MiddleLeft, wrap: false, "Label");
		_label.rectTransform.FillParent(14f);
		_amount = DeviceUI.Text(_wallet, "$0", DeviceFonts.Heavy, 20, Color.white, TextAnchor.MiddleRight, wrap: false, "Amount");
		_amount.rectTransform.FillParent(90f, 0f, 12f);
		DeviceUI.Shadow(_amount, 1.5f);
	}

	private void OnMoney(long delta, string memo)
	{
		if (delta == 0L)
		{
			return;
		}
		bool flag = delta > 0;
		Color color = (flag ? HUDTheme.Heal : HUDTheme.Hot);
		string text = HUDWallet.Format(delta);
		if (flag)
		{
			text = "+" + text;
		}
		if (!string.IsNullOrEmpty(memo))
		{
			string text2 = memo.Trim().ToUpperInvariant();
			if (text2.Length > 22)
			{
				text2 = text2.Substring(0, 21) + "…";
			}
			text = text + "   <color=#" + HUDTheme.Hex(HUDTheme.TextMain) + ">" + text2 + "</color>";
		}
		Text text3 = DeviceUI.Text(_wallet, text, DeviceFonts.BodyBold, 17, color, TextAnchor.MiddleRight, wrap: false, "Delta");
		text3.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(420f, 22f));
		DeviceUI.Shadow(text3, 1.5f);
		_deltas.Insert(0, (text3, 0f));
		while (_deltas.Count > 4)
		{
			UnityEngine.Object.Destroy(_deltas[_deltas.Count - 1].text.gameObject);
			_deltas.RemoveAt(_deltas.Count - 1);
		}
		_flashT = 1f;
		_flashColor = color;
		HUDAudio.Play(HUDAudio.UIClick, 0.35f, flag ? 1.5f : 0.8f);
	}

	private void OnFeed(string title, string detail, Color color)
	{
		RectTransform rectTransform = HUDTheme.Rect("Entry", _feed).Place(Vector2.one, Vector2.one, new Vector2(340f, 0f), new Vector2(300f, 38f));
		Entry item = new Entry
		{
			rt = rectTransform,
			group = rectTransform.gameObject.AddComponent<CanvasGroup>()
		};
		HUDTheme.Img("Bg", rectTransform, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.94f)).rectTransform.Fill();
		HUDTheme.Img("Bar", rectTransform, null, color).rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(3f, 38f));
		DeviceUI.Text(rectTransform, DeviceUI.Track((title ?? "").ToUpperInvariant()), DeviceFonts.Display, 11, Color.Lerp(color, Color.white, 0.2f), TextAnchor.UpperRight, wrap: false, "Title").rectTransform.FillParent(10f, 4f, 12f);
		DeviceUI.Text(rectTransform, detail ?? "", DeviceFonts.BodyBold, 15, HUDTheme.TextMain, TextAnchor.LowerRight, wrap: false, "Detail").rectTransform.FillParent(10f, 0f, 12f, 3f);
		_entries.Insert(0, item);
		while (_entries.Count > 5)
		{
			UnityEngine.Object.Destroy(_entries[_entries.Count - 1].rt.gameObject);
			_entries.RemoveAt(_entries.Count - 1);
		}
	}

	private void Update()
	{
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		long? num = null;
		try
		{
			num = HUDWallet.Balance?.Invoke();
		}
		catch (Exception)
		{
			num = null;
		}
		_walletGroup.alpha = Mathf.MoveTowards(_walletGroup.alpha, num.HasValue ? 1f : 0f, unscaledDeltaTime * 4f);
		if (num.HasValue)
		{
			if (!_known)
			{
				_shown = num.Value;
				_known = true;
			}
			_target = num.Value;
			double num2 = (double)_target - _shown;
			_shown = ((Math.Abs(num2) < 1.0) ? ((double)_target) : (_shown + num2 * (double)Mathf.Clamp01(unscaledDeltaTime * 6f)));
			_amount.text = HUDWallet.Format((long)Math.Round(_shown));
		}
		_flashT = Mathf.MoveTowards(_flashT, 0f, unscaledDeltaTime * 1.6f);
		_flash.color = _flashColor.WithAlpha(_flashT * 0.07f);
		_amount.color = Color.Lerp(Color.white, _flashColor, _flashT * 0.8f);
		_bar.color = Color.Lerp(HUDTheme.Heal, _flashColor, _flashT);
		for (int num3 = _deltas.Count - 1; num3 >= 0; num3--)
		{
			(Text text, float age) tuple = _deltas[num3];
			Text item = tuple.text;
			float item2 = tuple.age;
			item2 += unscaledDeltaTime;
			if (item2 > 2.6f || item == null)
			{
				if (item != null)
				{
					UnityEngine.Object.Destroy(item.gameObject);
				}
				_deltas.RemoveAt(num3);
			}
			else
			{
				_deltas[num3] = (item, item2);
				float num4 = Mathf.SmoothStep(0f, 1f, item2 / 2.6f) * 26f;
				Vector2 b = new Vector2(-10f - num4, (float)(-num3) * 22f);
				item.rectTransform.anchoredPosition = Vector2.Lerp(item.rectTransform.anchoredPosition, b, unscaledDeltaTime * 12f);
				Color color = item.color;
				color.a = Mathf.Clamp01(item2 / 0.12f) * Mathf.Clamp01((2.6f - item2) / 0.6f);
				item.color = color;
			}
		}
		for (int num5 = _entries.Count - 1; num5 >= 0; num5--)
		{
			Entry entry = _entries[num5];
			entry.age += unscaledDeltaTime;
			if (entry.age > 6f || entry.rt == null)
			{
				if (entry.rt != null)
				{
					UnityEngine.Object.Destroy(entry.rt.gameObject);
				}
				_entries.RemoveAt(num5);
			}
			else
			{
				Vector2 vector = new Vector2(0f, (float)(-num5) * 43f);
				Vector2 anchoredPosition = entry.rt.anchoredPosition;
				entry.rt.anchoredPosition = new Vector2(Mathf.Lerp(anchoredPosition.x, vector.x, unscaledDeltaTime * 14f), Mathf.Lerp(anchoredPosition.y, vector.y, unscaledDeltaTime * 10f));
				entry.group.alpha = Mathf.Clamp01(entry.age / 0.15f) * Mathf.Clamp01((6f - entry.age) / 0.7f);
			}
		}
	}
}
