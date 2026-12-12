# 인어섬

[Blender 원본](../Art/Island/Island.blend) · [GLB](../Art/Island/Island.glb) · [도로 중심선](../Art/Island/Island.json)

![섬 전경](images/island/Coast.png)

Blender에서 독립적으로 편집할 수 있는 낮 시간대 무대다. 섬 전경과 도로 도면이 없어 중앙 물가를 감싸는 순환로와 고저차를 직접 설계했다. 기존 course01~10과 분리해 두었으며 게임 메뉴, 랩 판정, 충돌체와 연결하지 않았다.

| 매니페스트 ID | 모델링 범위 | 화면 |
| --- | --- | --- |
| B001 | 코발트색 외해, 청록색 얕은 물, 잔교, 풀밭, 열대꽃, 야자수, 숲과 덩굴 | [선착장](images/island/Arrival.png) · [숲길](images/island/North.png) |
| S011, C018, C019 | 소용돌이 포말, 바위, 중앙의 대형 부조와 작은 인어 두 명. C018은 06번 정면 자료를 기준으로 제작 | [물가](images/island/Lagoon.png) · [꽃밭](images/island/Garden.png) |
| C042 | 정면 자료에서 확인되는 두 명과 서로 다른 잎 장식 | [주민](images/island/Pier.png) · [진입로](images/island/Meadow.png) |
| S009, C047 | 숲속 가게 정면의 판벽, 걸린 간판과 메뉴판, 앞치마와 팔짱을 낀 점주 | [가게](images/island/Market.png) · [커브](images/island/Trail.png) |

정면 위주 자료는 입체 부조와 외곽선을 따라 만든 패널로 표현했다. 뒷면에 새 의상이나 표정을 추가하지 않았다. C052와 S019는 자료 미확보로 제외했다. 이번 무대에는 별도 야간 동굴, 가게 내부, 방갈로, 흔들다리가 없다.

## 파일과 검증

- Blender 5.3 원본은 미터 단위이며 수면이 Z=0이다. 카메라 9개와 조명, 하늘, 숨겨 둔 닫힌 경로 B001_Guide가 들어 있다. 파일을 열면 전경 카메라가 선택된다.
- GLB에는 무대 메시 48개, 삼각형 347,925개, 재질 2개가 있다. 색은 COLOR_0 정점 속성으로 전달한다. 구름, 카메라와 조명은 Blender에만 있다.
- JSON은 GLB와 같은 Y-up 좌표로 닫힌 중심선 384점을 제공한다. 한 바퀴는 439.611m, 표본에서 진행 방향에 수직으로 투영한 최소 도로 폭은 8.487m다. 폭 7.6m, 노면 위 0.13~4.75m 구간의 경계를 따라 장식 메시와의 교차를 검사했다. 실제 카트 물리와 카메라 테스트는 게임 연결 후 필요하다.
- 새 Blender 장면에서 GLB를 다시 열어 주요 오브젝트, 재질, 정점 색상, 삼각형 수와 중심선 384점의 노면 오차를 확인했다. 최대 오차는 0.052mm 이내였다.

## 다시 생성하기

저장소 루트에서 Blender 5.3과 Windows Meiryo Bold를 사용한다. 원본과 GLB는 Git LFS로 관리한다. 아래 첫 명령은 모델과 렌더를 다시 생성하므로 수동으로 편집한 원본은 별도 보관한다.

```powershell
blender -b --factory-startup --python-exit-code 1 -P Tools/Island/island.py -- final
blender -b --factory-startup --python-exit-code 1 -P Tools/Island/verify.py
```

## 메시 검사 기록

게임용 메시 검사는 정점 색상을 사용하므로 텍스처 UV 검사만 제외했다. 오류 0건, 경고 3건으로 통과했다. C018 내부의 맞닿은 면 74쌍과 B001_Border_01의 1쌍은 각각 부조와 식물의 외곽을 유지하기 위해 남겼다. 나머지 경고는 파도 메시가 수면 아래까지 이어져 최저점이 Z=-8.084m인 데서 발생했다. 겹쳐 깜박이는 면과 떨어진 부품은 검출되지 않았다.

| 메시 | 삼각형 수 |
| --- | ---: |
| B001_Border_00 | 13,282 |
| B001_Border_01 | 8,780 |
| B001_Border_02 | 12,972 |
| B001_Border_03 | 13,592 |
| B001_Border_04 | 13,158 |
| B001_Border_05 | 13,778 |
| B001_Border_06 | 12,290 |
| B001_Border_07 | 12,040 |
| B001_Canopy_00 | 984 |
| B001_Canopy_01 | 984 |
| B001_Canopy_02 | 984 |
| B001_Canopy_03 | 984 |
| B001_Canopy_04 | 984 |
| B001_Canopy_05 | 984 |
| B001_Canopy_06 | 984 |
| B001_Canopy_07 | 984 |
| B001_Canopy_08 | 984 |
| B001_Canopy_09 | 984 |
| B001_Canopy_10 | 984 |
| B001_Canopy_11 | 984 |
| B001_FlowerBank_00 | 3,322 |
| B001_FlowerBank_01 | 3,414 |
| B001_Grove_00 | 8,442 |
| B001_Grove_01 | 8,560 |
| B001_Grove_02 | 14,864 |
| B001_Grove_03 | 14,864 |
| B001_Grove_04 | 14,864 |
| B001_Grove_05 | 14,864 |
| B001_Grove_06 | 12,492 |
| B001_Grove_07 | 5,510 |
| B001_Landing | 3,852 |
| B001_LandingBeds | 8,948 |
| B001_Ribbon | 18,432 |
| B001_Sea | 6,528 |
| B001_Surf | 24,632 |
| C018 | 30,021 |
| C019_A | 6,104 |
| C019_B | 6,104 |
| C042_A | 4,008 |
| C042_B | 4,068 |
| C047 | 6,212 |
| C047_Apron | 592 |
| S009_Front | 320 |
| S009_Header | 648 |
| S009_Menu | 320 |
| S011_Breakers | 10,568 |
| S011_Rocks | 1,224 |
| S011_Wake | 2,448 |
