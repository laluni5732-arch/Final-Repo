using System.Collections;
using UnityEngine;

namespace Bounties
{
    /// <summary>Roars, then charges at the player at high speed. A hit sends you flying; hitting a wall stuns it.</summary>
    [CreateAssetMenu(menuName = "Bounties/Abilities/Charge", fileName = "Charge", order = 11)]
    public class ChargeAbility : BountyAbility
    {
        [Header("Charge")]
        public float roarTime = 0.6f;
        public float speed = 15f;
        public float maxDuration = 1.6f;
        [Tooltip("Degrees per second it can still steer during the charge.")]
        public float steering = 30f;
        public float damage = 32f;
        public float knockback = 14f;
        public float lift = 4f;
        [Tooltip("Seconds stunned after running into a wall.")]
        public float wallStun = 1.6f;

        void Reset()
        {
            abilityName = "Bull Charge";
            description = "Roars, then charges in a straight line. Getting hit sends you flying - sidestep it and it may slam into a wall and stun itself.";
            cooldown = 11f; firstUseDelay = 0.8f; minRange = 7f; maxRange = 24f; chance = 0.6f;
            color = new Color(1f, 0.3f, 0.3f);
        }

        public override IEnumerator Use(BountyTarget self)
        {
            self.Announce(abilityName);
            self.Rig.Play(BountyRig.Move.Roar, roarTime + 0.1f);
            BountyFX.Sound(BountyFX.Roar, self.HeadPosition, 1f, 0.9f);
            for (float t = 0f; t < roarTime; t += Time.deltaTime)
            {
                self.FacePlayer(360f);
                self.AddGlow(color * 1.2f);
                yield return null;
            }

            var dir = self.FlatDirectionToPlayer();
            float hitDist = self.Radius + 1.2f;
            for (float t = 0f; t < maxDuration; t += Time.deltaTime)
            {
                var want = self.FlatDirectionToPlayer();
                dir = Vector3.RotateTowards(dir, want, steering * Mathf.Deg2Rad * Time.deltaTime, 0f);
                self.Face(dir, 720f);
                self.Push(dir * speed);
                self.AddGlow(color * 0.8f);
                yield return null;

                if (self.HasTarget && self.DistanceToPlayer < hitDist)
                {
                    if (self.DamagePlayer(damage, dir * knockback + Vector3.up * lift))
                    {
                        BountyFX.Sound(BountyFX.Thud, self.PlayerChest, 1f, 0.7f);
                        BountyFX.Flash(self.PlayerChest, color, 5f, 6f);
                        BountyFX.Shake(1.1f, 0.5f, self.transform.position);
                    }
                    yield return new WaitForSeconds(0.4f);
                    yield break;
                }
                if ((self.LastMoveFlags & CollisionFlags.Sides) != 0 && t > 0.15f)
                {
                    BountyFX.Sound(BountyFX.Boom, self.ChestPosition, 0.8f, 1.3f);
                    BountyFX.Shake(0.6f, 0.4f, self.transform.position);
                    self.Announce("Stunned");
                    self.Rig.Play(BountyRig.Move.Stagger, wallStun);
                    yield return new WaitForSeconds(wallStun);
                    yield break;
                }
            }
        }
    }
}
