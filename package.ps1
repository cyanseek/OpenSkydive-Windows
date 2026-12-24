# Build from a committed tree, then compare every file in the portable ZIP.
[CmdletBinding()]
param(
    [string] $Revision = "HEAD",
    [string] $OutputDirectory = (Join-Path $PSScriptRoot "dist\package")
)
$ErrorActionPreference = "Stop"
$sha = git -C $PSScriptRoot rev-parse --verify --end-of-options "$Revision^{commit}"
if ($LASTEXITCODE -or $sha -notmatch '^[a-f0-9]{40}$') { throw "Unknown Git revision." }
$dir = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $dir) { throw "Provide a new output directory to preserve previous builds." }
$src = Join-Path $dir "source"
$stage = Join-Path $dir "app"
$zip = Join-Path $dir "OpenSkydive-Windows.zip"
$utf = [Text.UTF8Encoding]::new($false)
New-Item -ItemType Directory -Path $src,$stage | Out-Null
git -C $PSScriptRoot archive --format=zip --output="$dir\source.zip" $sha
if ($LASTEXITCODE) { throw "Could not export the source tree." }
Expand-Archive -LiteralPath "$dir\source.zip" -DestinationPath $src
& "$src\build.ps1" -Test
node "$src\docs\arm\test.cjs"
if ($LASTEXITCODE) { throw "Robot tests failed." }
node "$src\docs\arm\strategy.test.cjs"
if ($LASTEXITCODE) { throw "Robot strategy tests failed." }
node --test "$src\integrations\dsh-plugin\test\plugin.test.mjs"
if ($LASTEXITCODE) { throw "DSH plugin and live MCP tests failed." }
Copy-Item -LiteralPath "$src\dist\OpenSkydive.exe","$src\dist\OpenSkydive.Check.exe","$src\dist\OpenSkydive.Mcp.exe","$src\LICENSE","$src\package.json","$src\cordis.patch.yml","$src\gemini-extension.json" -Destination $stage
Copy-Item -LiteralPath "$src\integrations" -Destination "$stage\integrations" -Recurse
Copy-Item -LiteralPath "$src\scripts" -Destination "$stage\scripts" -Recurse
Copy-Item -LiteralPath "$src\skills" -Destination "$stage\skills" -Recurse
Copy-Item -LiteralPath "$src\docs\arm" -Destination "$stage\arm" -Recurse
Copy-Item -LiteralPath "$src\manual" -Destination $stage -Recurse
New-Item -ItemType Directory -Path "$stage\docs" | Out-Null
Get-ChildItem -LiteralPath "$src\docs" -File -Filter "*.png" | Copy-Item -Destination "$stage\docs"
Copy-Item -LiteralPath "$src\docs\voice-cover.jpg" -Destination "$stage\docs"
Copy-Item -LiteralPath "$src\docs\samples" -Destination "$stage\docs" -Recurse
New-Item -ItemType Directory -Path "$stage\docs\clips" | Out-Null
foreach ($clip in "guide.gif","guide.zh.gif","guide-cover.jpg","guide.zh-cover.jpg",
        "cursor.en.gif","cursor.zh.gif","cursor.en-cover.jpg","cursor.zh-cover.jpg",
        "gemini.en.gif","gemini.zh.gif","gemini.en-cover.jpg","gemini.zh-cover.jpg") {
    Copy-Item -LiteralPath "$src\docs\clips\$clip" -Destination "$stage\docs\clips"
}
foreach ($name in "README.md","README.zh-CN.md") {
    Copy-Item -LiteralPath "$src\$name" -Destination $stage
}
Get-ChildItem -LiteralPath $stage -Filter "*.md" -Recurse -File | ForEach-Object {
    $text = [IO.File]::ReadAllText($_.FullName)
    # Keep the portable ZIP small and readable without network access.
    $text = $text.Replace('docs/voice-preview.gif','docs/voice-cover.jpg').Replace('docs/clips/blue-rescue.webp','docs/arm-view.png')
    $prefix = if ($_.DirectoryName -eq $stage) { "docs/samples/" } else { "../docs/samples/" }
    $text = $text.Replace('https://cyanseek.github.io/OpenSkydive-Windows/samples/',$prefix)
    $text = $text.Replace('`docs/arm/index.html`','`arm/index.html`')
    $text = $text.Replace('](docs/arm/','](arm/').Replace('](../docs/arm/','](../arm/')
    $text = $text.Replace('](../src/',"](https://github.com/cyanseek/OpenSkydive-Windows/blob/$sha/src/")
    $text = $text.Replace('](../tests/',"](https://github.com/cyanseek/OpenSkydive-Windows/blob/$sha/tests/")
    [IO.File]::WriteAllText($_.FullName,$text,$utf)
}
# A new README image or sample must work from an extracted copy, too.
foreach ($entry in "README.md","README.zh-CN.md","manual\windows.md","manual\windows.zh-CN.md") {
    $file = Get-Item -LiteralPath (Join-Path $stage $entry)
    $body = [IO.File]::ReadAllText($file.FullName)
    foreach ($match in [regex]::Matches($body,'(?:\]\(|src="|srcset=")([^)"#?]+)')) {
        $rel = $match.Groups[1].Value
        if ($rel -match '^https?://') { continue }
        $target = [IO.Path]::GetFullPath((Join-Path $file.DirectoryName $rel))
        if (!$target.StartsWith($stage + '\',[StringComparison]::OrdinalIgnoreCase) -or
            !(Test-Path -LiteralPath $target -PathType Leaf)) {
            throw "Missing portable link in $entry -> $rel"
        }
    }
}
[IO.File]::WriteAllText("$stage\SOURCE.txt",$sha + [Environment]::NewLine,$utf)
Compress-Archive -Path "$stage\*" -DestinationPath $zip -CompressionLevel Optimal
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$zip.sha256",$hash + '  OpenSkydive-Windows.zip' + [Environment]::NewLine,$utf)
Expand-Archive -LiteralPath $zip -DestinationPath "$dir\unpacked"
foreach ($file in Get-ChildItem -File -LiteralPath $stage -Recurse) {
    $relative = $file.FullName.Substring($stage.Length+1)
    $unpacked = Join-Path "$dir\unpacked" $relative
    if ((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $unpacked).Hash) {
        throw "Archive mismatch in $relative"
    }
}
Write-Output "Source $sha"
Write-Output "$zip`nSHA-256 $hash"
