# NightOwl Cyberpunk / Sci-Fi Asset Shortlist

작성일: 2026-09-13

현재 상태:

- Quaternius `Modular Sci-Fi MegaKit[Standard].zip` 다운로드 완료
- 압축 해제 위치: `Assets/ThirdParty/Quaternius/ModularSciFiMegaKit/Modular SciFi MegaKit[Standard]`
- 전용 적용 메뉴: `NightOwl > 10. Replace Blockout Visuals With Quaternius`
- 제거 메뉴: `NightOwl > 11. Remove Quaternius Visual Replacement`

## 방향 정리

현재 로컬 `Flooded_Grounds` 기반 드레싱은 폐허/아포칼립스 인상이 강하다.
NightOwl의 목표는 사이버펑크 + 스팀펑크 지하 기계도시이므로, 현재 패스는 블록아웃 렌더러를 숨기고 충돌/동선 기능만 보존한 뒤 실제 SF 모듈러 파츠로 시각 구조를 치환한다.

## 1순위 후보

### Quaternius - Modular Sci-Fi MegaKit

링크: https://quaternius.itch.io/modular-sci-fi-megakit

용도:

- 1층/2층/코어 플랫폼의 바닥, 벽, 문, 기둥, 대형 룸 구성
- 큐브 블록아웃을 실제 SF 패널처럼 보이게 치환
- 격납고식 좀비 게이트와 브릿지/램프 주변 장식

확인한 정보:

- 270개 이상의 모듈러 환경 모델
- FBX/OBJ/glTF 제공
- 개인/교육/상업 프로젝트 사용 가능
- CC0 라이선스

판단:

NightOwl 맵 구조를 “큐브 경기장”에서 “기계 지하시설”로 바꾸는 데 가장 적합하다.
무료 Standard 버전부터 테스트하고, 색상/셰이더/충돌 최적화까지 필요하면 Source 버전을 고려한다.

## 2순위 후보

### Quaternius - Sci-Fi Essentials Kit

링크: https://quaternius.itch.io/sci-fi-essentials-kit

용도:

- 플레이어 무기, 로봇형 적/소품, 홀로그램, 스크린, 상점 디스플레이
- 좀비를 완전 생체 좀비보다 “감염된 기계/사이버 좀비” 쪽으로 바꾸는 보조 에셋
- UI/상점/코어 주변의 소품 밀도 추가

확인한 정보:

- 60개 이상의 SF 모델
- 애니메이션 로봇 적, 총기, 스크린, 크레이트 등 포함
- FBX/OBJ/glTF 제공
- CC0 라이선스

판단:

메인 맵 파츠보다는 게임 오브젝트, 소품, 무기, 적의 실루엣 개선에 적합하다.

## 보조 후보

### Kenney - Space Station Kit

링크: https://kenney-assets.itch.io/space-station-kit

용도:

- 경량 SF 바닥/벽/우주정거장식 패널
- 빠른 프로토타입 치환
- Unity 임포트 부담이 적은 소형 킷

확인한 정보:

- 80개 이상의 모델
- OBJ/FBX/glTF 제공
- Unity, Unreal, Godot 등에서 사용 가능
- CC0 1.0 Universal

판단:

가볍고 안전하지만, 단독으로는 사이버펑크 도시의 웅장함이 부족할 수 있다.

### Kenney - Conveyor Kit

링크: https://kenney-assets.itch.io/conveyor-kit

용도:

- 스팀펑크/공장 느낌의 기계 장치, 벨트, 산업 소품
- 게이트에서 코어로 이어지는 전력/물류 시스템 연출
- 상점 뒤쪽 제작 장치, 탄약 공급 라인

확인한 정보:

- 60개 이상의 모델
- 단일 컬러맵 기반 경량 모델
- CC0 1.0 Universal

판단:

메인 룩으로 쓰면 다시 공장/폐허 느낌이 강해질 수 있으므로, 보조 소품으로만 제한한다.

## 적용 우선순위

1. 기존 `NightOwl Modular Model Dressing V1` 플레이스홀더 제거
2. Quaternius `Modular Sci-Fi MegaKit` 임포트
3. 게이트 4개를 붉은 네온 격납고 포탈로 치환
4. 1층 바닥/2층 갤러리/상층 코어 플랫폼을 금속 패널로 덮기
5. 1층→2층 램프와 2층→코어 램프에 난간, 케이블, 네온 라인 추가
6. 코어를 청록색 반응로 실린더 + 회전 링 + 제어 콘솔로 재구성
7. 상점 UI와 무기 진열대를 홀로그램/네온 보드로 교체
8. 좀비 실루엣을 생체 좀비보다 사이버 감염체 느낌으로 변환
