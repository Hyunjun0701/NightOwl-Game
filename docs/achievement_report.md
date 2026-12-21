# NIGHT OWL 기획 대비 달성도 보고서

- 기준 문서: 중간 기획서 v1.0 (2026년 10월, 15쪽)
- 최종 결과물: 태그 `v1.0` (게임 내부 버전 1.9.0, 빌드 r58)
- 근거 표기: `파일`의 `이름`은 소스 코드 위치, 7자리 영문·숫자는 개발 저장소의 커밋, r숫자는 빌드 번호입니다. 개발 이력은 [`docs/CHANGELOG.md`](CHANGELOG.md)에 있습니다.

## 요약

| 달성도 | 뜻 | 항목 수 |
|---|---|---|
| 달성 | 기획서대로 만듦 | 43 |
| 변경 달성 | 만들었지만 기획서와 내용이 달라짐 | 15 |
| 부분 달성 | 일부만 만듦 | 12 |
| 미달성 | 만들지 못함 | 10 |
| 합계 | | 80 |

가장 큰 변경은 두 가지입니다.

1. **5분 전시 전용 모드를 만들지 않았습니다.** 중간 발표 뒤 우선순위를 "전시 전용 모드 추가"에서 "캠페인 자체의 완성도(화면 · 타격감 · 소리 · 동작)"로 옮겼고, 11월 일정이 전부 완성도 작업에 들어갔습니다. 전시는 전용 모드 없이 게임 그대로 시연했습니다. 아래 표에서 「전시 모드」로 묶인 미달성 항목은 모두 이 결정에서 나왔습니다.
2. **기본 시점을 1인칭에서 3인칭으로 바꿨습니다.** 사이버펑크 애니메이션 분위기를 살리려면 요원 캐릭터와 동작이 화면에 보여야 해서입니다. `V` 키로 1인칭으로 바꿀 수 있습니다.

## 01 게임 소개 (기획서 1~2쪽)

| 기획서 항목 | 달성도 | 변경 사유 | 근거 |
|---|---|---|---|
| 네온 도시에서 7번의 공세를 버티는 생존 FPS, Windows · Unity 6 · 1인 개발 | 변경 달성 | 기본 시점을 어깨 너머 3인칭으로 바꾸고 `V`로 1인칭 전환. 요원 캐릭터와 동작을 보여 주기 위해서 | 5264fe4 (r33~r37), `NOGame.cs`의 `NOSettings.ThirdPerson`, `NOPlayerBody.cs` |
| 적을 처치해 경험치와 돈을 모은다 | 달성 | | `NOGame.AddExp`, `NOGame.AddCredits`, `NOPickup.cs` |
| 강화 카드와 상자로 공격을 바꾼다 | 달성 | | `NOPerks.cs`, `NOItems.cs`, `NOExploration.cs` |
| 이동과 회피로 포위를 피한다 | 달성 | | `NOPlayer.cs` (슬라이딩 `RollTime`) |
| 7웨이브를 모두 처치하면 승리, 전멸하면 패배 | 달성 | | `NOGame.WaveCleared`, `NOGame.CheckWipe`, `NOGame.EndRoutine` |

## 02 핵심 규칙 (3쪽)

