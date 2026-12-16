# 윙 링크 · AfterRain 게임 화면

[현재 정비대 영상 · 60fps](inspection/tracking.mp4) · [네 탭의 구도 비교](inspection/composition.jpg)

![프레임, 무기, 내장, 확장 탭에서 보는 세린과 장비](inspection/composition.jpg)

## 정비대 카메라와 동작

왼쪽에는 실제 3D 기체가 서고 오른쪽에는 부품 목록과 성능 수치가 나란히 표시된다. 카메라가 따라가는 지점은 탭과 조종사에 따라 달라진다. 움직이는 동안에도 화면에 보이는 부위를 직접 선택할 수 있다.

[탭별 카메라 동선](inspection/tracking.mp4)은 게임에서 캡처한 1600×900, 60fps 영상이다. 무기·내장·확장 사이에서는 상반신 구도를 이어 간다. 카메라가 추적하는 관절의 위치는 그 프레임의 자세를 적용한 뒤에 계산한다. 다음 탭을 누르면 그 순간의 화면에서 새 동작을 시작한다.

| 전환 목적지 | 영상에서 볼 수 있는 움직임 |
| --- | --- |
| 무기 | 팔을 뻗는 쪽으로 먼저 이동하고 손목이 돌아올 때 멈춘다. 내장에서 돌아올 때는 반대편 어깨를 넘어 왼팔을 위에서 비춘다. |
| 내장 | 날개가 펼쳐지기 전에 카메라가 높이 올라간다. 어깨를 돌아 날개를 따라가다가 뒤돌아보는 얼굴에서 멈춘다. |
| 확장 | 몸을 숙일 때 눈높이를 따라 내려간다. 고개를 들면 얼굴 쪽으로 한 번 더 다가간다. 유나의 한 바퀴 회전은 프레임에서 출발할 때만 나온다. |
| 프레임 | 몸이 돌아서기 시작하면 카메라가 뒤로 물러난다. 뒷발이 착지하면 전신이 보인다. |

**비교용 영상** [이전 카메라 동선](inspection/composition.mp4)에서는 탭을 바꿀 때마다 전신 구도를 거쳤다. 아래 구간은 이전 영상 기준이다.

| 영상 구간 | 조작과 구도 |
| --- | --- |
| 00:00–00:04 | 세린이 한 발을 내딛는다. 무기 탭에서는 오른팔이 화면 아래를 가로지르고, 내장 탭에서는 카메라가 어깨 위로 올라가 등 장비를 비춘다. |
| 00:04–00:08 | 내장에서 무기로 돌아오면 왼팔을 먼저 보여 준다. 확장을 선택하면 몸을 기울여 올려다보는 세린을 위에서 담는다. |
| 00:08–00:13 | 레나로 교대하면 카메라가 아래로 내려가 어깨를 편 레나와 코어를 비춘다. 무기 탭을 거쳐 전신으로 복귀한다. |
| 00:13–00:22 | 유나는 프레임에서 확장으로 이동할 때 한 바퀴 돌고 고개를 기울인다. 내장과 무기 탭을 거쳐 전신으로 돌아간다. |

## 이전 버전과 비교

[이전 전신 탭 전환 60fps](inspection/steps.mp4) · [이전 카메라와 파일럿 동작](inspection/performance.mp4) · [장비별 점검 영상](inspection/bay.mp4) · [장비 65종과 아이콘](inspection/equipment.jpg) · [파일럿별 반응](inspection/pilots.jpg) · [분류 4개와 부위 12개의 자세](inspection/views.png) · [출격 화면](inspection/field.png)

![오른손 장비와 왼손 블레이드, 어깨 방패, 부스터를 보여 주는 자세](inspection/focus.png)

## 탭을 전환할 때의 전신 동작

[전신 전환 영상](inspection/steps.mp4)은 1600×900, 60fps로 촬영했다. 프레임에서 무기로 갈 때 한 발을 내디디고, 내장에서 무기로 돌아올 때는 반대쪽 팔을 먼저 보여 준다. 선회 중에는 카메라가 뒤로 빠져 발 디딤을 담고, 착지하면 상체를 따라가 얼굴과 장비로 시선을 옮긴다.

| 영상 구간 | 동작 |
| --- | --- |
| 00:00–00:09 | 세린이 한쪽 다리로 무게를 받으며 팔을 펼친다. 등 뒤의 날개를 보여 준 뒤 반대 방향으로 돌아온다. |
| 00:09–00:14 | 레나가 넓게 딛고, 어깨를 편 뒤 장비를 내린다. |
| 00:14–00:21 | 유나를 고르고 프레임에서 확장으로 전환한다. 한 바퀴 회전한 다음 얼굴을 가까이 보여 준다. |

