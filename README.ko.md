[AI 작업 가이드](AI_WORK_GUIDE.md) | [공통 개발 지침](https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD)
[한국어](README.ko.md) | [English](README.en.md)

# Force Raid Direction

RimWorld 1.7에서 적대 습격과 선택적으로 맨헌터 무리의 진입 방향을 제어하는 모드다. 8방향 가중치를 무작위로 적용하는 확률 방식과 사용자가 정한 순서대로 진입 가능 구역을 검사하는 우선순위 방식을 제공한다.

- **게임 버전:** RimWorld 1.7
- **PackageId:** `TSA.ForceRaidDirection`
- **필수 의존성:** Harmony (`brrainz.harmony`)
- **Harmony ID:** `TSA.ForceRaidDirection`
- **프로젝트:** `Source/ForceRaidDirection.csproj`
- **출력 DLL:** `Assemblies/ForceRaidDirection.dll`
- **소스:** [RimWorldLilly/Force-Raid-Direction](https://github.com/RimWorldLilly/Force-Raid-Direction)

> 이 문서는 저장소에 포함된 C# 구현을 기준으로 동작을 설명한다. 실제 게임 내 결과는 RimWorld 1.7의 습격 생성 과정, 다른 모드의 Harmony 패치 순서, 맵 지형과 도착 방식에 영향을 받을 수 있다. 문서의 코드 설명만으로 모든 모드 조합에서의 게임 내 동작이 검증되었다고 간주하지 않는다.

## 1. 전체 처리 구조

모드는 게임 시작 시 설정을 불러오고 Harmony 패치를 등록한다. 일반 적대 습격의 실행 직전에 습격 파라미터를 검사·변경하며, 맨헌터 무리는 별도 transpiler를 통해 폰 진입 셀 검색 함수만 제한한다.

```mermaid
flowchart TD
    A[모드 초기화] --> B[ModSettings 읽기]
    B --> C[Harmony 패치 등록]
    C --> D{사건 종류}
    D -->|적대 습격| E[IncidentWorker_RaidEnemy.TryExecuteWorker Prefix]
    E --> F{맵 유효 여부}
    F -->|아님| Z[원래 게임 로직 유지]
    F -->|맞음| G{우주형 맵인가?}
    G -->|예| Z
    G -->|아니오| H{카라반 충돌 맵인가?}
    H -->|예| Z
    H -->|아니오| I[팩션 확보]
    I --> J[습격 전략·도착 방식 전처리]
    J --> K[팩션별 또는 전역 가중치 취득]
    K --> L[가중치로 8방향 선택 및 유효성 재시도]
    L --> M[선택한 방향의 스폰 밴드에서 셀 검색]
    M --> N{셀을 찾았는가?}
    N -->|예| O[spawnCenter와 spawnRotation 지정]
    N -->|아니오| P[임의 가장자리 셀로 대체]
    O --> Q[원래 습격 실행 계속]
    P --> Q
    D -->|맨헌터 무리| R[IncidentWorker.TryExecute Prefix]
    R --> S[맨헌터 컨텍스트 등록]
    S --> T[대상 worker의 진입 셀 검색 호출을 transpiler로 대체]
    T --> U[선택 방향 밴드 predicate로 검색]
    U --> V{제한 검색 성공?}
    V -->|예| W[선택 방향 셀 반환]
    V -->|아니오| X[바닐라 검색으로 재시도]
    W --> Y[IncidentWorker.TryExecute Postfix에서 컨텍스트 정리]
    X --> Y
```

일반 습격과 맨헌터는 같은 방향 선택 방식 설정을 공유하지만, 실제 셀을 제한하는 방법은 서로 다르다. 확률 방식에서는 기존 8방향 가중치를 사용하고, 우선순위 방식에서는 설정된 8방향 순서를 사용한다.

- **일반 습격:** `IncidentParms.spawnCenter`와 `spawnRotation`을 지정한다. 실제 폰 배치는 바닐라 및 해당 도착 방식의 후속 로직이 계속 수행한다.
- **맨헌터:** `RCellFinder.TryFindRandomPawnEntryCell` 호출에 방향 제한 predicate를 적용한다. 일반 습격의 `spawnCenter`를 설정하는 방식이 아니다.

## 2. 8방향과 맵 좌표

방향은 월드 지도상의 북쪽이 아니라 **현재 전투 맵의 셀 좌표**를 기준으로 한다.

| 설정 이름 | 열거형 | 맵에서 의미하는 위치 | 일반적인 진입 방향/회전 |
|---|---|---|---|
| Left | `EdgeDir.Left` | 서쪽 가장자리 | 동쪽을 향함 |
| Right | `EdgeDir.Right` | 동쪽 가장자리 | 서쪽을 향함 |
| Top | `EdgeDir.Top` | 북쪽 가장자리 | 남쪽을 향함 |
| Bottom | `EdgeDir.Bottom` | 남쪽 가장자리 | 북쪽을 향함 |
| Left-Top | `EdgeDir.LeftTop` | 북서쪽 모서리 | 맵 중앙 방향 |
| Right-Top | `EdgeDir.RightTop` | 북동쪽 모서리 | 맵 중앙 방향 |
| Left-Bottom | `EdgeDir.LeftBottom` | 남서쪽 모서리 | 맵 중앙 방향 |
| Right-Bottom | `EdgeDir.RightBottom` | 남동쪽 모서리 | 맵 중앙 방향 |

카디널 방향의 회전은 고정 매핑을 쓴다.

- Left → `Rot4.East`
- Right → `Rot4.West`
- Top → `Rot4.South`
- Bottom → `Rot4.North`

대각선은 스폰 셀에서 `map.Center`로 향하는 벡터를 구하고 `Rot4.FromAngleFlat`에 전달한다. 스폰 위치가 어느 모서리 구역에서 정해졌는지에 따라 중앙을 향하도록 회전을 계산한다.

## 3. 방향 가중치 계산

### 3.1 가중치는 확률 그 자체가 아니라 상대적인 점수다

각 방향의 가중치는 0~100 정수로 관리한다. 여덟 값의 합이 100일 필요는 없다. 방향 선택 시 여덟 값을 더한 합계를 기준으로 무작위 정수를 하나 뽑아 구간별로 할당한다.

예를 들어 다음 값은 다음과 같은 원시 선택 비율을 의미한다.

| 방향 | 가중치 | 전체 합계 대비 비율 |
|---|---:|---:|
| Left | 50 | 25% |
| Right | 25 | 12.5% |
| Top | 50 | 25% |
| Bottom | 0 | 0% |
| Left-Top | 0 | 0% |
| Right-Top | 50 | 25% |
| Left-Bottom | 25 | 12.5% |
| Right-Bottom | 0 | 0% |
| **합계** | **200** | **100%** |

계산식은 다음과 같다.

`방향의 원시 비율 = 해당 방향 가중치 / 여덟 방향 가중치의 합계`

따라서 모든 방향을 50으로 설정하는 것은 각 방향에 같은 선택 점수를 주는 것이다. 합계는 400이며, 원시 비율은 각각 12.5%다.

### 3.2 실제 방향 선택과 가중치 구간

`SpawnBandUtility.ChooseDirByWeights`는 가중치를 다음 순서의 배열로 취급한다.

1. Left
2. Right
3. Top
4. Bottom
5. Left-Top
6. Right-Top
7. Left-Bottom
8. Right-Bottom

여덟 값을 합산해 `Random.Next(total)`로 0 이상, 합계 미만의 정수를 선택한다. 이후 각 방향의 가중치를 차례로 빼고, 값이 0 미만이 되는 첫 방향을 선택한다. 가중치가 0인 방향은 선택 구간의 길이가 0이므로 정상적인 양수 합계에서 뽑히지 않는다.

전체 합계가 0 이하인 경우의 직접 호출은 Left를 반환한다. 설정을 실제로 가져오는 `GetWeightsFor`에도 별도 방어 처리가 있어, 여덟 값이 전부 0이면 Left를 1로 만들어 무작위 선택이 성립하도록 한다. 습격 선택 코드에도 모든 값이 0일 때 월드 정착지 기반 계산을 시도하고 실패하면 Left 100으로 두는 추가 방어 분기가 있으나, 정상적인 `GetWeightsFor` 경로에서는 앞선 방어가 먼저 적용된다.

### 3.3 유효한 스폰 구역을 찾기 위한 재추첨

방향은 한 번만 뽑고 끝내지 않는다. `TryPickWeightedDir`의 순서는 다음과 같다.

1. 새로운 `Random` 인스턴스를 만든다.
2. 원래 여덟 가중치를 이용해 방향 하나를 뽑는다.
3. 그 방향의 스폰 밴드를 만든다.
4. `BandLooksUsable`로 밴드 안에 사용 가능한 셀이 있는지 표본 검사한다.
5. 사용 가능하면 해당 방향을 즉시 반환한다.
6. 사용 불가능하면 다시 가중치 추첨을 한다. 이 과정을 최대 8회 시도한다.
7. 8회 모두 유효 방향을 찾지 못하면, 유효성 검사 없이 가중치 추첨을 한 번 더 해 방향을 반환한다.

따라서 UI에 표시되는 가중치 비율은 **재추첨 이전의 기준 비율**이다. 실제 최종 방향 빈도는 각 방향 밴드의 지형·안개·통행 가능 셀 분포와 재추첨 결과에 따라 달라질 수 있다. 가중치가 큰 방향이어도 그 밴드가 사용 불가능하면 재추첨 과정에서 다른 방향이 선택될 가능성이 커진다.

마지막 9번째 추첨은 밴드 유효성을 확인하지 않는다. 이후 실제 셀 검색까지 실패하면 일반 습격은 임의 가장자리 셀로 대체하고, 맨헌터는 바닐라 진입 셀 검색으로 되돌아간다.

### 3.4 우선순위 방식

확률 방식과 별도로 **우선순위 방식**을 선택할 수 있다. 이 방식에서는 8방향의 순서를 지정하고, 습격이 실행될 때 1순위부터 차례대로 진입 구역 전체를 검사한다.

- 설정 화면에서 확률 방식과 우선순위 방식 중 하나를 선택한다. 전환해도 확률 가중치와 우선순위 목록은 서로 덮어쓰지 않고 각각 보존된다.
- 우선순위 목록은 드래그 앤 드롭으로 정렬할 수 있다. 선택한 방향을 최우선 또는 최후순위로 보내는 버튼도 제공한다.
- 우선순위 방식은 네 가장자리 중앙 구간과 네 모서리 구간을 서로 겹치지 않게 나누어 검사한다. `중앙 구간` 비율이 네 가장자리 중앙부의 폭을 정하고, 나머지는 모서리 네 구역에 분배된다.
- 각 방향의 진입 밴드 안에서 안개가 없는 `Standable` 셀을 먼저 전체 검사한다. 그런 셀이 하나도 없으면 안개가 없는 `Walkable` 셀이 있는지 검사한다.
- 현재 방향에 적합한 셀이 하나라도 있으면 그 방향을 선택하고, 그 구역 안에서 무작위 셀을 뽑는다. 사용할 수 없으면 다음 순위로 넘어간다.
- 8방향을 모두 검사해도 사용할 수 있는 구역이 없으면 모드가 임의의 가장자리 방향을 강제로 지정하지 않는다. 위치 결정은 바닐라 도착 방식에 맡긴다.
- 전역 우선순위 목록은 팩션 규칙이 전역 선택 방식을 따를 때 사용하는 기본 순서다. 활성 팩션 규칙마다 '전역 설정 따르기', '확률', '우선순위' 중 하나를 별도로 지정할 수 있다.
- 팩션별 우선순위를 선택하면 독립된 8방향 목록을 저장한다. 드래그 정렬과 최우선/최후순위 이동 버튼을 사용할 수 있으며, 전역 순서를 바꾸어도 팩션별 목록은 유지된다.
- 팩션별 규칙이 비활성화되면 모든 개별 설정이 보존된 채 전역 설정으로 돌아간다.
- 맨헌터 무리도 우선순위 방식에서는 같은 목록을 순서대로 검사한다. 모두 실패하면 기존처럼 바닐라 진입 셀 검색으로 되돌아간다.

기본 순서는 위쪽 → 오른쪽 위 → 오른쪽 → 오른쪽 아래 → 아래쪽 → 왼쪽 아래 → 왼쪽 → 왼쪽 위다. 우선순위 방식은 기존 확률 방식과 달리 가장자리 중앙 영역과 모서리 영역을 분리해 검사하므로, 먼저 검사하는 가장자리 구역이 대각선 모서리 구역을 가로채지 않는다. 기존 사용자 설정은 새 선택 방식 값이 없으므로 확률 방식으로 시작하며, 기존 8방향 가중치는 그대로 보존된다.

## 4. 스폰 밴드(가장자리 안쪽 영역)

스폰 밴드는 `CellRect.WholeMap(map)`을 바탕으로 생성된다. `EdgeBandWidth`가 가장자리에서 맵 안쪽으로 몇 칸까지 허용할지 결정한다.

### 4.1 일반 밴드 모드

현재 설정의 `SegmentEdgesIntoCenterAndCorners`가 false이면 다음 사각형을 사용한다.

| 방향 | 만들어지는 영역 |
|---|---|
| Left | 맵 왼쪽 끝에서 안쪽으로 폭 `w`, 맵 전체 높이 |
| Right | 맵 오른쪽 끝에서 안쪽으로 폭 `w`, 맵 전체 높이 |
| Top | 맵 위쪽 끝에서 안쪽으로 폭 `w`, 맵 전체 너비 |
| Bottom | 맵 아래쪽 끝에서 안쪽으로 폭 `w`, 맵 전체 너비 |
| 네 모서리 | 해당 모서리에 붙은 `w × w` 사각형 |

여기서 `w`는 요청한 밴드 폭을 맵의 최대 가로·세로 길이 범위 안으로 제한한 값이다. 설정 UI에서 폭은 2~24칸으로 입력하며 기본값은 8칸이다. 맵 크기가 더 작으면 실제 계산에서는 맵 크기에 맞춰 제한된다.

이 모드에서 Left/Right의 밴드는 맵 전체 높이를 따라 길게 이어지고, Top/Bottom은 맵 전체 너비를 따라 이어진다. 모서리 방향은 네모난 모서리 영역만 사용한다. 서로 다른 방향의 밴드가 모서리에서 공간상 겹칠 수 있지만, 최종 셀은 먼저 선택된 방향의 밴드에서 구한다.

### 4.2 중앙 구간과 모서리 구간 분할 모드

코드에는 `SegmentEdgesIntoCenterAndCorners`가 true일 때 각 가장자리를 중앙 구간과 양쪽 모서리 구간으로 나누는 별도 계산 경로가 있다.

- `SegmentCenterFraction`은 가장자리 길이 중 중앙 구간에 배분할 비율이다.
- 나머지 `1 - SegmentCenterFraction`은 양쪽 모서리에 절반씩 배분한다.
- 예를 들어 중앙 비율이 0.5면 중앙 50%, 모서리 각각 25%다.
- Left/Right 방향은 세로 길이를, Top/Bottom 방향은 가로 길이를 분할해 중앙 구간만 사용한다.
- 대각선 방향은 선택된 모서리 구간을 사용한다. 해당 모서리의 세로 조각 또는 가로 조각 중 하나를 `Rand.Bool`로 50:50 선택한다.

**현재 UI 구현상 주의:** 설정 창에는 `SegmentCenterFraction` 슬라이더가 표시되지만, `SegmentEdgesIntoCenterAndCorners`를 켜는 체크박스는 보이지 않는다. 저장된 플래그의 기본값도 false다. 따라서 기본 설치 상태에서는 중앙/모서리 분할 알고리즘이 활성화되지 않으며, 슬라이더를 움직여도 플래그가 false인 동안 실제 밴드 모양은 바뀌지 않는다. 이 동작은 현재 소스 구현을 설명한 것으로, README에서 활성화 UI가 존재한다고 가정하지 않는다.

### 4.3 밴드가 사용 가능한지 검사하는 기준

방향 재추첨 단계의 `BandLooksUsable`는 밴드 전체를 전수 조사하지 않는다.

- 검사 횟수는 밴드 면적과 220 중 작은 값이다.
- 매 검사마다 밴드 안에서 임의 셀 하나를 뽑는다.
- 맵 안에 있고, 안개에 가려지지 않았으며, `Walkable`이면 사용 가능한 밴드로 판정한다.
- 제한된 무작위 표본에서 적합한 셀을 찾지 못하면 해당 방향을 사용할 수 없다고 본다.

이 검사는 확률적 표본 검사이므로, 밴드에 통행 가능한 셀이 실제로 존재해도 표본에서 뽑히지 않으면 실패할 수 있다. 반대로 이 단계의 기준은 `Walkable` 여부이므로, 실제 스폰 셀 검색의 첫 번째 기준인 `Standable`과 완전히 같지는 않다.

### 4.4 실제 스폰 셀 검색

방향이 결정되면 `TryFindSpawnCell`이 같은 밴드에서 실제 셀을 찾는다.

1. 결과를 `IntVec3.Invalid`으로 초기화한다.
2. 유효한 밴드 사각형이 없으면 실패한다.
3. 최대 240회 임의 셀을 검사한다. 맵 안에 있고, 안개가 없으며, `Standable`이면 반환한다.
4. 앞 단계가 실패하면 최대 480회 더 검사한다. 맵 안에 있고, 안개가 없으며, `Walkable`이면 반환한다.
5. 두 검색이 모두 실패하면 실패를 반환한다.

즉, 스폰 후보는 먼저 설 수 있는 셀을 찾고, 그 다음 통행 가능한 셀까지 범위를 넓힌다. 이 검색 역시 전수 탐색이 아니라 제한된 무작위 시도다.

## 5. 월드 정착지로부터 방향 가중치 만들기

고급 팩션 규칙 창의 **From village** 버튼은 사용자가 정한 가중치 대신 월드에서 해당 팩션의 가장 가까운 정착지가 있는 방향을 계산해 8방향 가중치로 바꾼다. 자동으로 매 습격마다 방향을 다시 계산하는 기능이 아니라, 버튼을 눌렀을 때 규칙에 숫자를 기록하는 기능이다.

### 5.1 가장 가까운 정착지 찾기

1. 현재 기준 맵의 월드 타일 번호를 가져온다.
2. 월드 정착지 목록에서 대상 팩션이 소유한 정착지만 추린다.
3. 각 정착지와 기준 맵 타일 사이의 `ApproxDistanceInTiles`를 계산한다.
4. 거리가 가장 작은 정착지를 선택한다.
5. 같은 팩션의 정착지가 없으면 방향 계산에 실패한 것으로 처리한다.

고급 창의 단일 팩션 버튼은 현재 맵을 우선 사용하고, 현재 맵이 없으면 플레이어 홈 맵 중 첫 번째를 사용한다. 전체 팩션 버튼도 기준 맵을 한 번 정한 다음 모든 팩션 계산에 같은 맵을 사용한다.

### 5.2 구면 좌표를 맵의 4방향 성분으로 바꾸기

월드 타일 중심점을 구면상의 벡터로 취급해 기준 맵 위치에서의 접평면 좌표계를 만든다.

- `from`: 기준 맵 타일 중심 벡터를 정규화한 값
- `to`: 가장 가까운 팩션 정착지 타일 중심 벡터를 정규화한 값
- `up`: 기준 맵의 방사 방향인 `from`
- `northT`: 전역 +Y 벡터에서 `up` 방향 성분을 제거해 접평면에 투영한 뒤 정규화한 벡터
- 북쪽 투영 벡터의 길이가 너무 작으면 전역 +Z를 대신 투영한다.
- `eastT`: `Vector3.Cross(northT, up)`를 정규화한 벡터

이후 `to - from`을 기준 맵 접평면에 투영하고 정규화한다. 접평면 방향 벡터와 `eastT`, `northT`의 내적으로 동서·남북 성분을 구한다.

### 5.3 양수/음수 성분을 4방향으로 분리

각 성분을 양수와 음수 방향으로 나눈다.

- 동쪽 성분 = `max(0, eComp)`
- 서쪽 성분 = `max(0, -eComp)`
- 북쪽 성분 = `max(0, nComp)`
- 남쪽 성분 = `max(0, -nComp)`

네 값을 합으로 나눠 정규화하고 100을 곱한 뒤 정수로 반올림한다. 구현은 기존 동작과의 호환을 위해 좌우를 다음과 같이 매핑한다.

- 동쪽 성분 → Left
- 서쪽 성분 → Right
- 북쪽 성분 → Top
- 남쪽 성분 → Bottom

좌우 매핑은 직관적인 동서 명칭과 반대로 보일 수 있지만, 현재 소스 주석에서 기존 동작과 동일하게 유지하도록 명시한 규칙이다. 변경 시 실제 맵 좌표와 과거 사용자의 기대 동작을 확인해야 한다.

반올림 결과의 합이 100이 아니면 가장 큰 성분에 오차를 더하거나 빼서 합계를 100으로 맞춘다. 기준 타일과 정착지 타일이 같거나 접평면 벡터가 퇴화하면 Left 100, 네 성분 합이 거의 0이면 Top 100을 반환하는 방어 처리가 있다.

### 5.4 4방향을 모서리까지 포함한 8방향으로 변환

`CornerWeaver`는 자동 월드 방향 계산 결과에만 적용된다. 사용자가 전역/팩션 설정 창에서 직접 입력한 8개 가중치를 다시 코너 분배하지 않는다.

4방향 값 중 하나만 양수라면 해당 카디널 방향을 그대로 유지한다. 인접한 가로·세로 방향 두 개가 동시에 양수인 경우 해당 쌍에 모서리 가중치를 만든다.

예를 들어 Right와 Top이 양수이면 Right-Top 모서리 쌍을 계산한다. 일반적인 쌍 계산은 다음 변수를 사용한다.

- `hi`: 두 성분 중 큰 값
- `lo`: 두 성분 중 작은 값
- `S`: 두 성분의 합
- `r = lo / hi`
- `diag = lo + 0.60 × r² × hi`

이후 원래 합계에서 모서리 값 `diag`를 뺀 나머지를 강한 카디널 축과 약한 카디널 축에 나눈다. 남은 값 중 약한 축은 `lo`의 20%를 우선 유지하고, 나머지는 강한 축에 준다. 남은 합이 20% 유지량보다 작으면 남은 합까지만 약한 축에 배정한다.

정수 반올림 후 합계가 원래 두 입력의 합과 다르면 오차를 모서리 가중치에 우선 반영한다. 마지막으로 `Weights8.NormalizeTo100BiasMax`가 전체 8방향 합을 100으로 맞추며, 이때 가장 큰 항목에 반올림 오차를 반영한다.

소스 주석의 계산 예시는 다음과 같다.

| 입력 4방향 성분 | 코너 결과 | 남는 카디널 결과 |
|---|---:|---:|
| Top 50 + Right 50 | Right-Top 80 | Top 10, Right 10 |
| Top 75 + Right 25 | Right-Top 약 30 | Top 약 65, Right 약 5 |

위 예시는 알고리즘의 대표 예시이며, 실제 결과는 정수 반올림과 합계 보정이 적용된다.

## 6. 일반 적대 습격 처리

일반 습격 패치는 `IncidentWorker_RaidEnemy.TryExecuteWorker`의 Prefix에서 실행된다. 원래 습격 실행을 취소하는 대신, 실행 전에 `IncidentParms` 일부를 조정한다.

### 6.1 대상 맵과 예외 검사

- `parms.target`이 `Map`이 아니면 아무것도 변경하지 않는다.
- `SpaceMapGuard.IsSpaceLike(map)`가 true이면 방향 조향과 도착 방식 변경을 모두 건너뛴다.
- `CaravanClashGuard.ShouldSkipSteering(map)`가 true이면 방향 조향과 도착 방식 변경을 모두 건너뛴다.

두 번째 가드가 true인 맵은 별도 카라반 충돌/요격 시스템이 생성 위치를 관리하는 맵이다. 이 모드가 그 시스템의 위치 결정을 덮어쓰지 않도록 Prefix 전체를 조기에 종료한다.

### 6.2 습격 팩션 확보

`IncidentParms.faction`이 이미 있으면 그대로 사용한다. 없으면 Harmony의 `AccessTools.Method`로 `IncidentWorker_Raid.TryResolveRaidFaction`을 찾고, 현재 습격 worker와 파라미터를 넘겨 리플렉션으로 호출한다. 호출 중 예외는 무시한다.

이후에도 팩션이 없으면 `Find.FactionManager.RandomEnemyFaction`으로 무작위 적대 팩션을 찾는다. 호출 옵션은 숨겨진 팩션 제외, 패배한 팩션 제외, 비인간형 팩션 허용이다. 확보한 팩션은 팩션별 가중치를 조회할 때 사용한다.

### 6.3 습격 전략 전환

`ConvertStageThenAttackToImmediate`가 켜진 경우에만 실행된다.

- 현재 전략의 Def 이름이 대소문자 구분 없이 `StageThenAttack`이거나, worker 클래스 이름에 `StageThenAttack`이 포함된 경우에만 대상이 된다.
- `ImmediateAttackSmart`와 `ImmediateAttack` Def를 찾는다.
- Smart Def가 있고 습격 팩션이 `canUseAvoidGrid`를 지원하면 50% 확률로 Smart를 고른다.
- 나머지 경우에는 `ImmediateAttack`을 우선 사용하고, 그 Def가 없으면 Smart를 대체값으로 사용한다.
- 기존 전략이 null이면 이 변환을 강제로 수행하지 않는다. 주석에서 설명하듯, null 전략을 미리 덮으면 바닐라의 전략 선택 또는 스크립트 습격의 폰 생성에 영향을 줄 수 있기 때문이다.

### 6.4 도착 방식 전환

아래 옵션은 서로 독립적으로 적용된다.

**Convert center-drop raids to edge/corner drop pods**

- 옵션이 켜져 있고 도착 방식이 `CenterDrop` 또는 `RandomDrop`이면 `EdgeDrop`으로 변경한다.
- 일반 습격 Prefix는 우주형 맵에서 이 로직 전에 종료하므로, 우주형 맵에는 적용되지 않는다.

**Convert multi-side arrivals to a single direction**

- `EdgeWalkInGroups` → `EdgeWalkIn`
- Def가 존재할 때 `EdgeDropGroups` → `EdgeDrop`
- Def가 존재할 때 `EdgeWalkInDistributed` → `EdgeWalkIn`
- Def가 존재할 때 `EdgeWalkInDistributedGroups` → `EdgeWalkIn`

마지막으로 도착 방식이 null로 남아 있으면 `EdgeWalkIn`을 지정한다. 이 로직 뒤에 방향과 스폰 중심을 계산한다.

### 6.5 방향 선택과 파라미터 적용

1. `GetWeightsFor(parms.faction, ...)`로 유효한 8방향 가중치를 가져온다.
2. 활성화된 해당 팩션 규칙이 있으면 그 규칙을 쓰고, 없으면 전역 가중치를 쓴다.
3. `TryPickWeightedDir`로 밴드 유효성을 고려해 방향을 선택한다.
4. `TryPickBandCell`로 해당 밴드 안의 실제 스폰 셀을 찾는다.
5. 성공하면 해당 셀을 중심으로 지정하고 방향에 맞는 회전을 지정한다.
6. 실패하면 `CellFinder.RandomEdgeCell(map)`로 임의 가장자리 셀을 얻고, 그 셀에서 맵 중앙을 향하는 회전을 계산한다.
7. 중심 셀이 유효하면 `parms.spawnCenter`와 `parms.spawnRotation`에 기록하고, 선택된 맵·중심·회전을 현재 스레드의 임시 컨텍스트에도 보관한다.
8. RimWorld 1.7의 `PawnsArrivalModeWorker_EdgeWalkIn.TryResolveRaidSpawnCenter`는 공격 목표(`attackTargets`)가 있으면 이미 유효한 `spawnCenter`가 있어도 목표를 피하는 가장자리 셀을 다시 계산할 수 있다. `PawnsArrivalModeWorker_EdgeDrop.TryResolveRaidSpawnCenter`도 회전을 무작위로 초기화한다.
9. 모드는 두 도착 worker의 원래 메서드가 끝난 직후 Harmony Postfix를 실행해, 같은 맵에 대한 이번 습격 컨텍스트가 있으면 선택한 스폰 중심과 회전을 다시 적용한다.
10. 습격 worker가 끝나거나 예외가 발생하면 임시 컨텍스트를 정리한다.

따라서 이 모드는 일반 습격의 모든 폰을 직접 생성하거나 각 폰의 셀을 배치하지 않는다. 습격 파라미터의 스폰 중심·회전을 조정하고, 바닐라 도착 worker의 최종 위치 해석이 끝난 뒤에도 선택한 방향이 유지되도록 보정한다.

## 7. 맨헌터 무리 처리

맨헌터는 일반 습격 패치와 별도 구현이다. `ApplyToManhunters`가 true이면 `IncidentWorker.TryExecute`의 Prefix에서 현재 사건이 `ManhunterPack`인지 확인한다. 대상이 맵이고 우주형 맵이 아니면 현재 스레드에 맵 컨텍스트를 기록하고 `ManhunterEntryForcer.Begin(map)`을 호출한다.

### 7.1 대상 worker 검색

Harmony transpiler는 다음 타입 이름을 검색한다.

- `RimWorld.IncidentWorker_AggressiveAnimals`
- 호환성을 위한 이전 이름 `RimWorld.IncidentWorker_ManhunterPack`

타입이 발견되면 `TryExecuteWorker` 메서드를 찾아 목록에 추가한다. 둘 다 찾지 못하면 디버그 로그에 대상 worker를 찾지 못했다는 메시지를 남긴다.

### 7.2 진입 셀 검색 호출 교체

transpiler는 발견한 worker의 IL 명령을 순회하며, `OpCodes.Call`이고 피연산자가 아래 `RCellFinder.TryFindRandomPawnEntryCell` 오버로드와 정확히 일치하는 호출을 찾는다.

- 4개 인수: `out IntVec3, Map, float, bool`
- 5개 인수: `out IntVec3, Map, float, bool, Predicate<IntVec3>`

일치하는 호출만 모드의 대체 메서드로 교체한다. 동일한 이름이라도 인수 구성이 다르거나 위 조건에 해당하지 않으면 교체하지 않는다.

### 7.3 대체 검색의 동작

대체 메서드는 현재 맵이 등록된 컨텍스트와 같고, `ApplyToManhunters`가 켜져 있으며, 우주형 맵이 아닌지 확인한다. 조건이 맞지 않으면 해당 오버로드의 바닐라 메서드를 그대로 호출한다.

활성 상태라면 전역 가중치를 사용해 방향을 고른다. 맨헌터 경로는 `GetWeightsFor(null, ...)`을 사용하므로 팩션별 규칙이 아니라 전역 8방향 값을 사용한다.

선택 방향을 고정하기 위해 다음 좌표 조건을 predicate로 만든다.

- Left: `x < band`
- Right: `x >= map.Size.x - band`
- Top: `z >= map.Size.z - band`
- Bottom: `z < band`
- Left-Top: Left 조건과 Top 조건을 모두 만족
- Right-Top: Right 조건과 Top 조건을 모두 만족
- Left-Bottom: Left 조건과 Bottom 조건을 모두 만족
- Right-Bottom: Right 조건과 Bottom 조건을 모두 만족

4개 인수 오버로드는 방향 predicate를 사용해 5개 인수 검색을 먼저 호출한다. 이 제한 검색에는 `allowFogged=true`를 전달한다. 제한 검색이 실패하면 원래 4개 인수의 바닐라 검색을 호출하며 이때 원래 전달받은 `allowFogged` 값을 사용한다.

5개 인수 오버로드는 방향 predicate와 원래의 `extraValidator`를 AND 조건으로 결합한다. 따라서 원래 worker가 요구하던 추가 조건을 유지하면서 선택 방향 안쪽으로 제한한다. 결합 검색이 실패하면 원래 `extraValidator`를 전달해 바닐라 검색을 다시 시도한다.

`IncidentWorker.TryExecute`의 Postfix는 Prefix가 등록한 맨헌터 컨텍스트를 해제한다. 이 컨텍스트는 `ThreadStatic` 필드에 저장되므로 현재 스레드에서 실행되는 대상 검색 호출에만 적용된다.

## 8. 팩션별 규칙과 설정 저장

### 8.1 전역 규칙과 팩션 규칙의 선택 방식 우선순위

일반 적대 습격은 대상 팩션의 활성 규칙을 먼저 확인한다.

1. 습격 팩션의 `GetUniqueLoadID()`를 키로 규칙 사전을 검색한다.
2. 규칙이 없거나 `Enabled == false`이면 전역 선택 방식과 전역 설정을 사용한다.
3. 활성 규칙의 `SelectionMode`가 `InheritGlobalSelectionMode`(-1)이면 전역 선택 방식을 따른다.
4. 활성 규칙의 `SelectionMode`가 `WeightedSelectionMode`(0)이면 해당 팩션의 8개 가중치를 사용한다.
5. 활성 규칙의 `SelectionMode`가 `PrioritySelectionMode`(1)이면 해당 팩션의 독립된 우선순위 목록을 사용한다.
6. 전역 방식 상속은 선택 알고리즘만 상속한다. 전역이 확률이면 활성 팩션 규칙의 가중치를 계속 사용하고, 전역이 우선순위이면 전역 우선순위 목록을 사용한다.

전역 모드가 확률이어도 특정 팩션만 우선순위 방식으로 지정할 수 있고, 전역 모드가 우선순위여도 특정 팩션만 개별 확률 가중치를 사용할 수 있다. 비활성 규칙은 삭제되지 않으며 다시 활성화하면 저장된 선택 방식·가중치·우선순위 목록이 복원된다. 맨헌터는 팩션 인수를 null로 전달하므로 팩션별 규칙을 사용하지 않고 전역 선택 방식을 따른다.

### 8.2 고급 팩션 규칙 창

고급 창은 게임 내에서 연다. 코드가 나열하는 팩션은 다음 조건을 만족해야 한다.

- 플레이어 팩션이 아님
- Def가 숨김 상태가 아님
- 팩션 Def 표시 이름 기준 정렬, 이후 팩션 이름 기준 정렬

각 팩션 행에는 활성화 버튼과 두 가지 빠른 설정 버튼이 있다. 규칙이 활성화되면 아래쪽에 선택 방식 버튼이 표시된다.

- **Enable:** 해당 팩션의 규칙을 켜거나 끈다. 끄더라도 선택 방식, 가중치 및 우선순위 목록을 보존한다.
- **Use global / Probability / Priority:** 전역 선택 방식을 따르거나 팩션별 확률·우선순위 방식을 직접 선택한다.
- **From village (8-dir):** 기준 맵에서 해당 팩션의 가장 가까운 정착지 방향을 계산하고 8개 값을 저장한다. 성공적으로 호출되면 규칙을 활성화한다. 대상 팩션의 정착지가 없으면 방향 유틸리티는 Left 100을 대체값으로 반환한다.
- **Distribute equally:** 여덟 방향에 50씩 기록하고 규칙을 활성화한다.
- 확률 방식일 때만 해당 팩션의 8개 가중치 슬라이더를 표시한다. 각 슬라이더는 0~100 범위다. 우선순위 방식은 전용 8방향 목록과 드래그/최우선/최후순위 편집 버튼을 표시한다.

창 아래쪽에는 모든 팩션 규칙을 켜거나 끄는 버튼과 모든 팩션에 From village 계산을 수행하는 버튼이 있다. 두 작업 모두 확인 대화상자를 거친다. 전체 From village 작업은 현재 맵 또는 첫 플레이어 홈 맵을 기준 맵으로 선택하고, 해당 맵과 각 팩션의 가장 가까운 정착지를 비교한다.

규칙이 아직 없는 팩션을 처음 열면 Left 100, 나머지 0, 비활성 상태인 객체가 만들어진다. 이 값은 해당 팩션 규칙이 활성화되기 전까지 습격 방향에 영향을 주지 않는다.

### 8.3 실제 저장 위치

전역 값과 팩션별 규칙은 모두 `ForceRaidDirectionSettings : ModSettings`에 들어 있다. `ExposeData`에서 여덟 전역 가중치와 옵션은 `Scribe_Values.Look`, 팩션 규칙 사전과 우선순위 목록은 `Scribe_Collections.Look`로 저장·로드한다. 선택 방식은 기존 사용자에게 호환되도록 확률 방식이 기본값이며, 우선순위 목록은 모든 방향이 중복 없이 한 번씩 포함되도록 로드 후 정규화한다.

팩션 규칙 키는 문자열 `Faction.GetUniqueLoadID()`이며 값은 `FactionEdgeRule` 객체다. 각 객체는 8개 정수 가중치, `Enabled`, `SelectionMode`, 팩션별 `DirectionPriorityOrder`를 직렬화한다. 기존 저장에 새 선택 방식 키가 없으면 전역 상속(-1)으로 읽어 과거 팩션별 가중치 동작을 유지한다.

중요한 구현 구분: 현재 소스는 팩션별 규칙을 `WorldComponent` 또는 개별 월드 세이브 전용 컴포넌트에 저장하지 않는다. 모드의 `ModSettings`에 저장하는 구조다. 그러므로 “세이브별 규칙”이라고 단정할 수 없으며, 실제 규칙 적용 범위는 RimWorld의 ModSettings 저장·로드 수명주기를 따른다.

### 8.4 기본값 및 복원

현재 클래스 필드 초기값과 Restore defaults 버튼은 여덟 가중치를 모두 50으로 둔다. Restore defaults는 다음 값을 설정하고 `Settings.Write()`를 호출한다.

| 설정 | 복원값 |
|---|---:|
| 방향 선택 방식 | 확률 방식 |
| 전역 우선순위 목록 | 위쪽 → 오른쪽 위 → 오른쪽 → 오른쪽 아래 → 아래쪽 → 왼쪽 아래 → 왼쪽 → 왼쪽 위 |
| 팩션별 선택 방식 | 전역 설정 따르기 |
| 팩션별 우선순위 목록 | 전역 순서를 복사한 뒤 개별 편집 |
| 여덟 방향 가중치 | 전부 50 |
| Band width | 8 |
| Center fraction | 0.5 |
| CenterDrop → EdgeDrop | 켬 |
| Multi-side → Single direction | 켬 |
| StageThenAttack → ImmediateAttack | 끔 |
| Apply to Manhunters | 켬 |
| Debug logging | 켬 |
| Faction rules | 사전 전체 초기화 |

주의: `ExposeData`에서 개별 가중치 키가 없는 과거 설정을 읽을 때 사용하는 Scribe 기본값은 Left 100, 나머지 0이다. 이는 현재 필드 초기값 및 Restore defaults의 전부 50과는 다른 마이그레이션 기본값이다.

또한 현재 `RestoreDefaultsSafe` 구현은 `SegmentCenterFraction`을 0.5로 설정하지만 `SegmentEdgesIntoCenterAndCorners` 필드를 명시적으로 false로 돌리지는 않는다. 이 플래그를 별도로 켠 저장 설정이 있다면 복원 버튼이 그 플래그까지 초기화한다고 가정하면 안 된다.

## 9. 예외 맵 보호

### 9.1 우주형 맵 판정

`SpaceMapGuard.IsSpaceLike`는 RimWorld 1.7의 실제 행성 레이어 분류를 확인한다.

- 맵 객체가 null이면 false.
- `map.Tile.Valid`가 false이면 false. 타일이 유효하지 않다는 이유만으로 우주 맵으로 간주하지 않는다.
- 타일이 유효한 경우에만 `map.Tile.LayerDef.isSpace`를 반환한다.
- 바이옴 Def 이름이나 Parent Def 이름에 `space`, `ship`, `grav`, `asteroid` 같은 문자열이 들어 있는지는 검사하지 않는다.

이전 구현은 바이옴·Parent Def 이름의 부분 문자열과 음수 타일 번호만으로 우주형 맵을 추측했다. 일반 맵의 모드 전용 바이옴/월드오브젝트 이름이 우연히 해당 문자열을 포함하거나, 일반 맵에 유효 타일이 없으면 습격 Prefix 전체를 건너뛰는 오탐이 발생할 수 있었다. 이 오탐 경로를 제거하고 게임이 정의한 레이어의 `isSpace` 값만 사용한다.

일반 습격은 실제 우주 레이어에서만 도착 방식과 스폰 중심 변경을 건너뛴다. 맨헌터 컨텍스트 등록 및 대체 셀 검색도 실제 우주 레이어에서만 비활성화된다.

### 9.2 World Domination 카라반 충돌 맵

`CaravanClashGuard`는 맵 컴포넌트를 순회해 런타임 타입 이름이 정확히 `WD_MapComponent_CaravanClash`인 객체를 찾는다. 해당 컴포넌트에서 `ShouldSkipExternalRaidSteering`이라는 bool 속성을 리플렉션으로 읽고 값이 true이면 스킵한다.

이 방식은 World Domination 어셈블리를 프로젝트 참조나 필수 의존성으로 추가하지 않는다. 대상 타입 또는 속성 이름이 바뀌면 감지가 되지 않을 수 있다. 이 가드는 일반 적대 습격 Prefix의 진입 단계에서 적용되며, 별도 맨헌터 경로에는 같은 카라반 충돌 검사가 연결되어 있지 않다.

## 10. 디버그 로그

전역 `DebugLogging`이 켜져 있으면 로그 접두사는 `[TSA.ForceRaidDirection]`이다. 로그는 일반적으로 다음 정보를 확인하는 데 사용된다.

- 원래 습격 전략과 변경 후 전략
- 원래 도착 방식과 변경 후 도착 방식
- 선택된 8방향과 최종 `spawnCenter` 및 회전
- 사용된 8방향 가중치와 밴드 폭
- 대상 팩션 이름
- 맨헌터 worker를 찾았는지 여부 및 transpiler가 교체한 호출 수
- 팩션별 규칙 활성화·비활성화, 슬라이더 및 빠른 설정 변경

로그가 꺼져 있어도 방향 선택이나 패치 자체는 정상 경로로 실행된다. 로그는 동작 제어 옵션이 아니라 진단 출력 옵션이다.

## 11. 현재 구현의 경계와 주의할 점

1. **확률 방식의 실제 빈도는 표시 비율과 다를 수 있다.** 표시되는 백분율은 원시 가중치 비율이며, 밴드 유효성 재추첨 때문에 실제 결과 비율은 달라질 수 있다.
- **우선순위 방식은 첫 번째 사용 가능 구역을 선택한다.** 한 방향의 밴드에 적합한 셀이 있으면 그보다 낮은 순위는 검사하지 않는다. 모든 밴드가 불가능하면 바닐라 위치 결정으로 되돌아간다.
2. **유효성 검사는 무작위 표본이다.** Walkable 셀을 놓치거나, 실제 스폰 검색과 판정 기준이 달라질 수 있다.
3. **마지막 fallback은 선택 방향을 보장하지 않는다.** 일반 습격은 임의 가장자리 셀, 맨헌터는 바닐라 진입 검색으로 돌아간다.
4. **맨헌터는 전역 가중치를 사용한다.** 일반 습격의 팩션별 활성 규칙을 적용하지 않는다.
5. **일반 습격과 맨헌터의 제약 방식은 다르다.** 일반 습격은 spawnCenter/rotation을 지정하고, 맨헌터는 셀 검색 predicate를 바꾼다.
6. **Transpiler 적용 범위는 제한적이다.** 지정한 두 worker 타입과 정확히 일치하는 두 메서드 오버로드의 `call` 명령만 교체한다. 다른 모드가 다른 worker나 다른 시그니처를 사용하면 적용되지 않을 수 있다.
7. **우주형 맵 판정은 RimWorld 1.7의 `map.Tile.LayerDef.isSpace`를 사용한다.** 유효하지 않은 타일이나 바이옴/Parent Def 이름만으로 일반 맵을 제외하지 않는다.
8. **분할 밴드는 기본 비활성이다.** 슬라이더와 플래그가 현재 UI에서 완전히 연결되어 있지 않다.
9. **팩션 규칙은 ModSettings에 저장된다.** 현재 코드는 이를 월드 세이브 전용 컴포넌트에 보관하지 않는다.
10. **다른 모드와의 패치 충돌 가능성이 있다.** 습격 Prefix가 실행된 뒤 다른 Prefix가 같은 `IncidentParms` 값을 다시 덮거나, 이후 도착 방식 worker가 별도 위치를 선택할 수 있다. `EdgeWalkIn`과 `EdgeDrop`은 바닐라 위치 해석 직후 다시 적용하는 Postfix로 보정하지만, 다른 도착 worker나 다른 모드가 그 이후 폰 생성 위치를 별도로 바꾸는 경우까지 보장하지는 않는다.

## 12. 소스 파일 안내

| 파일 | 담당 로직 |
|---|---|
| [ModEntry.cs](Source/ModEntry.cs) | 모드 초기화, Harmony 등록, 전역 설정 UI, 기본값 복원 |
| [ForceRaidDirectionSettings.cs](Source/ForceRaidDirectionSettings.cs) | 전역 설정·팩션 규칙 자료형, Scribe 저장, 가중치 우선순위 |
| [AdvancedRulesWindow.cs](Source/AdvancedRulesWindow.cs) | 팩션 목록·규칙 편집, From village 계산 호출, 전체 적용 UI |
| [Patch_RaidEnemy.cs](Source/Patch_RaidEnemy.cs) | 일반 습격 Prefix, 전략/도착 방식 전처리, 방향 적용, 맨헌터 transpiler |
| [SpawnEdgeUtility.cs](Source/SpawnEdgeUtility.cs) | 기존 호출부와 방향·밴드 유틸리티 사이의 호환 facade |
| [SpawnBandUtility.cs](Source/SpawnBandUtility.cs) | 8방향 가중치 추첨, 전체 밴드 우선순위 검사, 셀·회전 계산 |
| [WorldDirectionResolver.cs](Source/WorldDirectionResolver.cs) | 가장 가까운 팩션 정착지와 월드 벡터를 이용한 4방향 계산 |
| [CornerWeaver.cs](Source/CornerWeaver.cs) | 월드 계산 4방향 결과를 코너 포함 8방향으로 재분배 |
| [Types.cs](Source/Types.cs) | `EdgeDir` 및 런타임 `Weights8` |
| [SpaceMapGuard.cs](Source/SpaceMapGuard.cs) | RimWorld 행성 레이어의 `isSpace` 값으로 우주 맵 판정 |
| [CaravanClashGuard.cs](Source/CaravanClashGuard.cs) | World Domination 카라반 충돌 맵 제외 판정 |

## 13. 빌드 및 개발

- .NET SDK 10을 사용한다.
- 모드 루트에서 `Build.bat`을 실행한다.
- 프로젝트는 `Source/ForceRaidDirection.csproj`이며 Release DLL은 `Assemblies/ForceRaidDirection.dll`에 생성한다.
- RimWorld 1.7 게임 루트의 `Assembly-CSharp.dll`, `UnityStubs.dll` 및 Harmony 3.0 / 1.7의 `0Harmony.dll`을 참조한다.
- 개인 PC 드라이브 문자나 절대경로를 프로젝트에 하드코딩하지 않는다. 경로 기준과 빌드 정책은 [RimWorldModBase README](https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD)를 따른다.

### 변경할 때 확인할 항목

- 방향 이름과 맵 좌표, 회전의 대응 관계가 일치하는가?
- 가중치 합이 0인 경우와 한 방향만 양수인 경우가 안전한가?
- 밴드 생성과 셀 predicate가 같은 방향·폭을 의미하는가?
- 일반 습격과 맨헌터 fallback이 원래 사건 실행을 막지 않는가?
- 팩션 규칙 저장 키·Scribe 구조 변경이 기존 설정을 깨뜨리지 않는가?
- 특수 맵 보호 및 선택적 모드 리플렉션이 유지되는가?
- 실제 RimWorld 1.7에서 일반 습격, 드롭 포드, 다방향 도착, 전략 전환, 맨헌터, 팩션별 규칙, 예외 맵을 각각 테스트했는가?

문서 수정만으로 게임 내 테스트가 완료된 것은 아니다. 빌드 및 실제 게임 테스트를 하지 않았다면 검증 완료로 기록하지 않는다.
