using System.Collections;
using UnityEngine;

namespace Bounties
{
    /// <summary>Spits a burst of glowing acid globs that leave burning puddles where they land.</summary>
    [CreateAssetMenu(menuName = "Bounties/Abilities/Acid Spit", fileName = "Acid Spit", order = 15)]
    public class AcidSpitAbility : BountyAbility
    {
        [Header("Acid Spit")]
        public float windUp = 0.4f;
        public int shots = 3;
        public float interval = 0.28f;
        public float projectileSpeed = 24f;
        public float gravity = 6f;
        [Tooltip("Random aim error, degrees.")]
        public float spread = 2.5f;
        public float damage = 12f;
        [Header("Puddle")]
        public float puddleRadius = 1.3f;
        public float puddleDamagePerSecond = 8f;
        public float puddleDuration = 4f;

        void Reset()
        {
            abilityName = "Acid Spit";
            description = "Spits a burst of corrosive acid. Each glob burns on impact and leaves a pool that keeps burning - don't stand in it.";
            cooldown = 6f; firstUseDelay = 0.4f; minRange = 4f; maxRange = 28f; chance = 0.7f;
            color = new Color(0.55f, 1f, 0.2f);
        }

        public override IEnumerator Use(BountyTarget self)
        {
            self.Announce(abilityName);
            self.Rig.Play(BountyRig.Move.Spit, windUp + shots * interval + 0.25f, windUp / (windUp + shots * interval + 0.25f));
            for (float t = 0f; t < windUp; t += Time.deltaTime)
            {
                self.FacePlayer(360f);
                yield return null;
            }
            for (int i = 0; i < shots; i++)
            {
                self.FacePlayer(720f);
                var origin = self.HeadPosition + self.transform.forward * (self.Radius + 0.35f) - Vector3.up * self.Height * 0.03f;
                var aim = self.PlayerChest;
                float flight = Vector3.Distance(origin, aim) / Mathf.Max(1f, projectileSpeed);
                aim += self.PlayerVelocity * flight * 0.6f + Vector3.up * 0.5f * gravity * flight * flight;   // lead + gravity drop
                var dir = Quaternion.Euler(Random.Range(-spread, spread), Random.Range(-spread, spread), 0f) * (aim - origin).normalized;
                var p = BountyProjectile.Launch(origin, dir * projectileSpeed, self.transform, color);
                p.damage = damage * self.DamageMultiplier * BossLevel.DamageDealt(self.Definition, BossLevel.LevelOf(self.Target));   // the level of whoever it is aimed at
                p.gravity = gravity;
                p.puddleRadius = puddleRadius;
                p.puddleDamagePerSecond = puddleDamagePerSecond;
                p.puddleDuration = puddleDuration;
                BountyFX.Sound(BountyFX.Spit, origin, 0.9f, Random.Range(0.9f, 1.2f));
                yield return new WaitForSeconds(interval);
            }
            yield return new WaitForSeconds(0.25f);
        }
    }
}
