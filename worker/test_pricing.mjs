// 파워 예산 계산 검산 스크립트 (Worker 배포 없이 밸런스만 확인)
// 실행: node test_pricing.mjs
import { readFileSync } from 'fs';
const TABLE = JSON.parse(readFileSync('./atom_table.json', 'utf8'));
const L = TABLE.limits;

const clamp = (v, lo, hi) => Math.min(hi, Math.max(lo, v));
const cost = (id, v) => { const a = TABLE.atoms[id]; return Math.abs(v - a.baseline) / a.step * a.cost; };
const benefit = (id, v) => { const a = TABLE.atoms[id]; return a.direction === 'lower' ? v < a.baseline : v > a.baseline; };

function price(atoms, originWeightSum) {
  let positive = 0, penalty = 0;
  for (const a of atoms) {
    const c = cost(a.id, a.value);
    if (benefit(a.id, a.value)) positive += c;
    else if (TABLE.atoms[a.id].penaltyEligible) penalty += c;
  }
  const credit = Math.min(penalty * L.creditRatio, positive * L.creditRatioOfPositive, L.creditAbsoluteMax);
  const net = positive - credit;
  const weight = clamp(Math.round(net / L.weightDivisor) + Math.round(L.originWeightFactor * originWeightSum), 1, 12);
  return {
    positive: Math.round(positive), penalty: Math.round(penalty),
    credit: Math.round(credit), net: Math.round(net), weight,
    over: positive > L.positivePowerMax ? 'POSITIVE 초과' : (net > L.netPowerMax ? 'NET 초과' : 'ok')
  };
}

const cases = [
  ['경량 절삭 링 (사거리 포기)', [{id:'radius_mult',value:0.7},{id:'attack_speed_mult',value:1.6},{id:'move_speed_mult',value:1.1}], 6],
  ['균형형',                  [{id:'damage_mult',value:1.3},{id:'radius_mult',value:1.2}], 6],
  ['과적 압착',               [{id:'damage_mult',value:1.5},{id:'knockback_mult',value:1.8},{id:'move_speed_mult',value:0.9}], 9],
  ['최대 공격력만',           [{id:'damage_mult',value:2.5},{id:'knockback_mult',value:1.2}], 8],
  ['공격력+공속 극단',        [{id:'damage_mult',value:2.5},{id:'attack_speed_mult',value:2.0}], 8],
  ['이동속도 극단',           [{id:'move_speed_mult',value:1.5},{id:'damage_mult',value:1.2}], 4],
  ['체력탱커',                [{id:'max_hp_add',value:60},{id:'armor_add',value:14},{id:'move_speed_mult',value:0.8}], 10],
  ['투사체 3추가',            [{id:'projectile_count',value:3},{id:'damage_mult',value:0.8}], 5],
  ['크레딧 악용 시도',        [{id:'damage_mult',value:2.0},{id:'pickup_range_mult',value:0.8},{id:'max_hp_add',value:-30}], 6],
  ['흡혈 빌드',               [{id:'lifesteal_pct',value:8},{id:'damage_mult',value:1.2},{id:'attack_speed_mult',value:1.2}], 7],
];

console.log('사례'.padEnd(24), 'pos'.padStart(5), 'pen'.padStart(5), 'cred'.padStart(5), 'net'.padStart(5), 'wt'.padStart(4), ' 판정');
console.log('-'.repeat(70));
for (const [name, atoms, ow] of cases) {
  const r = price(atoms, ow);
  console.log(
    name.padEnd(24),
    String(r.positive).padStart(5), String(r.penalty).padStart(5),
    String(r.credit).padStart(5), String(r.net).padStart(5),
    String(r.weight).padStart(4), ' ' + r.over
  );
}