빠르게 다음 탭을 누르면 들었던 발을 먼저 내리고 이전 자세에서 이어 간다. 무한궤도와 4족 기체에서는 하체가 고정된다. 발목과 허리 관절은 정비대에서 모델을 조립할 때만 분리한다.

## 이전 카메라와 파일럿 동작

[게임 실행 영상](inspection/performance.mp4)은 별도 저장 데이터를 사용해 1600×900, 30fps로 촬영했다. 시간은 영상 시작 기준이다.

| 구간 | 화면에서 확인할 동작 |
| --- | --- |
| 00:00–00:06 | 프레임에서 무기로 들어가면 오른팔을 내민다. 내장에서 무기로 돌아오면 왼팔을 먼저 들어 올린다. |
| 00:06–00:11 | 확장 탭에서는 얼굴과 코어가 함께 보인다. 파일럿을 바꾸면 눈을 감았다 뜨는 사이에 조명과 머리 색이 바뀌고, 카메라는 잠시 얼굴을 비춘 뒤 원래 자리로 돌아온다. |
| 00:11–00:17 | 프레임으로 돌아간 뒤 코어를 누른다. 유나는 윙크하고 세린은 고개를 숙인 뒤 다시 올려다본다. |
| 00:17–00:21 | 후면 장갑을 보는 동안 어깨 너머로 시선을 돌린다. 같은 부위에서 파일럿을 바꿔 레나의 표정과 자세를 비교할 수 있다. |
| 00:21–00:29 | 무기 탭에서 오른손 장비를 교체하고 상세 정보를 연 뒤 정면으로 복귀한다. |

탭을 누르면 새 목록이 먼저 보이고, 선회와 확대가 끝날 무렵 시선이 돌아온다. 대기할 때는 눈이 포인터를 따라간다. 전환 도중 드래그하거나 휠을 돌리면 그 순간의 구도에서 직접 조작한다. 교체 후보 위를 지날 때에는 모델을 바꿔도 진행 중이던 표정과 동작이 이어진다.

## 정비대 조작

| 조작 | 동작 |
| --- | --- |
| 프레임 · 무기 · 내장 · 확장 | 전신, 무장 사선, 후면, 상반신으로 각각 이동한다. |
| 기체의 보이는 부위, 오른쪽 부품 목록 또는 장착 모듈 클릭 | 선택한 장비를 보여 주는 자세로 움직이며 교체 후보를 연다. 팔과 다리는 기체에서 직접 누른 쪽을 보여 준다. |
| 화면 하단 파일럿 이름 | 세린 · 수줍음 → 레나 · 당당함 → 유나 · 장난기 순으로 전환한다. |
| 후면 장갑 | 전체 목록이나 다리 교체 화면에서 허리 뒤 장갑을 살펴본다. 기체를 돌려 장갑을 직접 눌러도 된다. |
| Q · E 또는 아래 화살표 | 목록에서는 분류를, 부품 교체 중에는 장착 위치를 순서대로 바꾼다. |
| 우클릭 드래그 · 휠 | 해당 부위를 중심으로 좌우 회전, 위아래 각도 조절, 확대와 축소를 한다. |
| Esc · 목록 복귀 | 교체 화면에서 해당 분류의 구도로 돌아간다. |
| 우클릭 · 정면 보기 | 우클릭으로 처음 전신 구도로, 정면 보기로 정면 전신 구도로 돌아간다. |
| 보호 지정 | 안전 소켓 한 개를 현재 선택한 장착 위치로 옮긴다. 기존 위치는 보호가 해제된다. |

가슴의 코어와 확장 기능, 허리 뒤 장갑을 선택하면 파일럿이 짧게 반응한다. 세린은 볼을 붉히며 시선을 피하고, 레나는 고개를 들고 어깨를 편다. 유나는 한쪽 눈을 찡긋한다. 세 파일럿은 같은 기본 모델과 골격을 쓰며 머리카락과 눈 색, 표정, 자세가 다르다. 선택은 로컬 저장 데이터의 `PilotStyle`에 남으며 다른 플레이어에게 전송하지 않는다.

