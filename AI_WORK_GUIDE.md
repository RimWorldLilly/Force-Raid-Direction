# AI_WORK_GUIDE.md — Force Raid Direction

> 작업 시작 전 [RimWorldModBase README.MD](https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD)를 처음부터 끝까지 읽고 공통 규칙을 적용한다.
>
> 로직을 파악할 때는 이 저장소의 [한국어 README](README.ko.md)와 [English README](README.en.md)를 읽고, 세부 구현은 아래 소스 파일을 직접 확인한다.

## 1. 프로젝트 개요

- 모드 이름: Force Raid Direction
- PackageId: `TSA.ForceRaidDirection`
- 저장소: https://github.com/RimWorldLilly/Force-Raid-Direction
- 지원 게임 버전: RimWorld 1.7
- 진입 클래스: `TSA.ForceRaidDirection.Mod_ForceRaidDirection`
- Harmony ID: `TSA.ForceRaidDirection`
- 필수 의존성: Harmony (`brrainz.harmony`)
- 선택적 호환 처리: World Domination 등의 특수 맵은 리플렉션 기반 감지로 조향을 건너뛴다.

## 2. 핵심 파일

| 경로 | 역할 |
|---|---|
| `Source/ModEntry.cs` | 모드 진입, Harmony 패치 등록, 전역 설정 UI |
| `Source/ForceRaidDirectionSettings.cs` | 전역 방향 가중치와 ModSettings 기반 팩션 규칙 저장 |
| `Source/AdvancedRulesWindow.cs` | 팩션별 방향 규칙 편집 창 |
| `Source/Patch_RaidEnemy.cs` | 적대 습격 생성/도착 처리, 최종 스폰 중심 재적용 Postfix, 맨헌터 진입 검색 transpiler |
| `Source/SpawnEdgeUtility.cs` | 맵 가장자리·코너의 스폰 위치 계산 |
| `Source/SpawnBandUtility.cs` | 가장자리 스폰 밴드의 유효 영역과 후보 위치 계산 |
| `Source/WorldDirectionResolver.cs` | 월드의 인접 정착지 방향을 이용한 방향 가중치 계산 |
| `Source/CornerWeaver.cs` | 4방향 가중치를 8방향(코너 포함)으로 분배 |
| `Source/Types.cs` | 방향 열거형과 런타임 가중치 자료형 |
| `Source/SpaceMapGuard.cs` | `map.Tile.LayerDef.isSpace` 기반 우주 레이어 판정 |
| `Source/CaravanClashGuard.cs` | World Domination 카라반 충돌 맵의 외부 조향 제외 판정 |
| `Source/ForceRaidDirection.csproj` | .NET 10 프로젝트 및 RimWorld/Harmony 참조 |
| `README.ko.md` / `README.en.md` | 일반 습격·맨헌터, 전역 및 팩션별 선택 방식, 저장 구조 상세 설명 |
| `Build.bat` | 저장소 루트에서 실행하는 Release 빌드 스크립트 |
| `tools/Publish-SteamWorkshop.ps1` | Workshop 업로드용 파일 스테이징 및 선택적 SteamCMD 업로드 |

## 3. 현재 제공 기능

- 습격의 진입 방향을 좌·우·상·하 및 네 모서리의 8방향 가중치로 설정한다.
- 선택 방식으로 기존 확률 가중치 방식 또는 8방향 우선순위 방식을 고를 수 있다. 새 설정이 없는 기존 설치는 확률 방식을 유지한다.
- 우선순위 방식은 전역 8방향 목록을 드래그하거나 최우선/최후순위 이동 버튼으로 정렬하며, 모든 팩션에 공통 적용된다.
- 우선순위 진입은 기존 확률 방식의 겹치는 가장자리 밴드를 재사용하지 않는다. 네 가장자리 중앙부와 네 모서리의 8개 비중첩 구역을 생성하며, 코너 구역은 두 개의 L자형 밴드 조각을 모두 검사한다. 각 구역에서 안개가 없는 Standable 셀을 우선 찾고, 없으면 Walkable 셀을 사용한다. 첫 번째 사용 가능 방향만 선택한다.
- 기본 방향 가중치를 지정하고, 각 방향의 실제 정규화 비율을 UI에 표시한다.
- 가장자리 중앙 구간과 모서리 구간의 분배 비율을 조정한다.
- 선택된 가장자리/모서리 안쪽의 스폰 밴드 폭을 설정한다.
- 중앙 드롭 포드를 가장자리/모서리 방향 드롭으로 전환하는 옵션을 제공한다.
- 여러 방향에서 진입하는 습격을 단일 방향으로 제한하는 옵션을 제공한다.
- '대기 후 공격' 습격 전략을 즉시 공격으로 전환하는 옵션을 제공한다.
- 맨헌터 무리에도 방향 제어를 적용할 수 있다.
- 팩션별 규칙 창에서 활성화 여부, 전역 상속/팩션별 확률/팩션별 우선순위 선택 방식, 개별 가중치 및 팩션별 8방향 순서를 설정한다. 규칙은 ModSettings 사전에 직렬화된다.
- 디버그 로그 옵션으로 도착 방식, 유효 스폰 밴드, 가중치 및 선택된 스폰 위치를 기록한다.
- 우주형 맵과 특정 카라반 충돌 맵에서는 일반적인 가장자리 조향을 건너뛰도록 방어 코드를 둔다.

