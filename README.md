# 달달 · Daldal Widgets

**한국어** · [English](README.en.md)　|　Windows x64 · C# · WinForms · [MIT](LICENSE)

**어제 하던 일부터 오늘의 첫 체크까지, 바탕화면에서.**

달달은 열 가지 위젯을 원하는 조합으로 꺼내 쓰는 Windows 앱입니다. 달력과 할 일은 주 모니터에, 메모와 시계는 보조 모니터에 놓아 보세요. 각 위젯은 따로 움직이고 가장자리를 끌면 격자에 맞춰 크기가 바뀝니다.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/widgets-dark.png">
  <img src="docs/widgets.png" alt="달달의 월간 달력, 스티커 메모, 서울·런던 시계, 할 일, 습관 잔디와 진행률을 세 열로 배치한 예시">
</picture>

*예제 데이터로 렌더링한 화면입니다. [밝은 테마](docs/widgets.png) · [어두운 테마](docs/widgets-dark.png)*

## 이렇게 써 보세요

- **어제 어디까지 했더라?** 날짜가 바뀌었을 때 미완료 항목이 있으면 **지난 할 일**이 먼저 열립니다. 오늘 이어갈 일만 `+`로 가져오고, 새 할 일은 위젯에서 바로 입력하세요.
- **오늘은 조금 일찍 도착했다면** 이름이 `출근`인 습관을 만들어 두세요. 한국 시간 오전 8시 전에 출근 도장을 찍으면 그날의 습관도 체크됩니다. 주간 체크표와 월간·연간 잔디로 돌아볼 수 있습니다.
- **반복해서 쓰는 문구는** 빠른 복사에 등록하세요. 한 번 클릭하면 복사하고 이름을 더블클릭하면 편집합니다. 그때그때 떠오른 생각은 여러 장의 스티커 메모에 적고 `Ctrl+B`로 강조하세요.

| 위젯 | 바탕화면에서 할 수 있는 일 |
| --- | --- |
| 달력 · 세계 시계 · 진행률 | 한국 공휴일 확인, 서울과 런던의 낮과 밤 비교, 올해·이번 달·오늘의 진행률 확인 |
| 오늘 할 일 · 습관 기록 · 출퇴근 기록 | 할 일 이월, 습관 체크와 잔디 보기, 출퇴근 시각 기록과 CSV 확인 |
| 스티커 메모 · 빠른 복사 | 색상별 메모 작성, 긴 메모 스크롤, 자주 쓰는 문구 복사 |
| 블루투스 · 알림 센터 | 표시할 기기 선택, 이어폰 연결과 기본 출력 전환, 배터리 확인, Windows 알림 미리보기 |

## 시작하기

64비트 Windows에서 .NET Framework 4.x C# 컴파일러와 Windows 메타데이터가 필요합니다. [Build.ps1](Build.ps1)이 이 파일들의 위치를 지정합니다. 앱 화면은 한국어이며 날짜와 출퇴근 기록은 한국 시간을 기준으로 합니다.

저장소를 내려받아 폴더에서 PowerShell을 열고 실행합니다.

```powershell
.\Build.ps1
.\Daldal.exe
```

1. 트레이의 달력 아이콘을 누르고 **위젯 표시**에서 필요한 항목만 켭니다.
2. 위젯의 빈 곳을 끌어 옮기고, 가장자리나 모서리로 크기를 조절합니다.
3. 배치가 마음에 들면 위젯을 우클릭하고 **달달 설정 → 전체 배치 잠금**을 켭니다. 테마와 로그인 시 자동 시작도 같은 메뉴에 있습니다.

**블루투스와 알림**은 기기, 드라이버 및 Windows 권한에 따라 지원 범위가 다릅니다. 이어폰 연결 시 기본 오디오 출력이 바뀔 수 있습니다. 화면을 공유하기 전에는 알림 위젯에서 **알림 내용 가리기**를 켜세요.

## 데이터는 어디에 저장되나요?

회원가입 없이 사용합니다. 배치, 할 일, 메모, 습관, 출퇴근 기록은 이 PC의 `%LOCALAPPDATA%\Daldal`에 저장됩니다. 메모와 출퇴근 기록 등은 일반 텍스트로 읽을 수 있고, 빠른 복사 문구는 Windows 사용자 계정으로 암호화합니다. 저장 폴더나 실제 알림이 보이는 화면을 이슈에 첨부하지 마세요.

## 코드 살펴보기

| 수정하려는 부분 | 시작할 파일 |
| --- | --- |
| 앱 시작, 트레이 메뉴, 설정 | [WidgetApp.cs](WidgetApp.cs) · [WidgetMenu.cs](WidgetMenu.cs) |
| 바탕화면에 붙이기, 이동, 격자 | [Desktop.cs](Desktop.cs) · [PlacementGrid.cs](PlacementGrid.cs) |
| 위젯 그리기, 크기, 대화상자 | [Cards.cs](Cards.cs) · [CardLayout.cs](CardLayout.cs) · [WidgetDialog.cs](WidgetDialog.cs) |
| 지난 할 일, 습관과 출근 연동 | [Todo.cs](Todo.cs) · [Habits.cs](Habits.cs) · [Attendance.cs](Attendance.cs) |
| 동작 검증 | [Tests.cs](Tests.cs) |

수정한 뒤에는 트레이에서 달달을 종료하고 `.\Build.ps1 -Test`로 테스트와 빌드를 실행하세요. 코딩 도구로 기능을 살펴볼 때도 위 표의 파일과 테스트를 함께 보면 동작을 확인할 수 있습니다.

## 만든 계기와 라이선스

[OneTaskBar의 바탕화면 위젯](https://github.com/Bundelldebug/OneTaskBar/releases/tag/v9.5.17-A1A2)에서 영감을 받았습니다. 자주 쓰는 위젯만 골라 독립적으로 배치하고 싶어 달달을 만들었습니다.

[PlacementGrid.cs](PlacementGrid.cs)는 OneTaskBar의 [WidgetEditing.cpp](https://github.com/Bundelldebug/OneTaskBar/blob/v9.5.17-A1A2/native/src/desktop/WidgetEditing.cpp) 일부를 바탕으로 작성했습니다. 원작자와 기여자들께 감사드립니다. 달달은 [MIT 라이선스](LICENSE)로 배포합니다. 재배포할 때는 [OneTaskBar의 저작권 및 라이선스 고지](OneTaskBar-LICENSE.txt)도 함께 유지해 주세요.

---

**달달이 바탕화면에 자리를 잡았다면 GitHub에서 ⭐ Star를 눌러 주세요.** 어떤 위젯을 함께 쓰는지, 어디서 불편했는지 [Issues](https://github.com/taewy12345-netizen/Daldal-Widgets/issues)에서 들려주셔도 좋아요.
