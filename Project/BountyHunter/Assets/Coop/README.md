# Co-op (Steam friends + LAN)

Friends join **your** world with **their own** hunter: the inventory, health, money and HSC account from their own
save. Joining puts them in **your game**: your game runs every bounty, and contracts are shared by the whole crew.
Everything they do keeps saving to their own save, so they take it home when they leave.
Namespace `Coop`, built in code like the rest of the game.

## Playing together
- **Esc ▸ INVITE FRIENDS** opens the Social tab on your Steam friends. Press **INVITE** next to a friend: your world
  opens (a friends-only Steam lobby) and they get a Steam invite. When they accept it with the game running they load
  straight into your world, next to you.
- Friends already in the game show **JOIN** next to their name. Steam's own "Join Game" on a friend also works.
- **Esc ▸ SOCIAL**:
  - **FRIENDS**: Steam friends (who's in the game shows **JOIN**), plus *Recent hunters* (people you played with,
    saved on your HSC account).
  - **YOUR WORLD**: who's here (name, Steam name), open / close your world, kick (host), leave (guest).
  - Your HSC ID is your Steam ID, so there's no separate ID card: `NetAccounts.SignIn()` signs you in from Steam.
  - **DIRECT CONNECT**: host / join by address over your home network, or two copies of the game on one PC.
- **Enter** opens chat; Enter sends, Esc cancels. Joins and leaves show up there too.
- Up to 4 hunters (`CoopSession.MaxPlayers`). While anyone else is connected, the pause menu doesn't stop time.

## What's shared
- Players: position, looking direction, held item, reloading / using an item, flashlight, shots (tracers + sound),
  down / alive. Other players appear as their character with a name tag showing their HSC handle and character,
  holding their actual item in their hands (the arms grip it, the upper body aims where they look) and you see
  them fire (recoil, slide / pump, tracers from the muzzle), swing a blade, change magazines, load shells, inject
  a stim or use a med case.
- Bounties run on the host's game (AI and abilities) and fight **every** hunter in the world: they go after the
  closest one, or whoever is shooting them. Everyone else sees a copy: its movement, attack moves, ability call-outs
  and effects (shockwaves, flashes, shields, acid globs) are replayed, and their hits are sent to the host.
  Acid globs are replayed as real projectiles, so each player dodges (or gets hit by) them in their own game.
- The city is the same for everyone (same seed); what happens in it is shared, see *Shared world* below.
- Not shared: bank transfers between players.

## Shared world
The host's game is the authority for the world (`CoopWorld`), so world actions happen for everyone:
- **Elevator**: a guest's button press is sent to the host's elevator; everyone rides the same car and sees the
  same doors, lit buttons and floor display. The door sensor reopens the doors for any player in the doorway.
- **Doors**: automatic sliding doors open for any player walking up to them.
- **Traffic lights** run on one world clock the host keeps everyone on, so the lights are the same for all.
- **Road traffic**: the host's traffic is the real one. Guests run the same simulation and the host sends the cars
  near each guest continuously (lane, position, speed, turns and lane changes), so cars line up in both games.
  Cars brake for every player standing in the road, not just the host.
- **Cars**: E on a car asks the host; the host gives each car to one driver at a time (a guest's request shows
  "..." until the host answers). Whoever drives a car (or knocked one loose by ramming it) simulates it and the
  others see it move, with lights and brake lights. Cars left alone rejoin the traffic once nobody is near
  (the host decides). When a guest leaves, the host takes over their parked cars. Joining someone's world
  puts your own stolen cars back into the traffic; leaving keeps the cars where they were.
- **Passengers**: E on a car someone else drives asks the host for a seat; the host hands out the passenger seats
  (front first), so two players never get the same one. Everyone sees who sits where: bodies in the seats, the
  driver's hands on the steering wheel. If the driver gets out, a passenger can slide over (C) and the host gives
  them the wheel.
- **Traffic drivers** are drawn by each game on its own, but a driver shot dead at the wheel is shared (message 42,
  `DriverKilled`, protocol 12): everyone sees that car's driver slumped over the wheel instead of running off, and
  the shooter's game rolls the car on. A car that comes near you later with a dead driver gets one too.
- **Dropped items** (Q): everyone sees them, and the host decides who picks each one up, so an
  item can only be taken once.
- A guest who joins gets a snapshot of the world first (clock, elevator, cars out of the traffic, items lying
  around), then live updates.

## Joining puts you in the host's world (protocol 13)
- **Their story is yours while you're there.** A guest's game shows the host's current story mission (its door at the
  host's hospital / hotel, the tracker, the red waypoint) instead of its own. Only the host's game gets the mission
  calls and moves the story on; it sends where it is (message 43, `StoryProgress`) when it changes and when someone
  joins. Do the mission together: the host goes in and the crew follows (or joins at the CREW beacon), or a guest goes
  in with the host right at the door (the host follows them in). The finale is always the host's to start.
  Everyone inside gets the mission's full rewards.
- **Their contracts are yours, yours wait at home.** The guest's own open contracts, the bounty they tracked and where
  their downed bounties' bodies lie are set aside on their HSC account (`NetAccount.awayFromHome` / `home*`, saved in
  the accounts file) and come off the ledger; their targets and bodies leave the game.
- **Leaving** (or the host closing their world, or losing the connection): the guest's own story mission and their
  own contracts come back exactly as they were before joining (targets respawn, bodies lie where they were). Saves
  made while visiting already write the guest's own story (`StoryState.Borrowed` / `HomeMission*`), and a game that
  closes mid-visit puts the contracts back at the next sign-in.