## 4. 구현 및 호환성 주의사항

- 방향은 맵 기준이다. `Left=West`, `Right=East`, `Top=North`, `Bottom=South`이며 대각선 네 방향도 별도 가중치를 가진다.
- 팩션 규칙은 `Faction.GetUniqueLoadID()`를 키로 `ForceRaidDirectionSettings : ModSettings`의 사전에 저장된다. `WorldComponent` 기반 개별 월드 세이브 저장이 아니므로 저장 범위를 설명하거나 변경할 때 이 차이를 유지한다.
- 전역 설정은 `ModSettings`에 저장된다. 기존 필드명과 기본값을 변경하면 기존 사용자 설정에 영향을 줄 수 있다.
- `DirectionSelectionMode`는 0=확률, 1=우선순위다. 기본값은 0으로 유지해 기존 사용자의 가중치 설정을 보존한다. `DirectionPriorityOrder`는 전역 `EdgeDir` 정수값 8개를 중복 없이 저장한다.
- `FactionEdgeRule.SelectionMode`는 -1=전역 상속, 0=팩션 확률, 1=팩션 우선순위다. 과거 저장에 이 키가 없으면 -1로 읽어 이전 팩션 가중치 동작을 유지한다.
- `UsePriorityModeFor(faction)`은 활성 팩션 규칙의 선택 방식을 먼저 해석한다. `GetPriorityOrderFor(faction)`은 팩션별 Priority일 때만 로컬 목록을 반환한다. `GetWeightsFor(faction)`은 팩션이 직접 Probability를 선택했거나 전역 Probability를 상속할 때만 팩션 가중치를 반환한다.
- 팩션별 목록은 Priority를 처음 선택할 때 전역 순서를 복사한다. 이후 전역 순서가 바뀌어도 덮어쓰지 않으며, 규칙 비활성화나 다른 방식 전환 시에도 보존한다. 맨헌터는 팩션 인수가 없으므로 전역 설정만 사용한다.
- 일반 습격 우선순위 검색은 `SpawnBandUtility.TryPickPriorityBandCell`에서 비중첩 8방향 섹터를 전수 검사한다. 모서리의 두 밴드 조각을 모두 확인한다. 모든 방향이 불가능하면 `spawnCenter`를 강제로 임의 가장자리로 설정하지 않고 바닐라 위치 결정에 맡긴다.
- 맨헌터 우선순위 검색은 `ManhunterEntryForcer.TryFindFirstPriorityDirection`에서 `RCellFinder` 검색을 순서대로 호출한다. 모든 우선순위 검색이 실패하면 원래 바닐라 검색으로 되돌아간다.
- Harmony 패치는 `PatchAll(typeof(Mod_ForceRaidDirection).Assembly)`로 모드 어셈블리를 명시해 등록한다. 패치 대상 메서드와 시그니처는 RimWorld 1.7 기준으로 확인한다.
- 일반 습격의 선택 스폰 중심은 `Patch_RaidEnemy_TryExecuteWorker`의 스레드별 임시 컨텍스트에 실행 중에만 저장된다. `PawnsArrivalModeWorker_EdgeWalkIn`과 `PawnsArrivalModeWorker_EdgeDrop`의 `TryResolveRaidSpawnCenter` 완료 후 Postfix가 이를 다시 적용한다. Prefix/Postfix/Finalizer의 컨텍스트 설정·정리 순서를 끊지 않는다.
- `CoerceMultiSideToSingleEdge`는 `EdgeWalkInDistributedGroups`도 `EdgeWalkIn`으로 변환한다(해당 Def가 존재할 때).
- `null`을 정상적인 선택값으로 사용하는 매개변수·필드는 nullable 형식(`Type?`)으로 선언한다. 리플렉션 결과를 값 형식으로 변환할 때는 null 여부를 먼저 확인한다.
- 우주 맵 제외 판정은 RimWorld 1.7의 `map.Tile.Valid && map.Tile.LayerDef.isSpace`만 사용한다. 타일 무효 또는 바이옴/Parent Def 이름의 단순 부분 문자열을 근거로 일반 맵을 제외하지 않는다.
- World Domination 카라반 충돌 맵 제외는 `CaravanClashGuard`의 타입/속성 리플렉션 판정으로 별도 유지한다.
- 현재 코드의 세부 패치 조건 및 예외 처리는 실제 `Patch_RaidEnemy.cs`와 유틸리티 구현을 기준으로 확인한다. 문서만으로 게임 동작을 단정하지 않는다.
- Combat Extended에 대한 직접 컴파일 참조는 두지 않는다. 해당 모드 전용 타입을 새로 사용하게 되면 필수 의존성으로 만들기 전에 리플렉션 등 선택적 호환 방식을 검토한다.

