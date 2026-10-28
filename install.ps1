# SABO QoL for Risk of Rain 2 - one line installer (sabo.gg). Windows PowerShell 5.1, ASCII only.
#   irm https://raw.githubusercontent.com/resetbtc/sabo-ror2-qol/main/install.ps1 | iex
# Finds the game in Steam, installs BepInExPack + RoR2BepInExPack from Thunderstore and SaboQoL from the latest
# GitHub release. Run it again to update. Close the game first.
param(
    [string]$GamePath = '',      # the folder with "Risk of Rain 2.exe" (found in Steam if empty)
    [string]$ModZip = ''         # a local SaboQoL zip instead of the GitHub release (for testing)
)
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$Repo = 'resetbtc/sabo-ror2-qol'

function Find-Game {
    $steam = $null
    foreach ($k in 'HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam') {
        try { $p = Get-ItemProperty -Path $k -ErrorAction Stop } catch { continue }
        if ($p.SteamPath) { $steam = $p.SteamPath; break }
        if ($p.InstallPath) { $steam = $p.InstallPath; break }
    }
    $libs = @()
    if ($steam) {
        $libs += $steam
        $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
        if (Test-Path $vdf) {
            foreach ($m in [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"')) {
                $libs += $m.Groups[1].Value -replace '\\\\', '\'
            }
        }
    }
    foreach ($l in $libs) {
        $g = Join-Path $l 'steamapps\common\Risk of Rain 2'
        if (Test-Path (Join-Path $g 'Risk of Rain 2.exe')) { return $g }
    }
    return $null
}

function Get-Thunderstore($ns, $name, $tmp) {
    $info = Invoke-RestMethod "https://thunderstore.io/api/experimental/package/$ns/$name/"
    $zip = Join-Path $tmp "$name.zip"
    Write-Host "  - $ns-$name $($info.latest.version_number)"
    Invoke-WebRequest -UseBasicParsing $info.latest.download_url -OutFile $zip
    $dir = Join-Path $tmp $name
    Expand-Archive $zip $dir -Force
    return $dir
}

Write-Host ''
Write-Host 'SABO QoL for Risk of Rain 2 (sabo.gg)' -ForegroundColor Cyan
if (-not $GamePath) { $GamePath = Find-Game }
if (-not $GamePath -or -not (Test-Path (Join-Path $GamePath 'Risk of Rain 2.exe'))) {
    throw 'Risk of Rain 2 not found. Run again with: & ([scriptblock]::Create((irm https://raw.githubusercontent.com/resetbtc/sabo-ror2-qol/main/install.ps1))) -GamePath "D:\path\to\Risk of Rain 2"'
}
$exe = (Resolve-Path (Join-Path $GamePath 'Risk of Rain 2.exe')).Path
if (Get-Process -Name 'Risk of Rain 2' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }) {
    throw 'Close Risk of Rain 2 first, then run this again.'
}
Write-Host "  game: $GamePath"

$tmp = Join-Path $env:TEMP ('sabo-qol-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try {
    # 1. BepInEx (the mod loader)
    $bep = Get-Thunderstore 'bbepis' 'BepInExPack' $tmp
    Copy-Item -Path (Join-Path $bep 'BepInExPack\*') -Destination $GamePath -Recurse -Force
    # 2. RoR2BepInExPack (game fixes every mod needs; brings the Newtonsoft.Json that the game no longer ships)
    #    It goes in plugins\RiskofThunder-RoR2BepInExPack (the r2modman name): the BepInExPack preloader deletes
    #    plugins\RoR2BepInExPack on every start, and Newtonsoft.Json goes with it (SaboQoL then fails to load).
    $r2 = Get-Thunderstore 'RiskofThunder' 'RoR2BepInExPack' $tmp
    $old = Join-Path $GamePath 'BepInEx\plugins\RoR2BepInExPack'   # where 1.0.0/1.0.1 put it
    if (Test-Path $old) { Remove-Item -Recurse -Force $old }
    $dst = Join-Path $GamePath 'BepInEx\plugins\RiskofThunder-RoR2BepInExPack'
    New-Item -ItemType Directory -Path $dst -Force | Out-Null
    Copy-Item -Path (Join-Path $r2 'plugins\RoR2BepInExPack\*') -Destination $dst -Recurse -Force
    # 3. SaboQoL
    if (-not $ModZip) {
        $rel = Invoke-RestMethod "https://api.github.com/repos/$Repo/releases/latest" -Headers @{ 'User-Agent' = 'sabo-qol-install' }
        $asset = $rel.assets | Where-Object { $_.name -like '*.zip' } | Select-Object -First 1
        if (-not $asset) { throw 'No zip in the latest GitHub release.' }
        Write-Host "  - SaboQoL $($rel.tag_name)"
        $ModZip = Join-Path $tmp 'SaboQoL.zip'
        Invoke-WebRequest -UseBasicParsing $asset.browser_download_url -OutFile $ModZip
    } else { Write-Host "  - SaboQoL (local zip)" }
    $mod = Join-Path $tmp 'SaboQoL'
    Expand-Archive $ModZip $mod -Force
    $dst = Join-Path $GamePath 'BepInEx\plugins\SaboQoL'
    New-Item -ItemType Directory -Path $dst -Force | Out-Null
    Copy-Item -Path (Join-Path $mod 'plugins\SaboQoL\*') -Destination $dst -Recurse -Force
} finally {
    Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
}
Write-Host ''
Write-Host 'Done. Start Risk of Rain 2 and open Settings > SABO.GG.' -ForegroundColor Green
Write-Host 'To remove: delete BepInEx\plugins\SaboQoL in the game folder.'
