using System.Collections.Generic;
using UnityEngine;

namespace MJ
{
    /// <summary>
    /// 장착 부품 목록 → 최종 StatBlock.
    /// Worker는 융합 1건만 보므로 누적 폭주는 여기서만 막을 수 있다.
    /// 이 파일의 상한 상수를 지우면 후반 밸런스가 무너진다.
    /// </summary>
    public static class AtomApplier
    {
        public const float MAX_DAMAGE_MULT = 4.0f;
        public const float MAX_ATTACK_SPEED_MULT = 3.0f;
        public const float MIN_MOVE_SPEED_MULT = 0.5f;
        public const float MAX_MOVE_SPEED_MULT = 1.8f;
        public const float MIN_COOLDOWN_MULT = 0.35f;
        public const float MIN_DASH_CD_MULT = 0.4f;
        public const float MAX_LIFESTEAL = 15f;
        public const float MAX_SLOW = 60f;

        /// <summary>이번 계산에서 상한에 걸린 항목. HUD의 "출력 제한" 표시에 쓴다.</summary>
        public static readonly List<string> LastClamped = new List<string>();

        public static void Apply(IReadOnlyList<RuntimePart> parts, StatBlock outStats)
        {
            outStats.Reset();
            LastClamped.Clear();

            for (int i = 0; i < parts.Count; i++)
            {
                var atoms = parts[i].atoms;
                for (int a = 0; a < atoms.Count; a++)
                    Accumulate(atoms[a], outStats);
            }

            ClampGlobal(outStats);
        }

        static void Accumulate(AtomModifier m, StatBlock s)
        {
            switch (m.id)
            {
                case AtomId.damage_mult:        s.damageMult      *= m.value; break;
                case AtomId.attack_speed_mult:  s.attackSpeedMult *= m.value; break;
                case AtomId.radius_mult:        s.radiusMult      *= m.value; break;
                case AtomId.cooldown_mult:      s.cooldownMult    *= m.value; break;
                case AtomId.knockback_mult:     s.knockbackMult   *= m.value; break;
                case AtomId.move_speed_mult:    s.moveSpeedMult   *= m.value; break;
                case AtomId.dash_cd_mult:       s.dashCdMult      *= m.value; break;
                case AtomId.pickup_range_mult:  s.pickupRangeMult *= m.value; break;
                case AtomId.overload_bonus:     s.overloadBonus   *= m.value; break;

                case AtomId.projectile_count:   s.projectileCount += Mathf.RoundToInt(m.value); break;
                case AtomId.pierce:             s.pierce          += Mathf.RoundToInt(m.value); break;
                case AtomId.chain:              s.chain           += Mathf.RoundToInt(m.value); break;
                case AtomId.armor_add:          s.armorAdd        += Mathf.RoundToInt(m.value); break;
                case AtomId.max_hp_add:         s.maxHpAdd        += Mathf.RoundToInt(m.value); break;
                case AtomId.contact_damage_add: s.contactDamageAdd += m.value; break;
                case AtomId.burn_dps:           s.burnDps         += m.value; break;
                case AtomId.slow_pct:           s.slowPct         += m.value; break;
                case AtomId.lifesteal_pct:      s.lifestealPct    += m.value; break;
                case AtomId.explode_on_kill:    s.explodeOnKill   += m.value; break;
            }
        }

        static void ClampGlobal(StatBlock s)
        {
            if (s.damageMult > MAX_DAMAGE_MULT) { s.damageMult = MAX_DAMAGE_MULT; LastClamped.Add("공격력"); }
            if (s.attackSpeedMult > MAX_ATTACK_SPEED_MULT) { s.attackSpeedMult = MAX_ATTACK_SPEED_MULT; LastClamped.Add("공격속도"); }
            if (s.moveSpeedMult > MAX_MOVE_SPEED_MULT) { s.moveSpeedMult = MAX_MOVE_SPEED_MULT; LastClamped.Add("이동속도"); }
            if (s.moveSpeedMult < MIN_MOVE_SPEED_MULT) { s.moveSpeedMult = MIN_MOVE_SPEED_MULT; LastClamped.Add("이동속도"); }
            if (s.cooldownMult < MIN_COOLDOWN_MULT) { s.cooldownMult = MIN_COOLDOWN_MULT; LastClamped.Add("재사용대기"); }
            if (s.dashCdMult < MIN_DASH_CD_MULT) { s.dashCdMult = MIN_DASH_CD_MULT; LastClamped.Add("대시대기"); }
            if (s.lifestealPct > MAX_LIFESTEAL) { s.lifestealPct = MAX_LIFESTEAL; LastClamped.Add("흡혈"); }
            if (s.slowPct > MAX_SLOW) { s.slowPct = MAX_SLOW; LastClamped.Add("둔화"); }
        }
    }
}