| 기획서 항목 | 달성도 | 변경 사유 | 근거 |
|---|---|---|---|
| 준비 → 전투 → 보상 → 강화를 되풀이 | 달성 | | `NOGame.cs`의 `GameState` (Title, Intro, Ready, Wave, Cleared, Victory, Defeat) |
| 라이플러 체력 110, 이동 5.6 m/s, 달리기 8.6 m/s | 달성 | | `NOClasses.Defs` (maxHealth 110), `NOPlayer.WalkSpeed` 5.6, `SprintSpeed` 8.6 |
| 슬라이드 0.75초, 5초 무피격 뒤 회복 | 달성 | | `NOPlayer.RollTime` 0.75, `NOPlayer.cs`의 `LastDamageTime > 5f` |
| 라이플 피해 29, 간격 0.12초, 탄창 32발, 장전 1.36초, 예비 탄약 무한 | 변경 달성 | 기본 수치는 같지만, 무기가 0.6배 세기로 시작해 레벨마다 40%씩 강해지게 바꿈. 초반이 너무 강하고 성장이 느껴지지 않는다는 플레이 의견 때문 | `NOWeapons.cs`의 `WeaponDef` (damage 29, fireInterval 0.12, magSize 32, reloadTime 1.7 × 라이플러 0.8), 9ef1baa (r56~r58) |
| 직업 스킬 Q: 6초간 연사 1.6배, 쿨타임 22초 | 달성 | | `NOClasses.cs`의 `OverclockAbility` |
| 강화 카드 3장 중 1장, 상자 120CR부터 살 때마다 1.32배 | 달성 | | `NOExploration.ChestPrice` (120 × 1.32^n) |
| 조작: WASD, 마우스, R, C, Q, E | 변경 달성 | 그대로 두고 키를 추가함: `V` 시점 전환, 벽 앞 점프로 벽 오르기. 키 재설정 17개 | `NOKeys.cs`, 테스트 `Keys_EveryActionHasNameAndDefault` |

## 03 콘텐츠와 밸런스 (4쪽)

| 기획서 항목 | 달성도 | 변경 사유 | 근거 |
|---|---|---|---|
| 직업 5종 (라이플러, 사무라이, 엔지니어, 저격수, 건슬링어) | 달성 | | `NOClasses.Defs`, 테스트 `Classes_EveryClassHasAbilityAndParses` |
| 적 18종 | 달성 | | `NOWaves.cs`의 `EnemyKind` 18개, 테스트 `EnemyDefs_CoverEveryKind` |
| 자동 스킬 12종 중 3개, 토메 10종 중 4개 장착 | 달성 | | `NOPassives.Ids` 12개, `NOPerks.SkillSlots` 3, `TomeSlots` 4 |
| 상자 아이템 35종 | 달성 | | `NOItems.All` 35개 |
| 7웨이브, 총 등장 수 W1 106체 → W7 1,667체 | 변경 달성 | W1 146체 → W7 1,652체. 요원을 약하게 시작시키면서 물량을 웨이브마다 1.5배(130 → 1,485)로 다시 잡음 | `NOWaves.Waves`, 테스트 `Horde_SwellsWaveByWave`, 9ef1baa |
| 주요 적 체력 W1 1.0배 → W7 2.0배 | 달성 | | `NOWaves.Waves`의 `healthScale` |
| 느린 적은 무리로, 빠른 적은 회피 유도, 중형 적은 스킬 집중 | 달성 | | `NOEnemy.TrySpecial`, README 「AI 소개」 4번 |

기획서에 없던 밸런스 변경: 레벨업 필요 경험치를 「처음 120, 레벨마다 +26」으로 바꿨습니다. 초반에는 느리게, 뒤로 갈수록 빠르게 크도록 한 것입니다(`NOGame.ExpNeeded`, 테스트 `Leveling_SpeedsUpWaveByWave`).

## 04 레벨 설계 (5쪽)

| 기획서 항목 | 달성도 | 변경 사유 | 근거 |
|---|---|---|---|
| 한 도시 맵에서 적 구성 · 날씨 · 조명을 바꿔 3개 스테이지 (네온 시장, 산성비 조차장, 블랙아웃 코어) | 달성 | | `NOStages.Build`, 테스트 `Stages_AreCompleteAndEscalate` |
| [계획] 전시 동선: 시작 표적 → 넓은 전투 공간 → 가까운 상자 | 미달성 | 전시 모드를 만들지 않음(요약 1번) | `NOWaves.cs`에 `CampaignWaves`, `EndlessWaves`만 있음 |
| [계획] 전시 3구간 (60초 12체 / 65초 16체 / 65초 20체) | 미달성 | 위와 같음 | 위와 같음 |

## 05 타겟과 시연 (6쪽)

