using System;

namespace MJ
{
    /// <summary>효과 원자 ID. Worker의 atom_table.json 키와 문자열이 정확히 일치해야 한다.</summary>
    public enum AtomId
    {
        None = 0,
        damage_mult,
        attack_speed_mult,
        radius_mult,
        cooldown_mult,
        projectile_count,
        pierce,
        chain,
        knockback_mult,
        armor_add,
        max_hp_add,
        move_speed_mult,
        dash_cd_mult,
        pickup_range_mult,
        contact_damage_add,
        burn_dps,
        slow_pct,
        lifesteal_pct,
        explode_on_kill,
        overload_bonus
    }

    public enum BehaviorBase
    {
        None = 0,
        projectile,
        orbit,
        flamethrower,
        chain_lightning,
        frontal_slam,
        passive_armor,
        shield,
        dash_trigger
    }

    public enum WeightTier { Light = 0, Medium = 1, Overload = 2 }

    public enum GameState { Boot, Playing, LevelUp, Fusion, Boss, Result }

    public enum EnemyKind { Rat = 0, Rammer = 1, Drone = 2 }

    [Serializable]
    public struct AtomModifier
    {
        public AtomId id;
        public float value;
        public AtomModifier(AtomId id, float value) { this.id = id; this.value = value; }
    }

    public static class AtomUtil
    {
        public static bool TryParse(string s, out AtomId id)
        {
            id = AtomId.None;
            if (string.IsNullOrEmpty(s)) return false;
            return Enum.TryParse(s, false, out id) && id != AtomId.None;
        }

        public static bool TryParseBehavior(string s, out BehaviorBase b)
        {
            b = BehaviorBase.None;
            if (string.IsNullOrEmpty(s)) return false;
            return Enum.TryParse(s, false, out b) && b != BehaviorBase.None;
        }

        /// <summary>결과 카드에 보여줄 한국어 라벨.</summary>
        public static string Label(AtomId id)
        {
            switch (id)
            {
                case AtomId.damage_mult: return "공격력";
                case AtomId.attack_speed_mult: return "공격속도";
                case AtomId.radius_mult: return "공격범위";
                case AtomId.cooldown_mult: return "재사용대기";
                case AtomId.projectile_count: return "투사체";
                case AtomId.pierce: return "관통";
                case AtomId.chain: return "연쇄";
                case AtomId.knockback_mult: return "넉백";
                case AtomId.armor_add: return "방어력";
                case AtomId.max_hp_add: return "최대체력";
                case AtomId.move_speed_mult: return "이동속도";
                case AtomId.dash_cd_mult: return "대시대기";
                case AtomId.pickup_range_mult: return "수거범위";
                case AtomId.contact_damage_add: return "충돌피해";
                case AtomId.burn_dps: return "화상";
                case AtomId.slow_pct: return "둔화";
                case AtomId.lifesteal_pct: return "흡혈";
                case AtomId.explode_on_kill: return "처치폭발";
                case AtomId.overload_bonus: return "과적보너스";
                default: return id.ToString();
            }
        }

        public static bool IsMultiplicative(AtomId id)
        {
            switch (id)
            {
                case AtomId.damage_mult:
                case AtomId.attack_speed_mult:
                case AtomId.radius_mult:
                case AtomId.cooldown_mult:
                case AtomId.knockback_mult:
                case AtomId.move_speed_mult:
                case AtomId.dash_cd_mult:
                case AtomId.pickup_range_mult:
                case AtomId.overload_bonus:
                    return true;
                default: return false;
            }
        }

        /// <summary>"공격속도 +60%" 또는 "관통 +2" 형태의 표시 문자열.</summary>
        public static string Describe(AtomModifier m)
        {
            if (IsMultiplicative(m.id))
            {
                int pct = UnityEngine.Mathf.RoundToInt((m.value - 1f) * 100f);
                string sign = pct >= 0 ? "+" : "";
                // cooldown/dash_cd는 낮을수록 좋으므로 표현을 뒤집는다
                if (m.id == AtomId.cooldown_mult || m.id == AtomId.dash_cd_mult)
                    return $"{Label(m.id)} {(-pct >= 0 ? "-" : "+")}{UnityEngine.Mathf.Abs(pct)}%";
                return $"{Label(m.id)} {sign}{pct}%";
            }
            int v = UnityEngine.Mathf.RoundToInt(m.value);
            return $"{Label(m.id)} {(v >= 0 ? "+" : "")}{v}";
        }
    }
}
