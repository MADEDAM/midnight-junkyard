using UnityEngine;

namespace MJ
{
    /// <summary>기본 자동 공격. 투사체는 반드시 풀링한다.</summary>
    public class WeaponController : MonoBehaviour
    {
        [Header("참조")]
        public PlayerController player;
        public PlayerHealth health;
        public PlayerBaseStats baseStats;
        public Transform muzzle;
        public Projectile projectilePrefab;

        [Header("발사")]
        public float spreadDegrees = 9f;
        public int poolSize = 96;

        SimplePool<Projectile> pool;
        float timer;

        void Awake()
        {
            var root = new GameObject("ProjectilePool").transform;
            root.SetParent(null);
            pool = new SimplePool<Projectile>(projectilePrefab, root, poolSize, poolSize * 2);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.State != GameState.Playing && gm.State != GameState.Boss) return;

            var s = player.stats;
            float baseInterval = baseStats != null ? baseStats.attackInterval : 0.45f;
            float interval = baseInterval / Mathf.Max(0.05f, s.attackSpeedMult);

            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                Fire(s);
                timer = interval;
            }
        }

        void Fire(StatBlock s)
        {
            int count = 1 + s.projectileCount;
            float dmg = (baseStats != null ? baseStats.attackDamage : 10f) * s.damageMult;
            float speed = baseStats != null ? baseStats.projectileSpeed : 11f;
            Vector2 baseDir = player.AimDirection;
            Vector3 origin = muzzle != null ? muzzle.position : transform.position;

            for (int i = 0; i < count; i++)
            {
                var p = pool.Get();
                if (p == null) return;

                float offset = (count == 1) ? 0f
                    : Mathf.Lerp(-spreadDegrees, spreadDegrees, i / (float)(count - 1));
                Vector2 dir = Quaternion.Euler(0, 0, offset) * baseDir;

                p.transform.position = origin;
                p.gameObject.SetActive(true);
                p.Launch(dir, speed, dmg, s.pierce, s.knockbackMult, s.slowPct, s.burnDps, health);
            }

            AudioManager.Play(AudioManager.Sfx.Shoot);
        }
    }

    public class Projectile : MonoBehaviour
    {
        public float lifetime = 2.2f;
        public SpriteRenderer sprite;

        Vector2 dir;
        float speed, damage, knockback, slow, burn;
        int pierceLeft;
        float life;
        PlayerHealth owner;

        public void Launch(Vector2 direction, float spd, float dmg, int pierce,
                           float knockbackMult, float slowPct, float burnDps, PlayerHealth ownerHealth)
        {
            dir = direction.normalized;
            speed = spd;
            damage = dmg;
            pierceLeft = pierce;
            knockback = 6f * knockbackMult;
            slow = slowPct;
            burn = burnDps;
            owner = ownerHealth;
            life = lifetime;
            transform.right = dir;
        }

        void Update()
        {
            transform.position += (Vector3)(dir * speed * Time.deltaTime);
            life -= Time.deltaTime;
            if (life <= 0f) gameObject.SetActive(false);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (other.CompareTag("Boss"))
            {
                var boss = other.GetComponentInParent<BossController>();
                if (boss != null)
                {
                    boss.TakeDamage(damage);
                    owner?.OnDealtDamage(damage);
                    gameObject.SetActive(false);   // 보스는 관통하지 않는다
                }
                return;
            }

            if (!other.CompareTag("Enemy")) return;
            var e = other.GetComponent<EnemyBase>();
            if (e == null) return;

            e.TakeDamage(damage, dir * knockback);
            if (slow > 0f) e.ApplySlow(slow, 1.5f);
            if (burn > 0f) e.ApplyBurn(burn, 2f);
            owner?.OnDealtDamage(damage);

            if (pierceLeft-- <= 0) gameObject.SetActive(false);
        }
    }

    /// <summary>적이 쏘는 투사체(용접 드론). 과적 상태 플레이어는 일정 확률로 파괴한다.</summary>
    public class EnemyProjectile : MonoBehaviour
    {
        public float speed = 5.5f;
        public float damage = 10f;
        public float lifetime = 4f;

        Vector2 dir;
        float life;

        public void Launch(Vector2 direction, float dmg)
        {
            dir = direction.normalized;
            damage = dmg;
            life = lifetime;
            transform.right = dir;
        }

        void Update()
        {
            transform.position += (Vector3)(dir * speed * Time.deltaTime);
            life -= Time.deltaTime;
            if (life <= 0f) gameObject.SetActive(false);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.CompareTag("Player")) return;

            var weight = other.GetComponent<WeightSystem>();
            if (weight != null && weight.IsOverloaded
                && Random.value < weight.overloadProjectileBreak)
            {
                // 과적 보너스: 투사체 파괴
                gameObject.SetActive(false);
                return;
            }

            var hp = other.GetComponent<PlayerHealth>();
            if (hp != null) hp.TakeDamage(damage);
            gameObject.SetActive(false);
        }
    }
}
