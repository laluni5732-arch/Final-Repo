using System.Collections;
using UnityEngine;

namespace Bounties
{
    /// <summary>
    /// Fires a burst of fast energy bolts at the hunter (gunmen, security droids, the arc bolts of an HSC subject).
    /// Bolts fly straight (no drop), hurt on a hit and leave nothing behind.
    /// </summary>
    [CreateAssetMenu(menuName = "Bounties/Abilities/Blaster", fileName = "Blaster", order = 16)]
    public class BlasterAbility : BountyAbility
    {
        [Header("Blaster")]
        public float windUp = 0.35f;
        public int shots = 3;
        public float interval = 0.2f;
        public float boltSpeed = 42f;
        [Tooltip("Random aim error, degrees.")]
        public float spread = 3.5f;
        public float damage = 7f;
        [Tooltip("Shout the ability's name on the HUD when it's used (bosses).")]
        public bool announce = false;
        [Tooltip("How the shooter moves: Spit = a raised hand, Attack = a swing.")]
        public BountyRig.Move move = BountyRig.Move.Spit;

        void Reset()
        {
            abilityName = "Blaster";
            description = "Fires a burst of energy bolts.";
            cooldown = 2.6f; firstUseDelay = 0.8f; minRange = 2.5f; maxRange = 34f; chance = 0.85f;
            color = new Color(1f, 0.35f, 0.25f);
        }

        public override IEnumerator Use(BountyTarget self)
        {
            if (announce) self.Announce(abilityName);
            float total = windUp + shots * interval + 0.15f;
            self.Rig.Play(move, total, windUp / total);
            for (float t = 0f; t < windUp; t += Time.deltaTime)
            {
                self.FacePlayer(540f);
                yield return null;
            }
            for (int i = 0; i < shots; i++)
            {
                self.FacePlayer(900f);
                var origin = self.ChestPosition + self.transform.forward * (self.Radius + 0.3f) + Vector3.up * 0.15f;
                var aim = self.PlayerChest;
                float flight = Vector3.Distance(origin, aim) / Mathf.Max(1f, boltSpeed);
                aim += self.PlayerVelocity * flight * 0.5f;
                var dir = Quaternion.Euler(Random.Range(-spread, spread), Random.Range(-spread, spread), 0f) * (aim - origin).normalized;
                var p = BountyProjectile.Launch(origin, dir * boltSpeed, self.transform, color);
                p.damage = damage * self.DamageMultiplier * BossLevel.DamageDealt(self.Definition, BossLevel.LevelOf(self.Target));   // the level of whoever it is aimed at
                p.gravity = 0f;
                p.puddleDuration = 0f;
                BountyFX.Sound(BountyFX.Spit, origin, 0.6f, Random.Range(1.6f, 2f));
                yield return new WaitForSeconds(interval);
            }
            yield return new WaitForSeconds(0.15f);
        }
    }
}
