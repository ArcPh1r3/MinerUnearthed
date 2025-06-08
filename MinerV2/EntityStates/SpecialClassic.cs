using EntityStates;
using RoR2;
using UnityEngine;
using KinematicCharacterController;
using R2API;
using System;

namespace EntityStates.Digger
{
    public class ToTheStarsClassic : BaseSkillState
    {
        public float baseDuration = 0.45f;
        public static float damageCoefficient = 3f;
        
        private float duration;
        public GameObject tracerEffectPrefab = LegacyResourcesAPI.Load<GameObject>("prefabs/effects/tracers/tracerembers");
        public GameObject smokeEffectPrefab = LegacyResourcesAPI.Load<GameObject>("prefabs/effects/muzzleflashes/muzzleflashLoader");
        public GameObject flashEffectPrefab = LegacyResourcesAPI.Load<GameObject>("prefabs/effects/muzzleflashes/muzzleflashfire");
        public GameObject ToTheStarsClassicEffectPrefab = LegacyResourcesAPI.Load<GameObject>("Prefabs/Effects/OmniEffect/OmniExplosionVFXQuick");

        private Quaternion major = Quaternion.FromToRotation(Vector3.forward, Vector3.down);

        public override void OnEnter()
        {
            base.OnEnter();
            this.duration = this.baseDuration;

            if (base.isAuthority)
            {
                base.characterMotor.velocity *= 0.2f;
                base.characterMotor.rootMotion.y += 0.5f;
                base.characterMotor.velocity.y = 25;

                base.gameObject.layer = LayerIndex.fakeActor.intVal;
                base.characterMotor.Motor.RebuildCollidableLayers();
            }

            base.PlayAnimation("FullBody, Override", "ToTheStarsStart", "ToTheStars.playbackRate", 1f);
            Util.PlayAttackSpeedSound("Play_commando_shift", base.gameObject, 1.8f);
        }

        public override void OnExit()
        {
            if (base.cameraTargetParams)
            {
                base.cameraTargetParams.fovOverride = -1f;
            }

            if (base.isAuthority)
            {
                Ray aimRay = base.GetAimRay();

                bool isCrit = base.RollCrit();
                BulletAttack bulletAttack = new BulletAttack
                {
                    owner = base.gameObject,
                    weapon = base.gameObject,
                    muzzleName = "Chest",
                    origin = aimRay.origin,
                    aimVector = Vector3.down,
                    minSpread = 0f,
                    maxSpread = 0f,
                    radius = 3f,
                    bulletCount = 1U,
                    procCoefficient = 1f,
                    damage = base.characterBody.damage * ToTheStarsClassic.damageCoefficient,
                    force = 0f,
                    falloffModel = BulletAttack.FalloffModel.None,
                    tracerEffectPrefab = this.tracerEffectPrefab,
                    hitEffectPrefab = null,
                    isCrit = isCrit,
                    HitEffectNormal = false,
                    smartCollision = true,
                    maxDistance = 300f,
                    damageType = DamageTypeCombo.GenericSpecial,
                    hitCallback = blastHit
                    //stopperMask = LayerIndex.world.collisionMask,
                };

                FireStar(bulletAttack, aimRay.direction);

                EffectData effectData = new EffectData();
                effectData.origin = aimRay.origin + (1 * Vector3.down);
                effectData.scale = 8;
                effectData.rotation = major;

                EffectManager.SpawnEffect(smokeEffectPrefab, effectData, true);
                effectData.scale = 16;
                EffectManager.SpawnEffect(flashEffectPrefab, effectData, true);
            }

            Util.PlaySound(DiggerPlugin.Sounds.ToTheStars, base.gameObject);

            base.gameObject.layer = LayerIndex.defaultLayer.intVal;
            base.characterMotor.Motor.RebuildCollidableLayers();

            base.PlayAnimation("FullBody, Override", "ToTheStarsEnd");

            base.OnExit();
        }

