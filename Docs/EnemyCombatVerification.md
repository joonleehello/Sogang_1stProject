# Enemy AI / 전투 개선 구현·검증 보고서

검증일: 2026-11-06 · Unity 6000.5.9f1 · 프로젝트: Sogang_1stProject

## A. 전체 작업 요약

기존 Enemy 부분 클래스, 가중치 공격 선택, 공격 데이터와 Resources 로딩 구조를 확장했다. 공격·튕겨내기·회피·방패·봉인·처형의 공용 판정 규칙은 유지했다.

이전 구현은 재개 시점의 `c497fe3 (temp)` 커밋에 이미 포함되어 있었다. 이번 재개 작업은 이를 중복 구현하지 않고 검증했으며, 붉은 공격의 보조 선 효과에 남아 있던 회복 잔상을 수정했다. Git commit/push/merge/PR 작업은 실행하지 않았다.

### 구현된 내용

- 돌진 속도와 근접 판정 여유 폭을 분리했다. 명시적인 `hitboxPadding`을 사용하고 최대 0.3u로 제한한다. 현재 일반 근접 공격 에셋은 주로 0.06u를 사용한다.
- 칼잡이 기존 공격 FX의 가시 픽셀 경계를 측정한 `fxBounds`로 이펙트만 판정 범위에 맞춘다. 캐릭터 몸체와 공용 스프라이트 렌더러는 바꾸지 않았다.
- 준비/활성/회복 상태를 유지하면서 회복 중 공격 FX를 숨겼다. 붉은 보조 선도 활성 상태에만 그리며 실제 공격 상자를 따라 이동한다.
- 근접 공격에 Ground 차단을 적용했다. OneWay 발판은 벽으로 처리하지 않는다. 공격 데이터의 `ignoresTerrain`으로 예외를 지정할 수 있다.
- 투사체 이동 경로를 검사하고, 벽과 캐릭터의 최초 접촉 순서로 처리한다. 반사 투사체는 접촉 위치에서 다음 틱부터 되돌아간다. 지면 파동에도 이동 경로와 벽 차단을 적용했다.
- 직전 공격 가중치 감소, 공격별 쿨다운, 거리 선호도, 정예 전용 공격을 추가했다.
- 회피에 일반 0.10초/정예 0.07초의 인지 지연을 적용했다. 준비 중 공격을 회피 행동으로 취소하지 않는다.
- 같은 층의 간격 조정, 지면·벽·발판 끝을 고려한 이동, 시야 차단에 따른 공격 제한을 추가했다.
- 일반 공격·연속 공격·방어 후 반격의 시작을 `BeginAttack`으로 공통화했다. 붉은 연속 공격에서도 경고음/시각 예고를 생성한다.
- 일반 칼잡이의 근거리 베기·중거리 찌르기 선호, 공격 후 짧은 후퇴, 빗나간 근접 공격의 추가 회복을 적용했다.
- 정예 칼잡이에 `slash → eliteDelayed → eliteThrust`의 흰/흰/붉은 연속 패턴을 추가했다. 거리·높이·시야·쿨다운 재검사로 연결이 중단될 수 있다.
- 투척수는 준비 중 조준을 고정하고 조준선을 표시한다. 근접 위협 시 후퇴하며, 가까운 거리에서는 기존 jab으로 대응한다.
- 승병은 뒤로 물러나는 이동을 억제해 압박하고, smash 회복을 1.05초로 늘렸다. 방패 규칙은 유지했다.
- 도약 공격은 목표 위치를 미리 고정하고 착지 예상 위치를 표시한다. 착지 후 회복 상태를 유지한다.
- 공격 토큰 최대 2개를 유지하며 같은 높이 적의 공격 시작 간격을 제한한다.

### 한계 및 미구현 범위

