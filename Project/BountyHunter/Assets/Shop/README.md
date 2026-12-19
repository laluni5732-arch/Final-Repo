# Shop

Buy ammo, heals, weapons and backpacks from shop kiosks around the city. The price comes out of the player's
**VaultLine bank account** (the same money bounties pay into), and the items go **straight into the inventory**.

## In the game

- **Shops around the city**: gun shops, 24/7 stores, pharmacies and a clinic, each with a lit name sign over the
  door and an orange **$** on the minimap. Inside, someone stands behind the counter. Look at them and press
  **Interact** (E) to talk. Replies (click, or press 1-4): **Show me what you've got** (opens their shop),
  **What's good today?**, **Any work around here?**, **See you around**. Esc or Interact leaves.
  When you close their shop they thank you if you bought something.
  - Gun shop: weapons and ammo. 24/7 store: ammo, meds and gear (10% dearer). Pharmacy: meds and stims.
    Clinic: meds and stims (20% dearer).
- **Kiosk**: the glowing "$" vending machine in the apartment tower lobby sells everything; look at it and press E.
- In a shop: pick a tab (All / Ammo / Health / Weapons / Gear), click an item, set the quantity and press **BUY**.
  **Shift + click** an item buys one straight away. Interact or **Esc** closes it.
- The header shows your balance (you're signed in to your HSC ID automatically).
- A purchase is refused, with nothing charged, if you can't afford it or your inventory is full. Purchases show
  up in the Bank app's history.
- Bought items fill existing stacks first, then free hotbar, inventory and backpack slots. A bought backpack is
  equipped automatically if a backpack slot is free.

## Prices and stock

Edit **Assets/Shop/Resources/Shop/DefaultCatalog** in the Inspector (the staffed shops sell from it too, filtered by
what kind of shop they are; `ShopDirectory.Sells`):

- **Shop Name**, **Tagline**, **Accent** colour (window, kiosk screen and minimap icon).
- **Entries**: each has an **Item** (any GameHUD item asset), an **Amount** (items per purchase, e.g. 30 rounds)
  and a **Price** (dollars per purchase). Add the same item twice for bundles (x30 and x120).

Tabs come from each item's category: Ammo → AMMO, Consumable → HEALTH, Weapon → WEAPONS, Backpack/Tool → GEAR.

## A different shop

1. **Assets ▸ Create ▸ Shop ▸ Shop Catalog**, fill it in.
2. Put a kiosk in the world with it:
   - from code: `Shop.ShopTerminal.Create(parent, floorPosition, facingDirection, myCatalog);`
   - or add a **Shop Terminal** component to your own model (it needs a collider) and assign the catalog.

## From your own scripts

```csharp
Shop.ShopWindow.Open(myCatalog);   // open the shop screen (null = default catalog)
Shop.ShopService.TryBuy(GameHUD.PlayerInventory.Local, catalog, entry, quantity, out string message);
Shop.ShopService.SpaceFor(inventory, item);  // how many more of an item fit
Shop.ShopService.Purchased += (catalog, entry, quantity, total) => { /* achievements, sounds... */ };
```

## Weapons

Per-shot body damage (head hits do 2x on bounties and mission enemies). Fire rates are rounds per second. Damage falls
off with distance for shotguns, SMGs, pistols and rifles (full damage out to the effective range, then easing down);
snipers, the DMR and melee don't fall off. Stats live on each `GameHUD/Items/Weapon_*` asset and in
`GameHUD/Editor/WeaponModelBuilder` (Tools ▸ Weapons ▸ Build Weapon Items rewrites the assets from it).

| Weapon | Level | Damage | Rate | Effective range |
|---|---|---|---|---|
| Bulldog .44 (revolver) | 1 | 52 | 1.6 | 30 m |
| Ranger P9 | 1 | 24 | 4.5 | 25 m |
| HX Pulse Carbine | 1 | 13 | 9 (auto) | 18 m |
| Shark Longrifle (sniper) | 1 | 170 | 0.9 | no falloff |
| Combat Knife | 1 | 34 | 2.6 | melee |
| Volt Pistol | 3 | 32 | 5 | 30 m |
| Static SMG | 5 | 19 | 12 (auto) | 20 m |
| Wasp MP-30 | 6 | 18 | 14 (auto) | 15 m |
| Breacher Shotgun | 7 | 16 x 8 pellets | 1.3 | 8 m (25% at 28 m) |
| Mono Blade | 8 | 80 | 2.2 | melee |
| Ion Carbine | 10 | 33 | 9.5 (auto) | 45 m |
| Judge .50 Hand Cannon | 12 | 110 | 2.2 | 35 m |
| Longshot DMR | 14 | 150 | 1.6 | no falloff |
| Warden AR-9 | 16 | 47 | 10 (auto) | 55 m |
| Ravager AS-12 | 18 | 17 x 10 pellets | 3.5 | 10 m (25% at 32 m) |
| Arbiter BR-7 | 20 | 92 | 4.5 | 100 m |
| Siege LMG | 23 | 53 | 11 (auto) | 60 m |
| Lancer Railgun | 26 | 620 | 0.7 | no falloff |
| Helix Plasma Rifle | 29 | 80 | 9 (auto) | 70 m |

The sniper rifles are the biggest single hits but never one-shot a boss: no hit takes more than 45% of a bounty's or
mission boss's health (see `Assets/Bounties/README.md`, Balance).

## Scripts

| Script | What it does |
|---|---|
| `ShopCatalog` | ScriptableObject: what a shop sells and for how much. |
| `ShopService` | The purchase: sign-in, money, room checks, bank withdrawal, adding items to the inventory. |
| `ShopWindow` | The shop screen (built in code with uGUI). |
| `ShopTerminal` | The kiosk in the world (E to open) and its procedural model. |
| `ShopDirectory` | The staffed shops: kinds, names, shopkeepers, their lines and what each kind sells (filtered from the default catalog). |
| `Shopkeeper` | The person behind the counter (a character model, procedurally animated, looks at you); Interact to talk. |
| `ShopDialog` | The conversation at the bottom of the screen; its first reply opens the shop window. |
| `ShopFront` | The lit name sign over a shop's door and the real item models on display inside. |
