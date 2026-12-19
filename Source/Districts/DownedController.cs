using System;
using System.Collections.Generic;
using Coop;
using CyberpunkCity;
using Devices;
using GameHUD;
using Progression;
using UnityEngine;
using UnityEngine.UI;

namespace Districts;

[DefaultExecutionOrder(10000)]
public class DownedController : MonoBehaviour
{
	public const float BleedOut = 60f;

	public const float ReviveHold = 3f;

	public const float CallHold = 1.5f;

	public const float ReviveRange = 2.3f;

	private const float CrewHelpRange = 250f;

	private PlayerHealth _hp;

	private Vector3 _downPos;

	private float _downAt;

	private float _hold;

	private float _lowered;

	private bool _camSaved;

	private bool _restoringCam;

	private Vector3 _camPos;

	private Vector3 _riseFromPos;

	private Quaternion _camRot;

	private Quaternion _riseFromRot;

	private float _rising;

	private EmtCall _call;

	private Facility _hospital;

	private int _bed;

	private float _phaseT;

	private float _hospitalAt;

	private bool _inBed;

	private bool _gaveUp;

	private CoopPlayer _reviving;

	private float _reviveT;

	private readonly HashSet<byte> _knownDown = new HashSet<byte>();

	private Canvas _canvas;

	private CanvasGroup _group;

	private Image _vignette;

	private Image _bar;

	private Image _barBack;

	private Text _title;

	private Text _status;

	private Text _hint;

	private GUIStyle _style;

	private static readonly Color HospitalColor = new Color(1f, 0.35f, 0.35f);

	public DownPhase Phase { get; private set; }

	private void Awake()
	{
		Downed.Controller = this;
		BuildUI();
	}

	private void OnDestroy()
	{
		if (Downed.Controller == this)
		{
			Downed.Controller = null;
		}
		_call?.Dispose();
		if (_canvas != null)
		{
			UnityEngine.Object.Destroy(_canvas.gameObject);
		}
	}

	internal void GoDown(PlayerHealth hp)
	{
		CityPlayerDriver local = CityPlayerDriver.Local;
		if (local != null && local.InVehicle && local.gameObject == hp.gameObject)
		{
			local.Exit();
		}
		_hp = hp;
		_downPos = hp.transform.position;
		_downAt = Time.time;
		_hold = 0f;
		_inBed = false;
		SaveCamera();
		_lowered = 0f;
		_restoringCam = false;
		_rising = 0f;
		_gaveUp = false;
		bool num = CrewCanHelp();
		Phase = DownPhase.Waiting;
		_phaseT = 0f;
		HUDAudio.Play(HUDAudio.SegmentBreak, 1f, 0.6f);
		if (num)
		{
			HUDMessages.Show("You're down!  Hold on: a crewmate can get you back up.", HUDTheme.Hot);
		}
		else if (Downed.ArenaGiveUp == null)
		{
			HUDMessages.Show("You're down!  Calling the EMTs...", HUDTheme.Hot);
		}
		PlayerProgress.AddStat("times_downed", 1.0);
	}

	private static bool CrewCanHelp()
	{
		if (!CoopSession.IsMultiplayer)
		{
			return false;
		}
		foreach (CoopPlayer player in CoopSession.Players)
		{
			if (!player.isLocal && player.hasState && player.Alive && (player.flags & 4) == 0 && Downed.SamePlace(player) && (player.space != 0 || (player.position - LocalPlayer.Position).sqrMagnitude < 62500f))
			{
				return true;
			}
		}
		return false;
	}

	internal void RevivedBy(string by)
	{
		if ((Phase == DownPhase.Waiting || Phase == DownPhase.Emts) && !ScreenFade.Busy)
		{
			PlayerHealth playerHealth = ((_hp != null) ? _hp : LocalPlayer.Health);
			if (!(playerHealth == null) && !playerHealth.IsAlive)
			{
				playerHealth.Revive(playerHealth.Max * 0.35f);
				_call?.Dismiss();
				_call = null;
				Phase = DownPhase.None;
				_restoringCam = true;
				HUDAudio.Play(HUDAudio.HealSound);
				HUDMessages.Show(by + " got you back up!", HUDTheme.Heal);
			}
		}
	}

