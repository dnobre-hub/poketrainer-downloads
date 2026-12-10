# POKETRAINER

Aplicativo gratuito para Windows 10 e 11 de 64 bits. A edição pública não exige código de ativação.

**[Conheça o aplicativo e confira os requisitos](https://dnobre-hub.github.io/poketrainer-downloads/)**

**[Baixar a versão mais recente](https://github.com/dnobre-hub/poketrainer-downloads/releases/latest)**

Este repositório contém a página, os downloads e o **código-fonte da edição pública para PC**, disponível em [desktop/](desktop/README.md). O código próprio é open source sob a [licença MIT](LICENSE); marcas, personagens, imagens do jogo e dependências mantêm os direitos e licenças de seus titulares. Veja [THIRD_PARTY.md](THIRD_PARTY.md).

Para trabalhar no VS Code, abra [PokeTrainer.code-workspace](PokeTrainer.code-workspace). As instruções de compilação estão no [README da edição pública](desktop/README.md). O [histórico de versões](CHANGELOG.md) registra as releases 1.0.8, 1.0.9, 2.0.0, 2.1.1 e 2.1.2, além das revisões desta página e dos fontes. A marca do produto é somente **POKETRAINER**; a revisão é exibida separadamente.

Projeto independente, sem afiliação ou endosso das marcas e plataformas mencionadas. Confira as notas da versão antes de instalar.

A página usa o tema atual do hub, em marrom, cobre e dourado. As prévias são demonstrações; o instalador público continua seguindo a release publicada no GitHub.

A apresentação inclui animações de rolagem e um vídeo de demonstração do celular (18 s, H.264, sem áudio). As contas, os valores, a compra e os avisos são fictícios. A cena usada para renderizar o vídeo está em `demo/`; o vídeo está em `assets/demo/phone-showcase.mp4`. Nenhuma demonstração envia comandos a contas reais. A reprodução automática respeita a preferência de movimento reduzido e pausa fora da tela.

O instalador público atual é o **POKETRAINER 2.1.2**, com novas configurações de FPS, início com o Windows, contas simultâneas e espera de 1 ou 2 minutos antes das lives. As lives iniciam silenciadas, respeitam as contas marcadas no Live Manager e podem continuar na bandeja. Inclui notificações por destino e o download opcional do BetterTTV. A edição pública permanece sem Auto Sniper e sem o painel Prey pessoal.

As oito capturas são da interface pública desta release, com contas e valores fictícios: sessão completa, /hunt, Live Manager, Auto Market, inicialização, desempenho, notificações e extensões. Os títulos foram uniformizados para remover as faixas de degradê.

Downloads diretos: [instalador Windows](https://github.com/dnobre-hub/poketrainer-downloads/releases/latest/download/POKETRAINER_Setup.exe), [fontes ZIP](https://github.com/dnobre-hub/poketrainer-downloads/releases/latest/download/POKETRAINER_Codigo_Fonte.zip) e [SHA-256](https://github.com/dnobre-hub/poketrainer-downloads/releases/latest/download/SHA256SUMS.txt).

A apresentação própria do PokeTrainer usa uma abertura alinhada à esquerda e ilustrações de Charizard e Eevee. Somente a área dos oito painéis usa o carrossel horizontal, com abas acima e prévias laterais. `identity.css` mantém a identidade da abertura; `showcase.css` define o carrossel. As ilustrações de Pokémon recebem saturação e contraste levemente maiores por CSS; os prints mantêm suas cores originais. A fonte do conteúdo é a do sistema, e a fonte Lilita One dos títulos do carrossel e do painel de apoio é local, com licença em `assets/fonts/Lilita-One-OFL.txt`. `showcase.js` desenha as estrelas em um único canvas a até 24 quadros por segundo, com menos partículas no celular. O fundo fica estático quando o visitante pede movimento reduzido e para quando a aba está oculta. As quatro ilustrações são locais, somam menos de 100 KB e têm créditos em `assets/pokemon/CREDITS.md`.

O botão **Apoie** abre um painel com animações de moedas e gemas rosa. Os destinos informados pelo responsável são públicos: gold para o nick `dzk011` e gemas rosa para a carteira exibida no painel. Os botões apenas copiam esses textos; o envio é realizado pelo visitante no jogo. A página não cria pagamentos, não pede valores e não envia comandos às contas. O código da carteira é apresentado como texto, sem transformá-lo em um link de destino desconhecido. O diálogo tem navegação por teclado, fechamento com Escape e retorno de foco.

Os prints do PC aparecem um por vez no carrossel de `carousel.js`/`carousel.css`, com transição horizontal, oito seletores, setas, teclado, gesto de arrastar no celular, progresso e pausa. A troca automática para quando o carrossel sai da tela, a aba está oculta, o visitante interage com os controles ou a imagem está ampliada. Com movimento reduzido, a navegação é manual. Sem JavaScript, os oito painéis continuam visíveis como uma galeria.
