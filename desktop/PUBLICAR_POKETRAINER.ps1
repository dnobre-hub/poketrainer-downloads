param(
    [string]$ProjectRoot = $PSScriptRoot,
    [string]$ReleaseFolder = (Join-Path $PSScriptRoot 'release-online'),
    [ValidatePattern('^\d+\.\d+\.\d+$')][string]$VersionOverride
)

$ErrorActionPreference = 'Stop'
$mainProject = Join-Path $ProjectRoot 'POKETRAINER.csproj'
$frontendFolder = Join-Path $ProjectRoot 'frontend'
$frontendDist = Join-Path $frontendFolder 'dist'

if (!(Test-Path -LiteralPath $mainProject)) { throw "Projeto principal ausente: $mainProject" }
if (!(Test-Path -LiteralPath (Join-Path $frontendFolder 'package.json'))) {
    throw "Frontend ausente: $frontendFolder"
}
if (!(Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'dotnet nao encontrado no PATH.' }
if (!(Get-Command npm.cmd -ErrorAction SilentlyContinue)) { throw 'npm.cmd nao encontrado no PATH.' }

# Permite preparar uma pasta nova enquanto uma versao anterior esta em uso.
$outputPrefix = [IO.Path]::GetFullPath($ReleaseFolder).TrimEnd('\') + '\'
$buildPrefix = [IO.Path]::GetFullPath((Join-Path $ProjectRoot 'bin')).TrimEnd('\') + '\'
$running = Get-Process -Name 'SUPER_POKEIDLE','POKETRAINER','POKETRAINER','GPokefarm.Api' -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -and ($_.Path.StartsWith($outputPrefix, [StringComparison]::OrdinalIgnoreCase) -or
        $_.Path.StartsWith($buildPrefix, [StringComparison]::OrdinalIgnoreCase)) }
if ($running) {
    throw 'Feche o aplicativo executado na pasta de destino ou bin antes de publicar.'
}

# Exige destino novo para nao reaproveitar backend, licencas ou arquivos antigos.
if ((Test-Path -LiteralPath $ReleaseFolder) -and
    (Get-ChildItem -LiteralPath $ReleaseFolder -Force | Select-Object -First 1)) {
    throw 'Escolha uma pasta ReleaseFolder nova e vazia. O publicador nao apaga versoes antigas.'
}

Write-Host '1/4 - Compilando o frontend React...' -ForegroundColor Cyan
Push-Location $frontendFolder
$previousAppVersion=$env:VITE_APP_VERSION
$previousPublicDistribution=$env:VITE_PUBLIC_DISTRIBUTION
try {
    $env:VITE_PUBLIC_DISTRIBUTION='true'
    if($VersionOverride){$env:VITE_APP_VERSION=$VersionOverride}
    $nativeErrorPreference=$ErrorActionPreference
    try{$ErrorActionPreference='Continue';& npm.cmd run build;$frontendExit=$LASTEXITCODE}
    finally{$ErrorActionPreference=$nativeErrorPreference}
    if ($frontendExit -ne 0) { throw 'Falhou npm run build.' }
}
finally { $env:VITE_APP_VERSION=$previousAppVersion;$env:VITE_PUBLIC_DISTRIBUTION=$previousPublicDistribution;Pop-Location }
if (!(Test-Path -LiteralPath (Join-Path $frontendDist 'index.html'))) {
    throw "Frontend compilado sem index.html: $frontendDist"
}

Write-Host '2/4 - Publicando o POKETRAINER.exe...' -ForegroundColor Cyan
New-Item -ItemType Directory -Path $ReleaseFolder -Force | Out-Null
$publishArguments=@('publish',$mainProject,'-c','Release','-r','win-x64','--self-contained','true','-p:PublishTrimmed=false','-p:PublicDistribution=true','-o',$ReleaseFolder)
if($VersionOverride){$publishArguments+=('-p:Version='+$VersionOverride);$publishArguments+=('-p:FileVersion='+$VersionOverride+'.0')}
& dotnet @publishArguments
if ($LASTEXITCODE -ne 0) { throw 'Falhou a publicacao do aplicativo principal.' }
$mainExe = Join-Path $ReleaseFolder 'POKETRAINER.exe'
if (!(Test-Path -LiteralPath $mainExe)) {
    throw "O executavel $mainExe nao foi gerado. Confira AssemblyName no POKETRAINER.csproj."
}

Write-Host '3/4 - Preparando cliente publico sem ativacao...' -ForegroundColor Cyan
Copy-Item -LiteralPath (Join-Path $ProjectRoot 'online-services.json') -Destination $ReleaseFolder -Force

Write-Host '4/4 - Copiando a interface React...' -ForegroundColor Cyan
$uiOut = Join-Path $ReleaseFolder 'ui'
New-Item -ItemType Directory -Path $uiOut -Force | Out-Null
Get-ChildItem -LiteralPath $frontendDist -Force | Copy-Item -Destination $uiOut -Recurse -Force
if (!(Test-Path -LiteralPath (Join-Path $uiOut 'index.html'))) { throw 'Falha ao copiar a interface ui/index.html.' }

Write-Host ''
Write-Host 'PUBLICACAO GERADA COM SUCESSO:' -ForegroundColor Green
Write-Host $mainExe
Write-Host 'Arquivos essenciais:'
Write-Host ('  ' + (Join-Path $ReleaseFolder 'ui\index.html'))
Write-Host ('  ' + (Join-Path $ReleaseFolder 'online-services.json'))
Write-Host ''
Write-Warning 'Credenciais da Twitch/Kick NAO sao incluidas. Nao distribua ClientSecret nem user-secrets no instalador.'
Write-Host 'O cliente consulta HTTPS diretamente e nao inicia API local.'