	private void CallEmts()
	{
		if (Phase != DownPhase.Waiting)
		{
			return;
		}
		if (Downed.ArenaGiveUp != null)
		{
			if (!_gaveUp)
			{
				_gaveUp = true;
				try
				{
					Downed.ArenaGiveUp();
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
			}
		}
		else
		{
			Phase = DownPhase.Emts;
			_phaseT = 0f;
			_hospital = CityFacilities.HospitalFor(_downPos);
			_call = new EmtCall(_downPos, (LocalPlayer.Go != null) ? LocalPlayer.Go.transform : null);
			string text = ((_hospital != null) ? _hospital.name : "the nearest hospital");
			HUDMessages.Show("EMTs dispatched from " + text + ".", HospitalColor);
		}
	}

	private void Update()
	{
		float deltaTime = Time.deltaTime;
		PlayerHealth health = LocalPlayer.Health;
		if (Phase != DownPhase.None && (health == null || (health.IsAlive && Phase != DownPhase.Hospital)))
		{
			_call?.Dismiss();
			_call = null;
			Phase = DownPhase.None;
			_restoringCam = true;
		}
		switch (Phase)
		{
		case DownPhase.Waiting:
		{
			_phaseT += deltaTime;
			bool flag = CrewCanHelp();
			bool flag2 = !CityPlayerController.UIWantsCursor && Keybinds.Held(GameAction.Interact);
			_hold = (flag2 ? (_hold + deltaTime) : 0f);
			if (_hold >= 1.5f || (!flag && _phaseT > 2.5f) || Time.time - _downAt > 60f)
			{
				CallEmts();
			}
			break;
		}
		case DownPhase.Emts:
			_phaseT += deltaTime;
			if (_call != null)
			{
				_call.Tick(deltaTime);
				if (_call.ReadyToCarry || _phaseT > 40f)
				{
					CarryOff();
				}
			}
			else if (_phaseT > 4f)
			{
				CarryOff();
			}
			break;
		case DownPhase.Hospital:
			_phaseT += deltaTime;
			if (_inBed && _phaseT > 3.2f)
			{
				GetUp();
			}
			else
			{
				if (!(Time.time - _hospitalAt > 25f) || ScreenFade.Busy)
				{
					break;
				}
				Debug.LogWarning("[Downed] The hospital wake-up stalled; getting the hunter up.");
				if (_inBed)
				{
					GetUp();
					break;
				}
				PlayerHealth health2 = LocalPlayer.Health;
				if (health2 != null && !health2.IsAlive)
				{
					health2.Revive(health2.Max * 0.6f);
				}
				Phase = DownPhase.None;
				_restoringCam = true;
			}
			break;
		}
		UpdateReviveOthers(deltaTime);
		UpdateUI();
	}

	private void CarryOff()
	{
		if (!ScreenFade.Busy)
		{
			Facility hosp = _hospital ?? CityFacilities.HospitalFor(_downPos);
			string caption = ((hosp != null) ? ("<size=20>EMTs rush you to</size>\n" + hosp.name.ToUpperInvariant()) : "<size=20>EMTs rush you to hospital</size>");
			Phase = DownPhase.Hospital;
			_hospitalAt = Time.time;
			_phaseT = -100f;
			ScreenFade.Run(1f, 1.8f, 1.4f, delegate
			{
				_call?.Dispose();
				_call = null;
				PutInBed(hosp);
			}, caption, delegate
			{
				_phaseT = 0f;
			});
		}
	}

	private void PutInBed(Facility hosp)
	{
		_hospital = hosp;
		GameObject go = LocalPlayer.Go;
		if (go == null)
		{
			return;
		}
		if (hosp == null || hosp.beds.Count == 0)
		{
			_inBed = false;
			PlayerHealth health = LocalPlayer.Health;
			if (health != null)
			{
				health.Revive(health.Max * 0.6f);
			}
			Phase = DownPhase.None;
			_restoringCam = true;
			return;
		}
		_bed = UnityEngine.Random.Range(0, hosp.beds.Count);
		Pose pose = hosp.beds[_bed];
		Pose pose2 = ((_bed < hosp.standSpots.Count) ? hosp.standSpots[_bed] : new Pose(pose.position + pose.rotation * Vector3.right * 1.1f - Vector3.up * 0.6f, pose.rotation));
		CharacterController component = go.GetComponent<CharacterController>();
		if (component != null)
		{
			component.enabled = false;
		}
		go.transform.SetPositionAndRotation(pose2.position, Quaternion.Euler(0f, pose2.rotation.eulerAngles.y, 0f));
		if (component != null)
		{
			component.enabled = true;
		}
		Transform transform = Camera();
		if (transform != null)
		{
			Vector3 vector = pose.rotation * Vector3.forward;
			Vector3 position = pose.position - vector * 0.72f + Vector3.up * 0.28f;
			transform.SetPositionAndRotation(position, Quaternion.LookRotation((vector * 0.9f + Vector3.up).normalized, vector));
		}
		_inBed = true;
		Downed.MarkWoke(hosp.id);
		Bill(hosp);
	}

	private void Bill(Facility hosp)
	{
		long hospitalBill = CityZones.Get(hosp.zone).hospitalBill;
		NetAccount current = NetAccounts.Current;
		long num = 0L;
		if (current != null && hospitalBill > 0)
		{
			num = Math.Min(hospitalBill, current.balance);
			if (num > 0 && Bank.TryWithdraw(current, num, "Hospital: EMT transport and treatment, " + hosp.name, out var _))
			{
				NetAccounts.MarkChanged();
			}
			else
			{
				num = 0L;
			}
		}
		HUDMessages.Show((num >= hospitalBill) ? ("Treated at " + hosp.name + ".  Bill: " + Bank.Format(hospitalBill)) : ((num > 0) ? ("Treated at " + hosp.name + ".  Bill " + Bank.Format(hospitalBill) + ": your account covered " + Bank.Format(num)) : ("Treated at " + hosp.name + ".  (No money in the account: the hospital wrote it off.)")), HospitalColor);
		PlayerProgress.AddStat("hospital_visits", 1.0);
	}

	private void GetUp()
	{
		_inBed = false;
		PlayerHealth health = LocalPlayer.Health;
		Facility hospital = _hospital;
		Transform transform = Camera();
		Vector3 position = ((transform != null) ? transform.position : Vector3.zero);
		Quaternion quaternion = ((transform != null) ? transform.rotation : Quaternion.identity);
		if (health != null && !health.IsAlive)
		{
			Pose pose = ((hospital != null && _bed < hospital.standSpots.Count) ? hospital.standSpots[_bed] : new Pose(health.transform.position, health.transform.rotation));
			health.ReviveAt(pose.position, Quaternion.Euler(0f, pose.rotation.eulerAngles.y, 0f), health.Max * 0.75f);
		}
		Phase = DownPhase.None;
		if (transform != null && transform.parent != null)
		{
			_riseFromPos = transform.parent.InverseTransformPoint(position);
			_riseFromRot = Quaternion.Inverse(transform.parent.rotation) * quaternion;
			_rising = 1f;
			transform.localPosition = _riseFromPos;
			transform.localRotation = _riseFromRot;
		}
		else
		{
			_restoringCam = true;
		}
		HUDMessages.Show("You're patched up.  The doctor wants a word.", HUDTheme.TextMain);
	}

	private Transform Camera()
	{
		GameObject go = LocalPlayer.Go;
		if (go == null)
		{
			return null;
		}
		CityPlayerController component = go.GetComponent<CityPlayerController>();
		if (!(component != null) || !(component.playerCamera != null))
		{
			return null;
		}
		return component.playerCamera.transform;
	}

	private void SaveCamera()
	{
		Transform transform = Camera();
		if (!(transform == null) && !_camSaved)
		{
			_camPos = transform.localPosition;
			_camRot = transform.localRotation;
			_camSaved = true;
		}
	}

	private void LateUpdate()
	{
		UpdateCamera(Time.deltaTime);
	}

	private void UpdateCamera(float dt)
	{
		Transform transform = Camera();
		if (transform == null || !_camSaved)
		{
			return;
		}
		if (Phase == DownPhase.Waiting || Phase == DownPhase.Emts)
		{
			_lowered = Mathf.MoveTowards(_lowered, 1f, dt * 1.4f);
			float t = Mathf.SmoothStep(0f, 1f, _lowered);
			float num = Mathf.Sin(Time.time * 0.7f) * 2.5f;
			transform.localPosition = Vector3.Lerp(_camPos, new Vector3(0.15f, 0.32f, 0f), t);
			transform.localRotation = Quaternion.Slerp(_camRot, Quaternion.Euler(-28f + num, 12f, 72f), t);
		}
		else if (_rising > 0f)
		{
			_rising = Mathf.Max(0f, _rising - dt / 1.3f);
			float t2 = Mathf.SmoothStep(0f, 1f, _rising);
			transform.localPosition = Vector3.Lerp(_camPos, _riseFromPos, t2);
			transform.localRotation = Quaternion.Slerp(Quaternion.identity, _riseFromRot, t2);
			if (_rising <= 0f)
			{
				transform.localPosition = _camPos;
				transform.localRotation = Quaternion.identity;
				_camSaved = false;
				_restoringCam = false;
				_lowered = 0f;
			}
		}
		else if (_restoringCam)
		{
			_lowered = Mathf.MoveTowards(_lowered, 0f, dt * 1.6f);
			float t3 = Mathf.SmoothStep(0f, 1f, _lowered);
			transform.localPosition = Vector3.Lerp(_camPos, new Vector3(0.15f, 0.32f, 0f), t3);
			transform.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(-28f, 12f, 72f), t3);
			if (_lowered <= 0f)
			{
				transform.localPosition = _camPos;
				_restoringCam = false;
				_camSaved = false;
			}
		}
	}

