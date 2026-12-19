# HSC Bounties

The **HSC (Human Systems Check)** bounty network: an app on the holo armband (**B**) and the laptop, styled after the HSC website,
plus the wanted targets that roam the city.

## How it plays

1. Open **HSC** on your armband (**B**) or the laptop (kitchen counter). There is no log-in: your HSC ID is your Steam ID
   (an offline ID when Steam isn't running), and you're signed in automatically.
   Contracts above your level show **LOCKED // LEVEL N** until you reach the bounty's recommended level.
2. **Wanted Board**: click a portrait for the rotating 3D scan, or the red bounty panel for the case file.
3. **Accept the contract**. The target appears on a street 70-240 m away, with a waypoint on your HUD.
   The armband's **Tracker** tab shows a heading-up radar with distance and direction.
4. Fight it. Each target has special abilities, a boss health bar and call-outs. Head hits deal double damage.
5. When it dies **the body stays where it fell** (a ragdoll that settles and never despawns while the contract is
   open). The HUD waypoint, minimap diamond and armband Tracker switch to the body (amber).
6. **Pick up the body**: look at it and press **Interact** (E / controller A). You crouch, heave it up and onto your
   shoulder (the camera dips; in first person you see it over your right shoulder, crewmates see it on yours).
   Carrying, you walk slower, can't sprint, jump low, and can't shoot or aim (hands full).
   **Put it down** with **Drop Item** (Q), or Interact with nothing else under the crosshair.
7. **Get it to a police station** (the waypoint switches to the nearest station while you have the body):
   - **on foot**, all the way;
   - **in a car's trunk**: Interact at the back of any car you can drive ("Put ...'s body in the trunk"); the lid
     swings up and it goes in. Getting into a car while carrying also stows it. Take it back out the same way. It
     stays in through driving and towing; if the car goes (garaged, despawned, destroyed) the body drops out there;
   - **on a motorbike**: get on while carrying and it's strapped across your back; you're carrying it again when you
     get off.
8. **Turn it in** at the police station's front desk: talk to the desk sergeant while carrying it, or put it down at
   the desk. The reward goes into your **VaultLine** bank account (Bank app). Repeatable warrants can be taken again.

The first time a bounty goes down (per save) a step-by-step guide card opens at the top of the screen
(`Runtime/Carry/FirstBountyGuide`, stat `tip-first-bounty`), with keyboard or controller prompts and the Neural OS
reading it out when the Tutorial Voice Guide is on.

Saving: where each downed bounty's body is goes on the account (`bounty-body:<id>` in the account's app data) on every
change and every few metres while it's carried, so a reload puts it back where it was last seen (lying, behind the car
it was in, or where you were carrying it). Proof tags still in inventories from older saves are taken at the desk too,
but kills don't drop them any more.

In co-op, contracts are **crew contracts** (everyone holds them, everyone gets paid when anyone turns the body in) and
bosses get tougher with every hunter in the world. A crew bounty's body is shared: one hunter carries it at a time (the
host decides), the others see it on that hunter's shoulder, in the car's trunk or on the bike (`Coop/CoopBodies`,
messages 40-41). See `Assets/Coop/README.md`. Each bounty's **Co-op scaling**
fields (health / damage / aggression / speed per extra hunter) tune how much.

## The two bounties

| | Warrok Kurniawan, "The Iron Bear" | Subject M-13, "The Mutant" |
|---|---|---|
| Reward / threat | $1,000,000 / Critical | $750,000 / High |
| Model | `Characters/Warrok W Kurniawan` | `Characters/Mutant` |
| Abilities | Ground Slam, Bull Charge, Iron Hide, Berserk | Pounce, Acid Spit, Regeneration, Frenzy |

Their data is in `Resources/Bounties/*.asset` (case story, stats, reward) and `Abilities/*.asset` (tuning).

## Adding a bounty with a new character

