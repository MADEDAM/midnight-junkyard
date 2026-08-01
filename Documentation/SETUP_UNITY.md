# Unity 조립 가이드

> 코드는 다 있습니다. 이 문서는 **에디터에서 클릭해야 하는 것**만 순서대로 적었습니다.
> 위에서부터 그대로 따라가면 됩니다. 예상 소요: 2~3시간.

---

## 0. 프로젝트 설정 (10분)

1. Unity Hub → New Project → **2D (Built-in Render Pipeline)**
2. **Edit → Project Settings → Player**
   - Other Settings → **Color Space: Gamma**
   - Other Settings → **Active Input Handling: Input Manager (Old)**
   - Resolution and Presentation → Default Canvas Width/Height: **1280 × 720**
   - Publishing Settings (WebGL 탭) → **Decompression Fallback 체크**
   - Publishing Settings → **Compression Format: Gzip** (Fallback을 켰으므로 Gzip 가능)
3. **Edit → Project Settings → Editor → Asset Serialization: Force Text**
4. **Edit → Project Settings → Quality** → WebGL 기본 레벨 하나만 남기고 삭제
5. **Edit → Project Settings → Physics 2D** → Simulation Mode: `Fixed Update`, Gravity Y: **0**

## 1. 태그와 레이어 (5분)

**Tags** (Edit → Project Settings → Tags and Layers)
```
Player · Enemy · Boss · Scrap
```

**Layers**
```
8: Player
9: Enemy
10: PlayerProjectile
11: EnemyProjectile
12: Pickup
13: Boss
```

**Layer Collision Matrix** — 아래만 체크, 나머지는 해제

| | Player | Enemy | PlayerProj | EnemyProj | Pickup | Boss |
|---|---|---|---|---|---|---|
| Player | | ✅ | | ✅ | | ✅ |
| Enemy | ✅ | | ✅ | | | |
| PlayerProj | | ✅ | | | | ✅ |
| EnemyProj | ✅ | | | | | |
| Boss | ✅ | | ✅ | | | |

> **Enemy↔Enemy를 반드시 해제하세요.** 150마리가 서로 밀치면 프레임이 무너지고 벽에 낍니다.

## 2. 스크립트 배치 (2분)

`Assets/Scripts/` 아래에 동봉 폴더를 그대로 복사 → 컴파일 에러 0 확인.

## 3. ScriptableObject 만들기 (30분)