- **What you keep**: everything that's your character's, earned or bought in either world: money (bank, debt,
  loans), XP and levels, guns, items, memory chips, cars, houses.
- **Districts**: one any hunter in the session may enter is open to the whole crew (`CityZones.CrewLevel` /
  `AccessLevel`), so a guest can follow the host's missions into the Slums or the Rich district. HSC gigs still
  go by your own level. Back home, the locks are your own again (the zone guard walks you out of a locked district).
- Code: `CoopMissions` (StoryProgress, `LeadCheck`), `StoryMissions.FollowHostStory` / `ReturnToOwnStory` /
  `CrewStory`, `BountyManager.StashHome` / `RestoreHome`.

## Crew contracts
- Whoever accepts a contract in a shared world (host or guest), it's on **every** hunter's HSC ledger. A guest's
  ACCEPT is sent to the host, whose game spawns the target for everyone.
- When a guest joins, the host's open contracts land on their ledger; the guest's own wait at home (see above).
- When the target dies its **body** stays in the world, shared (`CoopBodies`, messages 40-41): one hunter carries it at a
  time (a guest asks the host, who decides; the host's own grabs are decided on the spot). Everyone sees it on that
  hunter's shoulder, in the trunk of the car it was put in, or across a rider's back. A hunter who leaves with it drops
  it where they were. When **anyone** turns it in at a police desk, every hunter on the contract is paid the **full
  reward** into their own bank and the body leaves every game.
- ABANDON calls a crew contract off for everyone.
- Leaving the world: your own contracts are back as they were before you joined (their targets respawn at solo
  strength); the friend's world's contracts stay in their world, and what they paid you stays in your bank.
- Code: `BountyManager.Role` (Solo / Host / Guest), `CrewRequest` (guest → host), `CrewBroadcast` (host → guests).

## Bosses scale with the crew
Every hunter in the lobby after the first makes bosses tougher. Solo is always normal strength. Defaults, per extra
hunter: **+75% health**, **+20% damage**, attacks and abilities **~15% more often**, **+5% speed**:

| Hunters | Health | Damage | Cooldowns |
|---|---|---|---|
| 1 | 1x | 1x | 1x |
| 2 | 1.75x | 1.2x | 0.87x |
| 3 | 2.5x | 1.4x | 0.77x |
| 4 | 3.25x | 1.6x | 0.69x |

Tune it per bounty on its `BountyDefinition` (**Co-op scaling** section). Bosses rescale live when someone joins or
leaves mid-fight, keeping the same fraction of health. The boss bar shows `CREW OF N  1.75X`.

## Steam setup (testing)
- Uses **Steamworks.NET** (Packages/manifest.json) and Steam's free developer test App ID **480** ("Spacewar").
  `steam_appid.txt` (project folder) holds it for the editor; builds get a copy next to the .exe automatically.
- Steam must be running and signed in. While you play, friends see you "playing Spacewar".
- Steam can't connect a PC to itself: to test alone, use **DIRECT CONNECT** with two copies of the game.
  To test over Steam you need a friend (another Steam account on another PC) running the same build.
- With App ID 480, accepting an invite while the game *isn't* running starts Spacewar instead of this game,
  so friends should start the game first, then accept. This goes away with your own App ID.
- The Steam overlay (Shift+Tab, Steam's invite window) doesn't work in the Unity editor; the in-game Social tab does
  the same job.

## Your own App ID
After Steam Direct gives you an App ID: set `SteamService.AppId`, change `steam_appid.txt`, and in Steamworks set up
rich presence if you want custom status text.

## Your own player model
Put a humanoid character prefab (e.g. a Mixamo FBX set to Humanoid) at `Assets/Coop/Resources/Coop/PlayerModel`
and other players show up as that model (walk animation is procedural, like the bounties). Otherwise they're a
hunter built from shapes in their player colour.

## Code map
- `CoopSession`: hosting / joining, message protocol, player + bounty syncing, chat, kick, recent hunters.
- `CoopWorld`: the shared world (elevators, world clock, traffic, cars, dropped items) through the city's
  `CityNet` hooks.
- `CoopBodies`: bounty bodies (who carries each, where it is: shoulder, trunk, bike, ground).
- `SteamService`: Steam start-up, friends, lobbies, invites, rich presence (shares your HSC ID), avatars.
- `SteamTransport` / `DirectTransport`: Steam P2P (relayed, no port forwarding) / TCP for LAN.
- `RemotePlayer`: other players' avatars (also an `IBountyHunter`, so the host's bounties can fight them).
  `CoopChat`: chat. `SocialPanel`: the Social tab.
- Hooks it uses elsewhere: `PauseMenu.Building`, `BountyTarget.CreateRemote` / `RemoteDamage` / `Animated` /
  `Announced`, `BountyFX.Emitted` / `Replay`, `BountyHunters` (party size, other players), `BountyManager` crew API,
  `HeldItemController.TracerDrawn`, `GameFlow.LeavingGame`, `CityNet` (elevator presses, car requests, other
  players for doors / traffic), `CityElevator` net state, `CityTrafficSystem.ReadNet` / `ApplyNet`,
  `CityVehicles.SetOwner`, `ItemPickup.Dropped` / `NetworkTake`.
- Protocol version 12: everyone needs the same build.
