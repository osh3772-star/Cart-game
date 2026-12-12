# Cart Game

오리지널 1~4가 달리는 카트 레이싱 게임입니다. Unity 6000.3.29f1, Built-in 렌더 파이프라인, Windows 기준.

![course03 overview](docs/images/course03-overview.png)

## 들어 있는 것

| 영역 | 내용 |
| --- | --- |
| 메인 메뉴 (차고) | 모드 선택(싱글 · 로컬 멀티 · 온라인, 싱글 안에 CPU 없음 = 타임 어택), 캐릭터 4종, 탈것 8종, 기본 카트 차체 색 8가지, 코스 카드, 바퀴 수, CPU 난이도, 조작법 창. 돌아가는 3D 미리보기와 성능 막대. 고른 값은 다음 실행에도 남습니다. |
| course01 · 첫 초원 서킷 | 549 m. 나무다리 위에서 출발해 연꽃 연못과 초가집 사이를 달립니다. 중간에 출발 직선 아래를 통과합니다. |
| course02 · 호숫가 순환로 | 478 m. 등롱이 걸린 마을과 연꽃섬을 지나 마지막 헤어핀에서 바깥쪽 가속 패널 두 개를 연속으로 밟을 수 있습니다. |
| course03 | course03 「시냇가 언덕」: 610 m, S자 오르막, 지그재그 헤어핀, 나무다리, 부스트 패드 두 줄, 아이템 상자 세 줄. 레이아웃은 새로 설계했고 Blender 파이프라인(`Tools/course03`)으로 만듭니다. |
| course04 · 8자 교차 계곡 | 614 m. 연꽃과 억새가 있는 저지대에서 개울 옆으로 다리를 통과한 뒤 초가집이 있는 고원에 오릅니다. |
| course05 · 동굴 깊은 곳 | 525 m. 랜턴이 밝히는 지하 주거지에서 두 단의 내리막과 저층 교차로를 지나 오른쪽 연속 코너로 이어집니다. |
| course06 · 꽃밭 소풍길 | 549 m. 연못가의 피크닉과 동쪽 꽃 언덕을 지나 다리 밑 물결 코너로 들어갑니다. 아이템 네 줄이 있습니다. |
| course07 · 축제 스타디움 | 477 m. 해 질 무렵의 관중석과 장터 사이를 달립니다. 외곽 경사 코너와 두 교차 다리, 마지막 헤어핀이 이어집니다. |
| course08 · 구름 위 하늘정원 | 550 m. 구름 사이의 교차로를 지나 별사탕 아치까지 15m 올랐다가 노을을 향해 내려옵니다. |
| course09 · 황혼의 목장 | 534 m. 줄그네가 걸린 큰 나무와 건초 더미를 지나 목책을 따라 7m 높이의 언덕을 넘습니다. |
| course10 · 깊은 숲 정글 | 479 m. 연못 옆 좁은 길과 숲 터널을 지나 12m까지 오릅니다. 거목 오두막이 보이는 서쪽 굽이에 3m 낙차가 세 번 이어집니다. |
| 카트 | 캐릭터 × 탈것 조합 32가지. 탈것은 카트 5종, 스포츠 바이크, 스쿠터, 픽업트럭이고 바이크는 코너에서 기울어집니다. |
| 주행 | 3·2·1 출발, 드리프트 3단 충전과 미니 부스트(파랑 → 주황 → 분홍), 부스트 패드, 아이템(대시 · 버블 방어막 · 꿀 함정), 뒤 보기, 길 밖 감속, 리셋. |
| 레이스 | 순위표, 일시정지(혼자 모드에서는 시간이 멈춤, 처음부터 다시), 결과 화면, 코스·바퀴 수별 최고 기록과 최고 랩 저장, 신기록 표시. |
| CPU | 빈자리는 아무도 고르지 않은 캐릭터가 무작위 탈것으로 채웁니다. 난이도 3단계. |
| 휴대폰 컨트롤러 | 화면의 QR을 찍으면 휴대폰이 핸들이 됩니다(기울이기 또는 핸들 드래그, 페달, 드리프트 · 아이템 · 뒤 보기 버튼). 폰 1대 = 슬롯 1개, 최대 4대. |
| 로컬 멀티 | 한 PC에서 최대 4명: 폰 여러 대 + 키보드 2명(P1 WASD · Space, P2 방향키 · 오른쪽 Shift). 사람 수만큼 화면 분할(2명 위아래, 3~4명 4분할), 슬롯마다 카메라 · HUD. 폰이 끊기면 그 자리에서 CPU가 이어 달림. |
| 온라인 | Unity Relay 참가 코드로 인터넷 대전, 또는 같은 와이파이에서 IP로 참가. 최대 4명이고 각자 고른 캐릭터 · 탈것 · 색이 모두에게 보입니다. 나간 사람 자리는 CPU가 이어 달립니다. |

