[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $PublishDirectory,
    [Parameter(Mandatory)] [string] $OutputDirectory
)

$ErrorActionPreference = 'Stop'

if (-not $Version.StartsWith('v', [StringComparison]::Ordinal) -or
    $Version.IndexOfAny([IO.Path]::GetInvalidFileNameChars()) -ge 0) {
    throw "无法用此版本号命名 Windows 压缩包：$Version"
}

$publishPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($PublishDirectory)
$outputPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
$archivePath = Join-Path $outputPath "NeteaseLyric-$Version-win-x64.zip"
$repositoryRoot = Join-Path $PSScriptRoot '../..'
$project = Join-Path $repositoryRoot 'NeteaseLyric/NeteaseLyric.csproj'

if (Test-Path -LiteralPath $archivePath) {
    throw "压缩包已存在：$archivePath"
}

if ((Test-Path -LiteralPath $publishPath) -and (Get-ChildItem -LiteralPath $publishPath -Force | Select-Object -First 1)) {
    throw "请选择一个空的发布暂存目录：$publishPath"
}

dotnet publish $project -c Release -r win-x64 --self-contained false -o $publishPath | Out-Host
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish 失败，退出码 $LASTEXITCODE"
}

Copy-Item -LiteralPath (Join-Path $repositoryRoot 'LICENSE') -Destination $publishPath
$requiredFiles = @(
    'NeteaseLyric.exe'
    'NeteaseLyric.dll'
    'NeteaseLyric.runtimeconfig.json'
    'NeteaseLyric.deps.json'
    'Assets/tray-light.ico'
    'Assets/tray-dark.ico'
)
foreach ($file in $requiredFiles) {
    if (-not (Test-Path -LiteralPath (Join-Path $publishPath $file) -PathType Leaf)) {
        throw "发布目录缺少 $file"
    }
}

[void] [IO.Directory]::CreateDirectory($outputPath)
[IO.Compression.ZipFile]::CreateFromDirectory($publishPath, $archivePath)
Write-Output $archivePath
