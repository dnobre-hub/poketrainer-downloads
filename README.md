# POKETRAINER

Aplicativo gratuito para Windows 10 e 11 de 64 bits. A edição pública não exige código de ativação.

**[Conheça o aplicativo e confira os requisitos](https://dnobre-hub.github.io/super-pokeidle-downloads/)**

**[Baixar a versão mais recente](https://github.com/dnobre-hub/super-pokeidle-downloads/releases/latest)**

Este repositório contém a página, os downloads e o **código-fonte da edição pública para PC**, disponível em [desktop/](desktop/README.md). O código próprio é open source sob a [licença MIT](LICENSE); marcas, personagens, imagens do jogo e dependências mantêm os direitos e licenças de seus titulares. Veja [THIRD_PARTY.md](THIRD_PARTY.md).

Para trabalhar no VS Code, abra [PokeTrainer.code-workspace](PokeTrainer.code-workspace). As instruções de compilação estão no [README da edição pública](desktop/README.md). O [histórico de versões](CHANGELOG.md) registra as releases 1.0.8, 1.0.9 e 2.0.0, além das revisões desta página e dos fontes. A identidade visual permanece **POKETRAINER V2**.

Projeto independente, sem afiliação ou endosso das marcas e plataformas mencionadas. Confira as notas da versão antes de instalar.

A página usa o tema atual do hub, em marrom, cobre e dourado. As prévias são demonstrações; o instalador público continua seguindo a release publicada no GitHub.

A apresentação inclui animações de rolagem e um vídeo de demonstração do celular (18 s, H.264, sem áudio). As contas, os valores, a compra e os avisos são fictícios. A cena usada para renderizar o vídeo está em `demo/`; o vídeo está em `assets/demo/phone-showcase.mp4`. Nenhuma demonstração envia comandos a contas reais. A reprodução automática respeita a preferência de movimento reduzido e pausa fora da tela.

O instalador público atual é o **POKETRAINER V2 (2.0.0)**: `POKETRAINER_Setup.exe`, com Pokébola, nova abertura e tema cobre. Não inclui Auto Sniper. O arquivo `SUPER_POKEIDLE_Setup.exe` na release V2 é uma cópia idêntica de compatibilidade com links antigos.

A página usa menus de jogo, detalhes em cobre, títulos legíveis e um visor de Pokémon com cores quentes. `hud.css` contém a estrutura; `refined.css` suaviza as molduras, melhora a leitura e diferencia os painéis. `hud.js` permite alternar entre Charizard, Eevee, Gengar e Snorlax e indica a seção atual no menu. Esse visor é ilustrativo; não se conecta a contas do jogo. As quatro ilustrações são locais, somam menos de 100 KB e têm créditos em `assets/pokemon/CREDITS.md`. A apresentação atual usa a fonte do sistema; os arquivos Oxanium da apresentação anterior mantêm sua licença em `assets/fonts/Oxanium-OFL.txt`. As animações respeitam a preferência por movimento reduzido.

Os prints do PC aparecem um por vez no carrossel de `carousel.js`/`carousel.css`, com transição horizontal, seis seletores, setas, teclado, gesto de arrastar no celular, progresso e pausa. A troca automática para quando o carrossel sai da tela, a aba está oculta, o visitante interage com os controles ou a imagem está ampliada. Com movimento reduzido, a navegação é manual. Sem JavaScript, os seis painéis continuam visíveis como uma galeria.
