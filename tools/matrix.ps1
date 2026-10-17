<#
.SYNOPSIS
    Runs the relocation test matrix by itself: clicks the mirrored icons, records where each popup
    opened, and closes it again.

.DESCRIPTION
    A development aid, never called by the application. It drives the real mouse with SendInput,
    so nobody may touch the mouse or keyboard while it runs (about two minutes).

    For each row it:
      1. snapshots every visible, uncloaked top-level window;
      2. clicks (or turns the wheel) on one icon of the mirror on the secondary monitor, or on the
         real primary taskbar for the control row;
      3. waits, snapshots again, and reports every window that appeared or moved, with the monitor
         it ended up on;
      4. captures the whole virtual screen to a PNG;
      5. closes the popup, by a second click on the same icon for the rows that test closing, or
         else by a click on an empty part of a taskbar, and samples the popup's position every few
         milliseconds while it closes to catch a flash on the wrong monitor;
      6. copies the traymirror log lines written during the row.

    Escape is only sent when the foreground window belongs to the process of the popup that just
    opened. Escape goes to whatever has the foreground, and sending it blind could cancel work in
    another application.

    Icons are found by UI Automation on the primary taskbar, by class name where Windows provides a
    stable one and by tooltip text otherwise. The mirror is found as traymirror's own window at the
    bottom of the secondary monitor.

.PARAMETER Rows
    Row numbers to run. Defaults to all of them.

.PARAMETER OutDir
    Where the report, the JSON and the screenshots go. Defaults to %TEMP%\traymirror-matrix.

.PARAMETER SettleMs
    How long to wait after a click before looking. Defaults to 1500, the relocator's arm window.

.EXAMPLE
    ./tools/matrix.ps1
    ./tools/matrix.ps1 -Rows 1,2,8
#>
[CmdletBinding()]
param(
    [int[]]$Rows,
    [string]$OutDir = (Join-Path $env:TEMP 'traymirror-matrix'),
    [ValidateRange(200, 10000)][int]$SettleMs = 1500
)

$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms

Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public static class TmHarness
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy, data, flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort vk, scan; public int flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Explicit)] struct UNION { [FieldOffset(0)] public MOUSEINPUT m; [FieldOffset(0)] public KEYBDINPUT k; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public int type; public UNION u; }
    delegate bool EnumProc(IntPtr h, IntPtr l);

    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int s);
    [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] i, int s);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);

    public sealed class Win
    {
        public long Handle; public string Class; public int Pid; public int L, T, R, B;
        public int W { get { return R - L; } }
        public int H { get { return B - T; } }
    }

    public static List<Win> Snapshot()
    {
        var list = new List<Win>();
        EnumWindows((h, l) =>
        {
            Win w = Read(h);
            if (w != null) { list.Add(w); }
            return true;
        }, IntPtr.Zero);
        return list;
    }

    /// Reads a window if it is visible, uncloaked and not empty; otherwise returns null.
    public static Win Read(IntPtr h)
    {
        if (!IsWindowVisible(h)) { return null; }
        int cloaked;
        if (DwmGetWindowAttribute(h, 14, out cloaked, 4) >= 0 && cloaked != 0) { return null; }
        RECT r;
        if (!GetWindowRect(h, out r) || r.R - r.L <= 0 || r.B - r.T <= 0) { return null; }
        var sb = new StringBuilder(256);
        GetClassName(h, sb, 256);
        int pid;
        GetWindowThreadProcessId(h, out pid);
        return new Win { Handle = h.ToInt64(), Class = sb.ToString(), Pid = pid, L = r.L, T = r.T, R = r.R, B = r.B };
    }

    public static int ProcessOf(IntPtr h)
    {
        int pid;
        GetWindowThreadProcessId(h, out pid);
        return pid;
    }

    static INPUT Mouse(int x, int y, int flags, int data)
    {
        int left = GetSystemMetrics(76), top = GetSystemMetrics(77);
        int width = Math.Max(GetSystemMetrics(78), 1), height = Math.Max(GetSystemMetrics(79), 1);
        var i = new INPUT { type = 0 };
        i.u.m.dx = (int)Math.Round((x - left) * 65535.0 / (width - 1));
        i.u.m.dy = (int)Math.Round((y - top) * 65535.0 / (height - 1));
        i.u.m.data = data;
        i.u.m.flags = flags | 0x8000 | 0x4000;
        return i;
    }

    public static uint Click(int x, int y, bool right)
    {
        int down = right ? 0x0008 : 0x0002, up = right ? 0x0010 : 0x0004;
        INPUT[] batch = { Mouse(x, y, 0x0001, 0), Mouse(x, y, down, 0), Mouse(x, y, up, 0) };
        return SendInput((uint)batch.Length, batch, Marshal.SizeOf(typeof(INPUT)));
    }

    public static uint Wheel(int x, int y, int delta)
    {
        INPUT[] batch = { Mouse(x, y, 0x0001, 0), Mouse(x, y, 0x0800, delta) };
        return SendInput((uint)batch.Length, batch, Marshal.SizeOf(typeof(INPUT)));
    }

    public static uint Escape()
    {
        var down = new INPUT { type = 1 }; down.u.k.vk = 0x1B;
        var up = new INPUT { type = 1 }; up.u.k.vk = 0x1B; up.u.k.flags = 0x0002;
        INPUT[] batch = { down, up };
        return SendInput((uint)batch.Length, batch, Marshal.SizeOf(typeof(INPUT)));
    }
}
'@

