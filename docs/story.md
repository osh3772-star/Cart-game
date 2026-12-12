# 코스별 데코와 재테마

COURSE_MANIFEST의 배정과 DECO_MANIFEST의 확보 범위를 함께 확인했다. 표의 ID는 공통 접두어 `deco-`를 생략했다. 주행 경로, 플레이어 캐릭터 original1~4와 코스 ID는 유지한다.

| 코스 | 적용 ID | 배치와 자료 범위 |
| --- | --- | --- |
| course03 숲속 보물찾기 | C001, S007, S010 | 단풍 숲 공터의 좌상, 보물상자와 안내판 두 개 |
| course04 개울가 마을 | S015 | 기와집 외관과 기존 물가 주변의 징검다리. 집 내부는 생략 |
| course05 지하 감옥 | C010, C046, S016 | 책을 든 세 명씩 세 무리. 철창 안에는 정면 상반신만 배치. 거처는 상자 탁자와 등잔, 컵 등 실내 소품만 차용 |
| course06 한낮의 책장터 | S002, S005, C045 | 파라솔과 깃발, 책 상자, 그루터기 위 음료와 안주, 정면 배지 |
| course07 노을빛 라이브 | S004, C020, S014, C045, C043 | 무대와 정면 공연조 네 명, 노점 두 종류, 정면 배지. 공통 후보 C043은 무대를 바라보는 뒷모습만 배치 |
| course09 노을 초원 언덕 | S005 | 목장 시설을 걷어내고 노을과 큰 나무가 보이는 언덕에 그루터기 쉼터 배치 |
| course10 깊은 숲의 공터 | C001, S007 | 거목 오두막 근처 공터에 course03과 같은 좌상 재사용 |

## 제외한 범위

- course01의 S015, S012와 course02의 C050, S018은 보류했다. S018은 참고 이미지도 없다. S015는 course04에만 적용했다.
- course08은 대응 무대가 없어 미배정했다. 소재만 겹치는 C049도 제외했다.
- course07의 S017은 회장 전경 자료가 없다. C020, C045는 자료에 보이는 정면만 구현했다. C046은 코스 문서의 전신 표기와 달리 실제 파일에서 상반신만 확인했다. S016은 외관 자료가 없다.
- 신규 섬 후보 B001, C018, C019, C042, C047, S009, S011, C052, S019는 기존 코스에 배정되지 않았다. C052와 S019는 미확보다.

## 재현과 확인

- C001과 C010은 각각 제공 사진 한 장으로 Higgsfield SAM 3D 메시를 생성한 뒤 나머지 사진과 대조해 색, 표정, 꼬리 등 세부를 보정했다. 게임에서 읽는 메시 파일은 `Assets/Tour/Architecture`에 있다. 다시 가공할 때만 로컬 `Builds/C001.glb`, `Builds/C010.glb`와 `Tools/Tour/bake_figures.py`가 필요하다.
- 정면 패널과 표지판은 `Tools/Tour/make_panels.py`로 만든 `Assets/Tour/StoryPanels.png`를 공유한다.
- Unity 에디터에서 `StoryReview.Refresh`로 대상 7개 코스를 다시 임포트하고 `Builds/Story`에 구간별 화면을 저장한다. 코스 선택용 카드는 해당 코스의 `courseXX-card.png`를 `Assets/Tour/Resources/Scenery/courseXX.png`로 복사한다.
- `TourAudit.Run`은 배치 ID, 캐릭터 수, 제외 코스, 도로와 주행 카메라를 검사한다. Windows 빌드는 `GameBuild.Build`를 사용한다.

[Unity 에디터 주행 시점과 근접 화면 모음](images/story.jpg)
