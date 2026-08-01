using System;
using System.Collections;
using UnityEngine;

namespace MJ
{
    /// <summary>
    /// 폐기장 관리자. 2단계 확정(3단계와 압축벽은 삭제됨).
    ///
    /// 1단계 수거: 집게팔 근접 공격 + 직선 돌진 + 고철 흡인
    /// 2단계 압축(체력 60% 이하): 바닥 위험 구역 + 돌진 속도 증가 + 공격 간격 감소
    /// </summary>
    public class BossController : MonoBehaviour
    {
        public enum Phase { Idle, One, Two, Dead }

        [Header("능력치")]
        public float maxHp = 3000f;
        public float phaseTwoThreshold = 0.6f;
        public float moveSpeed = 1.8f;

        [Header("공격: 집게팔")]
        public float clawDamage = 22f;
        public float clawRange = 2.6f;
        public float clawInterval = 2.6f;
        public GameObject clawTelegraph;

        [Header("공격: 돌진")]
        public float chargeDamage = 28f;
        public float chargeSpeed = 12f;
        public float chargeTime = 0.9f;
        public float chargeInterval = 6f;
        public float chargeTelegraphTime = 1.0f;
        public GameObject chargeTelegraph;

        [Header("2단계: 위험 구역")]
        public GameObject hazardPrefab;
        public float hazardInterval = 2.4f;
        public float hazardRadius = 8f;

        [Header("표현")]
        public SpriteRenderer sprite;
        public GameObject bossRoot;
        public GameObject shutter;
        public ParticleSystem deathVfx;

        public Phase CurrentPhase { get; private set; } = Phase.Idle;
        public float Hp01 => maxHp <= 0f ? 0f : Mathf.Clamp01(hp / maxHp);

        public event Action OnBossDefeated;
        public event Action<Phase> OnPhaseChanged;

        float hp;
        float clawTimer, chargeTimer, hazardTimer;
        bool charging;
        Vector2 chargeDir;
        Transform player;
        PlayerHealth playerHp;

        void Awake()
        {
            if (bossRoot != null) bossRoot.SetActive(false);
            if (shutter != null) shutter.SetActive(false);
        }

        public void Appear()
        {
            var go = GameObject.FindGameObjectWithTag("Player");
            if (go != null) { player = go.transform; playerHp = go.GetComponent<PlayerHealth>(); }

            hp = maxHp;
            if (bossRoot != null) bossRoot.SetActive(true);
            SetPhase(Phase.One);

            clawTimer = clawInterval;
            chargeTimer = chargeInterval;
            hazardTimer = hazardInterval;

            AudioManager.Play(AudioManager.Sfx.BossWarning);
            ScreenShake.Heavy();
            StartCoroutine(EntranceRoutine());
        }

        IEnumerator EntranceRoutine()
        {
            // 등장 연출: 잠시 조작 불가 없이 카메라만 흔들고 사이렌
            yield return new WaitForSeconds(1.4f);
        }

        void Update()
        {
            if (CurrentPhase != Phase.One && CurrentPhase != Phase.Two) return;
            if (player == null) return;

            float dt = Time.deltaTime;

            if (charging) return;   // 돌진 코루틴이 이동을 담당

            // 이동
            Vector2 d = (Vector2)player.position - (Vector2)transform.position;
            float dist = d.magnitude;
            float speed = moveSpeed * (CurrentPhase == Phase.Two ? 1.3f : 1f);
            if (dist > clawRange * 0.8f && dist > 0.01f)
                transform.position += (Vector3)(d / dist * speed * dt);

            // 집게팔
            clawTimer -= dt;
            if (clawTimer <= 0f && dist <= clawRange * 1.3f)
            {
                clawTimer = clawInterval * (CurrentPhase == Phase.Two ? 0.65f : 1f);
                StartCoroutine(ClawRoutine());
            }

            // 돌진
            chargeTimer -= dt;
            if (chargeTimer <= 0f)
            {
                chargeTimer = chargeInterval * (CurrentPhase == Phase.Two ? 0.7f : 1f);
                StartCoroutine(ChargeRoutine());
            }

            // 2단계 위험 구역
            if (CurrentPhase == Phase.Two && hazardPrefab != null)
            {
                hazardTimer -= dt;
                if (hazardTimer <= 0f)
                {
                    hazardTimer = hazardInterval;
                    SpawnHazard();
                }
            }
        }