### 캐릭터와 탈것 성능

캐릭터가 성격을 정하고, 탈것은 값을 조금 더하거나 뺍니다. 값은 [`KartRoster.cs`](Assets/Game/Runtime/KartRoster.cs) 한 곳에 있습니다.

| 캐릭터 | 성격 | 최고 속도 | 가속 | 핸들링 | 드리프트 유지 |
| --- | --- | --- | --- | --- | --- |
| 오리지널 1 | 균형형 | 83 km/h | 보통 | 보통 | 보통 |
| 오리지널 2 | 균형 + 약간 빠름 | 87 km/h | 보통 | 보통 | 보통 |
| 오리지널 3 | 최고속 · 고위험 | 92 km/h | 빠름 | 예민함 | 어려움 |
| 오리지널 4 | 가속 최고 · 코너형 | 78 km/h | 가장 빠름 | 날카로움 | 쉬움 |

## 여는 법

1. Unity Hub에서 이 폴더를 **6000.3.29f1**로 엽니다. 첫 실행 때 패키지를 받느라 시간이 걸립니다.
2. `Assets/Game/Scenes/menu.unity`를 열고 Play.
3. 실행 파일: 상단 메뉴 **Kart > Build game (Windows)** → `Builds/CartGame/CartGame.exe`.

씬이 깨졌거나 코스를 고친 뒤에는 **Kart > Rebuild all scenes**로 메뉴 · 레이스 · course03 시험 씬을 다시 만듭니다.

## 조작

| 동작 | 키보드 | 게임패드 | 휴대폰 |
| --- | --- | --- | --- |
| 가속 / 브레이크 · 후진 | W, ↑ / S, ↓ | A / B, X (RT / LT) | 가속 페달 / 브레이크 페달 |
| 조향 | A, D, ←, → | 왼쪽 스틱 | 기울이기, 핸들 드래그, ◀ ▶ |
| 드리프트 | Space, Shift | RB | 드리프트 버튼 |
| 아이템 | E, Ctrl | LB | 아이템 버튼 |
| 뒤 보기 | C, Q | Y | 뒤 보기 버튼 |
| 리셋 | R | | 리셋 버튼 |
| 일시정지 | Esc | Start | |

메뉴: Tab 모드, Z / X 코스, Q / E 캐릭터, 1~8 또는 ← → 탈것, A / D 미리보기 회전, Enter 출발, F1 조작법.

코스 카드를 클릭해도 선택할 수 있습니다. 온라인에서는 모두 같은 코스를 선택한 뒤 방을 만들거나 참가하세요. [초원·호숫가](docs/meadow-circuits.md), [교차 계곡·동굴](docs/valley-hollow.md), [소풍길·스타디움](docs/picnic-festival.md), [하늘정원·목장](docs/twilight.md), [깊은 숲](docs/woodland.md)에서 화면과 검사 결과를 확인할 수 있습니다.

## 휴대폰 컨트롤러

- PC와 휴대폰이 **같은 와이파이**에 있어야 합니다.
- 휴대폰은 보안 페이지(https)에서만 기울기 값을 주기 때문에 게임이 자체 서명 인증서로 https를 엽니다. 인증서는 프로젝트를 처음 열 때나 빌드할 때 자동으로 만들어집니다(`Assets/StreamingAssets/course03-controller/phonepad-cert.pfx`, 개인 키라서 git에는 올리지 않습니다).
- 첫 접속 때 나오는 경고 화면에서 **고급 > 계속**을 누르면 됩니다.
- Windows 방화벽이 물으면 개인 네트워크를 허용합니다.

## 온라인 대전

