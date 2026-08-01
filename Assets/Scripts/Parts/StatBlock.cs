using System.Collections.Generic;
using UnityEngine;

namespace MJ
{
    /// <summary>기본 부품이든 융합 부품이든 동일하게 다루는 런타임 표현.</summary>
    public class RuntimePart
    {
        public string partId;
        public string displayName;
        public string flavor;
        public BehaviorBase behavior;
        public int weight;
        public List<AtomModifier> atoms = new List<AtomModifier>();
        public bool isFused;
        public bool isFallback;
        public PartDefinition source;       // 기본 부품일 때만
        public string[] visualTags;         // 융합 부품일 때만
        public Color glowColor = new Color(0.2f, 0.9f, 1f);

        public static RuntimePart FromDefinition(PartDefinition def)
        {
            return new RuntimePart
            {
                partId = def.partId,
                displayName = def.displayName,
                flavor = def.roleText,
                behavior = def.behavior,
                weight = def.weight,
                atoms = new List<AtomModifier>(def.atoms),
                isFused = false,
                source = def,
                glowColor = def.glowColor
            };
        }

        public string EffectSummary(int maxLines = 3)
        {
            var sb = new System.Text.StringBuilder();
            int n = Mathf.Min(maxLines, atoms.Count);
            for (int i = 0; i < n; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(AtomUtil.Describe(atoms[i]));
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// 최종 능력치. 부품이 바뀔 때만 재계산한다.
    /// PlayerController 등은 이 값을 읽기만 하고 소유하지 않는다.
    /// </summary>
    public class StatBlock
    {
        public float damageMult = 1f;
        public float attackSpeedMult = 1f;
        public float radiusMult = 1f;
        public float cooldownMult = 1f;
        public float knockbackMult = 1f;
        public float moveSpeedMult = 1f;
        public float dashCdMult = 1f;
        public float pickupRangeMult = 1f;
        public float overloadBonus = 1f;

        public int projectileCount = 0;
        public int pierce = 0;
        public int chain = 0;
        public int armorAdd = 0;
        public int maxHpAdd = 0;
        public float contactDamageAdd = 0f;
        public float burnDps = 0f;
        public float slowPct = 0f;
        public float lifestealPct = 0f;
        public float explodeOnKill = 0f;

        public void Reset()
        {
            damageMult = attackSpeedMult = radiusMult = cooldownMult = 1f;
            knockbackMult = moveSpeedMult = dashCdMult = pickupRangeMult = overloadBonus = 1f;
            projectileCount = pierce = chain = armorAdd = maxHpAdd = 0;
            contactDamageAdd = burnDps = slowPct = lifestealPct = explodeOnKill = 0f;
        }
    }
}
