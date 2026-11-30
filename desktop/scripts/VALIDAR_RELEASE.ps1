param([Parameter(Mandatory=$true)][string]$ReleaseFolder)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath($ReleaseFolder)
foreach($name in @('SUPER_POKEIDLE.exe','SUPER_POKEIDLE.dll','SUPER_POKEIDLE.runtimeconfig.json','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','online-services.json','ui\index.html')) {
    if(!(Test-Path -LiteralPath (Join-Path $root $name) -PathType Leaf)){throw "Arquivo essencial ausente: $name"}
}
$forbidden=Get-ChildItem -LiteralPath $root -File -Recurse | Where-Object {
    $_.Name -match '^(license\.spk|issued\.csv|issuer_private\.pem|user-secrets\.json|secrets\.json|\.env(?:\..*)?)$' -or
    $_.Extension -in '.pem','.key','.pfx','.p12' -or ($_.Name -like '*License_Manager*' -or $_.Name -eq 'spk-activation-helper.exe') -or $_.Name -like 'appsettings*' -or
    $_.FullName -match '\\(backend|UIProfile|WebView2|AccountProfiles|EBWebView)\\'
}
if($forbidden){throw 'A release contem dados pessoais, configuracao de servidor ou componente administrativo. Pacote bloqueado.'}
$config=Get-Content -LiteralPath (Join-Path $root 'online-services.json') -Raw | ConvertFrom-Json
if(@($config.PSObject.Properties.Name | Where-Object {$_ -notin @('TwitchBaseUrl','KickBaseUrl','UpdateManifestUrl')}).Count -gt 0){throw 'Configuracao online contem campos extras nao permitidos no cliente.'}
if($config.UpdateManifestUrl){
    $updateUri=$null
    if(![Uri]::TryCreate($config.UpdateManifestUrl,[UriKind]::Absolute,[ref]$updateUri) -or $updateUri.Scheme -ne 'https' -or $updateUri.IsLoopback -or $updateUri.UserInfo -or $updateUri.Fragment){throw 'Canal de atualizacao invalido.'}
}
foreach($platform in @('Twitch','Kick')) {
    $uri=$null
    if(![Uri]::TryCreate($config.($platform+'BaseUrl'),[UriKind]::Absolute,[ref]$uri) -or $uri.Scheme -ne 'https' -or $uri.IsLoopback -or $uri.UserInfo -or $uri.Query -or $uri.Fragment){throw "URL online invalida: $platform"}
}
$html=Get-Content -LiteralPath (Join-Path $root 'ui\index.html') -Raw
foreach($match in [regex]::Matches($html,'(?:src|href)="(\./assets/[^"?#]+)"')) {
    if(!(Test-Path -LiteralPath (Join-Path $root ('ui\'+$match.Groups[1].Value.Substring(2))))){throw 'Asset referenciado no index.html ausente.'}
}
if(!(Get-ChildItem -LiteralPath (Join-Path $root 'ui\assets') -Filter 'simulation.worker-*.js')){throw 'Worker da hunt ausente.'}
Write-Host 'PASS: cliente publico, assets, worker, HTTPS remoto e ausencia de dados privados/servidor.' -ForegroundColor Green