- 새 애니메이션/아트를 만들지 않았다. 찌르기와 정예 연속 공격은 기존 atk1/atk2 리소스를 재사용한다. 전용 찌르기 모션의 완성도는 별도 아트 작업이 필요하다.
- 도약 표시는 중력과 목표 바닥 높이에 따른 예상 착지점이다. 중간 벽·천장·여러 발판을 통과하는 전체 궤적을 탐색하는 시스템은 구현하지 않았다. 복잡한 지형에서 실제 착지점과 표시가 달라질 수 있다.
- 원거리 시야가 막히면 공격을 제한하고 기존 이동을 따른다. 복잡한 장애물을 우회하는 경로 탐색은 추가하지 않았다.
- 투척수의 막다른 곳 대응은 안전한 이동 중지/기존 근접 jab 범위에서의 반격이다. 전용 탈출 기술은 추가하지 않았다.
- 같은 종류의 강공격이라도 서로 다른 공격 ID에는 별도 쿨다운이 적용된다. 예를 들어 thrust와 eliteThrust는 쿨다운을 공유하지 않는다.
- 간보기는 기존 대기·접근 로직을 활용한다. 별도의 신규 간보기 애니메이션 상태는 없다.
- 자동 검사와 짧은 Play Mode 전투로 전체 게임의 무회귀를 보장하지 않는다. 아래 미검증 항목을 별도로 확인해야 한다.

## B. 단계별 수정 전/후

| Phase | 수정 전 | 수정 후 |
|---|---|---|
| 1 판정 | lunge 속도에 따라 판정 확장, 회복 FX 잔존, 투사체 종점 검사 | 독립 padding, FX 경계 보정, 회복 FX 제거, Ground 차단, 이동 경로 최초 충돌 |
| 2 AI | 동일 공격 반복 가능, 즉각 회피, 높이를 무시한 간격 간섭 | 반복 가중치 감소/개별 쿨다운/거리 선호, 인지 지연, 같은 높이 간격·안전 이동·시야 검사 |
| 3 공격 시작 | 연속 공격 시작 처리 분산 | BeginAttack 공통화, 흰/붉은 혼합 연결, 데이터별 연결 재검사, 준비 중 방향 반전 방지 |
| 4 적별 패턴 | 역할 차이가 제한적 | 정예 지연 연속기, 고정 조준 투척, 승병 압박/긴 회복, 도약 목표 예고, 칼잡이 공격 후 후퇴 |
| 5 검증 | 구현 확인과 실플레이 확인이 구분되지 않음 | 독립 프로젝트 Unity Play Mode 자동 검사 25개, MCP Stage1 실행 검사, 미검증 범위 명시 |

이전 Phase 1~4는 단계별 로컬 C# 빌드 성공을 확인했다. 재개 후에는 MCP `recompile`이 실제 Unity Editor에서 `completed / failed=false / errors=[] / compilationFailed=false`를 반환했다.

## C. 변경 파일 및 영향

다음 경로는 프로젝트 루트 기준이다. '이전'은 이미 temp 커밋에 들어 있던 구현, '이번'은 재개 후 추가 수정이다.

### Enemy 전용

| 파일 | 목적 및 핵심 내용 | 영향 / 시점 |
|---|---|---|
| Assets/Scripts/Enemies/EnemyAttack.cs | padding, FX bounds, 쿨다운, 거리 선호, 연결 재검사, 정예 데이터, 조준 고정 | 공격 데이터 확장. 신규 선택 필드는 기본값으로 기존 데이터 지원 / 이전 |
| Assets/Scripts/Enemies/EnemyDefinition.cs | 일반/정예 반응 지연, 반복 가중치, 공격 시작 간격 | Enemy AI 설정 / 이전 |
| Assets/Scripts/Enemies/Enemy.AI.cs | 공격 선택·이동·회피·조준·공통 시작·도약·연속 공격 | 모든 Enemy 종류에 적용 / 이전 + 이번에 시간제 붉은 선 제거 |
| Assets/Scripts/Enemies/Enemy.Combat.cs | 속도 독립 판정, CanHit 지형 차단 | 적 근접 공격 / 이전 |
| Assets/Scripts/Enemies/Enemy.Draw.cs | 활성 FX만 표시, 칼잡이 FX 맞춤, 조준/착지 예고 | 적 시각 표현 / 이전 + 이번에 활성 상태 기반 붉은 선 |
| Assets/Scripts/Enemies/EnemyTable.cs | 에셋 누락 시 대체값 및 에디터 생성값 갱신 | Resources 에셋과 공격 필드 동기화 / 이전 |
| Assets/Resources/Enemies/Swordsman.asset | 기본/정예 5개 공격, 칼잡이 FX 보정, 거리 선호/회복 | 일반 및 MakeElite 칼잡이에 실제 적용 / 이전 |
| Assets/Resources/Enemies/Thrower.asset | 투척 조준 고정 및 쿨다운·선호 | 투척수 / 이전 |
| Assets/Resources/Enemies/Monk.asset | smash 회복 및 AI 데이터 | 승병 / 이전 |
| Assets/Resources/Enemies/Leaper.asset | 도약 준비·회복·목표 고정 | 도약 암살자 / 이전 |
| Assets/Resources/Enemies/Boss.asset | 공통 판정·선호·쿨다운·조준 데이터 | 보스도 공통 개선의 영향을 받음. 전체 보스 전투는 미검증 / 이전 |

