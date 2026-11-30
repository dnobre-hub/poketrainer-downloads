# Código e materiais de terceiros

A licença MIT na raiz cobre o código próprio do PokeTrainer e desta página. Ela não transfere direitos sobre marcas, Pokémon, ilustrações do jogo, recursos de terceiros ou dependências externas.

- Pokémon, nomes e ilustrações: direitos de Nintendo, Creatures Inc., GAME FREAK e respectivos titulares. Este projeto de fã é independente. As ilustrações da página têm a origem documentada em [assets/pokemon/CREDITS.md](assets/pokemon/CREDITS.md).
- Imagens e ícones do jogo presentes na interface e nos prints: pertencem aos respectivos titulares e não são relicenciados pela licença MIT do projeto. As prévias usam dados de demonstração.
- .NET e Windows Forms: projetos Microsoft, com suas próprias licenças. Windows é uma plataforma externa.
- Microsoft Edge WebView2: pacote NuGet e runtime Microsoft, sujeitos aos próprios termos. O instalador do runtime não faz parte dos fontes deste repositório.
- React e React DOM, Vite, dnd-kit e qrcode: dependências externas, com licenças fornecidas nos respectivos pacotes.
- Lucide: ícones distribuídos sob a licença ISC do projeto Lucide.
- Oxanium, usada nos títulos da página: Copyright 2019 The Oxanium Project Authors, sob SIL Open Font License 1.1. Os arquivos de fonte são servidos localmente; a licença está em `assets/fonts/Oxanium-OFL.txt`.
- Lilita One, usada na apresentação atual da página: fonte disponibilizada pelo Google Fonts sob SIL Open Font License 1.1. O arquivo é servido localmente; os créditos e a licença completa estão em `assets/fonts/Lilita-One-OFL.txt`.
- Inno Setup: ferramenta externa para gerar o instalador, com sua própria licença.

As versões exatas das dependências JavaScript estão em `desktop/frontend/package-lock.json`; a referência NuGet está em `desktop/G Pokefarm.csproj`. Ao redistribuir um build, preserve os avisos de licença das dependências que ele inclui.
