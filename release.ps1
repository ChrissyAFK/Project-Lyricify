# Build both editions without touching the developer's running bin directory.
[CmdletBinding()]
param([switch]$RefreshMedia)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dist = Join-Path $root 'dist'
$version = '0.1'
$name = "Lyricify-v$version-win-x64"
$stageName = 'work-' + [Guid]::NewGuid().ToString('N')
$work = Join-Path $dist $stageName
$src = Join-Path $work 'src'
$zip = Join-Path $work "$name.zip"
$unpack = Join-Path $work 'verify'
$checked = Join-Path $unpack $name
Add-Type -AssemblyName System.IO.Compression.FileSystem

New-Item -ItemType Directory -Path $work | Out-Null
Push-Location -LiteralPath $root
try {
    foreach ($dir in @('', 'Live', 'tests', 'Fonts', 'assets', 'tools')) {
        New-Item -ItemType Directory -Path (Join-Path $src $dir) -Force | Out-Null
    }
    Copy-Item -Path *.cs,app.manifest,Theme.xaml,build.ps1 -Destination $src
    Copy-Item -Path Live\*.cs -Destination "$src\Live"
    Copy-Item -Path tests\*.cs -Destination "$src\tests"
    Copy-Item -Path tools\Showcase.cs -Destination "$src\tools"
    Copy-Item -Path assets\Lyricify.ico -Destination "$src\assets"
    Copy-Item -Path Fonts\*.ttf,Fonts\*-OFL.txt -Destination "$src\Fonts"
    if (([xml](Get-Content app.manifest -Raw)).assembly.assemblyIdentity.version -ne "$version.0.0") {
        throw 'Release and manifest versions disagree'
    }

    & "$src\build.ps1" -Test -PreviewMotion:$RefreshMedia -Showcase:$RefreshMedia
    Set-Location -LiteralPath $root
    $apps = 'LyricifyLive.exe','Lyricify.exe'
    $files = [ordered]@{
        'START-HERE.txt' = 'START-HERE.txt'
        'GUIDE.md' = 'docs\guide.md'
        'PRIVACY.md' = 'PRIVACY.md'
        'THIRD_PARTY_NOTICES.md' = 'THIRD_PARTY_NOTICES.md'
        'RELEASE-NOTES.md' = "releases\v$version.md"
    }
    foreach ($app in $apps) {
        $files[$app] = "$src\bin\$app"
        $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($files[$app])
        if ($info.FileVersion -ne "$version.0.0" -or $info.ProductVersion -ne $version) {
            throw "Version mismatch in $app"
        }
    }
    $fonts = @(Get-ChildItem "$src\bin\Fonts\*.ttf" -File)
    if ($fonts.Count -ne 15) { throw 'Expected 15 fonts' }
    foreach ($font in $fonts) {
        $notice = ($font.BaseName -split '-')[0].ToLowerInvariant() + '-OFL.txt'
        $files["Fonts\$($font.Name)"] = $font.FullName
        $files["Fonts\$notice"] = "$src\bin\Fonts\$notice"
        if (!(Select-String -LiteralPath $files["Fonts\$notice"] -SimpleMatch 'SIL OPEN FONT LICENSE' -Quiet)) {
            throw "Missing OFL notice for $font"
        }
    }
    # Use portable ZIP entry separators even under Windows PowerShell 5.1.
    $archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
    try {
        foreach ($target in $files.Keys) {
            $entry = "$name/" + $target.Replace('\', '/')
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive, (Resolve-Path -LiteralPath $files[$target]).Path, $entry, [IO.Compression.CompressionLevel]::Optimal
            ) | Out-Null
        }
    } finally {
        $archive.Dispose()
    }
    [IO.Compression.ZipFile]::ExtractToDirectory($zip, $unpack)
    if (@(Get-ChildItem $unpack -Recurse -File -Force).Count -ne $files.Count) {
        throw 'Unexpected ZIP contents'
    }
    foreach ($target in $files.Keys) {
        $original = (Get-FileHash -LiteralPath $files[$target]).Hash
        if ((Get-FileHash -LiteralPath (Join-Path $checked $target)).Hash -ne $original) {
            throw "ZIP file mismatch for $target"
        }
    }
    Write-Host "Verified $($files.Count) extracted files."
    # Compile the smoke test only after sealing the ZIP. It runs next to the extracted fonts.
    $framework = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
    $refs = 'WindowsBase','PresentationCore','PresentationFramework' | ForEach-Object { "/reference:$framework\WPF\$_.dll" }
    & "$framework\csc.exe" /nologo /platform:x64 /reference:System.Xaml.dll @refs "/out:$checked\PackageCheck.exe" tools\PackageCheck.cs
    if ($LASTEXITCODE) { throw 'Package check build failed' }
    foreach ($app in $apps) {
        & "$checked\PackageCheck.exe" "$checked\$app"
        if ($LASTEXITCODE) { throw "$app package check failed" }
    }
    if ($RefreshMedia) {
        Copy-Item "$src\assets\Lyricify.ico" -Destination assets
        Copy-Item "$src\docs\media\*.png" -Destination docs\media
        Copy-Item "$src\bin\kinetic.gif" -Destination docs\media\director.gif
        Copy-Item "$src\bin\motion.gif" -Destination docs\media\captions.gif
    }
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $name.zip" | Set-Content -LiteralPath "$zip.sha256" -Encoding ASCII
    Copy-Item -LiteralPath $zip,"$zip.sha256" -Destination $dist -Force
    Write-Host "Ready for local review at $dist\$name.zip"
    Write-Host "SHA256 $hash"
} finally {
    Pop-Location
    # Only remove the unique staging directory created by this invocation.
    if (Test-Path -LiteralPath $work) {
        $stage = Get-Item -LiteralPath $work
        if ($stage.Parent.FullName -eq [IO.Path]::GetFullPath($dist) -and $stage.Name -eq $stageName -and
            !($stage.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            Remove-Item -LiteralPath $stage.FullName -Recurse -Force
        }
    }
}