	private void UpdateReviveOthers(float dt)
	{
		if (!CoopSession.IsMultiplayer)
		{
			_reviving = null;
			_reviveT = 0f;
			_knownDown.Clear();
			return;
		}
		foreach (CoopPlayer player in CoopSession.Players)
		{
			if (!player.isLocal && Downed.SamePlace(player))
			{
				bool downed = player.Downed;
				if (downed && _knownDown.Add(player.id))
				{
					HUDMessages.Show(Name(player) + " is DOWN!  Get to them and hold " + Keybinds.Name(GameAction.Interact) + " to revive.", HUDTheme.Hot);
				}
				else if (!downed)
				{
					_knownDown.Remove(player.id);
				}
			}
		}
		GameObject go = LocalPlayer.Go;
		PlayerHealth health = LocalPlayer.Health;
		CoopPlayer coopPlayer = null;
		if (go != null && health != null && health.IsAlive && CityPlayerController.Active != null && !CityPlayerController.UIWantsCursor && CityPlayerDriver.LocalVehicle == null)
		{
			float num = 2.3f;
			foreach (CoopPlayer player2 in CoopSession.Players)
			{
				if (player2.isLocal || !player2.Downed || !player2.hasState || !Downed.SamePlace(player2))
				{
					continue;
				}
				Vector3 vector = player2.position - go.transform.position;
				if (!(Mathf.Abs(vector.y) > 1.6f))
				{
					vector.y = 0f;
					float magnitude = vector.magnitude;
					if (magnitude < num)
					{
						num = magnitude;
						coopPlayer = player2;
					}
				}
			}
		}
		if (coopPlayer != _reviving)
		{
			_reviving = coopPlayer;
			_reviveT = 0f;
		}
		if (_reviving == null)
		{
			return;
		}
		if (Keybinds.Held(GameAction.Interact))
		{
			_reviveT += dt;
			if (_reviveT >= 3f)
			{
				CoopSession.SendRevive(_reviving.id);
				HUDAudio.Play(HUDAudio.HealSound);
				HUDMessages.Show("You got " + Name(_reviving) + " back up!", HUDTheme.Heal);
				PlayerProgress.AddStat("crew_revives", 1.0);
				_knownDown.Remove(_reviving.id);
				_reviving.flags2 = 0;
				_reviving = null;
				_reviveT = 0f;
			}
		}
		else
		{
			_reviveT = Mathf.Max(0f, _reviveT - dt * 2f);
		}
	}

