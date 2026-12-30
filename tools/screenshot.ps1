<#
.SYNOPSIS
    Captures every monitor once, plus a crop of the bottom of each, for checking mirror placement.

.DESCRIPTION
    A development aid, never called by the application. It takes one capture per run, on request,
    so it is not a capture loop.

    For each monitor it writes <timestamp>-<device>.png and <timestamp>-<device>-bottom.png (the
    bottom -BottomCrop pixels, where the taskbars are) to -OutDir, and prints the paths.

    The process is made per-monitor DPI aware (v2) before anything is measured, so the captures and
    the reported bounds are in physical pixels, the same units traymirror works in.

.PARAMETER DelaySeconds
    Wait this long before capturing, so a menu or flyout can be opened first. A flyout that closes
    when it loses focus stays open, because this script never takes the foreground.

.PARAMETER BottomCrop
    Height of the bottom crop, in physical pixels. Defaults to 100.

.PARAMETER OutDir
    Defaults to %TEMP%\traymirror-shots.

.EXAMPLE
    ./tools/screenshot.ps1 -DelaySeconds 5
#>
[CmdletBinding()]
param(
    [ValidateRange(0, 600)][int]$DelaySeconds = 0,
    [ValidateRange(1, 2000)][int]$BottomCrop = 100,
    [string]$OutDir = (Join-Path $env:TEMP 'traymirror-shots')
)

$ErrorActionPreference = 'Stop'

Add-Type -Namespace TrayMirrorTools -Name Dpi -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool SetProcessDpiAwarenessContext(System.IntPtr value);
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern System.IntPtr GetThreadDpiAwarenessContext();
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool AreDpiAwarenessContextsEqual(System.IntPtr a, System.IntPtr b);
'@

# DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 is (HANDLE)-4. The call fails if the process already
# has an awareness set, which is fine as long as it is the same one.
$perMonitorV2 = [System.IntPtr]::new(-4)
if (-not [TrayMirrorTools.Dpi]::SetProcessDpiAwarenessContext($perMonitorV2)) {
    $current = [TrayMirrorTools.Dpi]::GetThreadDpiAwarenessContext()
    if (-not [TrayMirrorTools.Dpi]::AreDpiAwarenessContextsEqual($current, $perMonitorV2)) {
        Write-Warning 'Could not switch to per-monitor DPI awareness. On a scaled monitor the captures may be in logical pixels.'
    }
}

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms

if ($DelaySeconds -gt 0) {
    Write-Host "Capturing in $DelaySeconds s..."
    Start-Sleep -Seconds $DelaySeconds
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'

# A plain copy is enough. With desktop composition the screen holds the composed frame, layered
# and topmost windows included, and CopyFromScreen rejects combined flags such as CaptureBlt.
$operation = [System.Drawing.CopyPixelOperation]::SourceCopy

foreach ($screen in [System.Windows.Forms.Screen]::AllScreens) {
    $bounds = $screen.Bounds
    $device = ($screen.DeviceName -replace '[^A-Za-z0-9]', '')
    $full = Join-Path $OutDir "$stamp-$device.png"
    $bottom = Join-Path $OutDir "$stamp-$device-bottom.png"

    $bitmap = [System.Drawing.Bitmap]::new($bounds.Width, $bounds.Height)
    try {
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.CopyFromScreen($bounds.X, $bounds.Y, 0, 0, $bounds.Size, $operation)
        }
        finally {
            $graphics.Dispose()
        }

        $bitmap.Save($full, [System.Drawing.Imaging.ImageFormat]::Png)

        $cropHeight = [Math]::Min($BottomCrop, $bounds.Height)
        $cropRect = [System.Drawing.Rectangle]::new(0, $bounds.Height - $cropHeight, $bounds.Width, $cropHeight)
        $crop = $bitmap.Clone($cropRect, $bitmap.PixelFormat)
        try {
            $crop.Save($bottom, [System.Drawing.Imaging.ImageFormat]::Png)
        }
        finally {
            $crop.Dispose()
        }
    }
    finally {
        $bitmap.Dispose()
    }

    $role = if ($screen.Primary) { 'primary' } else { 'secondary' }
    Write-Host ("{0} ({1}) {2}x{3} at ({4},{5})" -f $screen.DeviceName, $role, $bounds.Width, $bounds.Height, $bounds.X, $bounds.Y)
    Write-Host "  $full"
    Write-Host "  $bottom"
}