- **같은 와이파이**: 메뉴에서 온라인 → 「LAN 방 열기」. 다른 PC는 그 PC의 IP를 넣고 「IP로 참가」(포트 7777).
- **인터넷 (참가 코드)**: Unity Relay를 씁니다. 공개 저장소라 클라우드 프로젝트 ID는 넣지 않았으니, 한 번만 설정하면 됩니다.
  1. Unity 에디터 **Edit > Project Settings > Services**에서 자기 Unity Cloud 프로젝트에 연결.
  2. [Unity Cloud 대시보드](https://cloud.unity.com)에서 그 프로젝트의 **Relay**를 켭니다.
  3. 다시 빌드하면 「방 만들기」가 참가 코드를 보여 줍니다. 친구는 코드를 넣고 「코드로 참가」.
- 각 PC가 자기 카트를 계산하고, 방장(호스트)이 출발 시각 · 순위 · 아이템 · CPU를 정합니다. 설계는 [docs/online-multiplayer-design.md](docs/online-multiplayer-design.md).

## 폴더

| 경로 | 내용 |
| --- | --- |
| `Assets/Game` | 메인 메뉴, 선택 저장(`GameSession`), 코스 목록(`CourseCatalog`), 성능표(`KartRoster`), 공용 UI |
| `Assets/Meadow` | course01·02·04~10 주행선과 풍경을 생성하는 Unity 임포터, 셰이더, 가옥·가구·관중석·별사탕·목장·거목 오두막 메시 |
| `Assets/Course03` | course03 메시 · 셰이더 · 씬, 주행(`Course03Drive`), 아이템, 휴대폰 컨트롤러 서버 |
| `Assets/KartOnline` | 레이스 진행(`OnlineRace`: 혼자 · 타임 어택 · LAN · Relay 공통), 원격 카트 보간, 레이스 씬 |
| `Assets/KartGarage` | 캐릭터 4종과 탈것 8종 모델(`GarageCatalog`, `GarageRig`) |
| `Assets/KartGarageDemo/Icons` | 메뉴 아이콘 |
| `Assets/KartCore` | 대체용 카트, 휴대폰용 인증서 생성, 씬 일괄 생성 |
| `Tools/course03` | 코스 생성 파이프라인: 중심선 → 지형 → Blender → Unity, 플레이 모드 합격 시험 |
| `Tools/tests` | 봇끼리 달리는 자동 레이스 시험 |
| `docs` | 온라인 설계 문서, 코스 렌더 |

## 맵과 카트 합치기

- **새 코스**: 레이스 씬은 `Course03Track`과 같은 형식(중심선, 체크포인트, 자식 `Grid`의 출발 칸 4개)의 트랙이면 그대로 돌아갑니다. 레이스 씬을 `Assets/KartOnline/Scenes`에 저장하고 [`CourseCatalog`](Assets/Game/Runtime/GameSession.cs)에 등록합니다. `Assets/Game/Art/<코스 ID>-card.png`를 넣고 메뉴와 빌드 목록을 다시 만듭니다. 온라인에서는 코스마다 고유한 프로토콜 번호를 사용합니다.
- **새 카트**: `GarageCatalog`에 탈것을 추가하고 `KartRoster`에 이름 · 종류 · 성능 보정을, `MenuAuthor`에 아이콘을 넣습니다.
- 큰 원본 파일(`.fbx`, `.blend`, `.psd`, 소리 등)은 Git LFS로 올라가도록 `.gitattributes`에 적어 두었습니다. 처음 한 번 `git lfs install`을 해 두세요.

## 자동 시험

```powershell
.\Tools\tests\run_all.ps1                      # 모드별 전체 (싱글 · LAN · 로컬 멀티 · 온라인)
.\Tools\tests\local_test.ps1 -Scenario full    # 로컬 멀티: 가상 폰 2대 + 분할 화면 완주
.\Tools\tests\local_test.ps1 -Scenario drop    # 로컬 멀티: 폰 3대 중 1대가 끊겨도 CPU가 이어받아 완주
.\Tools\tests\race_test.ps1 -Scenario solo     # 혼자 + CPU 3대
.\Tools\tests\race_test.ps1 -Scenario full     # LAN 3명, 각자 다른 캐릭터 · 탈것
.\Tools\tests\race_test.ps1 -Scenario drop     # 한 명이 도중에 꺼져도 CPU가 이어받아 완주
.\Tools\tests\race_test.ps1 -Scenario freeze   # 한 명이 멈춰도 10초 뒤 CPU가 이어받음
.\Tools\online\relay_test.ps1                  # 인터넷(Relay) 방 만들기 → 코드로 참가 (Cloud 연결 필요)
.\Tools\course03\build_course03.ps1 -Acceptance   # 코스 재생성 + 주행 · 아이템 · 휴대폰 합격 시험
```

## 넣지 않은 것

- 기존 게임의 맵을 바탕으로 만든 시승판과 외부 에셋 원본은 포함하지 않았습니다. 공개용 course01·02·04~10은 새로 설계한 레이아웃을 사용합니다.