### 공용 Combat / Core / World

| 파일 | 변경 이유 | 다른 시스템 영향 |
|---|---|---|
| Assets/Scripts/Combat/CombatDirector.cs | 적 근접 Overlaps 호출을 CanHit로 교체 | Ground 뒤의 적 근접 피격 차단. 튕겨내기/피해 분기 자체는 유지 / 이전 |
| Assets/Scripts/Combat/ProjectileSystem.cs | 고속 이동 관통과 벽/캐릭터 처리 순서 수정 | 적 수리검·쿠나이뿐 아니라 플레이어 부적·반사·Windcut·지면 파동에도 영향 / 이전 |
| Assets/Scripts/Core/Box.cs | 움직이는 상자의 최초 접촉 비율 계산 추가 | Sweep API 추가. 기존 Overlaps/Contains 동작 유지 / 이전 |
| World.cs / CharacterMotor2D.cs / PlayerController 계열 | 변경 없음 | 토큰 규칙·물리 이동·플레이어 전투 구조 유지 |

ProjectileSystem의 기존 풀/피해/반사 구조를 유지했다. 바람 계열 관통은 경로 순서대로 여러 적을 처리한다. 대나무·수풀 등 기존 OnProj 훅은 점 기반 API를 유지하므로 경로를 최대 0.05u 간격으로 샘플링한다. 이 훅은 연속 충돌 기하를 사용하지 않으며, 해당 스테이지 오브젝트의 전 기능은 수동 재검증 대상이다.

### 검증 파일 및 기존 변경 보존

- `Assets/Scripts/Editor/EnemyCombatValidation.cs` 및 `.meta`: 독립 프로젝트 batch Play Mode 검사. 이번에 가시 픽셀 경계 검사와 붉은 선 회복 잔상 검사를 추가했다. 실행 시 빈 씬을 만들므로 **폐기 가능한 복제 프로젝트에서만 실행**한다.
- `Docs/EnemyCombatVerification.md`: 본 보고서.
- `Docs/EnemyCombatValidation.txt`: 최종 25개 검사 결과.
- `Packages/manifest.json`, `Packages/packages-lock.json`: 재개 이전부터 있던 Pipeline 연결 복구 변경. 수정하거나 되돌리지 않았다.
- 이전 temp 커밋의 폰트 에셋 및 `.vsconfig` 변경도 이번 Enemy 작업에서 수정하거나 되돌리지 않았다. Enemy 변경만 분리해 제출하려면 사용자가 별도로 검토해야 한다.
- 씬·프리팹은 저장/수정하지 않았다. Play Mode에서 만든 적, 위치/HP 조정, CampaignDirector 임시 비활성화는 종료 시 복원됐다.

## D. 테스트 결과와 근거

### 자동 검사 — 성공 25 / 실패 0

동일 Unity 6000.5.9f1의 별도 프로젝트 `D:/sogang_project/clonetemp/EnemyValidationProject`에서 최종 Enemy 코드와 Resources 에셋으로 실행했다. Unity Play Mode에 진입한 뒤 실제 Physics2D 및 컴포넌트 코드를 호출한다. Stage1 전체 플레이를 대신하는 검사는 아니다.