| 기획서 항목 | 달성도 | 변경 사유 | 근거 |
|---|---|---|---|
| 타겟: 교내 전시 관람객, FPS 초보도 짧은 안내로 시작 | 부분 달성 | 전시는 마쳤고 시작 안내도 넣었지만, 초보 관람객이 얼마나 쉽게 시작했는지는 수치로 기록하지 못함 | `NOUI.PlayBriefing` (9ef1baa) |
| 0:00~0:25 이동 · 사격 · 회피 안내 | 변경 달성 | 전시 전용 안내 대신, 모든 판을 시작할 때 조작 키를 보여 주는 오프닝 브리핑으로 만듦. F1 도움말 창을 대체 | `NOUI.PlayBriefing`, 9ef1baa |
| 0:25~0:40 표적을 맞혀 조작 연습 | 미달성 | 전시 모드를 만들지 않음 | |
| 전투 60초 → 카드 1장 → 전투 65초(무료 상자) → 전투 65초, 합계 190초 | 미달성 | 위와 같음. 전시에서는 전용 구간 없이 게임 그대로 플레이 | `NOWaves.Waves` |
| 강화 카드 20초 뒤 추천 카드 자동 선택 | 미달성 | 위와 같음. 혼자 할 때는 카드를 고를 때까지 게임이 멈춤 | `NOGame.Update`의 `perkFrozen` |
| 결과 30초, 초기화 20초 (자동) | 부분 달성 | 결과 화면은 있고 초기화는 사람이 다시 시작을 눌러야 함 | `NOUI.ShowResult`, `NOGame.Restart` |

## 06 클래스 구조 (7쪽)

| 기획서 항목 | 달성도 | 변경 사유 | 근거 |
|---|---|---|---|
| `NOGame`이 게임 상태 · 돈 · 웨이브 진행을 맡음 | 달성 | | `NOGame.cs` |
| `NOPlayer : NOPawn` 이동 · 체력 · 무기 · 직업 스킬 | 달성 | | `NOPlayer.cs`, `Net/NORemotePlayer.cs`의 `NOPawn` |
| `NOEnemy` / `NOEnemySystem` 적 행동과 생성 · 재사용 | 달성 | | `NOEnemy.cs`, `NOFoundation.cs`의 `NOEnemySystem`, `NOEnemyPool` |
| `NOClassAbility`가 `IClassAbility` 5종을 보유 | 달성 | | `NOClasses.cs` (Overclock, Deadeye, GaleSlash, BulletDance, Overdrive) |
| `IEnemyState`: Advance / Engage / Attack | 달성 | | `NOEnemy.cs`의 `AdvanceState`, `EngageState`, `AttackState` |
| `IWaveSource` 구현: CampaignWaves, EndlessWaves, **BoothWaveSource 추가 예정** | 부분 달성 | 앞의 둘은 있고 BoothWaveSource는 만들지 않음(요약 1번) | `NOWaves.cs` |

## 07 상태 전이 (8쪽)

| 기획서 항목 | 달성도 | 변경 사유 | 근거 |
|---|---|---|---|
| 게임: 타이틀 → 도입(2.2초) → 준비 → 전투 → 정비(3초) → 준비 … → 승리 / 패배 | 달성 | | `NOGame.IntroRoutine` (2.2초), `NOGame.PerkRoutine` (3초), `GameState` |
| 준비는 시간 종료나 Enter로 넘어감 | 달성 | | `NOGame.Update`의 `SkipReadyPressed` |
| 적: 이동 → (발견) → 추적 → (공격 거리) → 공격, 타깃을 잃으면 이동으로 복귀 | 달성 | | `NOEnemy.cs`의 세 상태 `Tick` |
| 체력이 0이면 사망 처리 뒤 재사용 | 달성 | | `NOEnemy.Die`, `NOEnemyPool` |

## 08 이벤트 흐름 (9쪽)

| 기획서 항목 | 달성도 | 변경 사유 | 근거 |
|---|---|---|---|
| 사격 입력 → 명중 · 피해 → 사망 기록 → `GameEvents.EnemyKilled` → 보상 생성 → 수집 · 강화 | 달성 | | `NOEnemy.TakeDamage`, `NOGame.OnEnemyKilled`, `NOFoundation.cs`의 `GameEvents` |
| 새 게임을 시작할 때 `GameEvents.Reset()`으로 이전 구독 정리 | 달성 | | `GameEvents.Reset` |

