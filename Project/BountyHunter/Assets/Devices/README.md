# Devices: holo armband, laptop, apps, accounts and money

A small "operating system" for in-game computers, on two devices:

- **Holo armband**: every hunter wears it on the left wrist. Press **B** (rebind it in Options ▸ Controls ▸
  "Armband (Apps)") and you raise your wrist: the band's projector throws a see-through hologram of the home
  screen above it. Press **B** again or **Esc** to put it away. It opens anywhere, on foot or in a car, as long as
  no other menu is open.
- **Laptop**: sits on the apartment's kitchen counter (look at it, press **E**). Same apps, full-screen.

**Esc** goes back, then home, then closes the device. While a device is open the player can't move and the keyboard
goes to the apps.

Apps that come with the game: **HSC** (bounties, `Bounties`), **Police** (call armed backup, nearest precinct,
dispatch radio, bounty tags ready to turn in: `Districts/Scripts/Police`), **Bank**, **City Guide** (nearest
hospitals, shops, garages, your cars... with waypoints: `Districts/Scripts/Apps`) and **Notes**.

| Folder | What's in it |
|---|---|
| `Scripts/Core` | `DeviceApp` (base class for apps), `DeviceScreen` (the OS shell; `DeviceScreen.Holo.cs` is the armband hologram), `DeviceUI` (UI helpers), `AccountForm` (log-in / sign-up form), app registry and icons |
| `Scripts/Armband` | `Armband` (the key, open / close, the band on the first-person arm and the beam origin) and `ArmbandModel` (the procedural band mesh) |
| `Scripts/Economy` | `NetAccounts` (accounts, log-in, saving) and `Bank` (the currency) |
| `Scripts/World` | `LaptopTerminal` (the laptop you walk up to) |
| `Scripts/Apps` | `BankApp`, `NotesApp` (a small example), `AppTemplate.cs.txt` (a commented template to copy) |
| `Resources/Devices/Fonts` | Orbitron and Rajdhani (SIL Open Font License, see the OFL files) |

## Adding an app

Copy `Scripts/Apps/AppTemplate.cs.txt` anywhere under `Assets`, rename it to `MyApp.cs`, rename the class and change
`Name`. That's it: every class that derives from `DeviceApp` is found automatically and shows up on the armband and
the laptop. There is no list to add it to, and the home screen scrolls, so there's no limit on the number of apps.

```csharp
using Devices;
using UnityEngine;

public class WeatherApp : DeviceApp
{
    public override string Name => "Weather";
    public override string Description => "Forecast for your district";   // under the name on the armband
    public override AppGlyph Glyph => AppGlyph.Map;          // built-in icon, or override CustomIcon with a Sprite
    public override Color AccentColor => new Color(0.4f, 0.7f, 1f);
    public override int Order => 60;                         // position on the home screen (lower = first)
    public override int Badge => 0;                          // little number on the icon, 0 = none
    // public override DeviceKind Devices => DeviceKind.Armband;   // armband only (Laptop, Armband or Both)

    public override void OnOpen()                            // build the UI under Root
    {
        var t = DeviceUI.Text(Root, "Acid rain, 12 C", DeviceFonts.Display, 40, Color.white, TextAnchor.MiddleCenter);
        t.rectTransform.FillParent();
    }

    public override void OnUpdate() { }                      // every frame while open
    public override void OnClose() { }                       // save things here
    public override bool OnBack() => false;                  // return true if Esc was handled inside the app
}
```

Built-in icons (`AppGlyph`): Generic, Target, Bank, Notes, Radar, Mail, Gear, Map, Chat, Shop, Shield, Phone,
Medical, Car, Music, Camera. Order numbers in use: HSC 0, Police 10, Bank 20, City Guide 30, Notes 50.

`NotesApp.cs` is a complete, commented example (text input, saving per account); `CityGuideApp.cs` and
`PoliceApp.cs` are bigger ones (live data, lists, buttons). `DeviceUI` has helpers for text, buttons, text inputs,
scroll lists and layout; `DeviceFonts` has the techno fonts. `OnArmband` tells an app it's on the hologram (the app's
background is drawn a little see-through there). Add `[HiddenApp]` to a class to keep it off the home screen.

From any script you can open a device, optionally straight into an app (and a page argument for that app):

```csharp
Armband.Open();                       // raise the armband
Armband.Open("Bank");                 // ...straight into an app
Armband.Open("HSC", "tracker");       // ...with a launch argument (DeviceApp.LaunchArgument)
DeviceScreen.Open(DeviceKind.Laptop, "Bank");
if (Armband.IsOpen) Armband.Close();
```

