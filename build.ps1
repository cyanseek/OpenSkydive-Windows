param(
    [string] $OutputDirectory = (Join-Path $PSScriptRoot "dist"),
    [switch] $Test,
    [switch] $OfflineOnly,
    [switch] $TestPreflight,
    [switch] $TestMcp,
    [switch] $TestElements
)
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
if (!(Test-Path (Join-Path $framework 'csc.exe'))) {
    $framework = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319"
}
$compiler = Join-Path $framework 'csc.exe'
if (!(Test-Path $compiler)) { throw 'Install .NET Framework 4.8 on Windows first.' }
$outDir = (New-Item -ItemType Directory -Force -Path $OutputDirectory).FullName
$src = Join-Path $PSScriptRoot 'src'
$check = Join-Path $PSScriptRoot 'check'
$mcp = Join-Path $PSScriptRoot 'mcp'
$common = @('/nologo','/warn:4','/codepage:65001','/optimize+','/platform:anycpu','/langversion:5')
$probe = @('/noconfig','/target:exe','/r:System.dll','/r:System.Core.dll','/r:System.Web.Extensions.dll',
           "$src\FrameRules.cs","$check\Preflight.cs")
& $compiler @common "/win32manifest:$src\app.manifest" "/out:$outDir\OpenSkydive.Check.exe" @probe "$check\Windows.cs"
if ($LASTEXITCODE) { throw 'Could not compile OpenSkydive.Check.' }
if ($Test -or $TestPreflight) {
    # Only the synthetic metadata provider is linked into this test binary.
    & $compiler @common "/out:$outDir\PreflightTests.exe" @probe "$check\Tests.cs"
    if ($LASTEXITCODE) { throw 'Could not compile preflight checks.' }
    & "$outDir\PreflightTests.exe"
    if ($LASTEXITCODE) { throw 'Preflight checks failed.' }
    if ($TestPreflight) { return }
}
$sources = @(Get-ChildItem -LiteralPath $src -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName)
$opts = $common + @(
          "/win32manifest:$src\app.manifest",
          '/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll',
          '/r:System.Net.Http.dll','/r:System.Web.Extensions.dll','/r:System.Xml.dll','/r:System.Xaml.dll',
          '/r:System.Security.dll','/r:System.Configuration.dll','/r:Microsoft.CSharp.dll')
foreach ($assembly in @('WindowsBase','PresentationCore','PresentationFramework','UIAutomationClient','UIAutomationTypes','System.Speech')) {
    $opts += "/r:$framework\WPF\$assembly.dll"
}
foreach ($file in Get-ChildItem -LiteralPath $src -Filter '*.xaml' -File) {
    $opts += "/resource:$($file.FullName),$($file.Name)"
}
if ($OfflineOnly) {
    $sources = @($sources | Where-Object { (Split-Path -Leaf $_) -ne 'Vision.cs' })
} elseif (Test-Path "$src\Vision.cs") {
    $opts += '/define:VISION'
}
function Build-WindowsProgram([string] $entry, [string] $name, [string] $target, [string[]] $extra) {
    & $compiler @opts "/target:$target" "/main:DeskPilot.$entry" "/out:$outDir\$name.exe" @sources @extra
    if ($LASTEXITCODE -ne 0) { throw "Could not compile $name." }
    Write-Output (Join-Path $outDir "$name.exe")
}
Build-WindowsProgram 'Program' 'OpenSkydive' 'winexe' @()
Build-WindowsProgram 'McpProgram' 'OpenSkydive.Mcp' 'exe' @(
    "$check\Preflight.cs","$check\Windows.cs",
    "$mcp\McpProtocol.cs","$mcp\WindowsBackend.cs","$mcp\ElementActions.cs","$mcp\McpProgram.cs")
if ($Test -or $TestMcp) {
    Build-WindowsProgram 'McpTests' 'McpTests' 'exe' @("$mcp\McpProtocol.cs","$mcp\Tests.cs")
    & "$outDir\McpTests.exe"
    if ($LASTEXITCODE -ne 0) { throw 'MCP checks failed.' }
    if ($TestMcp) { return }
}
if ($Test -or $TestElements) {
    Build-WindowsProgram 'ElementProbe' 'ElementProbe' 'exe' @(
        "$PSScriptRoot\tests\elements\PrivateDesktop.cs","$PSScriptRoot\tests\elements\ElementProbe.cs")
    if ($TestElements) {
        & "$outDir\ElementProbe.exe"
        if ($LASTEXITCODE) { throw 'Private desktop UIA probe failed.' }
    }
}
if ($Test) {
    $opts += '/define:CHECKS'
    $testSources = @(Get-ChildItem -LiteralPath "$PSScriptRoot\tests" -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName)
    Build-WindowsProgram 'Checks' 'Checks' 'exe' $testSources
    & "$outDir\Checks.exe"
    if ($LASTEXITCODE -ne 0) { throw 'Checks failed.' }
}