## 09 UI / UX (10쪽)

| 기획서 항목 | 달성도 | 변경 사유 | 근거 |
|---|---|---|---|
| HUD: 체력 · 레벨 · 경험치 · 돈, 웨이브 · 적, 조준선, 스킬 사용 가능 여부, 무기 · 탄약, 상호작용 안내 | 변경 달성 | 항목은 그대로 두고 HUD와 메뉴 전체를 한 가지 스타일로 다시 그림. 화면마다 모양이 달라 어색했기 때문 | `NOHud.cs`, `NOUIKit.cs`, a678af9 (r38~r55) |
| 전시용 190초 남은 시간 타이머 | 미달성 | 전시 모드를 만들지 않음 | |
| 강화 카드마다 효과 한 줄 설명과 현재 단계 표시 | 달성 | | `NOPerks.cs`의 `PerkDef.Title`, `Desc` |
| 전시에서는 강화 선택 1회, 20초 뒤 자동 선택 | 미달성 | 전시 모드를 만들지 않음 | |
| 1920×1080 기준 화면 | 달성 | | 시연 영상(1920×1080), `Tools/visual_pass.ps1` 기본 창 크기 |

## 10 리소스 (11쪽)

| 기획서 항목 | 달성도 | 변경 사유 | 근거 |
|---|---|---|---|
| 코드는 `NO*.cs` | 달성 | | `Assets/Scripts/NightOwl/` 69개 파일 |
| 텍스처 최대 1024px | 달성 | | `docs/RELEASE_CHECKLIST.md` (텍스처 1024 상한) |
| 오디오 `SFX_이름.wav` / `BGM_이름.ogg`, 신규 파일 `PF_` · `T_` · `M_` 접두어 | 부분 달성 | 접두어 대신 용도를 앞에 붙인 이름(`Shot_`, `Voice_`, `Boom_`, `Combat_`, `Menu_`)을 씀. 무료 팩에서 스크립트로 잘라 만들면서 용도별 이름이 관리하기 쉬웠음. 프리팹과 머티리얼은 대부분 코드가 실행 중에 만들어서 파일이 없음 | `Assets/ThirdParty/CREDITS.md`, `Tools/audio/combat_sfx.py` |
| 모델 · 텍스처 · 음원의 사용 조건을 확인하고 크레딧에 기록 | 달성 | | `Assets/ThirdParty/CREDITS.md`, 게임 폴더 `CREDITS.txt`, 게임 안 크레딧 화면 |
| 사용 에셋: Quaternius, Kenney, ambientCG, Google Fonts / Galmuri, Of Far Different Nature, Vincent Sevedge(총성), dook(자판기), game-icons.net | 변경 달성 | 총성은 Michel Baradari(CC-BY 3.0) 녹음으로 교체(소리가 지저분하다는 의견), 자판기는 직접 만든 큐브 모델로 교체. 요원 몸은 VRoid 샘플 아바타(CC0), 동작은 Unity Standard Assets Characters와 Quaternius 애니메이션 라이브러리를 추가 | `CREDITS.md`, 4363397, a678af9, 9ef1baa |

## 11 개발 일정 (12쪽)

기획서는 주 10~12시간씩 6주 동안 전시 모드를 만드는 일정이었습니다. 실제로는 같은 기간에 캠페인의 완성도 작업을 했습니다.

