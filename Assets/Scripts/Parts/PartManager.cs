using System;
using System.Collections.Generic;
using UnityEngine;

namespace MJ
{
    /// <summary>
    /// 장착 부품 목록의 단일 소유자. 여기를 거치지 않고 스탯을 바꾸는 코드를 만들지 말 것.
    ///
    /// 융합 규칙(확정):
    ///  - 융합 부품(isFused)은 다시 융합 재료로 쓸 수 없다
    ///  - 기본 부품이 2개 미만이면 융합 이벤트는 다음 융합 레벨로 이월된다
    /// </summary>
    public class PartManager : MonoBehaviour
    {
        [Header("참조")]
        public PlayerController player;
        public WeightSystem weight;
        public PlayerVisual visual;
        public PartDatabase database;

        [Header("배출")]
        public float ejectDamage = 45f;
        public float ejectRadius = 3.4f;
        public float ejectKnockback = 14f;
        public float ejectSpeedBoostDuration = 1.6f;

        readonly List<RuntimePart> parts = new List<RuntimePart>();
        public IReadOnlyList<RuntimePart> Parts => parts;

        /// <summary>기본 부품(비융합)만. 융합 재료 후보.</summary>
        public List<RuntimePart> BaseParts
        {
            get
            {
                var list = new List<RuntimePart>();
                for (int i = 0; i < parts.Count; i++)
                    if (!parts[i].isFused) list.Add(parts[i]);
                return list;
            }
        }

        public int TotalWeight => weight != null ? weight.TotalWeight : 0;
        public int PendingFusions { get; private set; }

        public event Action OnPartsChanged;

        void Start() => Recalculate();

        // ---------- 장착 ----------

        public void Equip(PartDefinition def)
        {
            Equip(RuntimePart.FromDefinition(def));
        }

        public void Equip(RuntimePart part)
        {
            parts.Add(part);
            visual?.AttachPart(part);
            Recalculate();
        }

        /// <summary>융합 성공 시: 재료 2개 제거 + 결과 1개 장착.</summary>
        public void ApplyFusion(RuntimePart a, RuntimePart b, RuntimePart result)
        {
            RemoveInternal(a);
            RemoveInternal(b);
            parts.Add(result);
            visual?.AttachPart(result);
            Recalculate();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.Stats.fusionCount++;
                if (result.isFallback) GameManager.Instance.Stats.fallbackCount++;
            }
        }

        void RemoveInternal(RuntimePart p)
        {
            if (p == null) return;
            parts.Remove(p);
            visual?.DetachPart(p);
        }

        // ---------- 긴급 배출 ----------

        /// <summary>
        /// 가장 무거운 부품을 배출한다.
        /// (최근 장착 부품 배출은 플레이어의 의도와 어긋나므로 채택하지 않음)
        /// </summary>
        public bool EjectHeaviest()
        {
            if (parts.Count == 0) return false;

            int idx = 0;
            for (int i = 1; i < parts.Count; i++)
                if (parts[i].weight > parts[idx].weight) idx = i;

            var target = parts[idx];
            RemoveInternal(target);
            Recalculate();

            ExplodeAround();
            player?.GrantSpeedBoost(ejectSpeedBoostDuration);

            if (GameManager.Instance != null) GameManager.Instance.Stats.partsEjected++;
            ScreenShake.Heavy();
            HitStop.Play(0.07f);
            AudioManager.Play(AudioManager.Sfx.PartEject);
            return true;
        }

        void ExplodeAround()
        {
            var hits = Physics2D.OverlapCircleAll(transform.position, ejectRadius);
            for (int i = 0; i < hits.Length; i++)
            {
                if (!hits[i].CompareTag("Enemy")) continue;
                var e = hits[i].GetComponent<EnemyBase>();
                if (e == null) continue;

                Vector2 dir = ((Vector2)hits[i].transform.position - (Vector2)transform.position).normalized;
                e.TakeDamage(ejectDamage, dir * ejectKnockback);
            }
        }

        /// <summary>배출 대상 미리보기(UI 표시용).</summary>
        public RuntimePart PreviewEjectTarget()
        {
            if (parts.Count == 0) return null;
            int idx = 0;
            for (int i = 1; i < parts.Count; i++)
                if (parts[i].weight > parts[idx].weight) idx = i;
            return parts[idx];
        }

        // ---------- 융합 이벤트 ----------

        /// <summary>융합 레벨 도달. 조건 미달이면 이월하고 false를 반환한다.</summary>
        public bool CanStartFusion()
        {
            return BaseParts.Count >= 2;
        }

        public void DeferFusion() => PendingFusions++;

        public bool TryConsumePendingFusion()
        {
            if (PendingFusions > 0 && CanStartFusion()) { PendingFusions--; return true; }
            return false;
        }

        // ---------- 계산 ----------

        public void Recalculate()
        {
            if (player != null) AtomApplier.Apply(parts, player.stats);
            weight?.Recalculate(parts);
            visual?.RefreshTier(weight != null ? weight.Tier : WeightTier.Light);

            if (GameManager.Instance != null)
                GameManager.Instance.Stats.maxWeight =
                    Mathf.Max(GameManager.Instance.Stats.maxWeight, TotalWeight);

            OnPartsChanged?.Invoke();
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, ejectRadius);
        }
    }
}
