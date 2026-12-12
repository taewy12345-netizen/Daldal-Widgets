# Daldal Widgets · 달달

[한국어](README.md) · **English**　|　Windows x64 · C# · WinForms · [MIT](LICENSE)

**[Download Daldal.exe for Windows x64](https://github.com/taewy12345-netizen/Daldal-Widgets/releases/latest/download/Daldal.exe)** · [Release notes and SHA-256](https://github.com/taewy12345-netizen/Daldal-Widgets/releases/latest)

**Pick up yesterday’s work right on your Windows desktop.**

Daldal gives you ten independent desktop widgets. Put your calendar and tasks on the main display, then keep a sticky note and a world clock on the second. Drag any widget to move it, resize it along the grid, and lock the layout when it feels right.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/widgets-dark.png">
  <img src="docs/widgets.png" alt="A three-column Windows desktop layout with a Korean calendar, a sticky note, Seoul and London clocks, daily tasks, a habit heatmap and time progress bars">
</picture>

*Rendered with sample data. [Light theme](docs/widgets.png) · [Dark theme](docs/widgets-dark.png)*

[In action](#in-action) · [Get started](#get-started) · [Build from source](#build-from-source)

## In action

### Pick up where you left off

If you have unfinished tasks, the widget opens **지난 할 일** (previous tasks) on a new day. Click `+` beside “Plan the weekend trip” on the left to bring it into today’s list on the right. Type new tasks directly at the bottom of the widget.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/usage/tasks-dark.png">
  <img src="docs/usage/tasks.png" alt="Before and after moving the weekend trip planning task from yesterday’s list to today’s list">
</picture>

### Check off a habit when you clock in

Create a habit named `출근` (clock in). Daldal checks it off automatically when you clock in before 8 a.m. Korea time. Compare Tuesday at 8:05 with Friday at 7:52 in the weekly tracker and attendance log.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/usage/clock-in-dark.png">
  <img src="docs/usage/clock-in.png" alt="The attendance log and weekly tracker show a check for Friday’s 7:52 arrival and no check for Tuesday’s 8:05 arrival">
</picture>

### See a month of habits at a glance

Darker green means you checked off more habits that day. Click a date to see the week it belongs to. Open the habit editor to rename a habit or archive one you’re taking a break from.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/usage/habits-dark.png">
  <img src="docs/usage/habits.png" alt="A November habit heatmap beside the editor for a reading habit">
</picture>

### Color-code notes and highlight key details

Select text and press `Ctrl+B` to make it bold. Open the `⋯` menu to change a note’s color or delete it. A preview lets you check which note you’re about to delete.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/usage/notes-dark.png">
  <img src="docs/usage/notes.png" alt="A green sticky note with a bold heading for a weekend walk, its menu and a deletion confirmation with a preview">
</picture>

## Widgets at a glance

| Widgets | What you can do |
| --- | --- |
| Calendar, world clock, progress bars | Check Korean holidays, compare daylight in Seoul and London, and see how much of the year, month and day has passed. |
| Daily tasks, habit tracker, attendance | Carry tasks forward, track habits and record clock-in and clock-out times in CSV. |
| Sticky notes, quick copy | Scroll through long notes, click a saved snippet to copy it or double-click its name to edit it. |
| Bluetooth, notification center | Choose devices to display, connect earbuds, switch audio output, check battery levels and preview Windows notifications. |

## Get started

On 64-bit Windows, save [Daldal.exe](https://github.com/taewy12345-netizen/Daldal-Widgets/releases/latest/download/Daldal.exe) to a folder of your choice and run it. No installer or compiler is needed. To update, choose **종료** (Exit) in the tray menu before replacing the executable.

The executable is unsigned, so Windows may display a warning. The **app interface is in Korean**. Dates and attendance records use Korea Standard Time.

1. Click the calendar icon in the system tray. Open **위젯 표시** (show widgets) and choose what to display.
2. Drag an empty area of a widget to move it. Drag an edge or corner to resize it.
3. Right-click a widget and select **달달 설정 → 전체 배치 잠금** (settings → lock layout). The same menu lets you switch themes and start Daldal at sign-in.

**Bluetooth and notifications** depend on device support, drivers and Windows permissions. Connecting earbuds may change your default audio output. Before sharing your screen, turn on **알림 내용 가리기** (hide notification content).

## Local data

Daldal works without an account. It saves your layout, tasks, notes, habits and attendance records in `%LOCALAPPDATA%\Daldal`. Notes and attendance records are readable as plain text. Quick Copy encrypts saved snippets using your Windows user account. Keep the data folder and screenshots of personal notifications out of public issues.

## Build from source

The build targets 64-bit Windows and uses the .NET Framework 4.x C# compiler and Windows metadata at the paths in [Build.ps1](Build.ps1). Download or clone the repository and open PowerShell in the project directory.

```powershell
.\Build.ps1
.\Daldal.exe
```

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