| 기획서 항목 | 달성도 | 변경 사유 | 근거 |
|---|---|---|---|
| 10/26~11/1 기획 정리 · 전시 규칙 · Git 최신화 | 부분 달성 | Git은 새 저장소로 최신화함. 전시 규칙과 저장 분리 설계는 하지 않음(요약 1번) | 개발 저장소 첫 릴리스 r2 (11/9) |
| 11/2~11/8 3구간 전투 · 타이머 · 결과 · 초기화 | 미달성 | 전시 모드를 만들지 않음 | |
| 11/9~11/15 전시 동선 · 상자 · 강화 · 조작 안내, 5명 플레이 확인 | 변경 달성 | 이 주에는 화면 다듬기 r2~r18(조명, 이펙트 가독성, HUD 정리)을 함. 조작 안내는 12/1에 넣음 | 릴리스 r2~r18 (11/9~11/10) |
| 11/16~11/22 성능 · 난이도 · UI 조정, 전시 PC 10회 실행 | 변경 달성 | r19~r27: 픽셀 화면 복원, AI 이미지 제거, 도시 소품을 직접 만든 큐브 모델로 교체 | 4363397, 12bb994 |
| 11/23~11/29 오류 수정 · 크레딧 · 영상 · 백업, 20회 연속 시연 | 변경 달성 | r28~r37: 네온 조명, 3인칭 시점, 전시 판넬 제작. 크레딧과 백업(GitHub Release)은 완료 | 88a8134, 5264fe4 |
| 11/30~12/6 현장 리허설 · 기말 정리 | 변경 달성 | r38~r58: 요원 캐릭터와 동작, 타격감, 밸런스, 소리 재설계, 게임플레이 영상. 전시 완료 | a678af9, 9ef1baa |

## 12 우선순위와 리스크 (13쪽)

| 기획서 항목 | 달성도 | 변경 사유 | 근거 |
|---|---|---|---|
| Must: 솔로 · 라이플러 · 중앙 구역 | 달성 | | 기본 요원 라이플러, 솔로 캠페인 |
| Must: 이동 · 사격 · 강화 · 상자 | 달성 | | 위 02 · 03 |
| Must: 3구간 · 결과 · 자동 초기화 | 부분 달성 | 결과 화면만 있음. 3구간과 자동 초기화는 전시 모드와 함께 빠짐 | `NOUI.ShowResult` |
| Must: 전시 전용 저장 데이터 | 미달성 | 전시 모드를 만들지 않음. 저장은 일반 저장 파일 하나 | `NOSave.cs` |
| Should: 중형 적 등장 | 달성 | | 4웨이브 타이탄 · 메크, `NOWaves.Waves` |
| Should: HUD · 조작 안내 개선 | 달성 | | a678af9, 9ef1baa |
| Should: 일반 난이도 완주 확인 | 부분 달성 | 자동 플레이 봇이 무적 없이 7웨이브 승리까지 갔지만(681초) 61번 쓰러졌다가 다시 일어난 기록이라, 사람이 한 번에 완주할 수 있는지는 확인하지 못함 | `-autotest-balance` 기록 (12/1): `balance end state=Victory waves=7 level=56 downs=61 time=681s` |
| Should: 대체 영상 · 백업 준비 | 달성 | | 시연 영상(mp4), 버전별 빌드 릴리스 22개 |
| Could: 엔지니어 체험 | 달성 | | `NOClasses.Defs`의 Engineer, `NOTurret.cs` |
| Could: LAN 2인 시연 | 부분 달성 | 협동 기능은 있고 2인 자동 테스트도 통과함. 전시에서 2인 시연을 한 기록은 없음 | `Net/NONetSession.cs`, r58 2인 협동 자동 플레이 예외 0 |
| Could: 무한 모드 소개 | 달성 | | `NOWaves.cs`의 `EndlessWaves`, 테스트 `Endless_IsDeterministicPerSeed` |
| Could: 추가 직업 · 연출 | 변경 달성 | 직업은 5종 그대로 두고 연출에 집중함: 애니메이션풍 요원, 모션 캡처 동작, 타격 표식, 오프닝 브리핑 | a678af9, 9ef1baa |
| 리스크: 체험이 5분을 넘으면 강화 시간 제한 · 시간제 종료 | 미달성 | 전시 모드를 만들지 않아 적용할 곳이 없음 | |
| 리스크: 평균 60FPS 미달이면 동시 적 · 그림자 · 이펙트부터 줄임 | 달성 | | 품질 프리셋 4단계, 먼 적 AI 생략(`NOEnemy.Tick`), 자동 플레이 평균 77fps · 최저 60fps (개발 PC, 1080p, r58) |
| 리스크: 조작이 어려우면 안내를 줄이고 첫 구간 난이도 완화 | 부분 달성 | 오프닝 브리핑을 넣고 1웨이브 물량을 줄였지만, 「안내 뒤 첫 행동까지 30초」 기준으로 재 보지는 못함 | `NOUI.PlayBriefing`, `NOWaves.Waves[0]` |

