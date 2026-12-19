namespace GameHUD
{
    /// <summary>
    /// Marks a collider (on the same GameObject as the component) as a hit zone that wins over its owner's other
    /// colliders: when a shot hits a target's body collider first and the same ray goes on through this zone of the
    /// same target (within a step behind), the shot counts as hitting this zone. Used for bounty heads, which sit
    /// inside the body capsule (Bounties.BountyHeadHitbox).
    /// </summary>
    public interface IPreferredHitbox
    {
    }

    /// <summary>
    /// A hit zone inside something else's collider: a driver sitting inside a car's cabin box. A gun ray that hits a
    /// collider under <see cref="Shelter"/> first (the car's glass or door) and goes on through this zone within a car's
    /// width counts as hitting the zone: bullets go through windows and door skins. Melee doesn't reach through.
    /// </summary>
    public interface IShelteredHitbox
    {
        UnityEngine.Transform Shelter { get; }
    }
}