        IEnumerator ClawRoutine()
        {
            if (clawTelegraph != null) clawTelegraph.SetActive(true);
            yield return new WaitForSeconds(0.55f);
            if (clawTelegraph != null) clawTelegraph.SetActive(false);

            if (player != null && playerHp != null)
            {
                float dist = Vector2.Distance(player.position, transform.position);
                if (dist <= clawRange) playerHp.TakeDamage(clawDamage);
            }
            ScreenShake.Light();
        }

        IEnumerator ChargeRoutine()
        {
            charging = true;

            chargeDir = ((Vector2)player.position - (Vector2)transform.position).normalized;
            if (chargeTelegraph != null)
            {
                chargeTelegraph.SetActive(true);
                chargeTelegraph.transform.right = chargeDir;
            }
            AudioManager.Play(AudioManager.Sfx.Telegraph);
            yield return new WaitForSeconds(chargeTelegraphTime);
            if (chargeTelegraph != null) chargeTelegraph.SetActive(false);

            float speed = chargeSpeed * (CurrentPhase == Phase.Two ? 1.25f : 1f);
            float t = 0f;
            bool hitThisCharge = false;

            while (t < chargeTime)
            {
                t += Time.deltaTime;
                transform.position += (Vector3)(chargeDir * speed * Time.deltaTime);

                if (!hitThisCharge && player != null && playerHp != null
                    && Vector2.Distance(player.position, transform.position) < 1.6f)
                {
                    playerHp.TakeDamage(chargeDamage);
                    hitThisCharge = true;
                    ScreenShake.Heavy();
                }
                yield return null;
            }

            yield return new WaitForSeconds(0.6f);  // 돌진 후 경직
            charging = false;
        }

        void SpawnHazard()
        {
            Vector2 pos = (Vector2)transform.position + Random.insideUnitCircle * hazardRadius;
            var h = Instantiate(hazardPrefab, pos, Quaternion.identity);
            Destroy(h, 4f);
        }

        public void TakeDamage(float amount)
        {
            if (CurrentPhase == Phase.Dead || CurrentPhase == Phase.Idle) return;

            hp -= amount;
            if (sprite != null) StartCoroutine(Fx.Flash(sprite, Color.white, 0.05f));

            if (CurrentPhase == Phase.One && Hp01 <= phaseTwoThreshold)
                SetPhase(Phase.Two);

            if (hp <= 0f) Die();
        }

        void SetPhase(Phase p)
        {
            CurrentPhase = p;
            OnPhaseChanged?.Invoke(p);

            if (p == Phase.Two)
            {
                AudioManager.Play(AudioManager.Sfx.BossWarning);
                ScreenShake.Heavy();
            }
        }

        void Die()
        {
            SetPhase(Phase.Dead);
            if (deathVfx != null) deathVfx.Play();
            if (bossRoot != null) bossRoot.SetActive(false);
            if (shutter != null) shutter.SetActive(true);
            ScreenShake.Heavy();
            OnBossDefeated?.Invoke();
        }

    }

    /// <summary>바닥 위험 구역. 밟으면 지속 피해.</summary>
    public class HazardZone : MonoBehaviour
    {
        public float damagePerTick = 12f;
        public float tickInterval = 0.6f;
        public float activateDelay = 0.8f;
        public SpriteRenderer warning;
        public SpriteRenderer active;

        float tickTimer;
        bool activated;

        void OnEnable()
        {
            activated = false;
            tickTimer = 0f;
            if (warning != null) warning.enabled = true;
            if (active != null) active.enabled = false;
            Invoke(nameof(Activate), activateDelay);
        }

        void Activate()
        {
            activated = true;
            if (warning != null) warning.enabled = false;
            if (active != null) active.enabled = true;
        }

        void Update()
        {
            if (tickTimer > 0f) tickTimer -= Time.deltaTime;
        }

        void OnTriggerStay2D(Collider2D other)
        {
            if (!activated || tickTimer > 0f) return;
            if (!other.CompareTag("Player")) return;

            var hp = other.GetComponent<PlayerHealth>();
            if (hp != null) hp.TakeDamage(damagePerTick);
            tickTimer = tickInterval;
        }
    }
}
