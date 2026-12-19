using Characters;
using Devices;
using GameMenu;
using Progression;

namespace Coop;

public struct CoopProfile
{
	public string handle;

	public string hscId;

	public string accountNumber;

	public long memberSince;

	public int bountiesClaimed;

	public string steamName;

	public ulong steamId;

	public string character;

	public int level;

	public bool SignedIn => !string.IsNullOrEmpty(hscId);

	public string DisplayName
	{
		get
		{
			if (string.IsNullOrEmpty(handle))
			{
				if (string.IsNullOrEmpty(steamName))
				{
					return "Unknown hunter";
				}
				return steamName;
			}
			return handle;
		}
	}

	public string IdLabel
	{
		get
		{
			if (!SignedIn)
			{
				return "no HSC ID";
			}
			return "HSC ID " + hscId;
		}
	}

	public void Write(NetWriter w)
	{
		w.String(handle).String(hscId).String(accountNumber)
			.ULong((ulong)memberSince)
			.Int(bountiesClaimed)
			.String(steamName)
			.ULong(steamId)
			.String(character)
			.Int(level);
	}

	public static CoopProfile Read(NetReader r)
	{
		return new CoopProfile
		{
			handle = r.String(),
			hscId = r.String(),
			accountNumber = r.String(),
			memberSince = (long)r.ULong(),
			bountiesClaimed = r.Int(),
			steamName = r.String(),
			steamId = r.ULong(),
			character = r.String(),
			level = r.Int()
		};
	}

	public static CoopProfile Local()
	{
		NetAccount current = NetAccounts.Current;
		return new CoopProfile
		{
			handle = (current?.displayName ?? ""),
			hscId = (current?.username ?? ""),
			accountNumber = (current?.accountNumber ?? ""),
			memberSince = (current?.created ?? 0),
			bountiesClaimed = (current?.bountiesClaimed ?? 0),
			steamName = (SteamService.Ready ? SteamService.MyName : ""),
			steamId = SteamService.MySteamId,
			character = LocalCharacter(),
			level = PlayerProgress.Level
		};
	}

	private static string LocalCharacter()
	{
		PlayerCharacter local = PlayerCharacter.Local;
		if (!(local != null) || !(local.Definition != null))
		{
			return SaveSystem.Peek()?.character ?? "";
		}
		return local.Definition.Id;
	}
}
