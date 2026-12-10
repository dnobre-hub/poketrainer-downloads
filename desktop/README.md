# POKETRAINER — código público para PC

Fontes da edição pública **2.1.2**, com o hub Windows Forms/WebView2 e a interface React. O código próprio é distribuído sob a [licença MIT](../LICENSE). Veja também [materiais de terceiros](../THIRD_PARTY.md) e [histórico de versões](../CHANGELOG.md).

Esta árvore contém apenas a edição pública. Auto Sniper, o painel Prey da edição pessoal, ferramentas de emissão de licenças, servidor e dados de contas não estão incluídos. A barra de ações por conta, votação interna, bônus, catálogo automático de parceiros, novas configurações e a extensão opcional BetterTTV estão incluídos. Cada pessoa entra com suas próprias contas; nenhum login acompanha o código.

## Abrir no VS Code

Clone este repositório e abra `PokeTrainer.code-workspace`, na raiz. A pasta `desktop/` será a pasta do projeto. A tarefa padrão de compilação instala as dependências JavaScript e gera uma pasta de release nova.

## Requisitos de compilação

- Windows 10 ou 11, de 64 bits.
- SDK do .NET 10.
- Node.js compatível com o Vite 8, por exemplo Node.js 22.12 ou superior, com npm.
- Microsoft Edge WebView2 Runtime para executar o aplicativo.
- Internet para restaurar os pacotes NuGet/npm e usar os serviços do jogo e das lives.

## Compilar pelo terminal

No PowerShell, dentro de `desktop/`:

```powershell
npm.cmd --prefix frontend ci
.\PUBLICAR_POKETRAINER.ps1 -ReleaseFolder "$PWD\release-publica-local" -VersionOverride 2.1.2
.\scripts\VALIDAR_RELEASE.ps1 -ReleaseFolder "$PWD\release-publica-local"
```

O publicador exige uma pasta de destino nova e vazia. Para repetir, escolha outro nome. O resultado inclui o runtime .NET, a interface em `ui/` e a configuração pública dos serviços. Ele não copia perfis do Windows nem credenciais.

Execute `release-publica-local/POKETRAINER.exe`. O executável e o nome exibido são **POKETRAINER**. Feche uma instância anterior antes de executar outra.

Para desenvolver apenas a interface, execute `npm.cmd --prefix frontend run dev`. O navegador mostra uma prévia; abrir contas reais exige o aplicativo Windows.

## Gerar o instalador

Instale o Inno Setup 7. Obtenha o bootstrapper Evergreen do WebView2 pela [página oficial da Microsoft](https://developer.microsoft.com/microsoft-edge/webview2/) e salve-o como `installer/prerequisites/MicrosoftEdgeWebview2Setup.exe`. Esse binário Microsoft é uma dependência externa e não é distribuído nos fontes.

Execute no PowerShell:

```powershell
.\installer\PREPARAR_E_CRIAR_SETUP.ps1 -Version 2.1.2
```

O resultado fica em `installer/Output/POKETRAINER_Setup.exe`. O script valida a assinatura Microsoft do pré-requisito antes de usá-lo. A geração do setup não assina o aplicativo com um certificado próprio.

## Estrutura

- `*.cs`: cliente Windows, contas, WebView2, lives e integrações públicas.
- `frontend/src/`: componentes React e cálculos da interface.
- `streaming/`, `hunt/`, `market/`, `session/` e `display/`: scripts integrados ao cliente.
- `installer/`: definição do instalador PokeTrainer e imagens da instalação.
- `online-services.json`: endereços HTTPS públicos; não contém tokens nem segredos de servidor.
- `source-manifest.json`: inventário SHA256 dos arquivos de implementação exportados, versão técnica e revisão dos fontes.

A configuração de compilação fixa a edição pública. Os recursos privados foram retirados dos próprios fontes, e não apenas escondidos na interface. Os serviços remotos têm implementação separada; publicar este cliente não publica credenciais administrativas desses serviços.