1. Make a folder `Assets/Bounties/Characters/<Name>/` and drop the character FBX in it. It's set up automatically:
   imported as a Humanoid (Generic if Unity can't map the skeleton), and embedded textures are extracted into a
   `Textures` folder next to it.
2. Select the model and run **Tools ▸ HSC Bounties ▸ New Bounty From Selected Model**. This creates a
   `BountyDefinition` in `Resources/Bounties`, and it's on the wanted board straight away.
3. Fill in the case file (name, alias, case number, reward, story), the combat stats, and drag abilities into the
   list. Portraits are sketched from the model automatically; assign `Portrait` to use your own art.

No animation clips are needed: `BountyRig` animates any humanoid procedurally (idle, walk/run, attacks, ability
poses, flinch, death). To use real animations instead, give the bounty an Animator Controller with the parameters
`Speed` (float), `Attack`, `Hit`, `Ability` (triggers), `AbilityIndex` (int) and `Dead` (bool).

## Adding an ability

Abilities are ScriptableObjects. Derive from `BountyAbility`, add a `[CreateAssetMenu]`, then create an asset and add
it to a bounty's ability list:

```csharp
[CreateAssetMenu(menuName = "Bounties/Abilities/Smoke Bomb")]
public class SmokeBombAbility : BountyAbility
{
    public float radius = 4f;

    public override IEnumerator Use(BountyTarget self)          // an active move, run as a coroutine
    {
        self.Announce(abilityName);                              // HUD call-out
        self.Rig.Play(BountyRig.Move.Crouch, 0.5f);
        yield return new WaitForSeconds(0.5f);
        BountyFX.Shockwave(self.transform.position, radius, color);
        self.DamagePlayerInRadius(self.transform.position, radius, 10f, 6f, 2f);
    }
}
```

Cooldown, range, line of sight and chance are fields on every ability. For passive effects, override `Tick`,
`ModifyDamageTaken`, `SpeedMultiplier`, `DamageMultiplier` or `Status`. The seven built-in abilities in
`Scripts/Abilities` are good templates.

For co-op, use the `self` helpers: `PlayerPosition` / `PlayerChest` / `DistanceToPlayer` are the hunter it's
fighting (could be another player), `HasTarget` instead of checking `Player`, `DamagePlayer` hits that hunter, and
`DamagePlayerInRadius` hits every hunter in the area. Make effects with `BountyFX` (and moves with `self.Rig.Play`)
so other players see them.

## Balance: one level curve

`Data/CombatCurve` is the single table every enemy is tuned from: boss health and boss melee hit by level.

| Level | 1 | 3 | 5 | 10 | 14 | 17 | 20 | 24 | 27 | 30 |
|---|---|---|---|---|---|---|---|---|---|---|
| Boss health | 760 | 930 | 1100 | 1350 | 1500 | 1780 | 2050 | 2350 | 2700 | 3800 |
| Boss melee hit | 12 | 14 | 16 | 17 | 18 | 21 | 23 | 25 | 29 | 36 |

- **Bounties**: each board bounty's health and melee hit are the curve at its recommended level (abilities hit about
  1.2-1.6x the melee). To retune, change the curve and set the assets to match (BossSetup and Create Default Bounties
  write new assets from the curve).
- **Story missions** (`Story/StoryBalance`): a mission boss gets 90-100% of the same health (bigger bosses more) and
  hits 95% as hard, so it is within about 10% of the bounty of its level and never above it. A gig's lieutenant
  gets 80%; grunts are shares of it.
- **No one-shots**: a single hit never takes more than 45% of a boss's max health (an over-levelled railgun headshot
  on a level-1 bounty included). Grunts can still drop to one shot.
- Head hits do 2x (Mordred 1.5x). Every enemy carries a head hitbox (`Runtime/BountyHeadHitbox`, a sphere that
  follows the head bone, on the Pedestrian layer so cars and cameras ignore it): a shot anywhere on the head counts,
  even where the body capsule is hit first. Fighting under the recommended level still scales your damage down and
  theirs up (`Runtime/BossLevel`). The armour phases (Iron Hide etc.: 15-30% damage taken for 4-6 s) are on both
  bounties and mission bosses.

## Scripts

| Script | Purpose |
|---|---|
| `Data/BountyDefinition`, `Data/BountyAbility` | Bounty data and the ability base class |
| `Data/CombatCurve` | The level curve for bounties and story missions, and the one-hit cap on bosses |
| `Runtime/BountyManager` | Catalog, contracts per account, spawning, bodies left by kills, payouts, co-op crew contracts |
| `Runtime/Carry/BountyBody` | A downed bounty's body: limp ragdoll, shoulder / trunk / bike poses, blends, save record |
| `Runtime/Carry/BodyCarrier` | The local hunter carrying it: lift / put-down / trunk animations, camera dip, carry limits |
| `Runtime/Carry/CarTrunk` | A car's trunk prompt and lid (only on cars near a hunter with a body) |
| `Runtime/Carry/FirstBountyGuide` | The first-bounty guide card and its voice lines |
| `Runtime/BountyTarget` | The NPC: health, chase / melee AI (picks which hunter to fight), abilities, death, co-op scaling |
| `Runtime/BountyHeadHitbox` | The head hit zone every bounty / mission enemy gets (shots through the head count as headshots) |
| `Runtime/BountyHunters` | Everyone a bounty can fight (you + co-op players) and the party size |
| `Runtime/BountyRig` | Procedural humanoid animation |
| `Runtime/BountyHUD` | Waypoint marker and boss health bar |
| `Runtime/BountyStudio` | Sketch portraits and the live 3D scan (layer 31) |
| `Runtime/BountyFX` | Shockwaves, flashes, camera shake, projectiles, acid puddles, synthesised sounds |
| `App/HSCApp*`, `App/HSCTheme` | The HSC app (Home, Wanted Board, Contracts, Tracker, Customer Service) |
| `Editor/BountyCharacterImporter`, `Editor/BountyMenu` | Character import setup and the Tools menu |

Tools ▸ HSC Bounties also has play-mode helpers: spawn every bounty in front of you, or give yourself their (legacy)
proof items, to test fights and payouts quickly.
