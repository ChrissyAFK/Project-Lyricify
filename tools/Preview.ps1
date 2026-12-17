#requires -Version 7.0
# A local approximation of the GitHub page, release notes and linked documentation.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dist = Join-Path $root 'dist'
New-Item -Force -ItemType Directory -Path $dist | Out-Null
$pages = [ordered]@{
    'README.md' = 'GitHub-preview.html'
    'releases/v0.1.md' = 'Release-notes.html'
    'docs/guide.md' = 'Guide.html'
    'PRIVACY.md' = 'Privacy.html'
    'THIRD_PARTY_NOTICES.md' = 'Fonts.html'
}
$header = @'
<!doctype html>
<html lang="en">
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Lyricify v0.1 · Local review</title>
<style>
*{box-sizing:border-box}
:root{color-scheme:dark;--bg:#0d1117;--fg:#e6edf3;--line:#30363d;--soft:#151b23;--link:#79b8ff;--accent:#ccbaff}
@media(prefers-color-scheme:light){:root{color-scheme:light;--bg:white;--fg:#1f2328;--line:#d1d9e0;--soft:#f6f8fa;--link:#0969da;--accent:#6036b5}}
body{background:var(--bg);color:var(--fg);font:16px/1.55 -apple-system,"Segoe UI",sans-serif;margin:auto;max-width:990px;padding:20px}
header,nav{display:flex;align-items:center;gap:10px 22px;flex-wrap:wrap}
header{justify-content:space-between;font-size:14px;margin:8px 0 20px}
header b{color:var(--accent)}
main{padding:clamp(14px,4vw,36px);border:1px solid var(--line);border-radius:8px;overflow-wrap:anywhere}
a{color:var(--link);text-decoration:none}
a:hover{text-decoration:underline}
summary{cursor:pointer;color:var(--link)}
h1,h2{line-height:1.3;border-bottom:1px solid var(--line);padding-bottom:.3em}
h1{margin-top:0;font-size:2em}h2{margin:1.25em 0 .7em;font-size:1.5em}
li+li{margin-top:5px}
img{max-width:100%;height:auto}
p[align] img{border-radius:8px}
em{font-size:.9em}
table{border-collapse:collapse;display:block;overflow:auto;margin-bottom:16px}
td,th{border:1px solid var(--line);text-align:left;padding:8px 13px}
tr:nth-child(even),pre,code{background:var(--soft)}
pre{padding:16px;border-radius:6px;overflow:auto}
code{font:90%/1.5 Consolas,monospace;padding:2px 5px;border-radius:4px}
pre code{padding:0}
</style>
<header><b>Lyricify &nbsp; / &nbsp; Local review</b>
<nav><a href="GitHub-preview.html">README</a><a href="Release-notes.html">Release notes</a><a href="Guide.html">Guide</a><a href="../docs/media/social.png">Social preview</a></nav></header>
<main>
'@
foreach ($page in $pages.Keys) {
    $html = (ConvertFrom-Markdown -LiteralPath (Join-Path $root $page)).Html
    foreach ($path in $pages.Keys) {
        $html = $html.Replace('href="' + $path, 'href="' + $pages[$path])
    }
    $html = $html -replace '((?:src|href)=")(docs/media/|Fonts/)', '$1../$2'
    $output = Join-Path $dist $pages[$page]
    $header + $html + '</main></html>' | Set-Content -LiteralPath $output -Encoding utf8
}
foreach ($file in $pages.Values) {
    $content = Get-Content -LiteralPath (Join-Path $dist $file) -Raw
    foreach ($link in [regex]::Matches($content, '(?:src|href)="([^"]+)"')) {
        $url = $link.Groups[1].Value
        if ($url -match '^(https?:|mailto:)') { continue }
        $path, $id = $url -split '#', 2
        if (!$path) { $path = $file }
        $target = Join-Path $dist $path
        if (!(Test-Path -LiteralPath $target -PathType Leaf)) { throw "Missing $url in $file" }
        if ($id -and !(Select-String -LiteralPath $target -SimpleMatch ('id="' + $id + '"') -Quiet)) {
            throw "Unknown section $url in $file"
        }
    }
}
Write-Host "Verified local links. Open $dist\GitHub-preview.html"
