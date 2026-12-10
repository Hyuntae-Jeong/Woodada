<p align="right">🌐 <a href="README.md">English</a> · <b>한국어</b></p>

<div align="center">

<img src="app/docs/icon.png" alt="Woodada 아이콘" width="128" height="128">

<h1>Woodada Multi-Monitor</h1>

**모든 모니터를 자유롭게, 우다다 달리는 고양이**

컴퓨터가 바쁠수록 고양이도 더 빨리 달려요. 이제 연결된 모든 모니터를 넘나들어요.

![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-0078D4?logo=windows&logoColor=white) ![.NET](https://img.shields.io/badge/.NET-10.0%20LTS-512BD4?logo=dotnet&logoColor=white) ![Avalonia](https://img.shields.io/badge/UI-Avalonia-8B44AC) ![License](https://img.shields.io/badge/License-MIT%20%2B%20asset%20exceptions-yellow) [![Upstream](https://img.shields.io/badge/Upstream-Woodada-24292f?logo=github)](https://github.com/Hyuntae-Jeong/Woodada)

[Hyuntae Jeong의 Woodada](https://github.com/Hyuntae-Jeong/Woodada)를 기반으로 [mybrainz-git](https://github.com/mybrainz-git)이 개선한 비공식 커뮤니티 포크입니다.

<img src="app/docs/demo.gif" alt="원본 Woodada 작업표시줄 애니메이션" width="100%">

<sub>원본 Woodada 소개 영상입니다. 멀티모니터 개선 모드의 실제 시연 영상은 아닙니다.</sub>

<br><br>
<a href="https://github.com/mybrainz-git/Woodada-MultiMonitor/releases/download/mm-v1.1.0/Woodada-MultiMonitor-v1.1.0-win-x64.zip"><img src="app/docs/download-windows.svg" alt="Windows x64 v1.1.0 다운로드" height="64"></a>

[v1.1.0 출시 안내](https://github.com/mybrainz-git/Woodada-MultiMonitor/releases/tag/mm-v1.1.0) · [최신 릴리스](https://github.com/mybrainz-git/Woodada-MultiMonitor/releases/latest) · [소스코드](https://github.com/mybrainz-git/Woodada-MultiMonitor) · [원본 Woodada](https://github.com/Hyuntae-Jeong/Woodada)

</div>

> [!NOTE]
> **v1.1.0 정식 출시 — 2026년 12월 10일.** 원작 크리스마스 업데이트(`8a84394`)를 통합했으며, Windows x64 독립 실행형 빌드에 .NET 10.0.16 런타임이 포함됩니다. 자동 테스트 110개를 통과했고 Windows 11의 가로·세로 혼합 4모니터 환경에서 실기 검증했습니다. 공개 배포판에는 적용되는 라이선스와 이용 조건이 동봉됩니다.

## ✨ 이번 포크에서 개선한 기능

### 🖥️ 모든 모니터를 넘나드는 고양이

기존 Woodada는 고양이가 달릴 모니터를 하나 선택하는 방식이었어요. 이 포크에서는 **전체 모니터 모드**를 추가하여 CPU 고양이와 메모리 고양이가 연결된 모니터 전체를 좌우로 왕복할 수 있도록 개선했어요.

- Windows 모니터 번호가 아닌 실제 데스크톱 좌표로 이동 순서를 정해요.
- 세로·가로 혼합 배치, 음수 좌표, 서로 다른 화면 높이에 대응해요.
- 같은 고양이가 다음 모니터로 이동하고 전체 경로의 양쪽 끝에서만 방향을 바꿔요.
- 기존 단일 모니터 모드, 화면별 이동 거리 계산, 전체 화면 앱 숨김 기능을 유지해요.
- 모니터 연결 상태가 바뀌면 이동 경로를 갱신해요.

```text
 [모니터 4] ↔ [모니터 3] ↔ [모니터 1] ↔ [모니터 2]
     가장 왼쪽                            가장 오른쪽
```

세로 모니터 2대와 가로 모니터 2대의 실제 환경에서 동작을 확인했어요. 작업표시줄 높이가 다르면 다음 화면의 이동 경로로 고양이를 넘기며, 높이 차이를 연속적인 점프 애니메이션으로 표현하지는 않아요.

<p align="center">
  <img src="app/docs/settings-multimonitor.png" alt="Woodada Multi-Monitor 일반 설정에서 전체 모니터 모드와 개별 모니터 4대를 선택할 수 있는 화면" width="691"><br>
  <sub>실제 R3 설정 화면: 일반 → 달릴 모니터 → 전체 모니터 (좌↔우 왕복). 기존처럼 개별 모니터도 선택할 수 있어요.</sub>
</p>

### ⚡ Windows CPU 사용률 측정 개선

기존 `GetSystemTimes` 기반 CPU 시간 비율에 더해 Windows **PDH(Performance Data Helper)** API의 `Processor Information(_Total)`에 있는 `% Processor Utility` 성능 카운터를 우선 사용해요.

- 기본값은 Processor Utility이며, Processor Time도 선택할 수 있어요.
- 영문 카운터 경로를 사용하므로 한글 Windows에서도 현지화된 카운터 이름을 따로 찾을 필요가 없어요.
- 우선 카운터 측정에 실패하면 다른 PDH 카운터, 그다음 `GetSystemTimes`로 대체하고 PDH 쿼리 실패 시 재연결을 시도해요.
- 트레이 툴팁에서 현재 CPU 측정 방식을 확인할 수 있고, 고양이에 전달하는 사용률은 0~100%로 제한해요.
- 기존 이동 속도 공식, 메모리 측정 및 보상 계산은 그대로 유지해요.

개발자의 Windows 11 노트북(AMD Ryzen 7 PRO 4750U, 8코어 / 16스레드)에서 30회 측정한 결과, PDH Processor Time 평균은 1.50%, Processor Utility 평균은 28.43%였어요. Utility로 전환한 후 실제 고양이의 느린 이동 문제가 해결된 것을 확인했어요. 이는 특정 PC에서의 측정 결과이며 모든 Windows 버전에서 작업 관리자와 정확히 같은 값을 보장하는 것은 아니에요.

| 기능 | 원본 Woodada | Multi-Monitor |
|---|---|---|
| 모니터 선택 | 개별 모니터 | 개별 또는 전체 모니터 |
| 이동 범위 | 단일 화면 | 전체 화면 좌우 왕복 |
| Windows CPU 측정 | GetSystemTimes | PDH Utility / Time, 기존 방식 대체 |
| 트레이 CPU 측정 방식 표시 | — | 지원 |
| 메모리 고양이·꾸미기·보상 | 지원 | 유지 |
| 기존 사용자 데이터 | `%APPDATA%\Woodada` | 동일한 경로 사용 |
| 자동 업데이트 | 공식 배포판 지원 | 포크의 모든 빌드에서 비활성화 |

## 🐈 이런 앱이에요

- 🏃 **바쁠수록 빨라지는 고양이** — CPU 고양이와 메모리 고양이가 사용률에 따라 작업표시줄 위를 달려요.
- 🐟 **달린 만큼 생선** — 달릴수록 생선이 쌓이고 새 색과 새 친구를 데려올 수 있어요.
- 🎨 **내 맘대로 꾸미기** — 고양이마다 색 20가지 중에 고르고, 크기도 바꿀 수 있어요.
- 🎰 **냥뽑기** — 생선을 모아 특별한 고양이를 뽑아 보세요.
- 📏 **오늘 몇 km 달렸을까** — 모니터의 실제 픽셀 크기를 기준으로 거리를 계산하고, 확인할 수 없으면 추정값을 사용해요.
- 🪶 **방해하지 않아요** — 클릭 통과, 전체 화면 앱 숨김, 화면 캡처 제외 옵션을 유지해요.

<p align="center">
  <img src="app/docs/settings.png" alt="원본 Woodada 설정 창" width="600"><br>
  <sub>원본 설정 화면입니다. R3에는 달릴 모니터 목록에 전체 모니터 항목이 추가됩니다.</sub>
</p>

### 🎰 냥뽑기에서 만날 수 있는 고양이

| | 고양이 | 모습 |
|:-:|---|---|
| ★★ | **유령냥** | 반투명한 몸으로 둥실둥실 떠다녀요 |
| ★★ | **네온냥** | 몸 테두리가 네온사인처럼 빛나고 가끔 깜빡여요. 바쁠수록 더 환해요 |
| ★★★ | **플래시냥** | 지나온 길에 잔상과 불꽃을 남겨요. 빠를수록 꼬리가 길어져요 |
| ★★★ | **털실냥** | 털실을 툭툭 차며 달려요. 두 마리가 함께 입으면 털실 하나로 패스해요 |
| ★★★ | **다꾸냥** | 스티커 모습으로 달리며 지나간 자리에 스티커를 붙여요. 바쁠수록 자주 붙여요 |
| ★★★★ | **글리치냥** | 가끔 화면이 고장 난 것처럼 지지직거려요 |

원본 프로젝트에는 닥스훈트와 토끼 그림도 포함되어 있어요. 🐕 🐇

> 스페셜 스킨은 원본 프로젝트에서 이어받은 기능으로 별도 라이선스가 적용됩니다. 이 포크는 해당 디자인의 저작권을 주장하지 않습니다.

### 🎄 크리스마스 한정 — 2026년 12월 1일~31일

**한정 판매** 탭에서 산타냥과 루돌프냥을 각각 생선 500개로 데려올 수 있어요(PC 현지 시각 기준 2026년 12월). 구매한 스킨은 판매 종료 후에도 사용할 수 있어요.

- **산타냥:** 바쁠수록 선물 상자를 더 자주 던져요.
- **루돌프냥:** 빨간 코가 빛나고 방울에서 음표가 떠올라요.
- **썰매 합체:** 두 스킨을 입히면 함께 썰매를 타고 달리며 가끔 날아오르고 눈도 내려요. 전체 모니터 모드에서는 루돌프냥의 경로를 기준으로 두 고양이가 함께 이동해요. 경계에서는 썰매 일부가 잠시 잘릴 수 있어요. 실제 Windows 4모니터에서 동작을 확인했어요. **타는 중** 버튼을 누르면 분리되고 **썰매 태우기**를 누르면 다시 합체해요. 스킨은 그대로 유지하고 탑승 설정도 저장해요.

미공개 스킨을 포함한 원작자의 공개 조건은 그대로 유지합니다.

## 📥 시작하기

### Windows x64

1. [Windows x64 ZIP](https://github.com/mybrainz-git/Woodada-MultiMonitor/releases/download/mm-v1.1.0/Woodada-MultiMonitor-v1.1.0-win-x64.zip)을 다운로드하고 [릴리스 페이지](https://github.com/mybrainz-git/Woodada-MultiMonitor/releases/tag/mm-v1.1.0)의 SHA-256 체크섬을 확인한 뒤 압축을 모두 해제해 주세요. 동봉된 라이선스와 이용 조건을 확인하세요.
2. 기존 Woodada가 실행 중이면 시스템 트레이 메뉴에서 종료해요.
3. `Woodada.exe`를 사용하기 편한 폴더에 두고 실행해요. 독립 실행형 빌드에는 .NET 런타임이 포함돼요.
4. 시스템 트레이의 고양이 아이콘을 눌러 설정을 열어요.
5. **일반 → 달릴 모니터 → 전체 모니터 (좌↔우 왕복)**를 선택해요. 개별 모니터를 선택하면 기존 방식으로 달려요.

> [!TIP]
> Windows **설정 → 시스템 → 디스플레이**에서 모니터 배치를 먼저 맞춰 주세요. 고양이는 표시 번호가 아닌 실제 좌표를 따라 이동해요. 서명되지 않은 빌드에 Windows 보안 경고가 표시되면 출처와 무결성을 확인한 후 실행 여부를 결정하세요.

### CPU 측정 방식 변경

`cpu_mode.txt` 파일이 없거나 비어 있거나 잘못된 값이면 기본적으로 Utility를 사용해요. 직접 선택하려면 Woodada를 종료하고 `Woodada.exe`와 같은 폴더에 `cpu_mode.txt`를 만든 뒤 `utility` 또는 `time`을 한 줄로 저장하고 다시 실행하면 돼요. 트레이 아이콘에 마우스를 올리면 현재 측정 방식을 확인할 수 있어요. 측정 주기와 지표 차이로 작업 관리자의 순간값과 다를 수 있어요.

## 🛠️ 소스코드에서 빌드하기

Git과 .NET 10 SDK가 설치된 Windows PowerShell에서 아래 명령을 실행해 주세요. 프로그램 버전은 `Woodada.csproj`에서 관리합니다.

```powershell
git clone https://github.com/mybrainz-git/Woodada-MultiMonitor.git
cd Woodada-MultiMonitor

dotnet publish app/src/Woodada/Woodada.csproj -c Release -r win-x64 --self-contained true -o dist -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none
```

결과 파일: `dist/Woodada.exe`. 버전 번호와 관계없이 원본 자동 업데이트를 비활성화합니다. .NET 10 LTS를 대상으로 합니다. 원작의 스킨 미리보기 도구는 그대로 보존하며 이 Windows 빌드 대상이 아닙니다. 공개 배포에는 기존 에셋 라이선스 조건이 적용됩니다.

### 테스트

```powershell
dotnet run --project app/tests/Woodada.RouteTests/Woodada.RouteTests.csproj -c Release
dotnet run --project app/tests/Woodada.CpuTests/Woodada.CpuTests.csproj -c Release
dotnet run --project app/tests/Woodada.IntegrationTests/Woodada.IntegrationTests.csproj -c Release
```

v1.1.0은 멀티모니터 24개, CPU 측정 57개, 통합 기능 29개(총 110개) 자동 테스트를 통과했습니다. 실제 Windows 11 4모니터 환경에서 썰매 합체·분리 기능도 확인했습니다. 향후 수정판을 빌드할 때는 위 테스트를 다시 실행해 주세요.

## 💬 자주 묻는 질문

<details>
<summary><b>컴퓨터를 켤 때 같이 켜지게 할 수 있나요?</b></summary>

네. 트레이 아이콘 메뉴에서 **Windows 시작 시 실행**을 켜 주세요. 실행 파일을 옮겼다면 새 위치에서 이 설정을 갱신해 주세요.
</details>

<details>
<summary><b>업데이트는 어떻게 하나요?</b></summary>

포크의 모든 빌드에서 원본 자동 업데이트를 비활성화했어요. 이 포크의 변경 내용을 확인하고 기존 앱을 종료한 뒤 검증된 새 실행 파일로 교체해 주세요. 원본 공식 배포판에는 이 포크의 개선 사항이 포함되어 있다고 가정하면 안 돼요.
</details>

<details>
<summary><b>기존 고양이와 생선, 달린 기록은 유지되나요?</b></summary>

Release 빌드는 원본과 동일한 `%APPDATA%\Woodada` 폴더를 사용해요. 버전을 변경하기 전에 해당 폴더를 백업하는 것을 권장해요. 원본과 이 포크는 Release 빌드의 중복 실행 잠금도 공유하므로 한쪽을 종료한 후 다른 쪽을 실행해 주세요.
</details>

<details>
<summary><b>macOS도 지원하나요?</b></summary>

원본 프로젝트는 macOS를 지원하지만 이 포크의 전체 모니터 모드와 PDH 개선은 Windows 전용이에요. 공식 macOS 배포판은 [원본 프로젝트 Releases](https://github.com/Hyuntae-Jeong/Woodada/releases)에서 확인해 주세요.
</details>

<details>
<summary><b>지우고 싶어요.</b></summary>

Windows 시작 시 실행 옵션을 사용 중이면 해제하고, 트레이에서 앱을 종료한 뒤 실행 파일을 지우면 돼요. `%APPDATA%\Woodada`는 원본 Release 빌드와 공유하는 폴더이므로 설정, 생선, 이동 기록까지 모두 지울 때만 삭제하세요.
</details>

## 🙏 크레딧

- **원본 애플리케이션, UI 및 스페셜 스킨 연출:** [Hyuntae Jeong / Woodada](https://github.com/Hyuntae-Jeong/Woodada)
- **멀티모니터 이동 및 Windows CPU 측정 개선:** [mybrainz-git](https://github.com/mybrainz-git)
- **고양이 스프라이트:** [RunCat365](https://github.com/runcat-dev/RunCat365)(runcat-dev, Apache License 2.0)
- **닥스훈트와 토끼 스프라이트:** 원본 Woodada 프로젝트에서 고양이 그림체에 맞춰 제작

좋은 프로그램을 개발하고 공개하여 이번 개선 작업이 가능하도록 해 주신 원작자에게 감사드립니다.

## 📄 라이선스

원본 MIT 라이선스와 에셋별 별도 저작권 고지는 그대로 유지됩니다. 이 프로젝트는 원본 Woodada의 공식 배포판이 아닌 비공식 포크입니다.

- **일반 소스코드:** [MIT License](LICENSE)
- **고양이 스프라이트:** [Apache License 2.0](app/src/Woodada/Assets/RunCat/LICENSE)
- **스페셜 스킨 디자인 및 적용 대상 연출:** [별도 저작권 고지](app/src/Woodada/Sprites/Skins/LICENSE). MIT 적용 대상이 아니며, 해당 고지에서 정한 GitHub 포크, 원본 프로젝트 기여를 위한 Pull Request, Woodada 소개를 위한 화면 캡처·녹화 공유는 허용됩니다. 그 밖의 이용이나 적용 대상 자료의 배포에는 저작권자의 사전 서면 허락이 필요할 수 있습니다. 해당 자료를 포함한 수정 실행 파일은 필요한 허락 없이 공개 배포하지 않습니다.

원본의 모든 저작권 및 라이선스 고지를 유지해 주세요.