원시 결과는 `Docs/EnemyCombatValidation.txt`, 실행 로그는 복제 프로젝트의 `batch-verified.log`에 있다.

| 항목 | 상태 | 직접 확인한 근거 |
|---|---|---|
| Unity 컴파일 | 성공 | MCP recompile completed, compilationFailed=false |
| EnemyDefinition 적용 | 성공 | 5개 Resources 에셋과 EnemyFactory 반환값 일치. 대체 테이블과 공격 필드 비교, 애니메이션/연결 ID 유효성 검사 |
| 칼잡이 판정/FX | 성공 | 5개 공격 × 양 방향의 실제 PNG alpha 픽셀 변환 경계. 수평 오차 0.08u 이내(0.06 padding 포함), 수직 0.02u 이내 |
| 준비/활성/회복 | 성공 | 준비·회복에서 AtkActive=false, 활성 FX 표시, 회복 FX 숨김, 빗나간 공격의 회복 연장 |
| 붉은 보조 선 | 성공 | 자동 검사 및 MCP: 활성 메시 정점 6 → 회복 0, 회복 Sprite FX=false |
| 근접 지형 차단 | 성공 | Ground 벽 차단, OneWay 통과, lunge 변경 시 판정 폭 불변 |
| 고속 투사체 | 성공 | 한 틱에 플레이어를 넘어가는 경로 피격. 벽이 먼저/캐릭터가 먼저인 두 순서 검사 |
| 반사 및 방어 | 성공 | 흰 투사체 반사 후 적 피해, 붉은 공격 튕겨내기 불가, 회피 무적 유지 |
| 다중 피격 순서 | 성공 | 적 목록 등록 순서가 아니라 경로상 가까운 적부터 처리 |
| 지면 파동 | 성공 | 고속 이동 경로 피격, 바닥에 잘못 막히지 않음, 벽 뒤 피격 차단 |
| 공격 선택 | 성공 | 반복 가중치, 거리 선호, 쿨다운 만료, 정예 전용 제한 |
| 정예 연속기 | 성공 | 다음 공격/붉은 경고 생성, 범위 밖 연결 중단 및 토큰 반환 |
| 인지 지연 | 성공 | 즉시 회피하지 않고 지연 후 회피. 준비 중 공격 상태 유지 |
| 이동 안전성 | 성공 | 안전한 후퇴, 벽/낭떠러지 후퇴 금지, OneWay 지지 유지 |
| 높이/토큰 | 성공 | 다른 높이의 공격 시작 간격 간섭 제외, 세 번째 토큰 거절, 반환 후 재사용 |
| 조준 고정 | 성공 | 준비 중 목표 고정 후 플레이어 이동에도 유지, 가려진 원거리 공격 제외, 근거리 jab 선택 |
| 도약 | 성공 | 평지에서 목표 고정·실제 물리 착지·회복. 예상 착지 x 오차 0.2u 이내 |
| 승병 | 성공 | 방패 초기화 유지 및 smash 회복 데이터 |

초기 검사에서 회피/토큰 두 실패가 발생했으나, 테스트 준비 단계의 자동 공격 때문에 조건이 달라진 것이었다. 테스트 시작 전 Cd를 설정해 격리했고 이후 전체 검사를 다시 실행했다. 마지막 25개 결과에는 실패가 없다.

### 원본 Stage1 — Unity MCP 직접 확인

