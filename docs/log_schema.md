# AI 호출 로그 스키마

> **D1부터 수집합니다.** D4에 기능을 붙이면 그 이전 데이터가 존재하지 않아
> AI 활용 기술 문서 7장(측정 결과)이 비어버립니다.
>
> 구현: `Assets/Scripts/Fusion/FusionLogger.cs`

## 필드

| 필드 | 타입 | 설명 |
|---|---|---|
| `timestamp` | ISO8601 | 호출 시각 (UTC) |
| `requestId` | string(12) | 호출 식별자 |
| `attemptCount` | int | 모델 호출 횟수 (0=폴백, 1=1차 성공, 2=재시도 성공) |
| `latencyMs` | int | 요청~응답 전체 시간 |
| `cacheHit` | bool | Worker 캐시 적중 여부 |
| `validationResult` | string | `ok` 또는 실패 코드 |
| `removedAtoms` | string | 제거된 원자와 사유 (쉼표 구분) |
| `fallbackReason` | string | 폴백 사유. 비어 있으면 정상 |
| `positivePower` | int | 이득 원자 비용 합 |
| `netPower` | int | 크레딧 차감 후 순파워 |
| `finalWeight` | int | 산출된 무게 (1~12) |
| `atomCount` | int | 최종 원자 수 |
| `acceptedOrDiscarded` | string | `accepted` / `discarded` / `pending` |
| `inputHash` | string | 지시문 해시 |
| `inputRaw` | string? | **내부 테스트 빌드에서만.** 제출 빌드는 null |

## 실패 코드

| 코드 | 의미 |
|---|---|
| `not_object` | JSON이 객체가 아님 |
| `name_missing` | name 필드 없음 |
| `atoms_not_array` | atoms가 배열이 아님 |
| `behavior_not_from_origin` | behavior_base가 원본 두 부품 중 하나가 아님 |
| `atom_count_after_filter` | 필터 후 원자가 2개 미만 |
| `positive_over` | positivePower 상한(220) 초과 |
| `net_over` | netPower 상한(180) 초과 |
| `parse_failed` | JSON 파싱 실패 (코드펜스 등) |
| `timeout` | 호출 시간 초과 |
| `http_xxx` | API 오류 응답 |
| `rate_limited` | IP당 분당 제한 |
| `no_time_for_retry` | 예산 부족으로 재시도 생략 |

## 원자 제거 사유

`{원자id}:{사유}` 형태로 기록됩니다.

| 사유 | 의미 |
|---|---|
| `unknown` | 화이트리스트에 없는 id |
| `duplicate` | 같은 원자 중복 |
| `incompatible` | behavior_base와 호환되지 않음 |
| `nan` | 값이 NaN/Infinity |
| `noop` | 값이 기준값과 같아 효과가 없음 |

## 개인정보 정책

플레이어 지시문에는 개인정보나 공격적 표현이 들어올 수 있습니다.

- **내부 테스트 빌드**: `FusionLogger.storeRawInput = true` (프롬프트 개선에 필요)
- **제출 빌드**: `storeRawInput = false` — 해시만 저장
- 서버(Worker)는 지시문을 **저장하지 않습니다.** 캐시 키는 해시입니다.

## D4 측정 절차

1. 플레이 테스트를 30회 이상 진행 (융합은 판당 최대 3회 → 90건 내외)
2. Unity 에디터에서 `FusionLogger` 컴포넌트 우클릭 → **Print Summary**
3. 필요 시 **Export CSV to Console** → 콘솔 내용을 스프레드시트로

**기술 문서에는 여기서 나온 실측만 씁니다.** 추정치를 하나라도 섞으면 나머지 숫자까지 의심받습니다.

## 보고 항목

- [ ] 총 호출 수
- [ ] 최초 스키마 통과율 (attemptCount == 1 비율)
- [ ] 재시도 후 성공률
- [ ] 폴백 발생률
- [ ] 평균 / 최대 응답 시간
- [ ] 평균 원자 수
- [ ] positivePower 상한 초과율
- [ ] 원자 제거 발생률과 상위 사유
- [ ] 전역 스택 상한 발동률
- [ ] 어뷰징 입력 25종 방어 성공률
- [ ] 캐시 히트율
- [ ] 1플레이당 호출 수 / 예상 비용
