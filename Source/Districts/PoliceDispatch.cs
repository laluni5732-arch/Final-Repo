using System;
using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts;

public static class PoliceDispatch
{
	public static float Cooldown = 120f;

	public static float OfficerDamage = 8f;

	public static readonly Color Blue = new Color(0.38f, 0.58f, 1f);

	private static PoliceBackupCall _call;

	private static float _readyAt;

	private static int _unitSerial;

	private static readonly List<(DateTime at, string text, bool alert)> _log = new List<(DateTime, string, bool)>();

	public static BackupPhase Phase
	{
		get
		{
			if (!(_call != null))
			{
				return BackupPhase.None;
			}
			return _call.Phase;
		}
	}

	public static bool Active => _call != null;

	public static PoliceBackupCall Call => _call;

	public static float CooldownLeft => Mathf.Max(0f, _readyAt - Time.time);

	public static IReadOnlyList<(DateTime at, string text, bool alert)> Log => _log;

	public static int LogVersion { get; private set; }

	public static event Action Changed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_call = null;
		_readyAt = 0f;
		_unitSerial = 0;
		_log.Clear();
		LogVersion = 0;
		PoliceDispatch.Changed = null;
	}

	public static bool CanRequest(out string why)
	{
		CityPlayerController active = CityPlayerController.Active;
		if (active == null)
		{
			why = "No signal. Dispatch can't locate you.";
			return false;
		}
		PlayerHealth component = active.GetComponent<PlayerHealth>();
		if (component != null && !component.IsAlive)
		{
			why = "You're down. The EMTs are on their way.";
			return false;
		}
		if (_call != null)
		{
			why = _call.Unit + " is already assigned to you.";
			return false;
		}
		if (CooldownLeft > 0f)
		{
			why = "All units are busy. Try again in " + Clock(CooldownLeft) + ".";
			return false;
		}
		why = "";
		return true;
	}

	public static bool RequestBackup(out string message)
	{
		if (!CanRequest(out message))
		{
			return false;
		}
		CityPlayerController active = CityPlayerController.Active;
		_unitSerial++;
		string text = "Unit " + (2 + (_unitSerial * 7 + UnityEngine.Random.Range(0, 5)) % 46);
		string text2 = (CityZones.HasLayout ? CityZones.DefinitionAt(active.transform.position).displayName : "your location");
		_call = PoliceBackupCall.Begin(text, active.transform.position);
		Radio("Dispatch: hunter requesting backup in " + text2 + ". " + text + ", respond code 3.");
		message = text + " is responding.";
		return true;
	}

	public static void Cancel()
	{
		if (_call != null)
		{
			_call.Dismiss("Call cancelled by the hunter.");
		}
	}

	internal static void Radio(string text, bool alert = false, bool hud = true)
	{
		_log.Add((DateTime.Now, text, alert));
		while (_log.Count > 40)
		{
			_log.RemoveAt(0);
		}
		LogVersion++;
		if (hud)
		{
			HUDMessages.Show(text, alert ? HUDTheme.Hot : Blue);
		}
		PoliceDispatch.Changed?.Invoke();
	}

	internal static void Notify()
	{
		PoliceDispatch.Changed?.Invoke();
	}

	internal static void Ended(PoliceBackupCall c, bool arrived)
	{
		if (!(_call != c))
		{
			_call = null;
			_readyAt = Time.time + (arrived ? Cooldown : Mathf.Min(Cooldown, 20f));
			PoliceDispatch.Changed?.Invoke();
		}
	}

	public static string Clock(float seconds)
	{
		int num = Mathf.CeilToInt(seconds);
		if (num < 60)
		{
			return num + "s";
		}
		return $"{num / 60}:{num % 60:00}";
	}
}
