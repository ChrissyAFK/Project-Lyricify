param([switch]$Test,[switch]$PreviewMotion,[switch]$Showcase)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$framework = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$refs = 'WindowsBase','PresentationCore','PresentationFramework' | ForEach-Object { "/reference:$framework\WPF\$_.dll" }
New-Item -ItemType Directory -Force -Path bin | Out-Null
New-Item -ItemType Directory -Force -Path bin\Fonts | Out-Null
Copy-Item -Path Fonts\*.ttf,Fonts\*-OFL.txt -Destination bin\Fonts
$flags = @('/nologo','/optimize+','/platform:x64','/utf8output','/codepage:65001','/reference:System.Xaml.dll','/reference:System.Web.Extensions.dll','/reference:System.Web.dll','/reference:System.Net.Http.dll','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll','/reference:System.Security.dll','/resource:Theme.xaml','/win32manifest:app.manifest')
$shared = Get-ChildItem -File -Filter '*.cs' | Where-Object { $_.Name -notin 'Spotify.cs','SpotifyStudio.cs' } | ForEach-Object { $_.Name }
$liveRefs = @("/reference:$framework\System.Runtime.dll","/reference:$framework\System.Runtime.InteropServices.WindowsRuntime.dll",
    "/reference:$env:windir\System32\WinMetadata\Windows.Media.winmd","/reference:$env:windir\System32\WinMetadata\Windows.Foundation.winmd")
if ($Showcase) {
    & "$framework\csc.exe" @flags @refs @liveRefs /target:exe /out:bin\Showcase.exe /main:Lyricify.Showcase @shared Live\*.cs tools\Showcase.cs
    if ($LASTEXITCODE) { throw 'Showcase build failed' }
    & .\bin\Showcase.exe
    if ($LASTEXITCODE) { throw 'Showcase render failed' }
}
$flags += '/win32icon:assets\Lyricify.ico'
& "$framework\csc.exe" @flags @refs /target:winexe /out:bin\Lyricify.exe *.cs
if ($LASTEXITCODE) { throw 'Build failed' }
& "$framework\csc.exe" @flags @refs @liveRefs /target:winexe /out:bin\LyricifyLive.exe @shared Live\*.cs
if ($LASTEXITCODE) { throw 'Live build failed' }
if ($PreviewMotion) {
    & "$framework\csc.exe" @flags @refs /target:exe /out:bin\MotionPreview.exe /main:Lyricify.MotionPreview *.cs tests\MotionPreview.cs
    if ($LASTEXITCODE) { throw 'Preview build failed' }
    & .\bin\MotionPreview.exe
    if ($LASTEXITCODE) { throw 'Preview render failed' }
}
if ($Test) {
    & "$framework\csc.exe" @flags @refs /target:exe /out:bin\Tests.exe /main:Lyricify.Tests *.cs tests\Tests.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & .\bin\Tests.exe
    if ($LASTEXITCODE) { throw 'Tests failed' }
    & "$framework\csc.exe" @flags @refs @liveRefs /target:exe /out:bin\LiveTests.exe /main:Lyricify.LiveTests @shared Live\*.cs tests\LiveTests.cs
    if ($LASTEXITCODE) { throw 'Live test build failed' }
    & .\bin\LiveTests.exe
    if ($LASTEXITCODE) { throw 'Live tests failed' }
}
