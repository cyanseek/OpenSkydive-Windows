<#
.SYNOPSIS
Configure OpenSkydive for Windows MCP / plugin integration for Antigravity, Gemini CLI, DeepSeek Harness (DSH), Codex CLI, or Claude Code.
#>
[CmdletBinding()]
param(
    [ValidateSet('antigravity', 'gemini', 'dsh', 'codex', 'claude', 'all')]
    [string] $Target = 'all',
    [ValidateSet('ask', 'auto')]
    [string] $Approval = 'ask',
    [switch] $Background,
    [double] $HudOpacity = 0,
    [string] $McpPath = '',
    [switch] $CopyToLocal,
    [switch] $ApplyCodex,
    [switch] $DryRun
)

$ErrorActionPreference = 'Stop'
$utf8NoBom = [System.Text.UTF8Encoding]::new($false)
$root = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($McpPath)) {
    $candidates = @(
        (Join-Path $root 'OpenSkydive.Mcp.exe'),
        (Join-Path $root 'dist\OpenSkydive.Mcp.exe')
    )
    foreach ($c in $candidates) {
        if (Test-Path -LiteralPath $c -PathType Leaf) {
            $McpPath = [IO.Path]::GetFullPath($c)
            break
        }
    }
}
if ([string]::IsNullOrWhiteSpace($McpPath) -or !(Test-Path -LiteralPath $McpPath -PathType Leaf)) {
    throw 'OpenSkydive.Mcp.exe not found. Run .\build.ps1 first or pass -McpPath.'
}
$McpPath = [IO.Path]::GetFullPath($McpPath)

$stagedTargetPath = ''
if ($CopyToLocal) {
    $capsJson = (& $McpPath --capabilities) | ConvertFrom-Json
    $verTag = if ($capsJson -and $capsJson.version) { 'v' + $capsJson.version } else { 'latest' }
    $localBin = Join-Path $env:LOCALAPPDATA ("OpenSkydive\bin\$verTag")
    $srcDir = Split-Path -Parent $McpPath
    if ($DryRun) {
        $stagedTargetPath = Join-Path $localBin 'OpenSkydive.Mcp.exe'
        Write-Output "[dry-run] stage OpenSkydive binaries into $localBin (avoids file locks during rebuilds; target: $stagedTargetPath)"
    } else {
        New-Item -ItemType Directory -Force -Path $localBin | Out-Null
        foreach ($binName in 'OpenSkydive.Mcp.exe','OpenSkydive.exe','OpenSkydive.Check.exe') {
            $binSrc = Join-Path $srcDir $binName
            if (Test-Path -LiteralPath $binSrc -PathType Leaf) {
                Copy-Item -LiteralPath $binSrc -Destination (Join-Path $localBin $binName) -Force
            }
        }
        $McpPath = Join-Path $localBin 'OpenSkydive.Mcp.exe'
        Write-Output "[OK] Staged versioned runtime -> $localBin"
    }
}

