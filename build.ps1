# OCA ve kurulum programını derler: Windows'un içindeki .NET Framework 4.8 derleyicisiyle, ek indirme olmadan.
# Kullanım: powershell -ExecutionPolicy Bypass -File build.ps1
# Çıktı:    dist\OCA.exe  ve  dist\OCA-Setup.exe (OCA.exe'yi içinde taşır; tek dosyalık kurulum)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $fw 'WPF'
$md  = 'C:\Windows\System32\WinMetadata'
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory $dist -Force | Out-Null
$icon = Join-Path $root 'assets\oca.ico'
if (-not (Test-Path $icon)) { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'tools\make-icon.ps1') | Out-Null }

# Sürüm: src\AssemblyInfo.cs içindeki AssemblyVersion
$ver = [regex]::Match((Get-Content (Join-Path $root 'src\AssemblyInfo.cs') -Raw), 'AssemblyVersion\("(\d+)\.(\d+)\.(\d+)').Groups
$version = "$($ver[1].Value).$($ver[2].Value).$($ver[3].Value)"

# ---- OCA.exe
$refs = @(
  "$wpf\PresentationFramework.dll", "$wpf\PresentationCore.dll", "$wpf\WindowsBase.dll",
  "$wpf\UIAutomationClient.dll", "$wpf\UIAutomationTypes.dll",
  "$fw\System.Xaml.dll", "$fw\System.dll", "$fw\System.Core.dll", "$fw\System.Drawing.dll", "$fw\System.Web.Extensions.dll", "$fw\System.Management.dll",
  "$fw\Microsoft.CSharp.dll", "$fw\Microsoft.VisualBasic.dll",
  "$fw\System.Runtime.dll", "$fw\System.Threading.Tasks.dll", "$fw\System.Runtime.WindowsRuntime.dll",
  "$fw\System.Runtime.InteropServices.WindowsRuntime.dll",
  "$md\Windows.Foundation.winmd", "$md\Windows.Media.winmd"
)
$ocaExe = Join-Path $dist 'OCA.exe'
$files = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 "/win32icon:$icon" "/out:$ocaExe" ($refs | ForEach-Object { "/r:$_" }) $files
if ($LASTEXITCODE -ne 0) { throw "OCA derlenemedi ($LASTEXITCODE)" }

# ---- OCA-Setup.exe (OCA.exe ve lisansı gömülü)
$gen = Join-Path $dist 'Version.g.cs'
Set-Content $gen -Encoding UTF8 -Value @"
[assembly: System.Reflection.AssemblyVersion("$version.0")]
[assembly: System.Reflection.AssemblyFileVersion("$version.0")]
namespace OCASetup { static class Version { public const string Text = "$version"; } }
"@
$setupRefs = @("$wpf\PresentationFramework.dll", "$wpf\PresentationCore.dll", "$wpf\WindowsBase.dll", "$fw\System.Xaml.dll", "$fw\System.dll",
  "$fw\System.Core.dll", "$fw\System.Drawing.dll", "$fw\System.Management.dll", "$fw\Microsoft.CSharp.dll", "$fw\Microsoft.VisualBasic.dll")
$setupExe = Join-Path $dist 'OCA-Setup.exe'
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 "/win32icon:$icon" "/out:$setupExe" `
  "/resource:$ocaExe,OCA.exe" "/resource:$(Join-Path $root 'LICENSE'),LICENSE.txt" ($setupRefs | ForEach-Object { "/r:$_" }) `
  (Join-Path $root 'installer\Setup.cs') (Join-Path $root 'src\LogonTask.cs') $gen
if ($LASTEXITCODE -ne 0) { throw "Kurulum derlenemedi ($LASTEXITCODE)" }
Remove-Item $gen
Write-Host "Derlendi: OCA $version -> $ocaExe, $setupExe"