**Assets/Data/** 에서 우클릭 → Create → MJ

| 만들 것 | 개수 | 값 |
|---|---|---|
| Player Base Stats | 1 | 기본값 그대로 |
| Part Definition | 8 | `docs/PART_PRESETS.md` 표 참고 |
| Part Database | 1 | 위 8개를 `allParts`에 드래그 |
| Enemy Definition | 3 | `docs/PART_PRESETS.md` 하단 표 |
| Wave Table | 1 | 아래 참고 |

**Wave Table 설정**

| Entry | kind | startTime | ratePerSecond 커브 |
|---|---|---|---|
| 0 | Rat | 0 | (0, 2) → (420, 9) |
| 1 | Rammer | 60 | (60, 0.2) → (420, 1.4) |
| 2 | Drone | 180 | (180, 0.3) → (420, 1.2) |

maxAlive **150**, spawnRadius **13**

## 4. 프리팹 만들기 (60분)

### Player

```
Player                              [Tag: Player, Layer: Player]
├── Body            SpriteRenderer   (order 5)
├── AimPivot                         (빈 오브젝트, 위치 0,0,0)
│   └── Muzzle                       (위치 0.6, 0, 0)
├── Sockets
│   ├── Socket_RightArm
│   ├── Socket_LeftArm
│   ├── Socket_Back
│   └── Socket_Head
├── OrbitRoot                        (빈 오브젝트)
└── Vfx
    ├── OverloadDust    ParticleSystem
    └── ThrusterFlame   ParticleSystem
```

**Player 루트 컴포넌트**
- `Rigidbody2D` → Body Type **Kinematic**, Freeze Rotation Z ✅
- `CircleCollider2D` → **Is Trigger ✅**, Radius 0.35
- `TrailRenderer` → 대시 잔상용 (Emitting 해제)
- `PlayerController` — baseStats, aimPivot, bodyRenderer(Body), weight, partManager, dashTrail 연결
- `PlayerHealth` — player, baseStats, bodyRenderer, weight 연결
- `WeaponController` — player, health, baseStats, muzzle(Muzzle), projectilePrefab 연결
- `WeightSystem` — 기본값
- `PartManager` — player, weight, visual, database 연결
- `PlayerVisual` — bodyRenderer, tiers[3], 소켓 4개, orbitRoot, orbitPartPrefab 연결

> `PlayerVisual.tiers`는 3칸입니다. 시안 3·4번을 index 0(경량), 5번을 index 1(중량), 6번을 index 2(과적)에 넣으세요.
> **4장을 같은 캔버스 크기·같은 발바닥 기준선으로 만들어야 소켓이 안 어긋납니다.**

### Projectile
```
Projectile   [Layer: PlayerProjectile]
├── SpriteRenderer
├── CircleCollider2D (Is Trigger ✅, Radius 0.12)
└── Projectile 스크립트
```
Rigidbody2D **없음** (직접 이동).

### Enemy_Rat
```
Enemy_Rat   [Tag: Enemy, Layer: Enemy]
├── SpriteRenderer
├── CircleCollider2D (Is Trigger ✅, Radius 0.3)
├── Rigidbody2D (Kinematic, Simulated ✅)
└── EnemyChaser  — definition(Enemy_Rat), sprite 연결
```

### Enemy_Rammer
위와 동일 + `EnemyRammer` 사용 + 자식으로 **WarningLine** (긴 붉은 사각 스프라이트, 기본 비활성)

### Enemy_Drone
위와 동일 + `EnemyDrone` 사용 + 자식 **Muzzle**, projectilePrefab에 `EnemyProjectile` 연결

### Scrap
```
Scrap   [Layer: Pickup]
├── SpriteRenderer (청록색)
└── ScrapPickup
```
콜라이더 **없음** (거리 계산으로만 처리).

### OrbitPart
```
OrbitPart
├── SpriteRenderer (톱날)
├── CircleCollider2D (Is Trigger ✅, Radius 0.25)
└── OrbitPart 스크립트
```

### Boss
```
Boss                    [Tag: Boss, Layer: Boss]
├── BossRoot            (기본 비활성)
│   ├── SpriteRenderer
│   ├── CapsuleCollider2D (Is Trigger ✅)
│   ├── ClawTelegraph   (비활성)
│   └── ChargeTelegraph (비활성)
├── Shutter             (비활성)
└── BossController
```

### HazardZone
```
HazardZone
├── Warning  SpriteRenderer (붉은 테두리)
├── Active   SpriteRenderer (붉은 채움)
├── CircleCollider2D (Is Trigger ✅)
└── HazardZone
```

## 5. 씬 조립 (20분)

`Assets/Scenes/Game.unity`

```
Game
├── Systems
│   ├── GameManager      (GameManager)
│   ├── LevelSystem      (LevelSystem)
│   ├── AudioManager     (AudioManager)
│   ├── ScrapSpawner     (ScrapSpawner — scrapPrefab 연결)
│   ├── FusionLogger     (FusionLogger)
│   └── FusionService    (MockFusionService ← D2에는 이것, Worker 완성 후 WorkerFusionService로 교체)
├── Player               (프리팹 인스턴스)
├── EnemySpawner         (EnemySpawner — waveTable, prefabs 3종 연결)
├── Boss                 (프리팹 인스턴스)
├── Environment
│   ├── Floor            (타일 스프라이트)
│   └── Walls            (BoxCollider2D 4개로 경기장 둘러싸기)
├── Main Camera          Orthographic, Size 6.5
│   ├── CameraFollow
│   └── ScreenShake
├── HitStop              (HitStop)
└── UI_Canvas            Screen Space - Overlay, Scale With Screen Size 1280×720
    ├── HUD              (HUDView)
    ├── StartGate        ("클릭해서 시작" 버튼 → UIManager.OnClickStart)
    ├── LevelUpPanel     (LevelUpPanel)
    ├── FusionPanel      (FusionPanel)
    ├── ResultPanel      (ResultPanel)
    ├── PausePanel
    ├── Toast            (Text)
    └── UIManager        (UIManager)
```

**GameManager 인스펙터 연결**: player, playerHealth, partManager, spawner, boss, ui
**UIManager 인스펙터 연결**: startGate, hud, levelUpPanel, fusionPanel, resultPanel, pausePanel, toastText, game, level, partManager, database

## 6. FusionPanel UI 구성 (30분)

4개의 루트를 만들고 UIManager가 아니라 **FusionPanel이 직접 켜고 끕니다.**

```
FusionPanel
├── SelectRoot
│   ├── Title            "부품 융합"
│   ├── SelectHintText
│   ├── SlotRoot         (Grid Layout Group)
│   └── ConfirmButton    → FusionPanel.OnClickConfirmSelection
├── InputRoot
│   ├── PromptLabel      "어떤 부품으로 만들고 싶습니까?"
│   ├── InstructionField (InputField, Character Limit 40)
│   │                     On Value Changed → FusionPanel.OnInstructionChanged
│   ├── CharCountText    "0 / 40"
│   ├── ExampleHints     "예) 무게를 줄이고 사거리를 포기해"
│   │                    "예) 아까 건 너무 무거웠어, 이번엔 반대로"
│   ├── SubmitButton     → FusionPanel.OnClickSubmit
│   └── SkipButton       → FusionPanel.OnClickSkipInput
├── WaitingRoot
│   ├── WaitingText      "관리자 시스템이 형상을 계산 중..."
│   └── ScanlineImage
└── ResultRoot
    ├── ResultIcon
    ├── ResultNameText
    ├── ResultFlavorText
    ├── ResultBehaviorText
    ├── ResultEffectText     (3줄)
    ├── ResultWeightText
    ├── FallbackNoticeText   (비활성 기본)
    ├── EquipButton      → FusionPanel.OnClickEquip
    └── DiscardButton    → FusionPanel.OnClickDiscard
```

**PartSlot 프리팹**: Button + Icon(Image) + NameText + WeightText + SelectedMark(비활성)

> **영상에서 가장 중요한 화면입니다.** InstructionField의 글자 크기를 크게 잡으세요.
> 플레이어가 입력한 문장이 화면에서 안 보이면 심사위원은 그냥 아이템 획득 연출로 봅니다.

## 7. 확인 체크리스트

- [ ] 컴파일 에러 0
- [ ] "클릭해서 시작" 후 이동·공격 동작
- [ ] 적이 스폰되어 추적하고 총알에 죽음
- [ ] 고철을 먹으면 XP가 참
- [ ] 레벨업 시 부품 3개 중 선택 가능
- [ ] 부품 장착 시 HUD 아이콘이 늘어남
- [ ] 부품 여러 개 장착 시 눈에 띄게 느려짐
- [ ] 레벨 4에서 융합 패널이 뜸
- [ ] 융합 대기 중 게임이 멈춰 있고 스캔라인이 계속 움직임
- [ ] 융합 결과를 장착하면 스탯이 변함
- [ ] Esc로 일시정지
- [ ] 7분 후 보스 등장, 일반 적 정리됨
- [ ] 보스 체력 60% 이하에서 위험 구역 발생
- [ ] 사망/승리 시 결과 화면, 재시작 동작

## 8. 자주 나는 사고

| 증상 | 원인 |
|---|---|
| 적이 안 죽음 | Enemy 태그 미설정 또는 Layer Collision Matrix에서 PlayerProj↔Enemy 해제됨 |
| 총알이 벽을 통과 | 정상. 벽은 플레이어만 막으면 됨 |
| 융합 대기가 안 끝남 | `WaitForSeconds`를 썼기 때문. 반드시 `WaitForSecondsRealtime` |
| 적이 서로 밀침 | Enemy↔Enemy 충돌이 켜져 있음 |
| 소리가 안 남 | 첫 사용자 입력 전. StartGate 클릭 후 `AudioManager.StartMusic()` 호출 확인 |
| 부품이 허공에 뜸 | 4단계 스프라이트의 캔버스 크기가 다름. `PlayerVisual.tiers[].offset`으로 보정 |