function Rewrite-DryRunPath([string] $Text) {
    if (-not $DryRun -or [string]::IsNullOrEmpty($stagedTargetPath)) { return $Text }
    $srcRaw = $McpPath
    $srcEsc = $McpPath.Replace('\', '\\')
    $dstEsc = $stagedTargetPath.Replace('\', '\\')
    return $Text.Replace($srcEsc, $dstEsc).Replace($srcRaw, $stagedTargetPath)
}

if (-not ('OpenSkydiveJsonMerge' -as [type])) {
    Add-Type -ReferencedAssemblies 'System.Web.Extensions' -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;

public static class OpenSkydiveJsonMerge
{
    public static string MergeMcpServer(string existingJson, string snippetJson, string serverName)
    {
        var j = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
        var snippet = j.DeserializeObject(snippetJson) as Dictionary<string, object>;
        var snippetServers = snippet != null && snippet.ContainsKey("mcpServers")
            ? snippet["mcpServers"] as Dictionary<string, object> : null;
        if (snippetServers == null || !snippetServers.ContainsKey(serverName))
            throw new InvalidOperationException("Missing MCP server snippet.");

        Dictionary<string, object> root = null;
        if (!String.IsNullOrWhiteSpace(existingJson))
            root = j.DeserializeObject(existingJson) as Dictionary<string, object>;
        if (root == null) root = new Dictionary<string, object>();

        Dictionary<string, object> servers = null;
        if (root.ContainsKey("mcpServers"))
            servers = root["mcpServers"] as Dictionary<string, object>;
        if (servers == null) {
            servers = new Dictionary<string, object>();
            root["mcpServers"] = servers;
        }
        servers[serverName] = snippetServers[serverName];
        return j.Serialize(root);
    }
}
'@
}

function Write-Utf8File([string] $Path, [string] $Content) {
    $dir = Split-Path -Parent $Path
    if ($DryRun) {
        Write-Output "[dry-run] write $Path"
        return
    }
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    [IO.File]::WriteAllText($Path, $Content, $utf8NoBom)
}

$extraFlags = @('--approval', $Approval)
if ($Background) { $extraFlags += '--background' }
if ($HudOpacity -gt 0) {
    if ($HudOpacity -lt 0.15 -or $HudOpacity -gt 1.0) { throw '-HudOpacity must be between 0.15 and 1.0.' }
    $extraFlags += '--hud-opacity'
    $extraFlags += $HudOpacity.ToString('0.##', [System.Globalization.CultureInfo]::InvariantCulture)
}

function Install-Antigravity {
    $dest = Join-Path $HOME '.gemini\config\plugins\openskydive-windows'
    $pluginSrc = Join-Path $root 'integrations\antigravity\plugin.json'
    $skillSrc = Join-Path $root 'skills\openskydive-windows\SKILL.md'
    $mcpJson = (& $McpPath --print-config antigravity @extraFlags) + [Environment]::NewLine
    if ($LASTEXITCODE -ne 0) { throw 'Failed to generate Antigravity MCP config.' }
    if ($DryRun) {
        Write-Output "[dry-run] install Antigravity plugin -> $dest"
        Write-Output (Rewrite-DryRunPath $mcpJson.TrimEnd())
        return
    }
    New-Item -ItemType Directory -Force -Path (Join-Path $dest 'skills\openskydive-windows') | Out-Null
    Copy-Item -LiteralPath $pluginSrc -Destination (Join-Path $dest 'plugin.json') -Force
    if (Test-Path -LiteralPath $skillSrc -PathType Leaf) {
        Copy-Item -LiteralPath $skillSrc -Destination (Join-Path $dest 'skills\openskydive-windows\SKILL.md') -Force
    }
    Write-Utf8File (Join-Path $dest 'mcp_config.json') $mcpJson
    Write-Output "[OK] Antigravity plugin installed -> $dest"
}

function Install-GeminiCli {
    $settingsPath = Join-Path $HOME '.gemini\settings.json'
    $snippetRaw = & $McpPath --print-config gemini @extraFlags
    if ($LASTEXITCODE -ne 0) { throw 'Failed to generate Gemini CLI MCP config.' }
    $existing = if (Test-Path -LiteralPath $settingsPath -PathType Leaf) { [IO.File]::ReadAllText($settingsPath) } else { '' }
    $merged = [OpenSkydiveJsonMerge]::MergeMcpServer($existing, $snippetRaw, 'openskydive-windows') + [Environment]::NewLine
    if ($DryRun) {
        Write-Output "[dry-run] update Gemini CLI MCP config -> $settingsPath"
        Write-Output (Rewrite-DryRunPath ($snippetRaw -join [Environment]::NewLine))
        return
    }
    Write-Utf8File $settingsPath $merged
    Write-Output "[OK] Gemini CLI MCP entry written -> $settingsPath"
}

function Show-Dsh {
    Write-Output '=== DeepSeek Harness (DSH) ==='
    Write-Output '1. Install native Cordis plugin bundle into your DSH profile:'
    Write-Output '   dsh plugin --profile web add github:cyanseek/OpenSkydive-Windows#main'
    Write-Output '2. Or configure executablePath / OPENSKYDIVE_MCP_EXE:'
    Write-Output (Rewrite-DryRunPath ((& $McpPath --print-config dsh @extraFlags) -join [Environment]::NewLine))
}

function Show-Codex {
    Write-Output '=== Codex CLI ==='
    $tomlSnippet = (& $McpPath --print-config codex @extraFlags)
    if ($LASTEXITCODE -ne 0) { throw 'Failed to generate Codex MCP config.' }
    if ($ApplyCodex) {
        $codexCfg = Join-Path $HOME '.codex\config.toml'
        if ($DryRun) {
            Write-Output "[dry-run] update Codex MCP config -> $codexCfg"
            Write-Output (Rewrite-DryRunPath ($tomlSnippet -join [Environment]::NewLine))
            return
        }
        $existing = if (Test-Path -LiteralPath $codexCfg -PathType Leaf) { [IO.File]::ReadAllText($codexCfg) } else { '' }
        $pattern = '(?ms)^\[mcp_servers\.openskydive-windows\]\r?\n(?:^(?!\[).*\r?\n?)*'
        if ($existing -match $pattern) {
            $updated = [regex]::Replace($existing, $pattern, ($tomlSnippet.TrimEnd() + [Environment]::NewLine))
        } else {
            $sep = if ($existing.Length -gt 0 -and !$existing.EndsWith("`n")) { [Environment]::NewLine + [Environment]::NewLine } elseif ($existing.Length -gt 0) { [Environment]::NewLine } else { '' }
            $updated = $existing + $sep + $tomlSnippet.TrimEnd() + [Environment]::NewLine
        }
        Write-Utf8File $codexCfg $updated
        Write-Output "[OK] Codex MCP config written -> $codexCfg"
    } else {
        Write-Output $tomlSnippet
    }
}

function Show-Claude {
    Write-Output '=== Claude Code ==='
    Write-Output (Rewrite-DryRunPath ((& $McpPath --print-config claude @extraFlags) -join [Environment]::NewLine))
}

switch ($Target) {
    'antigravity' { Install-Antigravity }
    'gemini' { Install-GeminiCli }
    'dsh' { Show-Dsh }
    'codex' { Show-Codex }
    'claude' { Show-Claude }
    'all' {
        Install-Antigravity
        Install-GeminiCli
        Show-Dsh
        Show-Codex
        Show-Claude
    }
}
