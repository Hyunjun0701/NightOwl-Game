# NightOwl Cyber-Steam Defense Concept

## Core Direction

NightOwl은 3D 아포칼립스 타워디펜스에 FPS/RPG 조작을 결합한 게임으로 재정리한다. 플레이어는 폐쇄된 거대 기계 구역 안에서 중앙 코어를 지키며, 준비 시간에는 탄약/수류탄/터렛을 구매하고, 전투 시간에는 사방의 게이트와 하층 통로에서 몰려오는 적을 직접 사격하거나 터렛 배치로 막는다.

비주얼 방향은 특정 작품을 직접 복제하지 않고, 다음 감각을 NightOwl 고유 스타일로 재해석한다.

- 사이버펑크: 어두운 철골 구조, 차가운 청록/자홍 네온, 홀로그램 UI, 전력 케이블, 감시 장치
- 스팀펑크: 황동 금속, 압력관, 증기 배출구, 기어/밸브, 낡은 산업 설비
- 폐쇄형 거대 구역: 높은 벽과 천장 구조, 좁은 통로, 하층/상층 고저차, 플레이어가 갇힌 느낌
- 타워디펜스 판독성: 코어, 적 진입구, 터렛 패드, 이동 경로가 플레이 중 명확히 읽혀야 함

## Gameplay Loop

1. Ready Phase
   - 상점 이용 가능
   - 탄약, 수류탄, 터렛 구매
   - 터렛 패드에 방어선 구축
   - 다음 웨이브 진입 게이트와 예상 루트 확인

2. Stage Phase
   - 상점 자동 종료
   - 좀비/구울 계열 적이 외곽 게이트에서 스폰
   - 적은 중앙 코어 또는 플레이어/터렛을 향해 압박
   - 플레이어는 직접 전투, 터렛 보조, 자원 회수로 버팀

3. Clear / Upgrade
   - 살아있는 적 정리
   - 보상 지급
   - 더 많은 방향/층/적 타입이 다음 스테이지에 추가

## Map Blockout Requirements

- 중앙에는 방어 대상인 코어 리액터가 있어야 한다.
- 코어 주변에는 1차 방어 플랫폼과 터렛 패드가 배치된다.
- 외곽에는 최소 4개 방향의 적 진입 게이트가 있다.
- 하층 통로와 상층 캣워크가 공존해야 한다.
- 플레이어가 직접 고지를 점령했을 때 이득이 있어야 한다.
- 터렛 패드는 너무 많지 않게 배치해서 선택을 만들고, 라인 오브 사이트가 겹치게 둔다.
- 증기/네온/파이프/압력 장치로 기계적 분위기를 만들되, 실제 충돌 구조는 단순해야 한다.

## Initial Blockout Scene

자동 생성 씬:

`Assets/Scenes/NightOwl_CyberSteam_Blockout.unity`

현재 대표 키아트:

`Assets/Art/Concept/NightOwl_Title_KeyArt_Current.png`

구성:

- `Steam Arc Core`: 중앙 방어 코어
- `Core Upper Defense Platform`: 코어 상층 원형 방어 구역
- `Lower Kill Ring`: 하층 적 이동 링
- `Spawn Gate North/East/South/West`: 4방향 외곽 적 진입구
- `Turret Pad *`: 터렛 배치 후보 지점
- `Catwalk *`: 상층 사격/이동 루트
- `Pressure Pipe *`, `Steam Vent *`, `Neon Strip *`: 분위기용 블록아웃 장치

## Near-Term Development Plan

1. 블록아웃 씬에서 코어/스폰/터렛 패드/플레이어 시작 위치를 확정한다.
2. 기존 게임루프(`PlayTimeUI`, `MonsterSpawner`, `MainCenter`, `Player`)를 새 씬에 연결한다.
3. 적 스폰 방식을 “원형 랜덤”에서 “게이트/루트 기반”으로 교체한다.
4. 터렛 패드를 `DataManager` 기반 설치 슬롯으로 관리한다.
5. 상점 UI를 Ready Phase 전용 업그레이드 콘솔로 정리한다.
6. FPS 조작감, 적 경로, 터렛 사거리, 코어 체력을 실제 플레이 기준으로 튜닝한다.

## Detailed Map / Enemy Design

맵 구조, 고저차, 게이트별 좀비 알고리즘, 짧은 플레이 루프 기준은 다음 문서에서 관리한다.

`Assets/Docs/NightOwl_MapAndEnemyDesign.md`
