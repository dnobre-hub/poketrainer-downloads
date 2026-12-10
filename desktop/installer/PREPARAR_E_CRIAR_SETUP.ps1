param(
    [string]$ProjectRoot=(Split-Path -Parent $PSScriptRoot),
    [string]$ReleaseFolder,
    [ValidatePattern('^2\.\d+\.\d+$')][string]$Version='2.1.2'
)
$ErrorActionPreference='Stop'
if(!$ReleaseFolder){$ReleaseFolder=Join-Path $ProjectRoot ('release-publico-poketrainer-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))}
$installerRoot=Join-Path $ProjectRoot 'installer'
$script=Join-Path $installerRoot 'POKETRAINER_Setup.iss'
foreach($file in @('POKETRAINER.ico','installer/POKETRAINER_Setup.iss','installer/assets/poketrainer-wizard.png','installer/assets/poketrainer-small.png')){
    if(!(Test-Path -LiteralPath (Join-Path $ProjectRoot $file))){throw ('Recurso POKETRAINER ausente: '+$file)}
}
$candidates=@("$env:LOCALAPPDATA/Programs/Inno Setup 7/ISCC.exe","${env:ProgramFiles(x86)}/Inno Setup 7/ISCC.exe","${env:ProgramFiles}/Inno Setup 7/ISCC.exe")
$iscc=$candidates|Where-Object {Test-Path -LiteralPath $_}|Select-Object -First 1
if(!$iscc){throw 'Inno Setup 7 nao encontrado.'}
$prerequisite=Join-Path $installerRoot 'prerequisites/MicrosoftEdgeWebview2Setup.exe'
if(!(Test-Path -LiteralPath $prerequisite)){throw 'Obtenha o bootstrapper oficial WebView2 da Microsoft e salve em installer/prerequisites/MicrosoftEdgeWebview2Setup.exe.'}
$signature=Get-AuthenticodeSignature -FilePath $prerequisite
if($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation'){throw 'O bootstrapper precisa ter assinatura Microsoft valida.'}
& (Join-Path $ProjectRoot 'PUBLICAR_POKETRAINER.ps1') -ProjectRoot $ProjectRoot -ReleaseFolder $ReleaseFolder -VersionOverride $Version
& (Join-Path $ProjectRoot 'scripts/VALIDAR_RELEASE.ps1') -ReleaseFolder $ReleaseFolder
& $iscc ('/DReleaseDir='+[IO.Path]::GetFullPath($ReleaseFolder)) ('/DMyAppVersion='+$Version) $script
if($LASTEXITCODE -ne 0){throw 'Falha ao compilar o instalador POKETRAINER.'}
$setup=Join-Path $installerRoot 'Output/POKETRAINER_Setup.exe'
if(!(Test-Path -LiteralPath $setup)){throw 'Instalador POKETRAINER ausente.'}
Write-Output ('Instalador publico POKETRAINER: '+$setup)
Get-FileHash -LiteralPath $setup -Algorithm SHA256
