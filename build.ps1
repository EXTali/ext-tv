# EXT TV - Developed by EXT Ali
# يبني الأداة والمثبّت بالمترجم الموجود داخل ويندوز. -Version 1.0
param([string]$Version = "1.0", [switch]$AppOnly)
$ErrorActionPreference = 'Stop'; $r = $PSScriptRoot; $fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"; $csc = "$fw\csc.exe"; $src = "$r\src"; $out = "$r\out"; $app = "$out\app"
New-Item -ItemType Directory -Force $app | Out-Null
if (-not (Test-Path "$src\icon.ico")) { python "$src\make_icon.py" "$src\icon.ico" "$r\ui\logo.png" }
$v4 = (@($Version -split '\.') + '0', '0', '0')[0..3] -join '.'; $ai = "$out\Info.cs"; [IO.File]::WriteAllText($ai, "using System.Reflection;[assembly:AssemblyTitle(`"EXT TV`")][assembly:AssemblyProduct(`"EXT TV`")][assembly:AssemblyCompany(`"EXT Ali`")][assembly:AssemblyCopyright(`"Developed by EXT Ali`")][assembly:AssemblyDescription(`"EXT TV`")][assembly:AssemblyVersion(`"$v4`")][assembly:AssemblyFileVersion(`"$v4`")][assembly:AssemblyInformationalVersion(`"$Version`")][assembly:System.Runtime.Versioning.TargetFramework(`".NETFramework,Version=v4.7.2`")]")   # بلا TargetFramework المثبّت يستعمل TLS 1.0 ومايكروسوفت ترفضه
$refs = "System.dll","System.Core.dll","System.Drawing.dll","System.Windows.Forms.dll","System.Web.Extensions.dll","System.Net.Http.dll","System.IO.Compression.dll","System.Xaml.dll","$fw\WPF\PresentationCore.dll","$fw\WPF\PresentationFramework.dll","$fw\WPF\WindowsBase.dll","$r\lib\wv\Microsoft.Web.WebView2.Core.dll","$r\lib\wv\Microsoft.Web.WebView2.WinForms.dll" | % { "/r:$_" }
function Build($exe, $extra) { & $csc /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /nowarn:1701,1702 "/out:$exe" "/win32manifest:$src\app.manifest" "/win32icon:$src\icon.ico" $refs $extra "$src\Host.cs" "$src\Live.cs" "$src\Catalog.cs" "$src\Update.cs" "$src\Setup.cs" $ai; if ($LASTEXITCODE) { throw "build failed" } }
Build "$app\ExtTv.exe" @()
Copy-Item "$src\ExtTv.exe.config" $app -Force; Copy-Item "$r\lib\wv\*.dll" $app -Force; robocopy "$r\ui" "$app\ui" /MIR /NJH /NJS /NFL /NDL /NP | Out-Null; if ($LASTEXITCODE -ge 8) { throw "ui copy failed" } robocopy "$r\lib" "$app\licenses" *.txt /NJH /NJS /NFL /NDL /NP | Out-Null; Copy-Item "$r\lib\wv\LICENSE.txt" "$app\licenses\WebView2-LICENSE.txt" -Force
if ($AppOnly) { "app ok"; exit 0 }
$zip = "$out\ext-tv-$Version.zip"; if (Test-Path $zip) { Remove-Item $zip }
Add-Type -A System.IO.Compression.FileSystem; Add-Type -A System.IO.Compression
$fs = [IO.File]::Create($zip); $za = New-Object IO.Compression.ZipArchive($fs, 'Create'); $ok = @('ExtTv.exe', 'ExtTv.exe.config') + @(Get-ChildItem "$r\lib\wv\*.dll" | % { $_.Name })   # بس ملفات الأداة: ولا ملف متروك من تشغيل سابق يدخل المثبّت
Get-ChildItem $app -Recurse -File | ? { $n = $_.FullName.Substring($app.Length + 1); $n -like 'ui\*' -or $n -like 'licenses\*' -or $ok -contains $n } | % { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($za, $_.FullName, $_.FullName.Substring($app.Length + 1).Replace('\', '/')) }; $za.Dispose(); $fs.Close()
Build "$out\EXT-TV-Setup.exe" @("/resource:$zip,payload.zip"); "{0} KB setup" -f [int]((Get-Item "$out\EXT-TV-Setup.exe").Length / 1KB); exit 0
