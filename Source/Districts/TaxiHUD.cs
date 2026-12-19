using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts;

public class TaxiHUD : MonoBehaviour
{
	private CanvasGroup _group;

	private Text _line1;

	private Text _line2;

	private float _show;

	private float _next;

	private void Awake()
	{
		GameObject obj = new GameObject("Taxi HUD", typeof(RectTransform));
		obj.layer = 5;
		obj.transform.SetParent(base.transform, worldPositionStays: false);
		Canvas canvas = obj.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 8;
		CanvasScaler canvasScaler = obj.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.matchWidthOrHeight = 0.5f;
		UIAccess.MarkHud(canvasScaler);
		RectTransform rectTransform = DeviceUI.Rect((RectTransform)obj.transform, "Taxi Panel").Anchor(new Vector2(0f, 0.52f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(340f, 74f));
		_group = rectTransform.gameObject.AddComponent<CanvasGroup>();
		_group.alpha = 0f;
		_group.blocksRaycasts = false;
		HUDTheme.Img("Bg", rectTransform, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.92f)).rectTransform.Fill();
		DeviceUI.Img(rectTransform, new Color(1f, 0.82f, 0.18f), null, "Bar").rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, 74f));
		DeviceUI.Text(rectTransform, DeviceUI.Track("AUTOCAB"), DeviceFonts.Display, 10, new Color(1f, 0.82f, 0.18f), TextAnchor.UpperLeft, wrap: false, "Kicker").rectTransform.FillParent(16f, 9f, 12f);
		_line1 = DeviceUI.Text(rectTransform, "", DeviceFonts.BodyBold, 18, Color.white, TextAnchor.UpperLeft, wrap: false, "Line 1");
		_line1.rectTransform.FillParent(16f, 24f, 12f);
		_line2 = DeviceUI.Text(rectTransform, "", DeviceFonts.Body, 15, HUDTheme.TextMain, TextAnchor.UpperLeft, wrap: false, "Line 2");
		_line2.rectTransform.FillParent(16f, 48f, 12f);
	}

	private void Update()
	{
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		TaxiPhase phase = TaxiService.Phase;
		bool flag = phase != TaxiPhase.None && phase != TaxiPhase.Leaving && CityPlayerController.Active != null && !OverlayWindow.IsOpen;
		_show = Mathf.MoveTowards(_show, flag ? 1f : 0f, unscaledDeltaTime * 4f);
		_group.alpha = _show;
		if (flag && !(Time.unscaledTime < _next))
		{
			_next = Time.unscaledTime + 0.2f;
			float remainingMetres = TaxiService.RemainingMetres;
			string text = ((remainingMetres >= 1000f) ? ((remainingMetres / 1000f).ToString("0.0") + " km") : (Mathf.RoundToInt(remainingMetres / 10f) * 10 + " m"));
			string text2 = (TaxiService.FreeRide ? "Central Taxi Stand  (free ride)" : TaxiService.DestinationName);
			switch (phase)
			{
			case TaxiPhase.EnRoute:
				_line1.text = "Cab on its way  ·  " + text;
				_line2.text = "To " + text2;
				break;
			case TaxiPhase.Waiting:
				_line1.text = "Your cab is here";
				_line2.text = "Get in the back  ·  to " + text2;
				break;
			case TaxiPhase.Riding:
			{
				float num = remainingMetres / Mathf.Max(6f, 11.25f);
				_line1.text = text2;
				_line2.text = text + "  ·  ETA " + Mathf.FloorToInt(num / 60f) + ":" + Mathf.FloorToInt(num % 60f).ToString("00") + ((TaxiService.FarePaid > 0) ? ("  ·  paid " + Bank.Format(TaxiService.FarePaid)) : "");
				break;
			}
			case TaxiPhase.Arrived:
				_line1.text = "Arrived: " + text2;
				_line2.text = "Thanks for riding AUTOCAB";
				break;
			}
		}
	}
}
