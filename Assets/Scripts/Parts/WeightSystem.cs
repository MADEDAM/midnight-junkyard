using System;
using System.Collections.Generic;
using UnityEngine;

namespace MJ
{
    /// <summary>
    /// 무게 → 단계 → 이동/대시 보정 + 과적 보너스.
    /// speedFloor는 절대 지우지 말 것. 없으면 과적에서 조작이 불가능해진다.
    /// </summary>
    public class WeightSystem : MonoBehaviour
    {
        [Header("단계 경계 (총 무게)")]
        public int mediumThreshold = 8;
        public int overloadThreshold = 16;

        [Header("이동 보정")]
        public float speedPenaltyPerWeight = 0.018f;
        [Tooltip("무게로 인한 최저 이동속도 배율. 안전장치이므로 제거 금지.")]
        public float speedFloor = 0.55f;

        [Header("대시 보정")]
        public float dashCdPenaltyPerWeight = 0.02f;
        public float dashCdCeil = 1.9f;

        [Header("과적 전용 보너스")]
        public float overloadContactDamage = 10f;
        [Range(0f, 1f)] public float overloadKnockbackResist = 0.7f;
        [Tooltip("과적 상태에서 적 투사체를 파괴할 확률")]
        [Range(0f, 1f)] public float overloadProjectileBreak = 0.35f;

        public int TotalWeight { get; private set; }
        public WeightTier Tier { get; private set; } = WeightTier.Light;
        public float SpeedFactor { get; private set; } = 1f;
        public float DashCdFactor { get; private set; } = 1f;

        public event Action<WeightTier> OnTierChanged;

        public void Recalculate(IReadOnlyList<RuntimePart> parts)
        {
            int w = 0;
            for (int i = 0; i < parts.Count; i++) w += parts[i].weight;
            TotalWeight = w;

            SpeedFactor = Mathf.Max(speedFloor, 1f - w * speedPenaltyPerWeight);
            DashCdFactor = Mathf.Min(dashCdCeil, 1f + w * dashCdPenaltyPerWeight);

            var newTier = w >= overloadThreshold ? WeightTier.Overload
                        : w >= mediumThreshold ? WeightTier.Medium
                        : WeightTier.Light;

            if (newTier != Tier)
            {
                Tier = newTier;
                OnTierChanged?.Invoke(Tier);
            }
        }

        public bool IsOverloaded => Tier == WeightTier.Overload;

        public string TierLabel => Tier == WeightTier.Light ? "경량"
                                 : Tier == WeightTier.Medium ? "중량" : "과적";

        /// <summary>Worker에 보낼 값. 프롬프트/캐시 키에 그대로 쓰인다.</summary>
        public string TierKey => Tier.ToString().ToLowerInvariant();
    }
}