	private static string Name(CoopPlayer p)
	{
		if (p == null)
		{
			return "Your crewmate";
		}
		return p.profile.DisplayName;
	}

	private void BuildUI()
	{
		GameObject gameObject = new GameObject("Downed UI", typeof(RectTransform))
		{
			layer = 5
		};
		UnityEngine.Object.DontDestroyOnLoad(gameObject);
		_canvas = gameObject.AddComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = 40;
		CanvasScaler canvasScaler = gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
		canvasScaler.matchWidthOrHeight = 0.5f;
		_group = gameObject.AddComponent<CanvasGroup>();
		_group.alpha = 0f;
		_group.blocksRaycasts = false;
		_group.interactable = false;
		RectTransform parent = (RectTransform)gameObject.transform;
		_vignette = HUDTheme.Img("Vignette", parent, HUDTheme.Vignette, new Color(0.6f, 0f, 0.05f, 0.85f));
		_vignette.type = Image.Type.Simple;
		_vignette.rectTransform.Fill();
		DeviceUI.Img(parent, new Color(0.25f, 0f, 0.02f, 0.25f), null, "Tint").rectTransform.FillParent();
		_title = DeviceUI.Text(parent, "DOWN", DeviceFonts.Heavy, 70, HUDTheme.Hot, TextAnchor.MiddleCenter, wrap: false, "Title");
		_title.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 140f), new Vector2(1000f, 100f));
		DeviceUI.AddGlow(_title, HUDTheme.Hot, 0.8f);
		_status = DeviceUI.Text(parent, "", DeviceFonts.BodyBold, 28, HUDTheme.TextMain, TextAnchor.MiddleCenter, wrap: true, "Status");
		_status.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1100f, 70f));
		_hint = DeviceUI.Text(parent, "", DeviceFonts.Body, 22, HUDTheme.TextDim, TextAnchor.MiddleCenter, wrap: true, "Hint");
		_hint.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1100f, 40f));
		_barBack = DeviceUI.Img(parent, new Color(0f, 0f, 0f, 0.6f), null, "Bar Back");
		_barBack.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(420f, 8f));
		_bar = DeviceUI.Img(_barBack.rectTransform, HUDTheme.Hot, null, "Bar");
		_bar.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 8f));
	}

	private void UpdateUI()
	{
		if (_group == null)
		{
			return;
		}
		bool flag = Phase == DownPhase.Waiting || Phase == DownPhase.Emts;
		_group.alpha = Mathf.MoveTowards(_group.alpha, flag ? 1f : 0f, Time.unscaledDeltaTime * (flag ? 1.2f : 3f));
		if (!flag)
		{
			return;
		}
		string text = Keybinds.Name(GameAction.Interact);
		float num = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f);
		_vignette.color = new Color(0.6f, 0f, 0.05f, 0.7f + 0.2f * num);
		if (Phase == DownPhase.Waiting)
		{
			float f = Mathf.Max(0f, 60f - (Time.time - _downAt));
			bool flag2 = CrewCanHelp();
			_title.text = "DOWN";
			if (Downed.ArenaGiveUp != null)
			{
				_status.text = (flag2 ? $"Waiting for a crewmate to revive you  //  dragged out in {Mathf.CeilToInt(f)}s" : "You're being dragged out...");
				_hint.text = (flag2 ? ("Hold <b>" + text + "</b> to give up") : "");
			}
			else
			{
				_status.text = (flag2 ? $"Waiting for a crewmate to revive you  //  EMTs in {Mathf.CeilToInt(f)}s" : "Calling the EMTs...");
				_hint.text = (flag2 ? ("Hold <b>" + text + "</b> to call the EMTs now") : "");
			}
			SetBar(_hold / 1.5f, HUDTheme.Hot);
		}
		else
		{
			_title.text = "EMTs EN ROUTE";
			_status.text = ((_call != null) ? _call.Status : "Help is on the way.");
			_hint.text = ((CoopSession.IsMultiplayer && CrewCanHelp()) ? "A crewmate can still revive you until the EMTs get to you" : "");
			SetBar((_call != null) ? _call.Progress : 0f, new Color(1f, 0.35f, 0.35f));
		}
	}

	private void SetBar(float k, Color c)
	{
		k = Mathf.Clamp01(k);
		_barBack.enabled = k > 0.001f;
		_bar.enabled = k > 0.001f;
		_bar.color = c;
		_bar.rectTransform.sizeDelta = new Vector2(420f * k, 8f);
	}

	private void OnGUI()
	{
		if (!CoopSession.IsMultiplayer)
		{
			return;
		}
		Camera main = UnityEngine.Camera.main;
		if (main == null)
		{
			return;
		}
		if (_style == null)
		{
			_style = new GUIStyle(GUI.skin.label)
			{
				fontSize = 15,
				alignment = TextAnchor.MiddleCenter,
				fontStyle = FontStyle.Bold
			};
		}
		Vector3 position = LocalPlayer.Position;
		foreach (CoopPlayer player in CoopSession.Players)
		{
			if (!player.isLocal && player.Downed && player.hasState && Downed.SamePlace(player))
			{
				Vector3 vector = main.WorldToScreenPoint(player.position + Vector3.up * 0.8f);
				if (!(vector.z <= 0f))
				{
					float num = (float)Screen.height - vector.y;
					float num2 = Vector3.Distance(position, player.position);
					string text = $"+ {Name(player).ToUpperInvariant()}  DOWN  {num2:0}m";
					Rect position2 = new Rect(vector.x - 160f, num - 14f, 320f, 28f);
					GUI.color = Color.black;
					GUI.Label(new Rect(position2.x + 1f, position2.y + 1f, position2.width, position2.height), text, _style);
					GUI.color = new Color(1f, 0.3f, 0.35f, 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f));
					GUI.Label(position2, text, _style);
				}
			}
		}
		if (_reviving != null)
		{
			float num3 = (float)Screen.width * 0.5f;
			float num4 = (float)Screen.height * 0.5f + 60f;
			string text2 = "Hold [" + Keybinds.Name(GameAction.Interact) + "] to revive " + Name(_reviving);
			GUI.color = Color.black;
			GUI.Label(new Rect(num3 - 249f, num4 + 1f, 500f, 26f), text2, _style);
			GUI.color = HUDTheme.Heal;
			GUI.Label(new Rect(num3 - 250f, num4, 500f, 26f), text2, _style);
			GUI.color = new Color(0f, 0f, 0f, 0.6f);
			GUI.DrawTexture(new Rect(num3 - 150f, num4 + 30f, 300f, 8f), Texture2D.whiteTexture);
			GUI.color = HUDTheme.Heal;
			GUI.DrawTexture(new Rect(num3 - 150f, num4 + 30f, 300f * Mathf.Clamp01(_reviveT / 3f), 8f), Texture2D.whiteTexture);
		}
		GUI.color = Color.white;
	}
}
