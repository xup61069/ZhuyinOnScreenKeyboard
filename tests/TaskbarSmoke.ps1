param([ValidateRange(1, 100)][int]$Cycles = 1)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies Accessibility -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class KeyboardTaskbarProbe {
    private delegate bool EnumProc(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr data);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, System.Text.StringBuilder text, int length);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("oleacc.dll")] private static extern int AccessibleObjectFromWindow(IntPtr window, uint objectId, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out Accessibility.IAccessible result);
    [DllImport("oleacc.dll")] private static extern int AccessibleChildren(Accessibility.IAccessible accessible, int start, int count, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex=2)] object[] children, out int obtained);
    public static bool InvokeTaskbarAccessible(IntPtr window, string name) {
        Guid iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
        Accessibility.IAccessible accessible;
        Marshal.ThrowExceptionForHR(AccessibleObjectFromWindow(window, 0xFFFFFFFC, ref iid, out accessible));
        return FindAndInvoke(accessible, name, 0);
    }
    private static bool FindAndInvoke(Accessibility.IAccessible accessible, string name, int depth) {
        if (depth > 8) return false;
        int count = accessible.accChildCount, obtained;
        if (count == 0) return false;
        object[] children = new object[count];
        AccessibleChildren(accessible, 0, count, children, out obtained);
        for (int i = 0; i < obtained; i++) {
            Accessibility.IAccessible child = children[i] as Accessibility.IAccessible;
            object id = child == null ? children[i] : 0;
            Accessibility.IAccessible target = child ?? accessible;
            string title = target.get_accName(id) ?? "";
            if (title.Contains(name) || title.Contains("ZhuyinKeyboard")) { target.accDoDefaultAction(id); return true; }
            if (child != null && FindAndInvoke(child, name, depth + 1)) return true;
        }
        return false;
    }
    public static IntPtr FindKeyboard(int processId) {
        IntPtr result = IntPtr.Zero;
        EnumWindows(delegate(IntPtr window, IntPtr data) {
            uint process; GetWindowThreadProcessId(window, out process);
            if (process == processId && (GetWindowLong(window, -20) & 0x80) != 0) {
                var title = new System.Text.StringBuilder(64);
                GetWindowText(window, title, title.Capacity);
                if (title.ToString() == "\u6CE8\u97F3\u5C0F\u9375\u76E4") { result = window; return false; }
            }
            return true;
        }, IntPtr.Zero);
        return result;
    }
}
'@

