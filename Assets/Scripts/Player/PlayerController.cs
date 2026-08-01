using System;
using System.Collections;
using UnityEngine;

namespace MJ
{
    /// <summary>
    /// WASD 이동 + Space 대시 + 마우스 조준 + 우클릭 긴급 배출.
    /// 몸통 스프라이트는 회전시키지 않고 좌우 플립만 한다(시안이 정면 뷰이므로).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour
    {
        [Header("참조")]
        public PlayerBaseStats baseStats;
        public Transform aimPivot;
        public SpriteRenderer bodyRenderer;
        public WeightSystem weight;
        public PartManager partManager;

        [Header("대시")]
        public TrailRenderer dashTrail;

        public StatBlock stats = new StatBlock();

        Rigidbody2D rb;
        Camera cam;
        Vector2 input;
        Vector2 aimDir = Vector2.right;

        float dashTimer, dashCdTimer;
        Vector2 dashVel;
        float speedBoostTimer;

        public bool IsDashing => dashTimer > 0f;
        public Vector2 AimDirection => aimDir;
        public float DashCooldown01 =>
            CurrentDashCooldown <= 0f ? 1f : Mathf.Clamp01(1f - dashCdTimer / CurrentDashCooldown);

        float BaseMoveSpeed => baseStats != null ? baseStats.moveSpeed : 5.5f;

        public float CurrentMoveSpeed
        {
            get
            {
                float boost = speedBoostTimer > 0f ? 1.45f : 1f;
                return BaseMoveSpeed * stats.moveSpeedMult * boost
                     * (weight != null ? weight.SpeedFactor : 1f);
            }
        }

        float CurrentDashCooldown
        {
            get
            {
                float cd = baseStats != null ? baseStats.dashCooldown : 1.6f;
                return cd * stats.dashCdMult * (weight != null ? weight.DashCdFactor : 1f);
            }
        }

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.bodyType = RigidbodyType2D.Kinematic;
            cam = Camera.main;
            if (dashTrail != null) dashTrail.emitting = false;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.State != GameState.Playing && gm.State != GameState.Boss) return;

            input.x = Input.GetAxisRaw("Horizontal");
            input.y = Input.GetAxisRaw("Vertical");
            if (input.sqrMagnitude > 1f) input.Normalize();

            if (cam != null)
            {
                Vector3 mw = cam.ScreenToWorldPoint(Input.mousePosition);
                Vector2 d = (Vector2)mw - (Vector2)transform.position;
                if (d.sqrMagnitude > 0.0001f) aimDir = d.normalized;
            }
            if (aimPivot != null) aimPivot.right = aimDir;
            if (bodyRenderer != null && Mathf.Abs(aimDir.x) > 0.05f)
                bodyRenderer.flipX = aimDir.x < 0f;

            float dt = Time.deltaTime;
            if (dashCdTimer > 0f) dashCdTimer -= dt;
            if (speedBoostTimer > 0f) speedBoostTimer -= dt;
            if (dashTimer > 0f)
            {
                dashTimer -= dt;
                if (dashTimer <= 0f && dashTrail != null) dashTrail.emitting = false;
            }

            if (Input.GetKeyDown(KeyCode.Space) && dashCdTimer <= 0f && dashTimer <= 0f)
                StartDash();

            if (Input.GetMouseButtonDown(1))
                partManager?.EjectHeaviest();
        }

        void StartDash()
        {
            Vector2 dir = input.sqrMagnitude > 0.01f ? input.normalized : aimDir;
            float dist = baseStats != null ? baseStats.dashDistance : 3.2f;
            float dur = baseStats != null ? baseStats.dashDuration : 0.14f;

            dashVel = dir * (dist / dur);
            dashTimer = dur;
            dashCdTimer = CurrentDashCooldown;
            if (dashTrail != null) dashTrail.emitting = true;
            AudioManager.Play(AudioManager.Sfx.Dash);
        }

        public void GrantSpeedBoost(float seconds) => speedBoostTimer = Mathf.Max(speedBoostTimer, seconds);

        void FixedUpdate()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.State != GameState.Playing && gm.State != GameState.Boss) return;

            Vector2 v = IsDashing ? dashVel : input * CurrentMoveSpeed;
            rb.MovePosition(rb.position + v * Time.fixedDeltaTime);
        }
    }

    /// <summary>플레이어 체력. 대시 중 무적 + 피격 후 짧은 무적.</summary>
    public class PlayerHealth : MonoBehaviour
    {
        [Header("참조")]
        public PlayerController player;
        public PlayerBaseStats baseStats;
        public SpriteRenderer bodyRenderer;
        public WeightSystem weight;

        [Header("설정")]
        public float invulnerableTime = 0.35f;

        public float CurrentHp { get; private set; }
        public float MaxHp => (baseStats != null ? baseStats.maxHp : 100f)
                            + (player != null ? player.stats.maxHpAdd : 0);

        public event Action OnDeath;
        public event Action<float, float> OnHpChanged;

        float invulTimer;
        bool dead;

        void Start()
        {
            CurrentHp = MaxHp;
            OnHpChanged?.Invoke(CurrentHp, MaxHp);
        }

        void Update()
        {
            if (invulTimer > 0f) invulTimer -= Time.deltaTime;
        }

        public void TakeDamage(float amount)
        {
            if (dead || invulTimer > 0f) return;
            if (player != null && player.IsDashing) return;

            float armor = player != null ? player.stats.armorAdd : 0f;
            float final = Mathf.Max(1f, amount - armor);

            CurrentHp -= final;
            invulTimer = invulnerableTime;
            OnHpChanged?.Invoke(CurrentHp, MaxHp);

            if (GameManager.Instance != null) GameManager.Instance.Stats.tookNoDamage = false;

            if (bodyRenderer != null) StartCoroutine(Fx.Flash(bodyRenderer, Color.white, 0.06f));
            ScreenShake.Light();
            AudioManager.Play(AudioManager.Sfx.PlayerHit);

            if (CurrentHp <= 0f)
            {
                dead = true;
                CurrentHp = 0f;
                OnDeath?.Invoke();
            }
        }

        public void Heal(float amount)
        {
            if (dead) return;
            CurrentHp = Mathf.Min(MaxHp, CurrentHp + amount);
            OnHpChanged?.Invoke(CurrentHp, MaxHp);
        }

        /// <summary>흡혈 처리. 적 처치 시 WeaponController/EnemyBase가 호출한다.</summary>
        public void OnDealtDamage(float damage)
        {
            if (player == null || player.stats.lifestealPct <= 0f) return;
            Heal(damage * player.stats.lifestealPct * 0.01f);
        }
    }
}
