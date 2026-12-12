# Daldal Widgets · 달달

[한국어](README.md) · **English**　|　Windows x64 · C# · WinForms · [MIT](LICENSE)

**Pick up yesterday’s work right on your Windows desktop.**

Daldal gives you ten independent desktop widgets. Put your calendar and tasks on the main display, then keep a sticky note and a world clock on the second. Drag any widget to move it, resize it along the grid, and lock the layout when it feels right.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/widgets-dark.png">
  <img src="docs/widgets.png" alt="A three-column Windows desktop layout with a Korean calendar, a sticky note, Seoul and London clocks, daily tasks, a habit heatmap and time progress bars">
</picture>

*Rendered with sample data. [Light theme](docs/widgets.png) · [Dark theme](docs/widgets-dark.png)*

## Three ways to use Daldal

- **Start the day with unfinished tasks.** On a new day, the task widget opens **지난 할 일** (previous tasks) if anything is still open. Click `+` next to the items you want to carry forward. Type new tasks directly in the widget.
- **Turn an early start into a habit.** Create a habit named `출근` (clock in). Clocking in before 8 a.m. Korea time checks it off for the day. Review your week or switch to a monthly or yearly heatmap.
- **Keep useful text within reach.** Click a saved snippet to copy it or double-click its name to edit it. Keep longer thoughts in color-coded sticky notes and press `Ctrl+B` to highlight a key phrase in bold.

| Widgets | What you can do |
| --- | --- |
| Calendar, world clock, progress bars | Check Korean holidays, compare daylight in Seoul and London, and see how much of the year, month and day has passed. |
| Daily tasks, habit tracker, attendance | Carry tasks forward, track habits and record clock-in and clock-out times in CSV. |
| Sticky notes, quick copy | Write and scroll through multiple notes, or copy frequently used snippets. |
| Bluetooth, notification center | Choose devices to display, connect earbuds, switch audio output, check battery levels and preview Windows notifications. |

## Build and run

The **app interface is in Korean**. Dates and attendance records use Korea Standard Time. The build targets 64-bit Windows and uses the .NET Framework 4.x C# compiler and Windows metadata at the paths in [Build.ps1](Build.ps1).

Download or clone the repository and open PowerShell in the project directory.

```powershell
.\Build.ps1
.\Daldal.exe
```

1. Click the calendar icon in the system tray. Open **위젯 표시** (show widgets) and choose what to display.
2. Drag an empty area of a widget to move it. Drag an edge or corner to resize it.
3. Right-click a widget and select **달달 설정 → 전체 배치 잠금** (settings → lock layout). The same menu lets you switch themes and start Daldal at sign-in.

**Bluetooth and notifications** depend on device support, drivers and Windows permissions. Connecting earbuds may change your default audio output. Before sharing your screen, turn on **알림 내용 가리기** (hide notification content).

## Local data

Daldal works without an account. It saves your layout, tasks, notes, habits and attendance records in `%LOCALAPPDATA%\Daldal`. Notes and attendance records are readable as plain text. Quick Copy encrypts saved snippets using your Windows user account. Keep the data folder and screenshots of personal notifications out of public issues.

## Code map

| Area | Start here |
| --- | --- |
| Startup, tray menu and settings | [WidgetApp.cs](WidgetApp.cs) · [WidgetMenu.cs](WidgetMenu.cs) |
| Desktop integration, dragging and grid snapping | [Desktop.cs](Desktop.cs) · [PlacementGrid.cs](PlacementGrid.cs) |
| Rendering, sizing and dialogs | [Cards.cs](Cards.cs) · [CardLayout.cs](CardLayout.cs) · [WidgetDialog.cs](WidgetDialog.cs) |
| Task carryover and clock-in habits | [Todo.cs](Todo.cs) · [Habits.cs](Habits.cs) · [Attendance.cs](Attendance.cs) |
| Behavior and regression tests | [Tests.cs](Tests.cs) |

When working with a coding assistant, pair the relevant source file with its examples in the test suite. Exit Daldal from the tray before running `.\Build.ps1 -Test` to test and rebuild.

## Inspiration and license

[OneTaskBar’s desktop widgets](https://github.com/Bundelldebug/OneTaskBar/releases/tag/v9.5.17-A1A2) inspired Daldal. The project started with a simple wish to keep just the widgets we use and arrange them independently.

[PlacementGrid.cs](PlacementGrid.cs) adapts parts of [WidgetEditing.cpp](https://github.com/Bundelldebug/OneTaskBar/blob/v9.5.17-A1A2/native/src/desktop/WidgetEditing.cpp). Thank you to the OneTaskBar contributors. Daldal is available under the [MIT License](LICENSE). Please retain the [original OneTaskBar copyright and license notice](OneTaskBar-LICENSE.txt) when redistributing the code.

---

**If Daldal earns a spot on your desktop, give it a ⭐ Star on GitHub.** Have a layout you love or a bug to report? [Open an issue](https://github.com/taewy12345-netizen/Daldal-Widgets/issues).
