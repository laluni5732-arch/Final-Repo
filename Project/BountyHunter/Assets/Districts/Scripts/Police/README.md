# Police backup

The **Police** app on the holo armband (**B**) or the laptop:

- **Request backup**: dispatch sends a patrol unit (a black-and-white cruiser, lights and siren, shown on the
  minimap) along the road to you. Two armed officers get out, cover you and open fire on any bounty subject that's
  in the fight or close to you. They never shoot bystanders. Bosses can target them too; a hurt officer goes down
  and gets back up when the unit leaves.
- The unit clears out once the area has been quiet for a while (or you move far away, or you press **CANCEL
  CALL**). Then dispatch needs **2 minutes** before it can send another unit (20 seconds if the unit never arrived).
- **Nearest precinct** with a **SET WAYPOINT** button, and the bounty tags in your bags that a precinct pays for.
- **Dispatch radio**: everything the unit has said (also shown on the HUD).

| File | What it does |
|---|---|
| `PoliceDispatch.cs` | `PoliceDispatch` (request / cancel, cooldown, radio log, `Changed` event) and `PoliceBackupCall` (the cruiser, the drive in, on scene, leaving) |
| `PoliceOfficerUnit.cs` | One officer: body, sidearm, moving, cover, shooting, going down. Implements `IBountyHunter`, so bosses fight back |
| `PoliceApp.cs` | The app |

Tuning: `PoliceDispatch.Cooldown` (seconds between units), `PoliceDispatch.OfficerDamage` (damage per hit on a
boss), `PoliceOfficerUnit.MaxHealth`. The drive in uses the same road route as the EMTs (`Health/ResponderRoute.cs`).

From code: `PoliceDispatch.RequestBackup(out string message)`, `PoliceDispatch.Cancel()`, `PoliceDispatch.Phase`.

In co-op the unit is local to the player who called it (other players don't see it); its shots on a boss count
like that player's shots.
