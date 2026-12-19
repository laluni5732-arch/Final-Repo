using System;
using System.Collections.Generic;
using Devices;
using GameHUD;
using UnityEngine;

namespace Coop
{
    /// <summary>
    /// Who a player is: their HSC identity plus their Steam name. Their HSC ID is their Steam ID (the account signs
    /// itself in; see <see cref="NetAccounts.SignIn"/>).
    /// </summary>
    public struct CoopProfile
    {
        /// <summary>HSC hunter handle (display name).</summary>
        public string handle;
        /// <summary>HSC ID: the player's Steam ID (or an offline ID without Steam).</summary>
        public string hscId;
        /// <summary>VaultLine bank account number.</summary>
        public string accountNumber;
        public long memberSince;
        public int bountiesClaimed;
        public string steamName;
        public ulong steamId;
        /// <summary>The character they play this run (Characters.CharacterDefinition id): others see that model.</summary>
        public string character;
        /// <summary>Their hunter level (protocol 9): the bosses your game runs hit them as hard as their level says.</summary>
        public int level;

        public bool SignedIn => !string.IsNullOrEmpty(hscId);
        public string DisplayName => !string.IsNullOrEmpty(handle) ? handle : !string.IsNullOrEmpty(steamName) ? steamName : "Unknown hunter";
        public string IdLabel => SignedIn ? "HSC ID " + hscId : "no HSC ID";

        public void Write(NetWriter w)
        {
            w.String(handle).String(hscId).String(accountNumber).ULong((ulong)memberSince).Int(bountiesClaimed).String(steamName).ULong(steamId).String(character).Int(level);
        }

        public static CoopProfile Read(NetReader r) => new CoopProfile
        {
            handle = r.String(),
            hscId = r.String(),
            accountNumber = r.String(),
            memberSince = (long)r.ULong(),
            bountiesClaimed = r.Int(),
            steamName = r.String(),
            steamId = r.ULong(),
            character = r.String(),
            level = r.Int(),
        };

        /// <summary>This player's profile, from the signed-in HSC account and Steam.</summary>
        public static CoopProfile Local()
        {
            var acc = NetAccounts.Current;
            return new CoopProfile
            {
                handle = acc?.displayName ?? "",
                hscId = acc?.username ?? "",
                accountNumber = acc?.accountNumber ?? "",
                memberSince = acc?.created ?? 0,
                bountiesClaimed = acc?.bountiesClaimed ?? 0,
                steamName = SteamService.Ready ? SteamService.MyName : "",   // never fall back to the PC's user name
                steamId = SteamService.MySteamId,
                character = LocalCharacter(),
                level = Progression.PlayerProgress.Level,
            };
        }

        static string LocalCharacter()
        {
            var pc = Characters.PlayerCharacter.Local;
            if (pc != null && pc.Definition != null) return pc.Definition.Id;
            return GameMenu.SaveSystem.Peek()?.character ?? "";   // still in the menu: the character of the save we'll load
        }
    }

    /// <summary>Someone in the shared world (including you).</summary>
    public sealed class CoopPlayer
    {
        public byte id;
        /// <summary>Transport peer (host side only).</summary>
        public ulong peer;
        public CoopProfile profile;
        public bool isLocal;
        public bool isHost;
        public RemotePlayer avatar;

        public bool hasState;
        public Vector3 position;
        public float yaw, pitch, speed;
        public byte flags;
        /// <summary>More state (protocol 7): <see cref="Flag2Downed"/>, <see cref="Flag2Emts"/>.</summary>
        public byte flags2;
        public string heldItem = "", heldName = "";
        public Color heldColor = Color.white;
        public byte heldKind;
        public float joinedAt;
        /// <summary>
        /// Where they are (protocol 9): 0 = the city streets, otherwise the token of the story arena they're in. Players
        /// only see, fight beside and revive the ones in the same place (see <see cref="Bounties.BountyHunters.LocalSpace"/>).
        /// </summary>
        public int space;

        public const byte FlagAlive = 1, FlagFlashlight = 2, FlagAway = 4, FlagPaused = 8, FlagHidden = 16, FlagDriving = 32, FlagReloading = 64, FlagUsing = 128;

        public const byte Flag2Downed = 1, Flag2Emts = 2;

        public bool Alive => (flags & FlagAlive) != 0;
        /// <summary>Down and waiting for a crewmate to revive them.</summary>
        public bool Downed => !Alive && (flags2 & Flag2Downed) != 0 && (flags2 & Flag2Emts) == 0;
        public Color Color => PlayerColors[id % PlayerColors.Length];

        public static readonly Color[] PlayerColors =
        {
            HUDTheme.Accent,                         // host: neon cyan
            HUDTheme.Hot,                            // hot pink
            HUDTheme.Warn,                           // amber
            new Color(0.45f, 1f, 0.5f),              // green
            new Color(0.7f, 0.5f, 1f),               // violet
            new Color(1f, 0.55f, 0.25f),             // orange
            new Color(0.35f, 0.6f, 1f),              // blue
            new Color(0.95f, 0.95f, 0.95f),          // white
        };
    }

    /// <summary>A hunter you've played with, remembered on your HSC account.</summary>
    [Serializable]
    public class RecentHunter
    {
        public string hscId, handle, steamName;
        public ulong steamId;
        public long lastSeen;
    }

    /// <summary>"Recent hunters" list stored on the signed-in HSC account (so it follows the account, not the PC user).</summary>
    public static class RecentHunters
    {
        const string Key = "coop.recent";
        const int Max = 24;

        [Serializable]
        class Store { public List<RecentHunter> items = new List<RecentHunter>(); }

        public static List<RecentHunter> Load()
        {
            var acc = NetAccounts.Current;
            if (acc == null) return new List<RecentHunter>();
            try
            {
                var json = acc.Get(Key);
                var s = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Store>(json);
                return s?.items ?? new List<RecentHunter>();
            }
            catch { return new List<RecentHunter>(); }
        }

        public static void Remember(CoopProfile p)
        {
            var acc = NetAccounts.Current;
            if (acc == null || (!p.SignedIn && p.steamId == 0)) return;
            var list = Load();
            list.RemoveAll(h => (p.SignedIn && h.hscId == p.hscId) || (p.steamId != 0 && h.steamId == p.steamId));
            list.Insert(0, new RecentHunter { hscId = p.hscId, handle = p.DisplayName, steamName = p.steamName, steamId = p.steamId, lastSeen = DateTime.Now.Ticks });
            if (list.Count > Max) list.RemoveRange(Max, list.Count - Max);
            acc.Set(Key, JsonUtility.ToJson(new Store { items = list }));
            NetAccounts.MarkChanged();
        }
    }
}