$executable = Join-Path (Split-Path $PSScriptRoot -Parent) 'bin\ZhuyinKeyboard.exe'
$existing = @(Get-Process -Name ZhuyinKeyboard -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $executable })
if ($existing.Count -gt 0) { throw 'Close this keyboard before running the taskbar smoke test.' }
$keyboardProcess = Start-Process -FilePath $executable -ArgumentList '--startup' -WorkingDirectory (Split-Path $executable -Parent) -WindowStyle Hidden -PassThru
try {
    $keyboardProcess.WaitForInputIdle(5000) | Out-Null
    $startup = [Diagnostics.Stopwatch]::StartNew()
    do {
        Start-Sleep -Milliseconds 100
        $window = [KeyboardTaskbarProbe]::FindKeyboard($keyboardProcess.Id)
        $keyboardProcess.Refresh()
        if ($keyboardProcess.HasExited) { throw 'Keyboard exited during startup.' }
    } while (($window -eq [IntPtr]::Zero -or $keyboardProcess.MainWindowHandle -eq [IntPtr]::Zero) -and $startup.ElapsedMilliseconds -lt 8000)
    if ($window -eq [IntPtr]::Zero) { throw 'Keyboard window was not created.' }
    Start-Sleep -Milliseconds 500
    if ([KeyboardTaskbarProbe]::IsWindowVisible($window)) { throw 'The keyboard must start hidden.' }
    $foreground = [KeyboardTaskbarProbe]::GetForegroundWindow()
    $taskbar = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ClassNameProperty, 'Shell_TrayWnd'))
    if ($null -eq $taskbar) { throw 'The Windows taskbar was not found.' }
    $keyboardName = ([char]0x6CE8).ToString() + [char]0x97F3 + [char]0x5C0F + [char]0x9375 + [char]0x76E4
    for ($click = 0; $click -lt (2 * $Cycles); $click++) {
        $buttons = $taskbar.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
        $matches = @($buttons | Where-Object { $_.Current.Name.Contains($keyboardName) -or $_.Current.Name.Contains('ZhuyinKeyboard') -or $_.Current.AutomationId.Contains('ZhuyinKeyboard.exe') })
        if ($matches.Count -ne 1) {
            $taskList = @($buttons | Where-Object { $_.Current.ClassName -eq 'MSTaskListWClass' })
            if ($taskList.Count -eq 1 -and [KeyboardTaskbarProbe]::InvokeTaskbarAccessible([IntPtr]$taskList[0].Current.NativeWindowHandle, $keyboardName)) {
                Start-Sleep -Milliseconds 600
                if ([KeyboardTaskbarProbe]::IsWindowVisible($window) -ne (($click % 2) -eq 0)) { throw 'MSAA taskbar click did not toggle visibility.' }
                if ([KeyboardTaskbarProbe]::GetForegroundWindow() -ne $foreground) { throw 'MSAA taskbar click changed input focus.' }
                continue
            }
            $bounds = $taskbar.Current.BoundingRectangle
            $bitmap = [System.Drawing.Bitmap]::new([int]$bounds.Width, [int]$bounds.Height)
            $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
            try { $graphics.CopyFromScreen([int]$bounds.X, [int]$bounds.Y, 0, 0, $bitmap.Size); $bitmap.Save((Join-Path (Split-Path $PSScriptRoot -Parent) 'artifacts\taskbar-preview.png')) }
            finally { $graphics.Dispose(); $bitmap.Dispose() }
            $buttons | ForEach-Object { Write-Output "$($_.Current.Name) [$($_.Current.AutomationId)] $($_.Current.ClassName)" }
            throw 'The unique keyboard taskbar button was not found.'
        }
        $button = $matches[0]
        $invoke = $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
        $invoke.Invoke()
        Start-Sleep -Milliseconds 600
        $expectedVisible = ($click % 2) -eq 0
        if ([KeyboardTaskbarProbe]::IsWindowVisible($window) -ne $expectedVisible) { throw "Taskbar click $click did not toggle keyboard visibility." }
        if ([KeyboardTaskbarProbe]::GetForegroundWindow() -ne $foreground) { throw 'Taskbar click changed the input focus.' }
    }
    Write-Output 'PASS actual Windows taskbar invocation hides/shows keyboard and preserves foreground'
    for ($launch = 0; $launch -lt 2; $launch++) {
        $secondary = Start-Process -FilePath $executable -WorkingDirectory (Split-Path $executable -Parent) -WindowStyle Hidden -PassThru
        if (-not $secondary.WaitForExit(5000)) { throw 'A second instance stayed open.' }
        Start-Sleep -Milliseconds 300
        if ([KeyboardTaskbarProbe]::IsWindowVisible($window) -ne ($launch -eq 0)) { throw 'Relaunch did not toggle the existing keyboard.' }
    }
    $remaining = @(Get-Process -Name ZhuyinKeyboard -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $executable })
    if ($remaining.Count -ne 1 -or $remaining[0].Id -ne $keyboardProcess.Id) { throw 'Unexpected duplicate keyboard processes.' }
    Write-Output "PASS relaunch toggles the same process; PID=$($keyboardProcess.Id)"
    $startupLaunch = Start-Process -FilePath $executable -ArgumentList '--startup' -WorkingDirectory (Split-Path $executable -Parent) -WindowStyle Hidden -PassThru
    if (-not $startupLaunch.WaitForExit(5000)) { throw 'A duplicate startup instance stayed open.' }
    Start-Sleep -Milliseconds 300
    if ([KeyboardTaskbarProbe]::IsWindowVisible($window)) { throw 'Startup should not toggle an already running keyboard.' }
    Write-Output 'PASS quiet startup remains hidden and duplicate startup does not toggle'
} catch {
    if (-not $keyboardProcess.HasExited) { Stop-Process -Id $keyboardProcess.Id }
    throw
}