[void][TmHarness]::SetProcessDpiAwarenessContext([IntPtr]::new(-4))
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$logPath = Join-Path $env:TEMP 'traymirror.log'

# ---- Geometry -------------------------------------------------------------------------------

$screens = [System.Windows.Forms.Screen]::AllScreens
$primary = $screens | Where-Object Primary | Select-Object -First 1
$secondary = $screens | Where-Object { -not $_.Primary } | Select-Object -First 1
if (-not $secondary) { throw 'No secondary monitor: there is no mirror to test.' }

function Get-MonitorName([int]$x, [int]$y) {
    foreach ($s in $screens) {
        if ($s.Bounds.Contains($x, $y)) { return $(if ($s.Primary) { 'primary' } else { 'secondary' }) }
    }
    return 'off screen'
}

$tm = Get-Process traymirror -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $tm) { throw 'traymirror is not running.' }

$mirror = [TmHarness]::Snapshot() | Where-Object {
    $_.Pid -eq $tm.Id -and $_.H -le 100 -and $_.B -ge $secondary.Bounds.Bottom - 2 -and
    $_.L -ge $secondary.Bounds.Left -and $_.R -le $secondary.Bounds.Right
} | Select-Object -First 1
if (-not $mirror) { throw 'The mirror window was not found on the secondary monitor.' }

$taskbarHandle = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst(
    [System.Windows.Automation.TreeScope]::Children,
    [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ClassNameProperty, 'Shell_TrayWnd'))
$buttons = foreach ($e in $taskbarHandle.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)) {
    $c = $e.Current
    if ($c.ControlType.ProgrammaticName -ne 'ControlType.Button') { continue }
    $r = $c.BoundingRectangle
    if ($r.IsEmpty) { continue }
    [pscustomobject]@{ Name = ($c.Name -replace "`r?`n", ' '); Class = $c.ClassName; Left = [int]$r.Left; Right = [int]$r.Right; Top = [int]$r.Top; Bottom = [int]$r.Bottom }
}

$clock = $buttons | Where-Object { $_.Class -eq 'SystemTray.OmniButton' } | Sort-Object Left | Select-Object -First 1
if (-not $clock) { throw 'The primary clock was not found.' }
$offset = $mirror.R - $clock.Left
$tray = $buttons | Where-Object { $_.Left -ge ($mirror.L - $offset) -and $_.Right -le $clock.Left }

function Find-Icon([string]$pattern, [string]$class) {
    $hit = if ($class) { $tray | Where-Object Class -eq $class } else { $tray | Where-Object { $_.Name -match $pattern } }
    return $hit | Select-Object -First 1
}

$icons = [ordered]@{
    Volume   = Find-Icon $null 'SystemTray.OmniButtonRight'
    Network  = Find-Icon $null 'SystemTray.AccentButton'
    Language = $tray | Where-Object { $_.Class -eq 'SystemTray.NormalButton' -and ($_.Right - $_.Left) -ge 40 -and $_.Name -match 'ndicat|nput' } | Select-Object -First 1
    Chevron  = $tray | Sort-Object Left | Select-Object -First 1
    KDrive   = Find-Icon 'kDrive'
    Steam    = Find-Icon 'Steam'
    Discord  = Find-Icon 'Discord'
    Update   = Find-Icon 'Obtenez|Windows Update|update'
}

function Get-Point([pscustomobject]$icon, [bool]$onMirror) {
    $cx = [int](($icon.Left + $icon.Right) / 2)
    $cy = [int](($icon.Top + $icon.Bottom) / 2)
    if ($onMirror) { return @(($cx + $offset), ($mirror.T + $mirror.H / 2)) }
    return @($cx, $cy)
}

