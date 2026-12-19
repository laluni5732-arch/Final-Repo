using System.Collections;
using UnityEngine;

namespace Bounties
{
    /// <summary>Crouches and leaps high through the air, landing where the player is heading with a shockwave.</summary>
    [CreateAssetMenu(menuName = "Bounties/Abilities/Leap Strike", fileName = "Leap Strike", order = 14)]
    public class LeapStrikeAbility : BountyAbility
    {
        [Header("Leap Strike")]
        public float crouchTime = 0.45f;
        public float flightTime = 0.85f;
        public float apexHeight = 4.5f;
        [Tooltip("How far ahead of the player it aims (0 = where they are now, 1 = where they'll be on landing).")]
        [Range(0f, 1f)] public float lead = 0.5f;
        public float radius = 3.8f;
        public float damage = 26f;
        public float knockback = 9f;
        public float lift = 4f;

        void Reset()
        {
            abilityName = "Pounce";
            description = "Crouches, then leaps high across the street and lands where you're heading. Keep moving sideways.";
            cooldown = 8f; firstUseDelay = 0.6f; minRange = 6f; maxRange = 20f; chance = 0.65f;
            color = new Color(0.55f, 1f, 0.3f);
        }

        public override IEnumerator Use(BountyTarget self)
        {
            self.Announce(abilityName);
            self.Rig.Play(BountyRig.Move.Crouch, crouchTime + 0.08f);
            for (float t = 0f; t < crouchTime; t += Time.deltaTime)
            {
                self.FacePlayer(400f);
                yield return null;
            }

            var start = self.transform.position;
            var target = self.PlayerPosition + Vector3.ProjectOnPlane(self.PlayerVelocity, Vector3.up) * flightTime * lead;
            var flat = target - start;
            flat.y = 0f;
            if (flat.magnitude > maxRange + 4f) target = start + flat.normalized * (maxRange + 4f) + Vector3.up * (target.y - start.y);
            BountyFX.Sound(BountyFX.Whoosh, self.ChestPosition, 1f, 0.7f);
            self.Airborne = true;
            self.Rig.Play(BountyRig.Move.Leap, flightTime);
            for (float t = 0f; t < flightTime; t += Time.deltaTime)
            {
                float s = Mathf.Clamp01(t / flightTime);
                var p = Vector3.Lerp(start, target, s) + Vector3.up * (4f * apexHeight * s * (1f - s));
                self.MoveBy(p - self.transform.position);
                self.Face(target - start, 720f);
                yield return null;
            }
            // Drop onto the ground.
            self.MoveBy(Vector3.down * 0.6f);
            self.Airborne = false;

            var c = self.transform.position;
            self.Rig.Play(BountyRig.Move.Slam, 0.6f, 0.05f);
            BountyFX.Shockwave(c, radius, color);
            BountyFX.Flash(c + Vector3.up * 0.5f, color, 6f, radius * 2f, 0.3f);
            BountyFX.Sound(BountyFX.Boom, c, 1f, 1.2f);
            BountyFX.Shake(0.8f, 0.5f, c, radius * 4f);
            self.DamagePlayerInRadius(c, radius, damage, knockback, lift);
            yield return new WaitForSeconds(0.6f);
        }
    }
}
