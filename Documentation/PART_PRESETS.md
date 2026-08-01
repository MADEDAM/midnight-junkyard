# 부품·적 프리셋 수치표

> ScriptableObject를 만들 때 그대로 입력하면 됩니다.
> **전부 초기값입니다.** D3~D4에 실측으로 조정하세요.

---

## 부품 8종

부품 12개에서 8개로 축소 확정. 잘라낸 것: 자석 방벽, 충격 흡수기, 고철 자석, 압축 해머(→ 로켓 해머로 통합).

### 1. 회전 톱날 `saw`
- 행동 `orbit` · 무게 **3** · 소켓 없음(궤도) · 글로우 시안
- 원자: `damage_mult 1.0` / `radius_mult 1.0` / `attack_speed_mult 1.0`
- 역할: 근접 방어 및 지속 피해
- **주의**: orbit 부품의 실제 피해는 `OrbitPart` 프리팹에서 나옵니다. 원자는 배율 역할만 합니다.

### 2. 못 발사기 `nailgun`
- 행동 `projectile` · 무게 **2** · 소켓 RightArm · 글로우 주황
- 원자: `projectile_count +1` / `attack_speed_mult 1.15`
- 역할: 기본 원거리 공격 강화

### 3. 폐유 화염방사기 `flamer`
- 행동 `flamethrower` · 무게 **3** · 소켓 RightArm · 글로우 주황
- 원자: `burn_dps +6` / `radius_mult 1.3` / `damage_mult 0.85`
- 역할: 다수의 적 처리

### 4. 전기 코일 `coil`
- 행동 `chain_lightning` · 무게 **4** · 소켓 Back · 글로우 시안
- 원자: `chain +2` / `damage_mult 1.1` / `cooldown_mult 0.9`
- 역할: 자동 범위 공격

### 5. 로켓 해머 `hammer`
- 행동 `frontal_slam` · 무게 **5** · 소켓 RightArm · 글로우 주황
- 원자: `damage_mult 1.6` / `knockback_mult 2.2` / `attack_speed_mult 0.7`
- 역할: 강한 넉백과 순간 피해

### 6. 장갑판 `plate`
- 행동 `passive_armor` · 무게 **5** · 소켓 Back · 글로우 회색
- 원자: `armor_add +8` / `max_hp_add +40` / `move_speed_mult 0.92`
- 역할: 생존력 증가

### 7. 불량 추진기 `thruster`
- 행동 `dash_trigger` · 무게 **2** · 소켓 Back · 글로우 주황
- 원자: `move_speed_mult 1.15` / `dash_cd_mult 0.8`
- 역할: 기동성 확보

### 8. 과부하 배터리 `battery`
- 행동 `passive_armor` · 무게 **3** · 소켓 Head · 글로우 붉은색
- 원자: `damage_mult 1.35` / `attack_speed_mult 1.2` / `max_hp_add -25`
- 역할: 고위험 공격 빌드

---

## 부품 설계 의도

| 축 | 부품 |
|---|---|
| **가벼운 쪽** (무게 2~3) | 못 발사기, 불량 추진기, 회전 톱날, 과부하 배터리, 화염방사기 |
| **무거운 쪽** (무게 4~5) | 전기 코일, 로켓 해머, 장갑판 |

가벼운 부품 5개 / 무거운 부품 3개 비율은 의도적입니다. 무거운 것만 나오면 플레이어가 선택할 여지 없이 과적으로 밀립니다.

**행동 분포**: `orbit` 1 / `projectile` 1 / `flamethrower` 1 / `chain_lightning` 1 / `frontal_slam` 1 / `passive_armor` 2 / `dash_trigger` 1

> **구현 우선순위**: `orbit`과 `projectile`만 실제 로직이 있습니다.
> 나머지 5개는 D2~D3에 만들되, 시간이 없으면 **`flamethrower`→`projectile`(관통+화상), `chain_lightning`→`projectile`(다중 발사), `frontal_slam`→`orbit`(큰 반경·느린 회전)** 으로 대체해도 플레이는 성립합니다.
> 이 경우 `atom_table.json`의 `behaviors` 목록은 그대로 두세요. Worker가 알아서 호환 원자를 걸러줍니다.

---

## 적 3종

### 고철 쥐 `Rat`
```
maxHp            20
moveSpeed        2.4
contactDamage    8
contactInterval  0.6
scrapValue       1
dropChance       1.0
hpScale          (0, 1) → (420, 3.2)
```

### 압축기 `Rammer`
```
maxHp            70
moveSpeed        1.9
contactDamage    18
contactInterval  1.2
scrapValue       3
dropChance       1.0
hpScale          (60, 1) → (420, 2.8)
```
`EnemyRammer` 추가 설정: telegraphTime **0.8** / chargeSpeed **13** / chargeTime **0.55** / recoverTime **0.9** / triggerRange **6.5**

> 경고선(WarningLine)은 시안 8번의 붉은 화살표 데칼을 그대로 쓰세요.
> **이게 "보고 피할 수 있다"는 완료 기준을 충족하는 유일한 장치입니다.**

### 용접 드론 `Drone`
```
maxHp            45
moveSpeed        2.1
contactDamage    6
contactInterval  0.8
scrapValue       2
dropChance       1.0
hpScale          (180, 1) → (420, 2.4)
```
`EnemyDrone` 추가 설정: preferredDistance **6** / fireInterval **2.2** / projectileDamage **10**

---

## 시간대별 의도

| 시간 | 상태 | 플레이어가 배우는 것 |
|---|---|---|
| 0~1분 | 쥐만 | 조작, 첫 부품 |
| 1~3분 | 압축기 추가 | 경고선 회피 |
| 3~5분 | 드론 추가 | 이동 공간 제한, 무게 관리 |
| 5~7분 | 정예 개체 + 스폰 증가 | 과적 판단, 긴급 배출 |
| 7분~ | 보스 | 지금까지 만든 기체의 시험 |

**융합은 레벨 4·8·12에 발생합니다.** 위 곡선에서 대략 2분·4분·6분 근처입니다.
D3에 실제 도달 레벨을 측정해 이 값을 조정하세요. 평균 10레벨이면 융합은 2회입니다 — **그래도 게임은 성립합니다.**

---

## 보스: 폐기장 관리자

```
maxHp              3000
phaseTwoThreshold  0.6
moveSpeed          1.8

집게팔    clawDamage 22 / clawRange 2.6 / clawInterval 2.6
돌진      chargeDamage 28 / chargeSpeed 12 / chargeTime 0.9
          chargeInterval 6 / chargeTelegraphTime 1.0
위험구역  hazardInterval 2.4 / hazardRadius 8 (2단계 전용)
```

**2단계(체력 60% 이하) 변화**: 이동 1.3배 / 집게팔 간격 0.65배 / 돌진 간격 0.7배 / 돌진 속도 1.25배 / 바닥 위험 구역 발생

3단계와 압축벽은 삭제 확정입니다. 다시 넣지 마세요.

---

## 밸런스 조정 시 만질 순서

1. **너무 쉬움** → `hpScale` 커브 상향 → `WaveTable` 스폰율 상향
2. **너무 어려움** → 플레이어 `attackDamage` 상향 → 적 `contactDamage` 하향
3. **과적이 안 됨 / 항상 과적** → `WeightSystem`의 임계값 8/16
4. **융합이 너무 무거움** → `worker/atom_table.json`의 `originWeightFactor`, `weightDivisor`
   (`DECISIONS.md`의 밸런스 발견 항목 참고)
5. **보스가 순삭 / 안 죽음** → `BossController.maxHp`만 조정. 패턴은 건드리지 말 것
