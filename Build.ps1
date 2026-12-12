param([switch]$Test,[string]$Output='Daldal.exe')
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $flags = @('/nologo','/codepage:65001','/platform:x64','/optimize+','/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
    $meta = "$env:windir\System32\WinMetadata"
    $fx = Split-Path $compiler
    $flags += @("/r:$meta\Windows.UI.winmd","/r:$meta\Windows.ApplicationModel.winmd","/r:$meta\Windows.Data.winmd","/r:$meta\Windows.Storage.winmd","/r:$meta\Windows.Devices.winmd","/r:$meta\Windows.Foundation.winmd","/r:$fx\System.Runtime.WindowsRuntime.dll","/r:$fx\System.Runtime.dll","/r:$fx\System.Runtime.InteropServices.WindowsRuntime.dll")
    $shared = @('CalendarData.cs','Cards.cs','Bluetooth.cs','BluetoothCard.cs','DevicePower.cs','PlacementGrid.cs','Habits.cs','HabitMap.cs','CardLayout.cs','WidgetButtons.cs','WidgetMenu.cs','WidgetDialog.cs','Attendance.cs','Todo.cs','TodoCard.cs','TodoInput.cs','Notifications.cs','NotificationView.cs','Sticky.cs')
    $flags += @('/r:System.Security.dll')
    $shared += @('QuickCopy.cs','NoticeActivation.cs')
    if ($Test) {
        & $compiler @flags /out:Tests.exe @shared Tests.cs
        if ($LASTEXITCODE) { throw 'Tests failed to compile.' }
        & .\Tests.exe
        if ($LASTEXITCODE) { throw 'Tests failed.' }
    }
    $app = @('Desktop.cs','WidgetApp.cs','StickyApp.cs','QuickCopyApp.cs')
    & $compiler @flags /target:winexe /win32manifest:Daldal.manifest /win32icon:Daldal.ico /resource:LICENSE /resource:OneTaskBar-LICENSE.txt "/out:$Output" @shared @app
    if ($LASTEXITCODE) { throw 'Build failed. Close Daldal before rebuilding.' }
} finally {
    Pop-Location
}