- `mcp__unity__list_instances`: Main Editor 1개, 프로젝트 경로 Sogang_1stProject, port 7800.
- `mcp__unity__list_open`: Stage1, active/loaded=true, dirty=false, rootCount=13.
- `mcp__unity__get_hierarchy`: 전체 220개. 루트는 GameLoop, Main Camera, Fx, FxTop, WorldUi, Projectiles, CombatDirector, ExecOverlay, Player, Parallax, Level, Stage, HUD.
- `mcp__unity__eval`: StageInfo/CampaignDirector, ProjectileSystem, Player motor, Ground 타일/합성 콜라이더, OneWay 발판/effector 설정 확인. Ground=6, OneWay=7, gravity=(0,-26).
- `mcp__unity__recompile`: 완료, 오류 없음.
- `mcp__unity__start`, `eval`, `wait`: 실제 Play Mode 진입 및 기존 TestBot 전투. 편집 상태에서는 적이 없고, 실행 후 칼잡이 2/투척수 2가 각각 Resources 에셋을 참조해 생성됨. motor groundMask=64, oneWayMask=128, edgeStop=true.
- `mcp__unity__game_view`: 실제 게임 화면 캡처 `Logs/enemy-stage1-multi.png` 확인.
- `mcp__unity__stop`, `list_open`, `eval`: 종료 후 Stage1 dirty=false, 루트 13개, CampaignDirector enabled=true, Player 위치 (1.2,-4,0) 복원.
- 최종 Console 오류 0 / 경고 0, compilationFailed=false. Console을 지우지 않고 조회했다.

일부 MCP 래퍼는 서버 명령 충돌/인자 형식 문제를 반환했다(`get_properties`, `batch`). 해당 읽기는 MCP eval로 수행했다. 임시 다대일 관측 스크립트의 delegate 타입도 수정 후 재실행했다. 이들은 게임 코드의 컴파일 실패와 구분한다.

| Stage1 실행 검사 | 상태 | 기록 |
|---|---|---|
| 일반 칼잡이 12초 | 성공 | 공격 시작 6, 튕겨내기 3, 붉은 예고 2, 회피 1, 봉인·처형 각 1. 자연 아레나 추가 생성이 포함된 스모크 검사 |
| 정예 패턴 관측 | 성공 | slash / eliteDelayed / eliteThrust 시작 및 eliteThrust의 0.65초 붉은 예고. 확률 고정과 플레이어 임시 무적으로 관측 |
| 투척수 12초 | 성공 | 공격 2, 튕겨내기 2, 봉인·처형 각 1 |
| 승병 12초 | 성공 | 공격 5, 튕겨내기 3, 방패 막기 2, 붉은 예고 2 |
| 도약 암살자 12초 | 성공 | 공격 1, 튕겨내기 1, 봉인·처형 각 1. 전체 도약 변형 검증은 자동 검사와 다대일 관측을 함께 참조 |
| 4종 다대일 12초 | 성공 | 3,147회 Editor update 관측, maxTokens=2/budget=2. 공격 12, 튕겨내기 6, 반사 적중 3, 회피 2 |
| 최종 붉은 회복 FX | 성공 | 원본 Stage1에서도 활성 정점 6/회복 정점 0, 회복 FX 비활성 |

투척수 이후 단독 전투와 다대일 검사는 자동 아레나 생성 간섭을 막기 위해 Play Mode에서 CampaignDirector를 임시 비활성화했다. 일부 HP·위치를 조정한 제어된 스모크 검사이며, 정상 난이도 밸런스 평가가 아니다. 모든 임시 변경은 Play Mode 종료로 복원했다.

### 미검증 / 수동 플레이 필요

- Stage1 전체 진행 및 나머지 7개 씬의 전체 회귀. 스테이지 전환·저장/재시작·전체 보스 페이즈.
- 복잡한 벽/천장/다층 발판에서 도약 예고와 실제 착지의 시각적 정확도.
- 대나무/수풀 파괴, 모든 부적 속성·패시브 조합과 투사체 경로 샘플링의 상호작용.
- 장시간 다대일 전투의 밀집/교착, 낮은 프레임레이트와 대량 투사체의 성능.
- 실제 사람 기준 반응 시간·난이도·공격 애니메이션 자연스러움 및 경고음 청취. 경고 생성 코드/이벤트는 확인했지만 소리를 직접 청취한 것은 아니다.

## E. 커밋 메시지 제안

이미 temp 커밋에 이전 구현이 포함되어 있으므로, **이번 추가 변경만** 커밋한다면:

```text
fix(enemy): synchronize red attack trails with active frames

- draw red attack accents from the current hitbox only while active
- verify visible slash pixels and recovery FX in Unity
- document automated and Stage1 MCP validation results
```