## 13 부스 운영과 진행 현황 (14쪽)

| 기획서 항목 | 달성도 | 변경 사유 | 근거 |
|---|---|---|---|
| 단위 테스트 19개 통과 | 달성 | 28개로 늘림 | `Assets/Editor/Tests/` 28개, r58에서 28개 통과 |
| 자동 봇으로 오류 · 예외 0개 확인 | 달성 | | r58 자동 플레이: `VERDICT PASS … exceptions=0 errors=0` |
| 전시 목표: 5명 중 4명 이상 기본 조작 이해 | 부분 달성 | 전시는 마쳤지만 인원을 세어 기록하지 않음 | 기록 없음 |
| 전시 목표: 20회 연속 시연 · 초기화 성공 | 부분 달성 | 전시는 마쳤지만 횟수를 기록하지 않음. 자동 초기화는 없음 | 기록 없음 |
| 전시 목표: 전시 PC 1080p 평균 60FPS | 부분 달성 | 개발 PC에서만 측정함(평균 77fps). 전시 PC 수치는 기록하지 않음 | r58 자동 플레이 기록 |
| 전시 목표: 실행 파일 · 백업 USB · 대체 영상 준비 | 변경 달성 | USB 대신 GitHub Release와 공개 다운로드 페이지에 올려 어디서든 받을 수 있게 함 | https://github.com/Hyunjun0701/NightOwl-Game |

## 14 부록 (15쪽)

| 기획서 항목 | 달성도 | 변경 사유 | 근거 |
|---|---|---|---|
| Git 저장소 `Hyunjun0701/NightOwl`에 최신 소스를 올리고 평가자 열람 권한 정리 | 변경 달성 | 2024년 판이 들어 있는 옛 저장소 대신, 누구나 볼 수 있는 공개 저장소 `NightOwl-Game`에 최종 소스 · 빌드 · 문서를 올림. 개발 이력이 쌓인 저장소는 커밋에 개인 메일 주소가 남아 있어 비공개로 둠 | https://github.com/Hyunjun0701/NightOwl-Game, `docs/CHANGELOG.md` |
| AI 활용 범위를 확인해 기록 | 달성 | | README 「생성형 AI 사용 표기」 |
| 기말에 최종 기획서 v2.0으로 변경 날짜 · 이유 · 검증 결과 기록 | 변경 달성 | 과제 안내에 맞춰 이 달성도 보고서와 개발 이력 문서로 대신함 | 이 문서, `docs/CHANGELOG.md` |

## 기획서에 없었지만 추가한 것

| 추가한 것 | 이유 | 근거 |
|---|---|---|
| 3인칭 시점과 요원 캐릭터 (VRoid 샘플 아바타, 모션 캡처 동작, 머리카락 · 옷 흔들림) | 사이버펑크 애니메이션 분위기 | 5264fe4, a678af9 |
| 네온 간판을 광원으로 쓰는 조명 (Deferred, 품질별 광원 수 제한) | 밤거리 분위기 | 88a8134 |
| 타격 표식 (맞은 자리의 얇은 별 모양 선, 처치 고리, 넉백) | 타격감 | 9ef1baa |
| 벽 오르기와 뛰어넘기 | 이동의 재미 | 9ef1baa |
| 자동 검증 도구 (빌드 → 봇 플레이 → 화면 캡처 → 전후 비교) | 혼자서 빌드마다 확인하기 위해 | `Tools/visual_pass.ps1`, `NOAutoTest.cs` |
| 공개 다운로드 페이지 | 로그인 없이 링크만으로 받게 하려고 | https://github.com/Hyunjun0701/NightOwl-Game |