# Empty parts of each taskbar, used to close menus by clicking elsewhere. Clicking empty taskbar
# space does nothing else.
$emptyPrimary = @(([int]($primary.Bounds.Left + $primary.Bounds.Width * 0.62)), ($primary.Bounds.Bottom - 24))
$emptySecondary = @(([int]($secondary.Bounds.Left + $secondary.Bounds.Width * 0.62)), ($secondary.Bounds.Bottom - 24))

# ---- Rows -----------------------------------------------------------------------------------

$matrix = @(
    @{ N = 1;  Icon = 'Volume';   Do = 'left';  Close = 'reclick' }
    @{ N = 2;  Icon = 'Volume';   Do = 'right'; Close = 'outside' }
    @{ N = 3;  Icon = 'Volume';   Do = 'wheel'; Close = 'none' }
    @{ N = 4;  Icon = 'Network';  Do = 'left';  Close = 'reclick' }
    @{ N = 5;  Icon = 'Language'; Do = 'left';  Close = 'outside' }
    @{ N = 6;  Icon = 'KDrive';   Do = 'left';  Close = 'outside' }
    @{ N = 7;  Icon = 'KDrive';   Do = 'right'; Close = 'outside' }
    @{ N = 8;  Icon = 'Steam';    Do = 'right'; Close = 'outside' }
    @{ N = 9;  Icon = 'Discord';  Do = 'right'; Close = 'outside' }
    @{ N = 10; Icon = 'Update';   Do = 'right'; Close = 'outside' }
    @{ N = 11; Icon = 'Chevron';  Do = 'left';  Close = 'reclick' }
    @{ N = 12; Icon = 'Steam';    Do = 'right'; Close = 'outside'; Primary = $true }
)
if ($Rows) { $matrix = $matrix | Where-Object { $Rows -contains $_.N } }

function Read-LogFrom([datetime]$from) {
    # By timestamp, not by byte offset: the log rolls over to traymirror.log.1 at 4 MiB, and an
    # offset taken before the roll points past the end of the new file. Both files are read.
    $lines = foreach ($path in @("$logPath.1", $logPath)) {
        if (-not (Test-Path $path)) { continue }
        $fs = [IO.File]::Open($path, 'Open', 'Read', 'ReadWrite')
        try { [IO.StreamReader]::new($fs).ReadToEnd() -split "`r?`n" }
        finally { $fs.Dispose() }
    }

    return @($lines | Where-Object {
        $_ -match '^(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d{3}) \[(menu|input|uia)\]' -and
        [datetime]::ParseExact($Matches[1], 'yyyy-MM-dd HH:mm:ss.fff', [Globalization.CultureInfo]::InvariantCulture) -ge $from
    })
}

