using System.Collections;
using UnityEngine;

namespace MJ
{
    /// <summary>
    /// 적 공통. 동시 150마리를 가정하므로 Update를 가볍게 유지한다.
    /// Update 안에서 GetComponent / Find / LINQ 를 쓰지 말 것.
    /// </summary>
    public abstract class EnemyBase : MonoBehaviour
    {
        [Header("데이터")]
        public EnemyDefinition definition;

        [Header("표현")]
        public SpriteRenderer sprite;
        public GameObject deathVfxPrefab;

        [HideInInspector] public EnemySpawner owner;

        protected static Transform playerTf;
        protected static PlayerHealth playerHp;
        protected static WeightSystem playerWeight;

        protected float hp, maxHp;
        protected float contactTimer;
        protected Vector2 knockbackVel;
        protected float slowUntil, slowPct;
        protected float burnUntil, burnDps, burnTick;

        public bool IsAlive => hp > 0f;

        protected virtual void OnEnable()
        {
            CachePlayer();
            float scale = definition != null && GameManager.Instance != null
                ? definition.hpScale.Evaluate(GameManager.Instance.Elapsed) : 1f;
            maxHp = (definition != null ? definition.maxHp : 20f) * Mathf.Max(0.5f, scale);
            hp = maxHp;
            contactTimer = 0f;
            knockbackVel = Vector2.zero;
            slowUntil = burnUntil = 0f;
            if (sprite != null) sprite.color = Color.white;
        }

        protected static void CachePlayer()
        {
            if (playerTf != null) return;
            var go = GameObject.FindGameObjectWithTag("Player");
            if (go == null) return;
            playerTf = go.transform;
            playerHp = go.GetComponent<PlayerHealth>();
            playerWeight = go.GetComponent<WeightSystem>();
        }

        protected float CurrentSpeed
        {
            get
            {
                float s = definition != null ? definition.moveSpeed : 2.4f;
                if (Time.time < slowUntil) s *= Mathf.Max(0.2f, 1f - slowPct * 0.01f);
                return s;
            }
        }

        protected virtual void Update()
        {
            if (playerTf == null) { CachePlayer(); return; }

            float dt = Time.deltaTime;

            // 화상
            if (Time.time < burnUntil)
            {
                burnTick -= dt;
                if (burnTick <= 0f)
                {
                    burnTick = 0.5f;
                    TakeDamage(burnDps * 0.5f, Vector2.zero, false);
                }
            }

            if (knockbackVel.sqrMagnitude > 0.02f)
            {
                transform.position += (Vector3)(knockbackVel * dt);
                knockbackVel = Vector2.Lerp(knockbackVel, Vector2.zero, dt * 8f);
            }
            else
            {
                Behave(dt);
            }

            if (contactTimer > 0f) contactTimer -= dt;
        }

        /// <summary>적 종류별 이동/공격 로직.</summary>
        protected abstract void Behave(float dt);

        /// <summary>정예 개체로 승격. 스폰 직후에만 호출한다.</summary>
        public void SetElite(float hpMult, float scale)
        {
            maxHp *= hpMult;
            hp = maxHp;
            transform.localScale = Vector3.one * scale;
            if (sprite != null) sprite.color = new Color(1f, 0.62f, 0.3f);
        }

        public void ApplySlow(float pct, float duration)
        {
            slowPct = Mathf.Max(slowPct, pct);
            slowUntil = Time.time + duration;
        }

        public void ApplyBurn(float dps, float duration)
        {
            burnDps = Mathf.Max(burnDps, dps);
            burnUntil = Time.time + duration;
        }

        public void TakeDamage(float amount, Vector2 knockback, bool showFx = true)
        {
            if (hp <= 0f) return;

            hp -= amount;
            knockbackVel += knockback;

            // 강한 타격에만 정지를 건다. 총알 한 발마다 걸면 게임이 끊긴다.
            if (showFx && amount >= maxHp * 0.5f) HitStop.Play(0.045f);

            if (showFx && sprite != null)
            {
                StopAllCoroutines();
                StartCoroutine(Fx.Flash(sprite, Color.white, 0.05f));
            }

            if (hp <= 0f) Die();
        }

        protected virtual void Die()
        {
            if (deathVfxPrefab != null)
                Instantiate(deathVfxPrefab, transform.position, Quaternion.identity);

            if (definition != null && Random.value <= definition.dropChance)
                ScrapSpawner.Spawn(transform.position, definition.scrapValue);

            // 처치 폭발 (explode_on_kill)
            var pc = playerTf != null ? playerTf.GetComponent<PlayerController>() : null;
            if (pc != null && pc.stats.explodeOnKill > 0f)
                ExplodeOnKill(pc.stats.explodeOnKill);

            if (GameManager.Instance != null) GameManager.Instance.Stats.kills++;
            AudioManager.Play(AudioManager.Sfx.EnemyDie);

            if (owner != null) owner.Release(this);
            else gameObject.SetActive(false);
        }

        void ExplodeOnKill(float dmg)
        {
            var hits = Physics2D.OverlapCircleAll(transform.position, 1.8f);
            for (int i = 0; i < hits.Length; i++)
            {
                if (!hits[i].CompareTag("Enemy")) continue;
                var e = hits[i].GetComponent<EnemyBase>();
                if (e != null && e != this) e.TakeDamage(dmg, Vector2.zero, false);
            }
        }