전체 작업을 새 변경 묶음으로 정리할 때의 논리적 단위(자동으로 이력 재작성하지 않음):

1. `fix(combat): sweep projectile collisions and respect terrain occlusion`
   - Box.cs, ProjectileSystem.cs, CombatDirector.cs, Enemy.Combat.cs 및 관련 공격 데이터 필드.
2. `feat(enemy-ai): add delayed reactions and adaptive attack selection`
   - Enemy.AI.cs, EnemyDefinition.cs, EnemyAttack.cs의 선택/인지/이동 필드.
3. `feat(enemy): add readable elite combos and locked attack telegraphs`
   - EnemyTable.cs, Resources/Enemies 5개 에셋, Enemy.Draw.cs, 공통 시작/연결/조준 로직.
4. `test(enemy): cover combat regressions and document Unity validation`
   - Editor/EnemyCombatValidation.cs 및 meta, Docs 검증 문서/결과.

여러 단위가 Enemy.AI/Attack 같은 파일을 공유하므로 실제 분리 시 파일 단위만으로 나누지 말고 의존 필드를 함께 포함해야 한다. 현재 temp 커밋을 굳이 분리할 필요는 없다. 기존 Packages 연결 복구 변경은 별도 검토 대상이다.

통합 커밋 메시지:

```text
feat(enemy): improve combat accuracy and readable AI patterns

- align attack effects and active hitboxes with terrain-aware collision
- sweep projectiles and preserve parry, dodge and shield rules
- add weighted cooldown selection, delayed evasion and safe movement
- introduce elite combos, locked throws and leap telegraphs
- validate Resources assets and combat behavior in Unity
```

## F. PR 설명문

### 작업 목적

기존 공격·튕겨내기·회피·경직·봉인 시스템을 유지하면서 적의 공격 예고와 실제 판정을 일치시키고, 적별로 학습 가능한 전투 행동을 제공한다.

### 주요 변경 사항 및 추가 기능

- 이동 속도와 판정 보정을 분리하고 칼잡이 공격 FX를 기존 리소스로 보정.
- 가중치 선택에 반복 억제·거리 선호·공격별 쿨다운을 추가.
- 일반/정예 회피 인지 지연, 안전한 후퇴, 같은 높이 간격 조정, 시야 차단 검사.
- 공통 공격 시작 처리, 정예 흰/붉은 연속기, 투척 조준 고정, 도약 착지 예고.
- 승병 압박과 공격 후 회복 개선, Resources EnemyDefinition 5종 반영.

### 버그 수정

- 돌진 속도에 따른 과도한 근접 판정 확장 제거.
- 회복 중 공격 FX 및 붉은 보조 선 잔상 제거.
- 근접 공격의 Ground 관통 차단.
- 빠른 투사체 관통 및 벽/캐릭터 충돌 순서 수정.
- 연속 붉은 공격의 경고 누락 방지.

### 테스트 결과

- Unity 6000.5.9f1 독립 Play Mode 자동 검사 25개 성공.
- 원본 Stage1 MCP 컴파일 성공, 최종 Console 오류/경고 0.
- 적 생성·에셋 적용, 4종 적 전투, 정예 연속기, 방패/튕겨내기/회피/반사 확인.
- 다대일 3,147회 관측에서 토큰 최대 2개 유지.
- 종료 후 Stage1 dirty=false 및 원래 컴포넌트 상태 복원.

### 팀원 확인 필요

- 공용 ProjectileSystem 변경에 따른 플레이어 부적·패시브·지형 오브젝트 상호작용.
- 정예 연속기 대응 시간, 일반 적 인지 지연, 공격별 쿨다운의 체감 난이도.
- 복잡한 지형의 도약 착지 표시와 전체 보스/나머지 씬 회귀.
- 기존 temp 커밋에 포함된 폰트/.vsconfig와 별도 Packages 변경의 제출 범위.
- 새 아트는 추가하지 않았으며 전용 찌르기 모션과 복잡한 장애물 경로 탐색은 이번 범위에 포함하지 않음.