블레이드를 선택하면 시선과 상체가 먼저 움직인 뒤 팔을 들고 손목을 돌린다. 어깨 장비는 앞면을 향하게 돌리고, 부스터는 상체를 기울이며 날개를 펼친다. 다리를 누르면 무게중심을 옮겨 한 발을 내딛는다. 무한궤도와 4족 기체는 하체를 고정한다. 전환 중 다른 부위를 누르면 현재 자세에서 다음 자세로 이어진다.

부품 목록 아래의 안전 소켓을 누르면 해당 부위를 보고, 수리 키트와 보험 영역을 누르면 출격 설정을 연다. 부품을 고르기 전에 후보 위에 포인터를 올리면 같은 구도에서 교체 결과와 수치 차이를 비교할 수 있다.

[소녀전선 2의 캐릭터 상호작용](https://store.steampowered.com/app/3347400/GIRLS_FRONTLINE_2_EXILIUM/)과 [아머드 코어 VI의 조립 메뉴](https://www.fromsoftware.jp/manual/armoredcore6/ps5/menu1.html)를 참고했다. 정비대에서는 첨부된 영상의 탭 전환을 참고해, 화면을 넓게 쓰는 전신 동작과 얼굴에 가까이 다가가는 장면을 연결했다.

## 정비대 검수 기록

전신 전환은 파일럿 3명과 하체 6종을 조합해 60fps로 27,054프레임을 검사했다. 0.15초마다 탭을 바꾸는 구간을 포함해, 이족 프레임에서는 양발 중 최소 한쪽의 접지점이 받침대 높이를 유지하는지 확인했다. 고정형 두 종류에서는 하체의 변환이 유지되는지 검사했다. 장비의 바닥 간섭 검사는 기본 손 장비와 길이가 긴 장비의 일부 조합을 사용했다.

AfterRain의 Windows Vulkan 빌드에서 실제 장비 65종을 각각 장착하고 아이콘과 정비 자세를 촬영했다. 1600×900에서 30fps로, 1280×720에서 60fps로 부위 선택과 전환을 점검했다. 모든 장비 조합을 검사하지는 않았다.

2026-12-15 검수에서 기본 작전 지역(맵 0)에 출격한 뒤 자동 종료를 요청하면 프로세스가 남는 현상이 있었다. 시드 63789에서 장비 외장을 연결하는 `BayModules.Fit` 호출을 생략해도 `Main._ExitTree` 기록 이후 같은 현상이 나타났다. 원인은 확인되지 않았다. 정비대와 맵 1에서는 검수 프로세스가 정상 종료됐다.

## 이전 화면과 전투 UI

[수정 전후 비교](changes.png) · [정비대](hangar.png) · [회전](spin.png) · [코어 교체](rig.png) · [레이드 HUD](field.png) · [인벤토리](bag.png) · [전체 15장 모음](screens.png)

[무기 탭](weapons.png) · [왼손 교체](hand.png) · [상세 성능](stats.png)

![AfterRain UI](wing-link.png)

## 실행

[배포본 설치 안내](../../../README.md#딥블루-엔진-설치와-업데이트)에 맞춰 프로젝트 루트에서 빌드한 뒤 에디터에서 F5로 시작한다. 윙 링크는 게임을 실행하면 자동으로 적용된다. 앞선 [브라우저 목업](../index.html)은 초기 방향을 비교하기 위해 보관했다.

## 조작과 데이터

- 정비대 중앙의 기체는 현재 장착 정보를 반영한 게임의 `MechRig`다. 화면상의 클릭 위치에서 가장 가까운 메시 표면을 검사해 부위를 선택한다. 교체 후보를 클릭하면 장착한다.
- 정비대의 프레임·무기·내장·확장 탭에서 장착 위치 12개를 고를 수 있다. 성능표는 기본으로 최대 AP, EN 용량, 초당 EN 회복, 가방 칸, 기체 중량을 표시한다. 상세를 누르면 공격과 방어, 이동 정보를 함께 볼 수 있다. 요약에 없는 값이 달라지는 경우에는 미리 보는 동안 비교표가 자동으로 펼쳐진다.
- [창고](stash.png)에서 분류를 고르면 해당 물품을 강조한다. [상점](shop.png)에서 물품을 선택한 후 구매 또는 납품한다. [협동](team.png)과 [출격 준비](deploy.png)에서 편성, 지역, 안전 소켓, 추가 수리 키트 수와 보험을 관리한다.
- 전투 중 Tab으로 [인벤토리](bag.png)를 연다. 드래그로 물건을 옮기고 드래그 중 R로 회전한다. [수색](loot.png)에서 C를 누르면 확인된 물품을 가방에 넣는다. 안전 주머니에 넣을 수 있는 물품은 희귀 등급 이하로 제한된다.
- [지도](map.png)에서 1·2·3 또는 지점 버튼으로 목적지를 바꾼다. 마감된 지점은 선택할 수 없다. [작전 메뉴](pause.png)는 P 또는 Esc로 연다. 메뉴와 가방을 열어도 월드 시뮬레이션은 계속된다.
- [내구도 경고](critical.png), [탈출 성공](result.png), [귀환 실패](loss.png)는 실제 상태값을 읽는다. 정산은 기존 게임에서 한 번만 수행한다. 화면 전환은 정산을 다시 호출하지 않는다.

## 코드 구조

| 담당 | 파일 |
| --- | --- |
| 공통 Theme, 텍스처 캐시, 버튼, 게이지, 상세 정보 | [Wing.cs](../../../scripts/ui/Wing.cs) |
| 장비 비교, 기체 선택, 회전 | [Hub.cs](../../../scripts/Hub.cs) |
| 분류·부위별 구도와 전환, 회전, 배율 | [BayCamera.cs](../../../scripts/ui/BayCamera.cs) |
| 정비 자세와 관절 보간 | [BayPose.cs](../../../scripts/ui/BayPose.cs) |
| 골반 이동, 무릎 굽힘과 발목 접지 | [BayFootwork.cs](../../../scripts/ui/BayFootwork.cs) |
| 장비 종류별 점검 자세 | [BayStances.cs](../../../scripts/ui/BayStances.cs) |
| 조작 종류와 방향, 파일럿별 속도 | [BayCue.cs](../../../scripts/ui/BayCue.cs) |
| 탭별 동작, 표정, 시선과 머리카락 움직임 | [BayPerformance.cs](../../../scripts/ui/BayPerformance.cs) · [armour.gdshader](../../../scripts/afterrain/armour.gdshader) |
| 장비 모델과 관절 연결 | [BayModules.cs](../../../scripts/ui/BayModules.cs) |
| 입체 메시 생성 및 캐시 | [EquipmentMesh.cs](../../../scripts/afterrain/EquipmentMesh.cs) |
| 프레임, 손 장비, 어깨와 내장 장비의 외형 | [FrameShells.cs](../../../scripts/afterrain/FrameShells.cs) · [HandShells.cs](../../../scripts/afterrain/HandShells.cs) · [SystemShells.cs](../../../scripts/afterrain/SystemShells.cs) |
| 시점 전환 버튼, 부위 표시와 회수 준비 상태 | [BayInspection.cs](../../../scripts/ui/BayInspection.cs) |
| 정비대 조명과 받침대, 격납고 구조물 | [ServiceBay.cs](../../../scripts/ui/ServiceBay.cs) |
| 창고, 상점, 협동, 출격 준비 | [HubPages.cs](../../../scripts/ui/HubPages.cs) |
| 조준점, 위협·피격 피드백, 격자 입력 | [Hud.cs](../../../scripts/Hud.cs) |
| 실시간 상태, 장비별 재사용 및 경로 | [WingHud.cs](../../../scripts/ui/WingHud.cs) |
| 가방, 안전 주머니, 네트워크 수색 요청 | [BagUi.cs](../../../scripts/ui/BagUi.cs) |
| 작전 지역 개요, 공통 축척과 탈출 지점 | [SectorChart.cs](../../../scripts/ui/SectorChart.cs) |
| 메뉴와 지도 전환, 귀환 결과 표시 | [RaidPanels.cs](../../../scripts/ui/RaidPanels.cs) |

UI는 포크의 CanvasLayer와 Control 위에서 1600×900 기준으로 표시한다. 고정 레이아웃은 중앙에 두고 HUD는 뷰포트의 각 모서리에 맞춘다. [기본 장비](../models/modules.blend), [코어·회수품](../models/cargo.blend), [추가 재료](../models/salvage.blend)에서 렌더한 PNG 총 24종과 [SVG 심볼](../../../scripts/ui/icons/)을 사용한다. 추가 재료는 [제작 스크립트](../models/build.py)에 `-- --salvage`를 전달해 재생성한다.

[장비 목록](../models/equipment.json)은 빈 슬롯을 제외한 65종이다. 60종은 C#에서 메시를 생성해 재사용한다. 프레임은 공용 기체의 장갑 위에 부위별 외장을 결합하고, 아이콘은 해당 모델을 SubViewport에서 렌더해 캐시한다. 정비대와 출격 기체에 같은 모델을 사용한다. 기존 외형을 선택하는 `--rain-legacy` 옵션과 장비 성능, 충돌 판정은 그대로 유지한다.

기본 라이플, 펄스 블레이드, 4연장 미사일, 펄스 방패, 어설트 펄스는 아이콘과 같은 3D 원본을 쓴다. 원본을 수정한 뒤에는 프로젝트 루트에서 포크 실행 파일에 `--headless --script demos/hud-study/models/bake_bay.gd`를 전달한다. [변환 스크립트](../models/bake_bay.gd)가 [modules.glb](../models/modules.glb)의 장비별 메시와 재질을 하나의 표면으로 묶어 `scripts/ui/items/`에 저장한다.

## 정비대와 작전 지도

정비대 배경은 [초기 시안](../assets/hangar.png)을 바탕으로 인물과 받침대를 제거한 [빈 격납고](../../../scripts/ui/service_bay.png)다. 렌더링 순서는 배경 캔버스, 입체 받침대와 정비 장치 및 기체, 조작용 UI 순이다. 기체와 팔 관절의 부품 선택 영역은 장착 정보와 정비 자세를 따라간다. 전투 HUD의 고정 폭 숫자는 [시안](../hud.js)의 벡터 숫자와 같은 획을 사용한다.

출격 전 작전 지도에서 구역의 경계와 A·B·C 탈출 위치는 게임 월드 좌표를 사용한다. 건물 블록과 선은 구역을 구별하기 위한 도식이다. 작전 중 지도는 생성된 엄폐물과 현재 위치, 탈출 지점 상태를 추가로 반영한다.

<details>
<summary>격납고 배경 제작 기록</summary>

ImageGen 편집에는 원본 격납고 한 장을 사용했다.

```text
Edit this original hangar concept into an EMPTY background plate, widescreen 16:9, preserving its exact art direction, proportions and composition. Completely remove the entire woman and her mechanical wings, weapons, accessories, her shadow and reflections. No characters, no robots, no figures, no vehicles in the middle. Reconstruct the dark environment that was behind her. Remove the entire circular illuminated platform too, continue the cool satin graphite, slightly reflective aircraft hangar floor across the bottom. A real-time 3D character and platform will be put here later by the game, so keep the center completely open, darkest in the center behind the character, no distracting focal point. Retain the fine angled steel maintenance girders, gantries, warm hazard paint on select handrails, cool seafoam horizontal utility light strips, industrial mechanical details on either side at 29% and 71% image width, slight cinematic industrial mist on the floor, overhead warm diffuse rays, floating dust motes, blue steel reflections near the sides. Keep it dim, legible and detailed in the middle (x=25 to 75%). Retain dark outer edges. Keep the back wall meets floor at about 67% from the top. Rich dark cool graphite palette, sophisticated hand-finished 3D anime game environment art, as in supplied image. No markings or labels, no text, no grid, no graphics or UI, no branding. Empty service bay.
```

</details>

## 검증 범위

AfterRain 4.7.2 .NET, Windows Vulkan Forward+, 1600×900에서 캡처했다. 별도 프로젝트 복사본과 테스트 세이브로 회전 입력과 버튼 신호, 장비 교체, 창고 구매, 지도 선택, 안전 주머니 이동 및 정산 후 복귀를 점검했다. 테스트용 시드 1215로 폐허 빌딩숲을 생성했다. 아이템·장비, 수색 상자, 내구도와 귀환 결과는 테스트용으로 지정했다. 여러 PC를 연결한 협동 및 다른 세 지역의 실전 플레이는 검증하지 않았다.

이전 구도 비교 영상은 1600×900, 60fps로 렌더링한 1,313프레임을 담았다. 1280×720에서 머리와 확장 모듈 선택, 빠른 탭 전환, 수동 회전과 줌, 1440×900에서는 코어와 확장 모듈, 오른손 장비의 클릭 판정과 후면 장갑 전환을 확인했다. 하체 6종과 파일럿 3명으로 전환을 반복해 접지와 화면 좌표 투영을 검사했다.

이전 장비별 점검 영상은 같은 포크의 1600×900 렌더링 결과를 초당 30프레임으로 기록했다. 별도 테스트 세이브에서 화면 좌표 입력으로 머리와 코어를 선택하고 탭, 장비 교체, 보호 지정과 복원, 우클릭 드래그, 휠, Q·E, Esc, 전신 복귀를 확인했다. 1280×720, 초당 60프레임에서도 머리 선택, 분류 전환, 왼손 선택과 수동 조작, 복귀를 확인했다.