        protected virtual void OnTriggerStay2D(Collider2D other)
        {
            if (contactTimer > 0f || !other.CompareTag("Player")) return;
            if (playerHp == null) return;

            float dmg = definition != null ? definition.contactDamage : 8f;
            playerHp.TakeDamage(dmg);
            contactTimer = definition != null ? definition.contactInterval : 0.6f;

            // 과적 보너스: 충돌한 적에게 피해
            var pc = other.GetComponent<PlayerController>();
            if (playerWeight != null && playerWeight.IsOverloaded && pc != null)
            {
                float back = playerWeight.overloadContactDamage + pc.stats.contactDamageAdd;
                Vector2 dir = ((Vector2)transform.position - (Vector2)other.transform.position).normalized;
                TakeDamage(back * pc.stats.overloadBonus, dir * 6f);
            }
        }
    }

    /// <summary>고철 쥐 — 단순 추적. 수가 많아 압박을 만든다.</summary>
    public class EnemyChaser : EnemyBase
    {
        protected override void Behave(float dt)
        {
            Vector2 d = (Vector2)playerTf.position - (Vector2)transform.position;
            float sq = d.sqrMagnitude;
            if (sq > 0.0001f)
                transform.position += (Vector3)(d / Mathf.Sqrt(sq) * CurrentSpeed * dt);
        }
    }

    /// <summary>압축기 — 조준 → 경고선 → 돌진 → 경직.</summary>
    public class EnemyRammer : EnemyBase
    {
        enum Phase { Approach, Telegraph, Charge, Recover }

        [Header("돌진")]
        public float telegraphTime = 0.8f;
        public float chargeSpeed = 13f;
        public float chargeTime = 0.55f;
        public float recoverTime = 0.9f;
        public float triggerRange = 6.5f;
        public GameObject warningLine;      // 바닥 경고선 데칼

        Phase phase = Phase.Approach;
        float phaseTimer;
        Vector2 chargeDir;

        protected override void OnEnable()
        {
            base.OnEnable();
            phase = Phase.Approach;
            phaseTimer = 0f;
            if (warningLine != null) warningLine.SetActive(false);
        }

        protected override void Behave(float dt)
        {
            phaseTimer -= dt;

            switch (phase)
            {
                case Phase.Approach:
                    {
                        Vector2 d = (Vector2)playerTf.position - (Vector2)transform.position;
                        float dist = d.magnitude;
                        if (dist > 0.01f)
                            transform.position += (Vector3)(d / dist * CurrentSpeed * dt);

                        if (dist <= triggerRange) EnterTelegraph();
                        break;
                    }
                case Phase.Telegraph:
                    if (phaseTimer <= 0f) EnterCharge();
                    break;

                case Phase.Charge:
                    transform.position += (Vector3)(chargeDir * chargeSpeed * dt);
                    if (phaseTimer <= 0f)
                    {
                        phase = Phase.Recover;
                        phaseTimer = recoverTime;
                    }
                    break;

                case Phase.Recover:
                    if (phaseTimer <= 0f) phase = Phase.Approach;
                    break;
            }
        }

        void EnterTelegraph()
        {
            phase = Phase.Telegraph;
            phaseTimer = telegraphTime;
            chargeDir = ((Vector2)playerTf.position - (Vector2)transform.position).normalized;

            if (warningLine != null)
            {
                warningLine.SetActive(true);
                warningLine.transform.right = chargeDir;
            }
            AudioManager.Play(AudioManager.Sfx.Telegraph);
        }

        void EnterCharge()
        {
            phase = Phase.Charge;
            phaseTimer = chargeTime;
            if (warningLine != null) warningLine.SetActive(false);
        }

        protected override void Die()
        {
            if (warningLine != null) warningLine.SetActive(false);
            base.Die();
        }
    }

    /// <summary>용접 드론 — 거리를 유지하며 느린 투사체를 쏜다.</summary>
    public class EnemyDrone : EnemyBase
    {
        [Header("사격")]
        public float preferredDistance = 6f;
        public float fireInterval = 2.2f;
        public float projectileDamage = 10f;
        public EnemyProjectile projectilePrefab;
        public Transform muzzle;

        float fireTimer;
        static SimplePool<EnemyProjectile> shared;

        protected override void OnEnable()
        {
            base.OnEnable();
            fireTimer = Random.Range(0.5f, fireInterval);

            if (shared == null && projectilePrefab != null)
            {
                var root = new GameObject("EnemyProjectilePool").transform;
                shared = new SimplePool<EnemyProjectile>(projectilePrefab, root, 40, 120);
            }
        }

        protected override void Behave(float dt)
        {
            Vector2 d = (Vector2)playerTf.position - (Vector2)transform.position;
            float dist = d.magnitude;
            if (dist < 0.01f) return;
            Vector2 dir = d / dist;

            // 선호 거리 유지
            if (dist > preferredDistance + 0.6f)
                transform.position += (Vector3)(dir * CurrentSpeed * dt);
            else if (dist < preferredDistance - 0.6f)
                transform.position -= (Vector3)(dir * CurrentSpeed * dt);

            fireTimer -= dt;
            if (fireTimer <= 0f)
            {
                fireTimer = fireInterval;
                Fire(dir);
            }
        }

        void Fire(Vector2 dir)
        {
            if (shared == null) return;
            var p = shared.Get();
            if (p == null) return;

            p.transform.position = muzzle != null ? muzzle.position : transform.position;
            p.gameObject.SetActive(true);
            p.Launch(dir, projectileDamage);
        }
    }
}
