# Characters

Playable hunters. After **NEW GAME** (and the "erase your save?" warning, if there is a save) the player picks a
character on the **select screen**: a live, turning 3D preview, portraits, bio, stats and abilities. The pick is used
for the whole playthrough and saved with the game (Continue loads it; older saves get the first character).
Namespace `Characters`, built in code like the rest of the game.

## The three characters

| | Doozey | Vampier A Lush | Mousey |
|---|---|---|---|
| Role | DEMOLITION | BRUISER | SCOUT |
| Health | 100 | 150 | 80 |
| Speed / jump | +5% / +15% | -5% / -5% | +20% / +45% |
| Damage / damage taken | normal / normal | +10% / -15% | -5% / normal |
| Active (G) | **Boom Bag**: thrown bomb, 140 dmg in 6.5 m, stuns bounties 3 s (20 s cooldown) | **Blood Frenzy**: 8 s of +40% damage, +20% speed, triple life steal (28 s) | **Vanish**: 6 s hidden from bounties, +30% speed, first hit from hiding 2.5x (30 s) |
| Passive | **Quick Hands**: reload 40% faster | **Bloodthirst**: heal 10% of damage dealt | **Small & Quiet**: bounties notice you from half as far |
| Passive | **Finder's Fee**: +25% bounty payouts | **Undying**: regenerate to full, 50% faster, half knockback | **Light Feet**: no fall damage |

Small characters also see the world from lower down (camera height per character). In first person you see your
character's own arms (cut out of its model, so Mousey has Mousey's arms) holding your item, with its fingers round
the grips. In co-op, other players see your character's model holding the same item, and the abilities work in a
friend's world too (Vanish hides you from the host's bounties, Boom Bag stuns them, Small & Quiet applies there).
In a car, the chase cameras show your character sitting in its seat.

The in-game HUD (bottom-right) shows the active ability, its key, cooldown and status, and the screen tints while
it's on.

## Changing a character

Everything is in assets, no code:
- `Resources/Characters/<Name>.asset` (**CharacterDefinition**): name, title, role, bio, accent colour, list order,
  model, height, camera height, base stats, the active ability and the passives.
- `Abilities/*.asset`: each ability's name, description, colour, cooldown, duration and numbers. Abilities are
  shared assets, so you can give the same one to several characters.

Untick **Selectable** to hide a character without breaking saves that use it. Don't change **Character Id** once
people have saves with that character.

## Adding a character

1. Make a folder `Assets/Characters/Models/<Name>/` and drop the character FBX in it. It's set up automatically:
   imported as a Humanoid (Generic if Unity can't map the skeleton), embedded textures extracted next to it.
   (If you dropped it somewhere else first, move it there and run **Tools ▸ Characters ▸ Set Up Character Models**.)
2. Select the model and run **Tools ▸ Characters ▸ New Character From Selected Model**. That creates a
   CharacterDefinition in `Resources/Characters`, and it's on the select screen straight away.
3. Fill in the bio and stats, and drag abilities into its slots (Assets ▸ Create ▸ Characters ▸ Abilities makes new
   ones from the built-in types below).

No animation clips are needed: models are posed and animated procedurally (the same rig as the bounties).

## Ability types

| Type | What it does |
|---|---|
| **Stat Boost** | Any mix of health, speed, jump, damage, melee damage, reload speed, toughness, knockback, regen (or regen to full), no fall damage, stealth, payouts. Always on, or for *Duration* seconds on the ability key (tick *Use With Key*). Most perks are one of these. |
| **Life Steal** | Heals a share of damage dealt (a bigger share while the character's active ability is on). |
| **Vanish** | Active: hidden from bounties, faster, bonus damage on the first hit from hiding (which ends it). |
| **Bomb** | Active: a thrown bomb that damages everything in its blast and stuns bounties. |

### Writing a new ability

Derive from `CharacterAbility`, add a `[CreateAssetMenu]`, then create an asset from it:

```csharp
[CreateAssetMenu(menuName = "Characters/Abilities/Adrenaline")]
public class AdrenalineAbility : CharacterAbility
{
    public float speed = 1.5f;
    public override bool IsActive => true;                       // used with the ability key

    public override void ModifyStats(ref CharacterStats s, PlayerCharacter self, bool running)
    {
        if (running) s.moveSpeed *= speed;                       // for `duration` seconds after pressing G
    }

    public override void Activate(PlayerCharacter self) => self.Health.Heal(25f);
}
```

Other hooks: `OnEquip` / `OnUnequip`, `Tick`, `CanActivate`, `OnEnd`, `OnDamageDealt` (every weapon hit),
`Status` (HUD text), `Details` (extra line on the select screen). `self.Data<T>(this)` stores per-player state.

## How it plugs in

- `PlayerCharacter` (added to the player when the game starts) works out the stats every frame and applies them to
  `CityPlayerController` (speed / jump / knockback multipliers), `PlayerHealth` (max health, damage taken, regen, fall
  damage), `HeldItemController` (damage, melee damage, reload speed; its `DamageDealt` event drives life steal),
  `BountyHunters` (stealth, hidden) and `BountyManager.PayoutMultiplier`. The ability key is the **Character Ability** binding (G by default, Options ▸ Controls; `Keybinds` / `GameAction.Ability`).
- `GameFlow.NewGame(characterId)` starts a game as a character; `GameRuntime` equips it on spawn (before restoring a
  save); `SaveData.character` remembers it.
- `CharacterSelectScreen` is opened by the main menu; `CharacterStudio` renders the previews and portraits (layer 30).
- Co-op: `CoopProfile.character` (protocol 3), `CoopPlayer.FlagHidden`, `Msg.TargetStun`; `RemotePlayer` builds the
  friend's character model.
