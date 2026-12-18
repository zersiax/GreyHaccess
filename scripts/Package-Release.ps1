#requires -Version 7.4
<#
.SYNOPSIS
    Builds GreyHaccess and creates the release archives.

.DESCRIPTION
    Builds the mod in Release mode without installing it, then writes two archives to the output folder:

    - GreyHaccess-v<Version>.zip, to extract into the Grey Hack folder by hand.
    - GreyHaccess-v<Version>-amm.zip, for the Amethyst mod manager. Its manifest installs MelonLoader 0.7.3 when it is missing.

    Entries are sorted and carry a fixed timestamp, so the same build produces byte-identical archives.

.PARAMETER Version
    The release version. It must match <Version> in GreyHaccess.csproj and the MelonInfo attribute in Main.cs.

.PARAMETER GameDir
    The Grey Hack folder with MelonLoader installed. Defaults to the Steam location set in GreyHaccess.csproj.

.PARAMETER PrismDir
    The extracted Prism 0.17.3 Windows x64 release. See docs\Prism.md.

.EXAMPLE
    pwsh -File .\scripts\Package-Release.ps1 -Version 1.3.0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Version,
    [string] $GameDir,
    [string] $PrismDir,
    [string] $OutputDir = (Join-Path (Split-Path -Parent $PSScriptRoot) 'dist')
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

# MelonLoader release that the mod manager installs. The archive hash is checked before extraction.
$melonLoaderUrl = 'https://github.com/LavaGang/MelonLoader/releases/download/v0.7.3/MelonLoader.x64.zip'
$melonLoaderSha256 = '5b2b2f3d1cd42b59ec886c5bdc2663edae87a0097a4f4a8f58c0965a99dda416'

$projectVersion = ([xml](Get-Content -LiteralPath "$root\GreyHaccess.csproj" -Raw)).Project.PropertyGroup.Version |
    Where-Object { $_ } | Select-Object -First 1
$melonInfo = Select-String -LiteralPath "$root\Main.cs" -Pattern 'MelonInfo\(typeof\(GreyHaccess\.Main\), "GreyHaccess", "([^"]+)"'
$melonVersion = if ($melonInfo) { $melonInfo.Matches[0].Groups[1].Value }
if ($projectVersion -ne $Version -or $melonVersion -ne $Version) {
    throw "Version $Version does not match GreyHaccess.csproj ($projectVersion) and Main.cs ($melonVersion)."
}

$buildArgs = @('build', "$root\GreyHaccess.csproj", '-c', 'Release', '-p:DeployMod=false', '-nologo', '-v:q')
if ($GameDir) { $buildArgs += "-p:GameDir=$GameDir" }
if ($PrismDir) { $buildArgs += "-p:PrismDir=$PrismDir" }
dotnet @buildArgs
if ($LASTEXITCODE) { throw 'The build failed.' }

$bin = Join-Path $root 'bin\Release\net472'
$prismNotices = Join-Path $bin 'GreyHaccess\Prism'
if (!(Test-Path -LiteralPath $prismNotices)) { throw "The build did not stage the Prism notices in $prismNotices." }

# Archive path -> source file. The same layout goes into both archives.
$files = [ordered]@{
    'Mods/GreyHaccess.dll'  = Join-Path $bin 'GreyHaccess.dll'
    'prism.dll'             = Join-Path $bin 'prism.dll'
    'GreyHaccess/README.md' = Join-Path $root 'README.md'
    'GreyHaccess/LICENSE'   = Join-Path $root 'LICENSE'
}
foreach ($file in Get-ChildItem -LiteralPath $prismNotices -Recurse -File) {
    $relative = [IO.Path]::GetRelativePath($prismNotices, $file.FullName).Replace('\', '/')
    $files["GreyHaccess/Prism/$relative"] = $file.FullName
}

$manifest = [ordered]@{
    gameId          = 'grey-hack'
    pluginId        = 'zersiax'
    modVersion      = $Version
    targetPlatform  = $null
    protonLaunch    = $null
    xivLauncher     = $null
    installActions  = @(
        [ordered]@{ type = 'copyFolder'; sourceDir = 'GreyHaccess'; targetDir = 'GreyHaccess' },
        [ordered]@{ type = 'copyFolder'; sourceDir = 'Mods'; targetDir = 'Mods' },
        [ordered]@{ type = 'copyFile'; source = 'prism.dll'; target = 'prism.dll' }
    )
    dependencies    = @(
        [ordered]@{
            id               = 'melonloader'
            type             = 'framework'
            targetPlatforms  = @('windows')
            minVersion       = '0.7.3'
            check            = [ordered]@{ registryKey = $null; registryValue = $null; registryHive = $null; registryView = $null; filePath = 'version.dll' }
            fix              = [ordered]@{
                downloadUrl = $melonLoaderUrl
                bundledPath = $null
                autoInstall = [ordered]@{ kind = 'extractZip'; targetDir = '.'; blocklist = @(); sha256 = $melonLoaderSha256 }
                xlm         = $null
            }
            required         = $true
            isGameInstaller  = $false
            versionDiscovery = $null
        }
    )
    verify          = @()
    preInstall      = $null
    postInstall     = $null
    postUninstall   = $null
}
$manifestBytes = [Text.UTF8Encoding]::new($false).GetBytes(($manifest | ConvertTo-Json -Depth 10) + "`n")

function New-ReleaseZip {
    param([string] $Destination, [System.Collections.IDictionary] $Entries)
    $fixedTime = [DateTimeOffset]::new(2026, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
    [string[]] $names = @($Entries.Keys)
    [Array]::Sort($names, [StringComparer]::Ordinal)
    if (Test-Path -LiteralPath $Destination) { Remove-Item -LiteralPath $Destination }
    $stream = [IO.File]::Open($Destination, [IO.FileMode]::CreateNew)
    try {
        $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($name in $names) {
                $source = $Entries[$name]
                $bytes = if ($source -is [byte[]]) { $source } else { [IO.File]::ReadAllBytes($source) }
                $entry = $zip.CreateEntry($name, [IO.Compression.CompressionLevel]::Optimal)
                $entry.LastWriteTime = $fixedTime
                $output = $entry.Open()
                try { $output.Write($bytes, 0, $bytes.Length) } finally { $output.Dispose() }
            }
        }
        finally { $zip.Dispose() }
    }
    finally { $stream.Dispose() }
}

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$manual = Join-Path $OutputDir "GreyHaccess-v$Version.zip"
$managed = Join-Path $OutputDir "GreyHaccess-v$Version-amm.zip"

New-ReleaseZip -Destination $manual -Entries $files

$managedEntries = [ordered]@{ 'manifest.json' = $manifestBytes }
foreach ($name in $files.Keys) { $managedEntries["files/$name"] = $files[$name] }
New-ReleaseZip -Destination $managed -Entries $managedEntries

$sums = foreach ($archive in $manual, $managed) {
    '{0}  {1}' -f (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant(), (Split-Path -Leaf $archive)
}
$sums | Set-Content -LiteralPath (Join-Path $OutputDir "GreyHaccess-v$Version-SHA256SUMS.txt") -Encoding utf8NoBOM
$sums
'GreyHaccess.dll  ' + (Get-FileHash -LiteralPath $files['Mods/GreyHaccess.dll'] -Algorithm SHA256).Hash.ToLowerInvariant()
