# 11개 코스 주행 가이드

## 같은 지점에서 본 변화

세 장면 모두 Unity 추적 카메라로 촬영했다. 주행 경로를 보기 위해 HUD를 숨겼다.

| 구간 | 수정 전 | 수정 후 |
| --- | --- | --- |
| 05 지하 감옥 348 m · 수정의 청록빛과 광차 옆의 호박빛을 분리하고 바위와 도로에 반사광을 입혔다. | ![이전 동굴](images/coastline/before-course05-348.jpg) | ![수정 광차](images/coastline/course05-348.jpg) |
| 03 숲속 보물찾기 404 m · 표지판을 가리던 나무를 옮기고 열쇠 두 개를 모으면 상자가 열리게 했다. | ![이전 단풍길](images/coastline/before-course03-404.jpg) | ![보물상자](images/coastline/course03-404.jpg) |
| 04 개울가 마을 335 m · 물레방아와 원경을 살리고 판자와 금속 테두리로 점프대를 만들었다. | ![이전 개울](images/coastline/before-course04-335.jpg) | ![개울 점프대](images/coastline/course04-335.jpg) |

## 한 바퀴의 목표

| 코스 | 노려 볼 구간 |
| --- | --- |
| [01 첫 초원 서킷](images/coastline/course01-315.jpg) | 오른쪽 편지 163 m → 왼쪽 우체통 227 m. 배달하면 가속한다. |
| [02 호숫가 순환로](images/coastline/course02-090.jpg) | 달빛 부두에서 입수한 뒤 161~227 m의 푸른 물살을 합계 29 m 이상 탄다. |
| 03 숲속 보물찾기 | 왼쪽과 오른쪽 단풍 코너에서 각각 4.5 m 이상 드리프트한다. |
| 04 개울가 마을 | 115 m 오른쪽 비눗방울로 6초 보호막을 얻는다. 수면 위로 나오면 오른쪽 나무 점프대를 노린다. |
| 05 지하 감옥 | 구르는 바위를 가까이 비껴가면 가속한다. 바위에 부딪히면 감속한다. |
| [06 한낮의 책장터](images/coastline/course06-105.jpg) | 오른쪽 92 m에서 이륙해 종이비행기 고리를 통과하거나 왼쪽 지상 아이템을 챙긴다. |
| [07 노을빛 라이브](images/coastline/course07-165.jpg) | 73, 165, 359 m 건반에서 드리프트를 한 번씩 눌러 앙코르를 완성한다. |
| [08 구름 위 하늘정원](images/coastline/course08-465.jpg) | 지상 별문 셋과 이륙 후 오른쪽, 왼쪽 고리를 순서대로 노린다. |
| [09 노을 초원 언덕](images/coastline/course09-135.jpg) | 낮은 길과 바람개비 데크가 갈라진다. 356 m에서 왼쪽 활공과 오른쪽 내리막을 선택한다. |
| [10 깊은 숲의 공터](images/coastline/course10-405.jpg) | 세 번의 낙차마다 떠오른 직후 0.23초 안에 드리프트를 눌러 착지 가속을 연결한다. |
| [11 인어섬 파도길](images/coastline/course11-390.jpg) | [산호 수로](images/coastline/course11-150.jpg) 왼쪽 진주 167 m → 절벽 450 m → 오른쪽 조개 고리 477 m. |

## 재현과 검증

Unity 6000.3.29f1에서 순서대로 실행한다. 편집기 테스트와 플레이어 테스트 모두 자동 운전이다.

```powershell
unity.exe run . -- -executeMethod TourAudit.Run
unity.exe run . -- -executeMethod RouteTrials.Run
unity.exe run . -- -executeMethod SkyTideAudit.Run
unity.exe run . -- -executeMethod GameBuild.Build
.\Tools\tests\coastline.ps1 -Parallel 2 -PairCourses @(2,4,6,8,9,11)
```

맵 작업본에서 도로 44,109개 표본 검사, 경로별 416회, 기존 04·08 장비 64회, Windows 단독 11개 코스와 같은 PC의 호스트·클라이언트 6개 코스를 통과했다. 원격 오디오·로비 변경을 합치기 전의 결과다. 외부 인터넷 대전과 실물 휴대폰은 확인하지 않았다. 별도 편집기 HUD 촬영 도구는 04번에서 그래픽 장치 오류로 종료됐다.

새 섬의 경로와 지형 변환은 [pack_coast.py](../Tools/Island/pack_coast.py), 수목·풀숲·집·바위의 Blender 소스는 [CoastKit.blend](../Art/Coast/CoastKit.blend)와 [build.py](../Tools/Coast/build.py)에 있다. 코스별 수면과 활공 정보는 [TravelProfile](../Assets/Tour/TravelProfile.cs), 보상 위치는 [CourseChallenges](../Assets/Tour/CourseChallenges.cs)에서 관리한다.