function Save-Screen([string]$path) {
    $vs = [System.Windows.Forms.SystemInformation]::VirtualScreen
    $bmp = [System.Drawing.Bitmap]::new($vs.Width, $vs.Height)
    try {
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        try { $g.CopyFromScreen($vs.X, $vs.Y, 0, 0, $vs.Size) } finally { $g.Dispose() }
        $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally { $bmp.Dispose() }
}

$cursorAtStart = [TmHarness+POINT]::new()
[void][TmHarness]::GetCursorPos([ref]$cursorAtStart)
$results = @()

foreach ($row in $matrix) {
    $icon = $icons[$row.Icon]
    if (-not $icon) {
        $results += [pscustomobject]@{ N = $row.N; Row = "$($row.Icon) $($row.Do)"; Opened = 'icon not found'; Popup = ''; Closed = ''; Flash = ''; Log = '' }
        continue
    }

    $onMirror = -not $row.Primary
    $x, $y = Get-Point $icon $onMirror
    $logStart = (Get-Date).AddMilliseconds(-1)
    $before = @{}
    foreach ($w in [TmHarness]::Snapshot()) { $before[$w.Handle] = $w }

    switch ($row.Do) {
        'left'  { [void][TmHarness]::Click($x, $y, $false) }
        'right' { [void][TmHarness]::Click($x, $y, $true) }
        'wheel' { [void][TmHarness]::Wheel($x, $y, 120); Start-Sleep -Milliseconds 200; [void][TmHarness]::Wheel($x, $y, -120) }
    }

    Start-Sleep -Milliseconds $SettleMs

    # Windows that appeared or moved, not counting traymirror's own and hosts filling a monitor.
    $changed = foreach ($w in [TmHarness]::Snapshot()) {
        if ($w.Pid -eq $tm.Id -or $w.W -lt 8 -or $w.H -lt 8) { continue }
        $old = $before[$w.Handle]
        if ($old -and $old.L -eq $w.L -and $old.T -eq $w.T -and $old.R -eq $w.R -and $old.B -eq $w.B) { continue }
        $w
    }
    $popups = @($changed | Where-Object { ($w = $_) -and -not ($screens | Where-Object { $w.W -ge $_.Bounds.Width * 0.9 -and $w.H -ge $_.Bounds.Height * 0.9 }) } |
        Sort-Object { $_.W * $_.H } -Descending)
    $main = $popups | Select-Object -First 1

    $shot = Join-Path $OutDir ("row{0:00}.png" -f $row.N)
    Save-Screen $shot

    $opened = 'nothing'
    $popupText = ''
    if ($main) {
        $opened = Get-MonitorName (($main.L + $main.R) / 2) (($main.T + $main.B) / 2)
        $popupText = '{0} {1}x{2} at ({3},{4})' -f $main.Class, $main.W, $main.H, $main.L, $main.T
        if ($popups.Count -gt 1) { $popupText += " (+$($popups.Count - 1) more)" }
    }
    else {
        # EnumWindows does not list windows in the immersive z-order bands, and the quick-settings
        # ControlCenterWindow is one of them. traymirror sees it through its WinEvent hooks, so its
        # log says where it went. Reported as such, so nobody mistakes it for a measurement here.
        $moved = Read-LogFrom $logStart | Where-Object { $_ -match '\[menu\] Relocated a (\S+) .* to \((-?\d+),(-?\d+)\)-\((-?\d+),(-?\d+)\) (\d+x\d+)' } | Select-Object -Last 1
        if ($moved -and $moved -match '\[menu\] Relocated a (\S+) .* to \((-?\d+),(-?\d+)\)-\((-?\d+),(-?\d+)\) (\d+x\d+)') {
            $opened = (Get-MonitorName (([int]$Matches[2] + [int]$Matches[4]) / 2) (([int]$Matches[3] + [int]$Matches[5]) / 2)) + ' (from the log)'
            $popupText = '{0} {1} at ({2},{3})' -f $Matches[1], $Matches[6], $Matches[2], $Matches[3]
        }
    }

    # Close, and watch the popup while it closes.
    $closed = ''
    $flash = ''
    if ($row.Close -ne 'none') {
        if ($row.Close -eq 'reclick') {
            [void][TmHarness]::Click($x, $y, $false)
        }
        else {
            $fg = [TmHarness]::GetForegroundWindow()
            if ($main -and [TmHarness]::ProcessOf($fg) -eq $main.Pid) {
                [void][TmHarness]::Escape()
            }
            else {
                $ex, $ey = $(if ($onMirror) { $emptySecondary } else { $emptyPrimary })
                [void][TmHarness]::Click($ex, $ey, $false)
            }
        }

        $wrong = 0
        $stopwatch = [Diagnostics.Stopwatch]::StartNew()
        while ($main -and $stopwatch.ElapsedMilliseconds -lt 800) {
            $now = [TmHarness]::Read([IntPtr]::new($main.Handle))
            if ($now -and (Get-MonitorName (($now.L + $now.R) / 2) (($now.T + $now.B) / 2)) -ne $opened) { $wrong++ }
            Start-Sleep -Milliseconds 5
        }
        if ($main) {
            $still = [TmHarness]::Read([IntPtr]::new($main.Handle))
            $closed = if ($still) { 'still open' } else { 'closed' }
            $flash = if ($wrong -gt 0) { "seen elsewhere in $wrong samples" } else { 'none' }
        }
        else {
            Start-Sleep -Milliseconds 800
            $closed = 'see the after screenshot'
        }

        # A second capture, after closing, so the result of the close is evidence too.
        Save-Screen (Join-Path $OutDir ("row{0:00}-after.png" -f $row.N))
        Start-Sleep -Milliseconds 600
    }

    $log = Read-LogFrom $logStart | ForEach-Object { $_ -replace '^\S+ \S+ ', '' }
    $results += [pscustomobject]@{
        N      = $row.N
        Row    = "$($row.Icon) $($row.Do)$(if ($row.Primary) { ' (real primary taskbar)' })"
        Opened = $opened
        Popup  = $popupText
        Closed = $closed
        Flash  = $flash
        Log    = ($log -join ' | ')
    }
}

[void][TmHarness]::SetCursorPos($cursorAtStart.X, $cursorAtStart.Y)

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$json = Join-Path $OutDir "matrix-$stamp.json"
$results | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath $json -Encoding utf8
$results | Format-Table N, Row, Opened, Popup, Closed, Flash -AutoSize -Wrap | Out-String -Width 220 | Write-Host
Write-Host "Report: $json"
Write-Host "Screenshots: $OutDir"
