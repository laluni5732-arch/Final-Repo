using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts;

public class SlotMachine : CityInteractable
{
	public string facilityId;

	private Text _screen;

	private float _next;

	private static readonly string[] Idle = new string[5] { "7  7  7", "BAR BAR BAR", "JACKPOT", "PLAY ME", "$  $  $" };

	private static readonly Color Gold = new Color(1f, 0.8f, 0.3f);

	public override string Prompt => "Play slots (" + Bank.Format(100L) + "+)";

	public static SlotMachine Create(Transform parent, Vector3 face, Quaternion facing, string facilityId)
	{
		GameObject gameObject = new GameObject("Slot Machine");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(face, facing);
		BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
		boxCollider.isTrigger = true;
		boxCollider.center = new Vector3(0f, 0.95f, 0.05f);
		boxCollider.size = new Vector3(0.85f, 1.7f, 0.25f);
		SlotMachine slotMachine = gameObject.AddComponent<SlotMachine>();
		slotMachine.facilityId = facilityId;
		GameObject obj = new GameObject("Screen", typeof(RectTransform));
		obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
		obj.transform.localPosition = new Vector3(0f, 1.15f, 0.025f);
		obj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
		RectTransform rectTransform = (RectTransform)obj.transform;
		rectTransform.sizeDelta = new Vector2(560f, 300f);
		rectTransform.localScale = Vector3.one * 0.001f;
		obj.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
		obj.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
		slotMachine._screen = DeviceUI.Text(rectTransform, Idle[Mathf.Abs(face.GetHashCode()) % Idle.Length], DeviceFonts.Heavy, 64, Gold, TextAnchor.MiddleCenter);
		slotMachine._screen.rectTransform.FillParent();
		slotMachine._next = Random.Range(1f, 4f);
		return slotMachine;
	}

	private void Update()
	{
		if (!(_screen == null) && !(Time.time < _next))
		{
			_next = Time.time + Random.Range(2.5f, 6f);
			_screen.text = Idle[Random.Range(0, Idle.Length)];
			_screen.color = Color.HSVToRGB(Random.Range(0f, 1f), 0.55f, 1f);
		}
	}

	public override void Interact()
	{
		if (!OverlayWindow.IsOpen && !NpcDialog.Busy && Time.frameCount - OverlayWindow.LastClosedFrame > 1)
		{
			if (NetAccounts.Current == null)
			{
				HUDAudio.Play(HUDAudio.Deny);
				HUDMessages.Show("Sign in to your bank (phone or laptop) to play.", HUDTheme.Hot);
			}
			else
			{
				Facility facility = CityFacilities.Find(facilityId);
				CasinoWindow.Show(CasinoGame.Slots, (facility != null) ? facility.name : "Casino", Gold);
			}
		}
	}
}