## 5. 빌드 및 테스트

- RimWorld 1.7, .NET SDK 10 기준으로 빌드한다.
- 프로젝트는 `Source/ForceRaidDirection.csproj`, 출력 DLL은 `Assemblies/ForceRaidDirection.dll`이다.
- 게임 DLL은 RimWorld 설치 루트의 `Assembly-CSharp.dll` 및 `UnityStubs.dll`을 참조한다.
- Harmony는 Workshop의 Harmony 3.0 / 1.7 어셈블리(`0Harmony.dll`)를 참조한다.
- 경로는 프로젝트 디렉터리 기준 상대경로로 계산한다. 드라이브 문자나 개인 PC 경로를 하드코딩하지 않는다.
- `Build.bat`은 저장소 루트에서 실행한다.
- 빌드 후 실제 게임에서 일반 습격, 드롭 포드 습격, 다방향 도착, 맨헌터 무리, 팩션별 규칙, 특수 맵 제외 및 기존 세이브 로드를 확인한다.
- 실제 빌드/게임 테스트를 수행하지 않았다면 성공했다고 보고하지 않는다.

## 6. 번역 및 게임 내 UI 문구

- 전역 모드 옵션과 팩션별 고급 규칙 창의 사용자 표시 문구는 C# 코드에 직접 영어 문장으로 작성하지 않는다.
- 번역 키는 `TSA_ForceRaidDirection_` 접두사를 사용하며, `Languages/English/Keyed/ForceRaidDirection.xml`과 `Languages/Korean/Keyed/ForceRaidDirection.xml`에 같은 키 집합을 유지한다.
- UI의 문구·버튼·툴팁·상태 안내·확인 대화상자는 모두 `Translate()`를 사용한다. 로그의 진단 문구는 게임 내 UI 번역 대상이 아니다.
- 전역 및 팩션별 우선순위 UI의 선택 방식, 방향 목록, 최우선/최후순위 버튼, 드래그 안내, 전역 상속 안내 키를 영어와 한국어 XML에 동일하게 유지한다. 순서 초기화 버튼은 제공하지 않는다.
- 기존 설정 필드와 Scribe 키를 변경하지 않는다. 번역 추가는 설정 저장 형식에 영향을 주지 않아야 한다.
- 새 UI 문구를 추가하거나 수정하면 영어·한국어 XML을 함께 갱신하고 두 파일의 키 집합이 동일한지 확인한다.
- 원작 저장소와 이 저장소를 확인한 결과 별도 `Languages/` 언어 폴더는 없으므로 현재 번역 지원은 필수 언어인 영어와 한국어로 관리한다.

## 7. 변경 관리

- 기능을 추가하거나 제거하면 README.ko.md, README.en.md, 루트 README.md, About 설명 및 이 문서를 실제 구현에 맞게 함께 갱신한다.
- 모든 커밋에서 `CHANGELOG.txt`를 갱신한다.
- 버전 및 누적 커밋 수 규칙은 베이스 README.MD를 따른다.
- Workshop 업로드 스크립트는 `About`, `Assemblies`, `Languages`를 스테이징한다. 개발 문서와 소스는 업로드 대상이 아니다.
- `tools/Publish-SteamWorkshop.ps1`은 영어·한국어 번역 XML이 스테이징에 포함됐는지도 확인한다.
- `tools/Publish-SteamWorkshop.ps1`의 업로드 동작은 사용자가 명시적으로 요청한 경우에만 실행한다.
