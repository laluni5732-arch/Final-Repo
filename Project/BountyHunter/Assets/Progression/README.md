# Progression

Levels, XP, skill points, a skill tree, unlockable abilities and feats. Namespace `Progression`, built in code like
the rest of the game. Saved with each playthrough (New Game starts at level 1).

## Playing

- **XP** comes from what you do: bounty payouts, taking down bounty targets, damaging them, stealing and buying
  cars, storing cars in a garage, driving and walking, discovering places (shops, dealerships, garages), shopping
  and using abilities. Small amounts pop up under the level badge (top-left).
- **Levels** (max 50): every level up gives **1 skill point** and a banner. Level 2 needs 500 XP, each level a bit
  more than the last.
- **Feats** pay extra skill points at milestones: reach level 5 / 10 / 20..., get paid for 1 / 3 / 5... bounties,
  steal 1 / 5 / 15 cars, drive 2 / 10 / 30 km, buy cars, discover places, spend money and more.
- **Skills & Level window** (**K** by default, Options ▸ Controls ▸ Skills & Level). Pauses the game when playing alone.
  - **SKILL TREE**: four branches (Survival, Combat, Mobility, Hustle). Each skill has ranks; each rank costs skill
    points and needs a level. **RESPEC SKILLS** refunds every skill point (abilities stay unlocked).
  - **ABILITIES**: your hunter's own ability plus ones you can unlock with skill points: the other hunters'
    signature abilities and three anyone can learn (**Nano Surge**, **Adrenaline Rush**, **Shock Pulse**). Click
    one to see it, unlock it, or select it.
  - **FEATS**: every milestone with a progress bar and what the next one pays.

### One ability slot, a switch key

Unlocked abilities don't add more HUD boxes. They share the one ability card (bottom-right): **G** uses the selected
ability, **X** (Options ▸ Controls ▸ Switch Ability) selects the next one. The card shows a dot per ability, and a
row of names appears for a moment when you switch. Each ability keeps its own cooldown, only one effect runs at a
time, and the selection is saved.

## Skill tree

| Branch | Skill | Per rank | Ranks |
|---|---|---|---|
| Survival | Vitality | +15 max health | 5 |
| | Subdermal Plating | 6% less damage taken | 4 |
| | Nano Regen | +25% health regeneration | 4 |
| | Second Wind | regenerate all the way to full | 1 |
| | Shock Absorbers | -20% knockback; rank 2: no fall damage | 2 |
| Combat | Marksman | +6% weapon damage | 5 |
| | Brawler | +12% melee damage | 3 |
| | Fast Hands | +10% reload speed | 3 |
| | Overclock | abilities recharge 10% faster | 3 |
| Mobility | Street Runner | +4% movement speed | 4 |
| | Spring Heels | +12% jump height | 3 |
| Hustle | Bounty Broker | +5% bounty payouts | 5 |
| | Haggler | 4% off at shops, car dealerships and tow fees | 4 |
| | Low Profile | bounties notice you 8% later | 3 |

## Changing things (all plain tables in code)

- `Scripts/SkillTree.cs`
  - `SkillTree.All`: skills. Each has an id (saved: don't rename), cost and level for every rank, and what a rank
    does to the stats (any field of `Characters.CharacterStats`).
  - `Feats.All`: milestones: the stat they count, thresholds, skill points per tier, XP per tier.
  - `XpRewards`: how much XP everything is worth.
- `Scripts/AbilityCatalog.cs`: unlockable abilities (cost, level). Other hunters' signature abilities are added
  automatically from the character roster, so a new character's ability becomes unlockable too.
- `Scripts/PlayerProgress.cs`: the XP curve (`XpToNext`), max level, points per level.

To count something new for a feat, call `PlayerProgress.AddStat("my-stat", 1)` where it happens and add a feat with
that stat. To give XP from your own scripts: `PlayerProgress.AddXp(250, "Delivery done")`.