More laptops: put `LaptopTerminal.Create(parent, position, rotation)` anywhere, or add the `LaptopTerminal` component to
your own model (it needs a collider).

## The armband hologram

`DeviceScreen` builds the same OS for both devices; on the armband it skips the laptop bezel and draws a
projection instead: a light fan from the band's projector up to a glass panel that unfolds (a line first, then it
rises), with scanlines, a sweep, edge glow and a little flicker. The panel keeps the same layout size as the laptop
screen so apps look the same on both. Tweak the look at the top of `DeviceScreen.Holo.cs` (`HoloGlass`,
`HoloEdge`, `HoloScale`, `HoloAppOpacity`...). The wrist pose is in `WeaponViewmodel.PoseWrist`
(`WeaponViewmodel.WristScreenPoint` sets where on screen the band sits); anything you're holding is lowered while the
wrist is up. `Armband.AttachTo(modelRoot, forearm, hand)` puts a band on a third-person body.

## Accounts and money

One City Network account works in every app (HSC and the bank share it). There is no log-in form:
`NetAccounts.SignIn()` opens the account keyed by the player's universal HSC ID (`NetAccounts.MyId`): the Steam ID
when Steam is running (`NetAccounts.PlatformId`, set by the co-op session), otherwise a per-machine `OFFLINE-########`
ID. An account from an older save (username + password) is moved onto the ID. Accounts are saved to
`city_network_accounts.json` in `Application.persistentDataPath` (Tools ▸ Devices ▸ Show Accounts File). New accounts
get a $500 welcome credit (`NetAccounts.StartingBalance`).

```csharp
var me = NetAccounts.Current;                               // null when logged out
Bank.Deposit(me, 250, "Courier job");
if (!Bank.TryWithdraw(me, 99, "Noodles", out var error)) Debug.Log(error);
me.Set("myapp.level", "3");  NetAccounts.Save();             // per-account storage for your apps
```

`NetAccounts.SessionChanged` and `NetAccounts.DataChanged` tell you when to refresh UI.

### HSC debt, loans and casino chips

Three records also live on each account (all saved with it, all reset by New Game):

- **HSC debt** (`HscDebt`, `NetAccount.hscDebt`): the $100,000,000 reconstruction bill (`StoryContacts.MedicalDebt`).
  Every bounty payout (`BountyManager.Paid`) and every story mission / HSC gig / crew job payout
  (`HscDebt.WorkPaid`, called next to the mission `Bank.Deposit`s) takes the same amount off the debt. The cash still
  goes to the bank. The ledger keeps what's left, the total paid off broken down by bounties, missions, the casino and
  direct payments, what the casino tab added, and the last 60 changes. `HscDebt.TryPay` pays it from the bank (the
  HSC front desk). At $0 the hunter gets a DEBT CLEARED message; the casino tab can open it again. The full tracker is
  `Districts.HscDebtWindow`: talk to the clerk at the HSC Headquarters front desk ("How much of my debt have I paid
  off?"). The HSC app's home page and the Bank app show what's left too.
- **VaultLine loan** (`Loans`, `NetAccount.loan`): one at a time, offered when the balance is under $1,000
  (`Loans.EligibleBelow`). When the balance drops under $100 the hunter gets a "running on empty" notice once. The most
  you can borrow depends on your level: $10K at levels 1–4, $50K at 5–11, $250K at 12–21 and $500K from 22. The Bank
  app offers a quarter, a half or all of that. There's a flat 15% fee, and 25% of every bounty or mission payout repays
  the loan automatically until it's clear (`Loans.AutoRepay`). You can also repay by hand in the Bank app.
- **Casino chips** (`CasinoChips`, `NetAccount.casino`): bought with bank money or on the **HSC tab**. Tab chips add
  their value to the HSC debt (up to $1,000,000 on the tab at once). Chips are bet at the tables and slots, and stay on
  the account between visits. Cash them out with the host at the cashier's desk, to the bank or to HSC against the debt.
  House rule: tab chips go back to HSC first, and only chips above them can go to the bank, so the tab can't be turned
  into cash.

```csharp
HscDebt.Owed(NetAccounts.Current);                       // what's left
HscDebt.WorkPaid(acc, 50000, DebtSource.Mission, "Mission: Cold Open");   // a job paid out: debt -50,000 (+ loan share)
Loans.TryTake(acc, 10000, out var err);                  // borrow (pay back $11,500)
CasinoChips.BuyOnTab(acc, 5000, "Golden Wyrm", out err); // chips on the HSC tab: debt +5,000
```

Tools ▸ Devices: open the laptop or the armband in play mode, delete saved accounts, show the accounts file.
