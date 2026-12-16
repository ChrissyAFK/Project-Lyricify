param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$framework = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$refs = 'WindowsBase','PresentationCore','PresentationFramework' | ForEach-Object { "/reference:$framework\WPF\$_.dll" }
New-Item -ItemType Directory -Force -Path bin | Out-Null
$flags = @('/nologo','/optimize+','/platform:x64','/utf8output','/codepage:65001','/reference:System.Xaml.dll','/reference:System.Web.Extensions.dll','/reference:System.Web.dll','/reference:System.Net.Http.dll','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll','/reference:System.Security.dll','/resource:Theme.xaml','/win32manifest:app.manifest')
& "$framework\csc.exe" @flags @refs /target:winexe /out:bin\Lyricify.exe *.cs
if ($LASTEXITCODE) { throw 'Build failed' }
if ($Test) {
    & "$framework\csc.exe" @flags @refs /target:exe /out:bin\Tests.exe /main:Lyricify.Tests *.cs tests\Tests.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & .\bin\Tests.exe
    if ($LASTEXITCODE) { throw 'Tests failed' }
}
