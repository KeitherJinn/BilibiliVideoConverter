#requires -Version 7.0
[CmdletBinding()]
param([switch] $Test, [switch] $FullTest, [switch] $ToolsOnly)
$ErrorActionPreference = 'Stop'
if ($ToolsOnly -and ($Test -or $FullTest)) { throw 'Use -ToolsOnly without -Test or -FullTest.' }
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
Push-Location -LiteralPath $root
try {
    $engine = Join-Path $root 'tools'
    $work = Join-Path $root 'work'
    $dist = Join-Path $root 'dist'
    foreach ($dir in @($engine,$work,$dist)) { [IO.Directory]::CreateDirectory($dir) | Out-Null }
    $hashes = @{
        'ffmpeg.exe'  = 'ED8F66CB877087A96F5BBB40A2944F0E764F2AD8870D5CB647360D912E62BC07'
        'ffprobe.exe' = 'DF0199F606FAA88E9AD192732A7C3987ACFB647663534C297772E17730611A08'
        'LICENSE'     = '8CEB4B9EE5ADEDDE47B31E975C1D90C73AD27B6B165A1DCD80C7C545EB65B903'
        'README.txt'  = '693A04EB542211FCEB84169B073578311C0FED751D716FF90806E0818C71E780'
    }
    function Assert-BvcHash([string]$Path,[string]$Expected) {
        if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Expected) {
            throw "Unexpected checksum for $Path. Check the source package."
        }
    }
    $missing = $hashes.Keys | Where-Object { -not (Test-Path -LiteralPath (Join-Path $engine $_) -PathType Leaf) }
    if ($missing) {
        $archive = Join-Path $work 'ffmpeg.7z'
        $url = 'https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.7z'
        if (-not (Test-Path -LiteralPath $archive)) {
            curl.exe -fLsS --retry 2 --connect-timeout 20 --max-time 600 $url -o $archive
            if ($LASTEXITCODE) {throw 'Could not fetch FFmpeg from the release mirror.'}
        }
        Assert-BvcHash $archive '835b9a733445ba7a56a37a26cf7bde84e2f3ce7da2a8ec984276bb2abb1b922c'
        $temp = Join-Path $work ('engine-' + [Guid]::NewGuid().ToString('N'))
        [IO.Directory]::CreateDirectory($temp) | Out-Null
        tar.exe -xf $archive -C $temp
        if ($LASTEXITCODE) {throw 'tar.exe could not unpack the 7z archive. Use the Windows 11 version of tar.'}
        $source = Join-Path $temp 'ffmpeg-9.1-essentials_build'
        foreach ($name in $missing) {
            $file = if ($name.EndsWith('.exe')) {Join-Path "$source\bin" $name} else {Join-Path $source $name}
            Assert-BvcHash $file $hashes[$name]
            Copy-Item -LiteralPath $file -Destination $engine
        }
        $resolvedTemp = (Resolve-Path -LiteralPath $temp).Path
        if ([IO.Path]::GetDirectoryName($resolvedTemp) -eq $work -and [IO.Path]::GetFileName($resolvedTemp) -match '^engine-[a-f0-9]{32}$') {
            Remove-Item -LiteralPath $resolvedTemp -Recurse -Force
        }
    }
    foreach ($name in $hashes.Keys) { Assert-BvcHash (Join-Path $engine $name) $hashes[$name] }
    if ($ToolsOnly) {
        Write-Host "FFmpeg and FFprobe verified in $engine"
        return
    }
    dotnet build 'BilibiliVideoConverter.slnx' -c Release
    if ($LASTEXITCODE) {throw 'Build failed.'}
    if ($Test -or $FullTest) {
        $modes = if ($FullTest) { @('--all-abr','--lossless','--formats','--sample-rates','--large','--upgrade') } else { @('--basic','--lossless','--upgrade') }
        foreach ($mode in $modes) {
            dotnet run --no-build -c Release --project tests\BilibiliVideoConverter.Tests -- $mode
            if ($LASTEXITCODE) {throw "Tests failed for $mode"}
        }
    }
    dotnet publish src\BilibiliVideoConverter -c Release -r win-x64 --self-contained true -o $dist -p:DebugType=None -p:DebugSymbols=false
    if ($LASTEXITCODE) {throw 'Publish failed.'}
    $exe = Join-Path $dist 'BilibiliVideoConverter.exe'
    Get-FileHash -LiteralPath $exe -Algorithm SHA256 | Format-List Path,Hash
} finally { Pop-Location }
