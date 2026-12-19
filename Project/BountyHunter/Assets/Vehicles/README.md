# Vehicles

Cars you own: car dealerships to buy them, public garages to store them and take them out. Namespace `Vehicles`.
Saved with each playthrough. The city generator builds the dealerships and garages (`Dealerships` and
`Public Garages` counts on the generator, 2 and 4 by default), spread over downtown with one garage near home.
They're on the minimap and the city map (**M**): car icons for dealerships, a blue **P** for garages.

## Buying a car

Walk into a dealership (glass showroom, cars turning on turntables) and talk to the salesperson. Pick a model (live
3D preview you can drag round), a paint colour and where it goes:
- **Loading zone outside**: it's parked in the yellow box on the road in front (a waypoint is set to it).
- **Store at a garage**: it goes straight into storage; take it out at any public garage.

**BUY** asks once more before paying from your VaultLine bank account (sign in on your armband or the laptop). The
Haggler skill gives a discount.

| Model | Type | Seats | Price |
|---|---|---|---|
| Ex-Fleet Cab | ex-taxi sedan | 4 | $16,500 |
| Orbis Zip | hatchback | 4 | $22,000 |
| Vanta Meridian | sedan | 4 | $38,000 |
| Hexa Courier 9 | van | 2 | $41,000 |
| Kessel Haulmark | pickup | 2 | $52,000 |
| Vanta Bulwark | SUV | 4 | $64,000 |
| Orbis Razorline GT | coupe | 4 | $145,000 |

Each model drives differently (power, top speed, grip). Your cars never go back into the traffic, keep their
colour and plate, show on your map, and stay where you leave them (also across saves).

## Garages

Drive in through the roll-up door (it opens when you come close) onto the lift, get out and use the **parking
terminal**:
- **STORE**: the lift takes the car down into storage.
- **TAKE OUT**: brings any stored car up on the lift, ready to drive (from any garage).
- **TOW IN** ($750): a car you left somewhere in the city is towed into storage.
- **WAYPOINT**: marks where a car you left is.

## Car health, breakdowns and repairs

Every car you can drive (and the motorbike) has **health** (0-100%, on the dashboard next to the mph dial). It's
`CarDamage` in `CyberpunkCity/Scripts/Runtime` (the city README has the damage numbers):
- **Damaged** (below 60%): grey smoke from the engine, a bit less power.
- **Critical** (below 25%): black smoke, the engine sputters, about half power. A red warning on the dashboard and
  a waypoint to the nearest mechanic shop; health drains slowly (0.25%/s) while you drive, so get there quickly.
- **Broken down** (0%): the car won't drive. Press **R** in the car (the flip key) or **E** on it from outside to
  call a **tow truck**.

**Tow truck** (`Tow/TowService.cs`, the HSC Roadside service): an orange tow truck drives in along the street,
stops in front of the car, winches it up onto its wheel lift and takes it to the nearest mechanic shop. If you're
within 30 m you ride along in the cab (with a short fade); the car is dropped in front of the shop and you're put
by its door. It's the **same** car (anything in the trunk stays in it). Fee: **$250 + $60 per km** (street
distance), taken from your bank; if you can't pay it all you pay what you have and HSC Roadside covers the rest
(your balance never goes below $0). One tow at a time.

**Repairs** at a mechanic shop:
- **Your own cars**: the **REPAIR** tab in the shop window (it opens on that tab when the car is damaged). Price
  = 6% of the car's price x the damage, at least $150 (the Haggler discount applies). The car has to be at the
  shop, or stored. Owned cars keep their damage in the save and in storage.
- **Any other car** (stolen, or towed in): park it in front of the shop and talk to the mechanic: **Fix the car out
  front** (priced as a $30,000 car).

Stolen cars break down and can be towed too; a stolen car you leave behind goes back into the traffic fixed.

## Co-op

Friends see your cars and you see theirs. Only the owner can drive a car ("Locked (name's car)"), but anyone can
ride along when the owner drives. Storing a car takes it away for everyone; a friend's cars leave with them.
Car health is decided by whoever drives the car and shown on everyone's copy (smoke, broken down). You can only
call a tow truck for a car you're driving or left yourself; friends see the car move to the shop.

## Changing things

`Scripts/CarCatalog.cs`: the models (any of the procedural body types, a price, handling) and paint colours. Ids
are saved with players' cars: add new ones rather than renaming. The tow fee is `PublicGarage.TowFee`; dealership
and garage names are in `CarDealership` / `PublicGarage`. The roadside tow truck's fee and timing are constants at
the top of `TowService`; damage thresholds, the critical drain and repair pricing are in `CarDamage`.
