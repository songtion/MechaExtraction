# 윙 링크 · AfterRain 게임 화면

[시점 전환 영상](inspection/bay.mp4) · [정비대 16개 구도](inspection/views.png)

![정비대 전신·머리·왼손·부스터 시점](inspection/focus.png)

## 정비대 조작

| 조작 | 동작 |
| --- | --- |
| 프레임 · 무기 · 내장 · 확장 | 전신, 무장 사선, 후면, 상반신으로 각각 이동한다. |
| 기체의 보이는 부위, 왼쪽 목록 또는 장착 모듈 클릭 | 선택한 부위를 중심으로 확대하고 교체 후보를 연다. |
| Q · E 또는 아래 화살표 | 목록에서는 분류를, 부품 교체 중에는 장착 위치를 순서대로 바꾼다. |
| 우클릭 드래그 · 휠 | 해당 부위를 중심으로 좌우 회전, 위아래 각도 조절, 확대와 축소를 한다. |
| Esc · 목록 복귀 | 교체 화면에서 해당 분류의 구도로 돌아간다. |
| 우클릭 · 정면 보기 | 우클릭으로 처음 전신 구도로, 정면 보기로 정면 전신 구도로 돌아간다. |
| 보호 지정 | 안전 소켓 한 개를 현재 선택한 장착 위치로 옮긴다. 기존 위치는 보호가 해제된다. |

정비대 왼쪽 아래에서는 안전 소켓을 누르면 해당 부위를 보고, 수리 키트와 보험 영역을 누르면 출격 설정을 연다. 부품을 고르기 전에 후보 위에 포인터를 올리면 같은 구도에서 교체 결과와 수치 차이를 비교할 수 있다.

[소녀전선 2의 캐릭터 상호작용](https://store.steampowered.com/app/3347400/GIRLS_FRONTLINE_2_EXILIUM/)과 [아머드 코어 VI의 조립 메뉴](https://www.fromsoftware.jp/manual/armoredcore6/ps5/menu1.html)를 참고했다. 각 구도는 현재 게임 기체의 관절 위치와 양쪽 정보 패널 사이의 공간에 맞춰 설계했다.

## 이전 화면과 전투 UI

[수정 전후 비교](changes.png) · [정비대](hangar.png) · [회전](spin.png) · [코어 교체](rig.png) · [레이드 HUD](field.png) · [인벤토리](bag.png) · [전체 15장 모음](screens.png)

[무기 탭](weapons.png) · [왼손 교체](hand.png) · [상세 성능](stats.png)

![AfterRain UI](wing-link.png)

## 실행

[포크 실행 안내](../../../engine/README.md)에 맞춰 프로젝트 루트에서 빌드한 뒤 에디터에서 F5로 시작한다. 윙 링크는 게임을 실행하면 자동으로 적용된다. 앞선 [브라우저 목업](../index.html)은 초기 방향을 비교하기 위해 보관했다.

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
| 시점 전환 버튼, 부위 표시와 회수 준비 상태 | [BayInspection.cs](../../../scripts/ui/BayInspection.cs) |
| 정비대 조명과 받침대, 격납고 구조물 | [ServiceBay.cs](../../../scripts/ui/ServiceBay.cs) |
| 창고, 상점, 협동, 출격 준비 | [HubPages.cs](../../../scripts/ui/HubPages.cs) |
| 조준점, 위협·피격 피드백, 격자 입력 | [Hud.cs](../../../scripts/Hud.cs) |
| 실시간 상태, 장비별 재사용 및 경로 | [WingHud.cs](../../../scripts/ui/WingHud.cs) |
| 가방, 안전 주머니, 네트워크 수색 요청 | [BagUi.cs](../../../scripts/ui/BagUi.cs) |
| 작전 지역 개요, 공통 축척과 탈출 지점 | [SectorChart.cs](../../../scripts/ui/SectorChart.cs) |
| 메뉴와 지도 전환, 귀환 결과 표시 | [RaidPanels.cs](../../../scripts/ui/RaidPanels.cs) |

UI는 포크의 CanvasLayer와 Control 위에서 1600×900 기준으로 표시한다. 고정 레이아웃은 중앙에 두고 HUD는 뷰포트의 각 모서리에 맞춘다. [기본 장비](../models/modules.blend), [코어·회수품](../models/cargo.blend), [추가 재료](../models/salvage.blend)에서 렌더한 PNG 총 24종과 [SVG 심볼](../../../scripts/ui/icons/)을 사용한다. 나머지 기체 부품은 기존 게임 모델을 SubViewport로 렌더해 캐시한다. 추가 재료는 [제작 스크립트](../models/build.py)에 `-- --salvage`를 전달해 재생성한다.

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

정비대 영상은 같은 포크의 1600×900 렌더링 결과를 초당 30프레임으로 기록했다. 별도 테스트 세이브에서 화면 좌표 입력으로 머리와 코어를 선택하고 탭, 장비 교체, 보호 지정과 복원, 우클릭 드래그, 휠, Q·E, Esc, 전신 복귀를 확인했다. 1280×720, 초당 60프레임에서도 머리 선택, 분류 전환, 왼손 선택과 수동 조작, 복귀를 확인했다.
