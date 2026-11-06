# Construit l'installeur Windows de PlaylistFetcher (Tauri + API .NET en sidecar).
# Prérequis : .NET 10 SDK, Node.js, Rust (rustup), Build Tools C++ de Visual Studio.
# Usage : .\build-desktop.ps1   →   installeur dans src\desktop\src-tauri\target\release\bundle\nsis\

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

function Step([string] $label, [scriptblock] $action) {
    Write-Host "`n== $label" -ForegroundColor Yellow
    $global:LASTEXITCODE = 0
    & $action
    if ($LASTEXITCODE -ne 0) { throw "Échec : $label (code $LASTEXITCODE)" }
}

# 0. yt-dlp et ffmpeg, embarqués dans l'installeur (téléchargés une fois, puis réutilisés)
$tools = "$root\artifacts\tools"
New-Item -ItemType Directory -Force $tools | Out-Null
if (-not (Test-Path "$tools\yt-dlp.exe")) {
    Step 'Téléchargement de yt-dlp' {
        Invoke-WebRequest 'https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe' -OutFile "$tools\yt-dlp.exe"
    }
}
if (-not (Test-Path "$tools\ffmpeg.exe")) {
    Step 'Téléchargement de ffmpeg' {
        $zip = "$env:TEMP\ffmpeg-release-essentials.zip"
        Invoke-WebRequest 'https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip' -OutFile $zip
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $archive = [IO.Compression.ZipFile]::OpenRead($zip)
        try {
            $entry = $archive.Entries | Where-Object { $_.FullName -like '*/bin/ffmpeg.exe' } | Select-Object -First 1
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, "$tools\ffmpeg.exe", $true)
        } finally { $archive.Dispose(); Remove-Item $zip -ErrorAction SilentlyContinue }
        $global:LASTEXITCODE = 0
    }
}

# 1. Front Angular → src\PlaylistFetcher.Api\wwwroot (livré comme ressource Tauri)
Step 'Build Angular' {
    Push-Location "$root\src\web"
    try { npm run build } finally { Pop-Location }
}

# 2. API autonome en un seul fichier (runtime .NET et DLL natives SQLite inclus)
$publish = "$root\artifacts\api"
Step 'Publication de l''API' {
    dotnet publish "$root\src\PlaylistFetcher.Api" -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $publish -nologo
}

# 3. Sidecar : Tauri attend le nom suffixé de la cible Rust (ex. -x86_64-pc-windows-msvc)
Step 'Copie du sidecar' {
    $triple = (rustc --print host-tuple).Trim()
    $binaries = "$root\src\desktop\src-tauri\binaries"
    New-Item -ItemType Directory -Force $binaries | Out-Null
    Copy-Item "$publish\PlaylistFetcher.Api.exe" "$binaries\PlaylistFetcher.Api-$triple.exe" -Force
}

# 4. Application Tauri et installeur NSIS
Step 'Build Tauri' {
    Push-Location "$root\src\desktop"
    try {
        npm install --no-fund --no-audit
        if ($LASTEXITCODE -eq 0) { npx tauri build }
    } finally { Pop-Location }
}

$installer = Get-ChildItem "$root\src\desktop\src-tauri\target\release\bundle\nsis\*.exe" | Sort-Object LastWriteTime | Select-Object -Last 1
Write-Host "`nInstalleur : $($installer.FullName)" -ForegroundColor Green
