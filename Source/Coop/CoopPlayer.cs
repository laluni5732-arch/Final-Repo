using GameHUD;
using UnityEngine;

namespace Coop;

public sealed class CoopPlayer
{
	public byte id;

	public ulong peer;

	public CoopProfile profile;

	public bool isLocal;

	public bool isHost;

	public RemotePlayer avatar;

	public bool hasState;

	public Vector3 position;

	public float yaw;

	public float pitch;

	public float speed;

	public byte flags;

	public byte flags2;

	public string heldItem = "";

	public string heldName = "";

	public Color heldColor = Color.white;

	public byte heldKind;

	public float joinedAt;

	public int space;

	public const byte FlagAlive = 1;

	public const byte FlagFlashlight = 2;

	public const byte FlagAway = 4;

	public const byte FlagPaused = 8;

	public const byte FlagHidden = 16;

	public const byte FlagDriving = 32;

	public const byte FlagReloading = 64;

	public const byte FlagUsing = 128;

	public const byte Flag2Downed = 1;

	public const byte Flag2Emts = 2;

	public static readonly Color[] PlayerColors = new Color[8]
	{
		HUDTheme.Accent,
		HUDTheme.Hot,
		HUDTheme.Warn,
		new Color(0.45f, 1f, 0.5f),
		new Color(0.7f, 0.5f, 1f),
		new Color(1f, 0.55f, 0.25f),
		new Color(0.35f, 0.6f, 1f),
		new Color(0.95f, 0.95f, 0.95f)
	};

	public bool Alive => (flags & 1) != 0;

	public bool Downed
	{
		get
		{
			if (!Alive && (flags2 & 1) != 0)
			{
				return (flags2 & 2) == 0;
			}
			return false;
		}
	}

	public Color Color => PlayerColors[id % PlayerColors.Length];
}
