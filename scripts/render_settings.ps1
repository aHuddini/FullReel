# Renders the settings view to a PNG, headless, at one rail group and page, so layout and text changes can be
# checked without installing the .pext. Build first (dotnet build -c Release). One render per process:
#
#   powershell -STA -NoProfile -ExecutionPolicy Bypass -File scripts/render_settings.ps1 `
#       -Group Player -Page "Controls Bar" -Out C:\path\page.png
#
# -Group / -Page  rail and strip headers as shown (default: the first of each)
# Renders without Playnite's theme, on a plain background. View-model-only bindings (tool status, bar preview,
# quality list) render empty; that is expected.
param(
    [string]$Group = '',
    [string]$Page = '',
    [Parameter(Mandatory = $true)][string]$Out,
    [int]$Width = 900,
    [int]$Height = 560
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Xaml

$bin = (Resolve-Path (Join-Path $PSScriptRoot '..\src\bin\Release\net4.6.2')).Path
[AppDomain]::CurrentDomain.add_AssemblyResolve({ param($sender, $e)
    $p = Join-Path $bin (($e.Name -split ',')[0] + '.dll')
    if (Test-Path $p) { return [Reflection.Assembly]::LoadFrom($p) }
    return $null })
$asm = [Reflection.Assembly]::LoadFrom((Join-Path $bin 'FullVid.dll'))
Add-Type -TypeDefinition 'public class FullReelRenderHolder { public object Settings { get; set; } }'
$null = New-Object System.Windows.Application  # makes pack:// URIs resolve

$holder = New-Object FullReelRenderHolder
$holder.Settings = $asm.CreateInstance('FullVid.FullVidSettings')
$view = $asm.CreateInstance('FullVid.FullVidSettingsView')
$view.DataContext = $holder

function Select-Tab($tabs, [string]$header, [string]$what) {
    if (-not $header) { $tabs.SelectedIndex = 0; return $tabs.Items[0] }
    $item = $tabs.Items | ? { $_.Header -eq $header } | Select -First 1
    if (-not $item) { throw "No $what '$header'. Have: $(($tabs.Items | % Header) -join ', ')" }
    $tabs.SelectedItem = $item
    return $item
}
$groupItem = Select-Tab $view.Content $Group 'group'
$null = Select-Tab $groupItem.Content $Page 'page'

$win = New-Object System.Windows.Window
$win.Width = $Width; $win.Height = $Height; $win.Content = $view
$win.WindowStyle = 'None'; $win.ShowInTaskbar = $false; $win.Left = -5000
$win.Show()
$win.Dispatcher.Invoke([Action]{}, 'ApplicationIdle')

$rtb = New-Object System.Windows.Media.Imaging.RenderTargetBitmap $Width, $Height, 96, 96, ([System.Windows.Media.PixelFormats]::Pbgra32)
$rtb.Render($win)
$enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
$enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($rtb))
$fs = [IO.File]::Create($Out)
try { $enc.Save($fs) } finally { $fs.Close() }
$win.Close()
"saved $Out"