        private bool blastHit(BulletAttack bulletAttack, ref BulletAttack.BulletHit hitInfo)
        {
            float blastRadius = 6f;
            EffectManager.SpawnEffect(ToTheStarsClassicEffectPrefab, new EffectData
            {
                origin = hitInfo.point,
                scale = blastRadius
            }, true);
            BlastAttack blastAttack = new BlastAttack
            {
                position = hitInfo.point,
                baseDamage = bulletAttack.damage,
                baseForce = 0f,
                radius = blastRadius,
                attacker = gameObject,
                inflictor = gameObject,
                teamIndex = TeamComponent.GetObjectTeam(gameObject),
                crit = bulletAttack.isCrit,
                procChainMask = bulletAttack.procChainMask,
                procCoefficient = bulletAttack.procCoefficient,
                damageColorIndex = bulletAttack.damageColorIndex,
                falloffModel = BlastAttack.FalloffModel.None,
                damageType = bulletAttack.damageType,
                bonusForce = 2000f * Vector3.down
            };
            blastAttack.damageType.damageSource = DamageSource.Special;
            blastAttack.Fire();

            bool result = false;
            if (hitInfo.collider)
            {
                result = ((1 << hitInfo.collider.gameObject.layer & bulletAttack.stopperMask) == 0);
            }
            return result;
        }

        public virtual void FireStar(BulletAttack bulletAttack, Vector3 forwardDirection)
        {
            float origRadius = bulletAttack.radius;
            bulletAttack.radius = 4.5f;
            //Fire initial center shot
            bulletAttack.aimVector = Vector3.down;
            bulletAttack.Fire();
            bulletAttack.radius = origRadius;


            //Fire the edges of the star
            forwardDirection.y = 0f;
            forwardDirection.Normalize();

            Vector3 origin = bulletAttack.origin;

            int edges = 5;
            float radiansPerRotation = 2f * Mathf.PI / edges;
            float distanceFromCenter = 8f;

            for (int i = 0; i < edges; i++)
            {
                Vector3 currentForward = forwardDirection;
                Vector3 newForward = currentForward;
                if (i != 0) //Rotate Vector laterally
                {
                    float cos = Mathf.Cos(i * radiansPerRotation);
                    float sin = Mathf.Sin(i * radiansPerRotation);

                    float x2 = currentForward.x * cos - currentForward.z * sin;
                    float z2 = currentForward.x * sin + currentForward.z * cos;
                    newForward.x = x2;
                    newForward.z = z2;
                }

                Vector3 shotOrigin = origin + distanceFromCenter * newForward;
                bulletAttack.origin = shotOrigin;
                bulletAttack.procChainMask = default;
                bulletAttack.Fire();
            }

            //This causes distribution to vary based on what heigh the skill was used. Bad for consistency.
            /*
            for (int i = 0; i < edges; i++)
            {
                Vector3 currentForward = forwardDirection;
                if (i != 0) //Rotate Vector laterally
                {
                    float cos = Mathf.Cos(i * radiansPerRotation);
                    float sin = Mathf.Sin(i * radiansPerRotation);

                    float x2 = currentForward.x * cos - currentForward.z * sin;
                    float z2 = currentForward.x * sin + currentForward.z * cos;
                    currentForward.x = x2;
                    currentForward.z = z2;
                }
                currentForward.Normalize();

                //Apply negative vertical modifier.
                currentForward.y = -1.8f;

                bulletAttack.aimVector = currentForward;
                bulletAttack.procChainMask = default;
                bulletAttack.Fire();
            }*/
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();

            if (base.cameraTargetParams)
            {
                base.cameraTargetParams.fovOverride = Mathf.Lerp(Commando.DodgeState.dodgeFOV, 60f, base.fixedAge / this.duration);
            }

            if (base.fixedAge >= this.duration && base.isAuthority)
            {
                this.outer.SetNextStateToMain();
                return;
            }
        }

        public override InterruptPriority GetMinimumInterruptPriority()
        {
            return InterruptPriority.PrioritySkill;
        }
    }
}
