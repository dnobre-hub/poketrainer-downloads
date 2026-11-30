export const systemGuides={
  grid:{name:'Modo grade',root:'.grid-layout-picker',steps:[
    {target:'.grid-layout-option',title:'1. Escolha a organização',text:'Grade normal divide as contas em quatro telas iguais. Lado a lado usa quatro colunas; Principal + 3 destaca a conta selecionada.'},
    {target:'.grid-layout-option:nth-of-type(3)',fallback:'.grid-layout-option',title:'2. Entre e ajuste quando quiser',text:'Clique no layout desejado para entrar na grade. Alterar layout permite escolher outra organização depois; Início volta à tela de uma conta.'}
  ]},
  prey:{name:'Prey',root:'.prey-panel',steps:[
    {target:'.prey-goals',title:'1. Escolha seu objetivo',text:'A conta e o Pokémon ativo vêm do jogo. Para procurar shiny, marque Caçar shiny: o painel prioriza encontros rápidos e indica Capture Boost.'},
    {target:'.prey-pokemon-column',title:'2. Veja os nove Pokémon',text:'O destaque mostra a opção mais fácil e rápida da cartela. Confira o nome, o nível da hunt e os encontros por hora. A recomendação não troca sua hunt.'},
    {target:'.prey-bonus-column',title:'3. Bônus recebido e indicado',text:'Roxo mostra o bônus que veio do jogo. Indicado marca o cenário recomendado. Rolar bônus faz um sorteio; não garante Capture Boost e custa o gold exibido.'},
    {target:'.prey-stars-column',title:'4. Suas estrelas contam',text:'O nível roxo é o que você recebeu. O bônus usa esse número de estrelas. Cada botão de rolagem faz um giro e tem seu próprio preço, que aumenta separadamente.'},
    {target:'.prey-result',title:'5. Compare antes de escolher',text:'Veja abates/h, encontros/h e a diferença com e sem esta cartela. Outra cartela já ativa entra nos dois cenários quando recebida. Escolher no jogo aplica o Pokémon. Capture Boost ajuda na captura, sem aumentar o aparecimento de shiny.'}
  ]},
  live:{name:'Live Manager',root:'.live-dropdown',steps:[
    {target:'.ld-menu>button:nth-child(1)',fallback:'.ld-account',title:'1. Lives por conta',text:'Abrir lives mostra as contas ativas. Ative ou pause as transmissões de cada conta e abra Twitch ou Kick pelos seus botões.'},
    {target:'.ld-menu>button:nth-child(2)',fallback:'.ld-platforms',title:'2. Canais de sua preferência',text:'Em Canais permitidos, escolha quais canais podem abrir. Um canal desativado fica recolhido na lista de offline, mesmo se estiver ao vivo.'},
    {target:'.ld-menu>button:nth-child(3)',fallback:'.ld-log-controls',title:'3. Confira seus resgates',text:'O histórico separa tentativas e resgates confirmados de Twitch e Kick. Atualize ou exporte o registro quando precisar conferir pontos e recompensas.'},
    {target:'.ld-menu>button:nth-child(4)',fallback:'.live-efficiency-card',title:'4. Automação e desempenho',text:'Configure quantas lives automáticas cada conta abre, a qualidade baixa, os baús gratuitos e as regras de troca de pontos.'}
  ]},
  'live-automation':{name:'Automação de lives',root:'.live-dropdown',steps:[
    {target:'.live-efficiency-card',title:'1. Ajuste o consumo',text:'Cada conta começa com duas lives por plataforma. Defina os limites e salve para essa conta. Qualidade baixa vale para próximas aberturas; mais lives não garante mais pontos.'},
    {target:'.live-automation-platforms',title:'2. Twitch e Kick separadas',text:'Cada plataforma tem suas regras e o login da conta. O histórico mantém canal, conta e plataforma de cada tentativa.'},
    {target:'.tw-auto-chests',fallback:'.tw-auto-actions',title:'3. Baú e recompensa são diferentes',text:'O baú gratuito da Twitch tem seu próprio botão. Recompensas gastam pontos e só executam com uma regra ativada e salva.'},
    {target:'.tw-auto-actions',title:'4. Escolha antes de gastar',text:'Adicione uma recompensa PokeIdle, leia o catálogo e escolha o nome exato. Configure reserva, custo máximo, limite diário e intervalo. Use as setas para ordenar as prioridades. Sem confirmação, a regra pausa.'}
  ]},
  session:{name:'Sessão Completa',root:'.complete-session',steps:[
    {target:'.cs-totals',title:'1. Um resumo das suas contas',text:'Aqui estão os ganhos, saldos e contas com leitura disponível. XP/h e gold/h precisam de pelo menos um minuto de observação.'},
    {target:'.cs-account-grid',title:'2. Acompanhe cada conta',text:'Cada card mostra seu Pokémon, ritmo e estado da sessão. Dados antigos aparecem sinalizados; deixe a conta conectada para atualizar.'},
    {target:'.cs-account-header button',fallback:'.cs-back',title:'3. Volte ao jogo',text:'Abrir conta leva diretamente ao jogo daquela conta. Voltar ao jogo retorna ao Início; a coleta de dados continua conforme a sessão.'}
  ]},
  automarket:{name:'Auto Market',root:'.gpm-hunt-panel',steps:[
    {target:'.gpm-hunt-settings-grid',title:'1. Conta e reserva',text:'Escolha a conta que receberá os suprimentos e quanto gold deve ficar guardado. Cada conta tem sua própria configuração.'},
    {target:'.gpm-hunt-balls',title:'2. Pokébolas, poções e revives',text:'Troque de categoria nas abas. Abaixo de é o gatilho; Comprar até é o estoque final desejado. Ver estoque e Testar conferem a configuração sem comprar.'},
    {target:'.gpm-hunt-switch',title:'3. Ative quando estiver pronto',text:'Ligar permite compras automáticas das regras configuradas. Confira os valores e acompanhe a primeira reposição; as dicas nunca ativam nem compram por você.'}
  ]},
  sniper:{name:'Auto Sniper',root:'.sniper-panel',steps:[
    {target:'.snp-source',fallback:'.snp-status',title:'1. Conta e monitoramento',text:'Escolha a conta e use Iniciar para acompanhar ofertas. Pausado significa que nenhuma busca automática está rodando.'},
    {target:'form',fallback:'.snp-kind-tabs',title:'2. Seus filtros',text:'Defina o item ou Pokémon, moeda e preço máximo. Salve uma regra para receber ofertas compatíveis. Limites de compra são configurados por regra.'},
    {target:'.sniper-panel nav',title:'3. Ofertas e confirmações',text:'Oportunidades compara ofertas recentes com seu limite. Favoritos guarda as encontradas; Atividade mostra pedidos e confirmações desta sessão. Uma oferta listada ainda pode ter sido vendida. A compra automática depende da regra e dos limites.'}
  ]},
  evo:{name:'EVO',root:'.evolution-panel',steps:[
    {target:'.evo-query-form',title:'1. Busque pelo nome',text:'Digite o Pokémon e clique em Buscar evoluções. A primeira consulta ao catálogo pode levar alguns segundos.'},
    {target:'.evo-stages',fallback:'.evo-empty',title:'2. Compare as etapas',text:'Os cards mostram formas, tipos e atributos base. Eles não representam os IVs ou os atributos específicos do seu Pokémon.'},
    {target:'.evo-requirement',fallback:'.evo-query-form',title:'3. Confira os requisitos',text:'Leia os níveis e itens indicados em cada etapa. O EVO é uma consulta: a evolução continua sendo feita no próprio jogo.'}
  ]},
  price:{name:'Precificador',root:'.mkt-panel',steps:[
    {target:'.mkt-owned',title:'1. Escolha seu Pokémon',text:'Selecione a conta e o Pokémon que deseja avaliar. A moeda e o período escolhidos mudam os dados da comparação.'},
    {target:'.mkt-price-cards',fallback:'.mkt-valuation-empty',title:'2. Leia o preço com contexto',text:'A estimativa usa vendas comparáveis disponíveis. Confira a quantidade de vendas e a confiança; poucas vendas oferecem uma referência mais limitada.'},
    {target:'.mkt-tabs',title:'3. Explore os dados',text:'Use as outras abas para analisar mercado e comparáveis. Copiar um preço apenas copia o valor; não anuncia nem vende seu Pokémon.'}
  ]},
  alerts:{name:'Alertas',root:'.gpm-alert-popover',steps:[
    {target:'.gpm-alert-header',title:'1. Novidades da sessão',text:'Os avisos reúnem eventos identificados nas suas contas. Confira qual conta recebeu cada aviso.'},
    {target:'.gpm-alert-actions',title:'2. Suas preferências',text:'A engrenagem abre as opções de alertas. Você escolhe quais tipos de aviso deseja acompanhar.'},
    {target:'.gpm-alert-settings',fallback:'.gpm-alert-header',title:'3. Verifique a conexão',text:'O acompanhamento depende da conta conectada e identificada. Avisos de leitura limitada ajudam a saber quando os dados ainda não estão completos.'}
  ]},
  settings:{name:'Configurações',root:'.sp-settings-dialog',steps:[
    {target:'.sp-settings-content',title:'1. Seu visual',text:'Ajuste tema, indicadores de CPU/GPU/RAM e pontos dos canais. Os controles mostram as preferências desta instalação.'},
    {target:'.sp-toolbar-choice',title:'2. Botões mais confortáveis',text:'Escolha entre ícones com texto ou somente ícones nos botões superiores.'},
    {target:'.sp-settings-footer',fallback:'.sp-settings-content',title:'3. Salve suas escolhas',text:'Use Salvar para aplicar as mudanças. Fechar ou cancelar mantém as preferências anteriores.'}
  ]},
  accounts:{name:'Contas',root:'.account-manager-panel',steps:[
    {target:'.managed-accounts',title:'1. Suas contas',text:'Aqui você organiza as contas abertas e confere os treinadores identificados.'},
    {target:'.managed-accounts select',fallback:'.managed-accounts',title:'2. Organize a ordem',text:'Escolha a posição de cada conta para organizar seu hub. Os perfis e logins pertencem à conta correspondente.'},
    {target:'.managed-logout',fallback:'.managed-accounts',title:'3. Saída de uma conta',text:'Sair encerra a sessão da conta escolhida. Use apenas quando quiser trocar o login; as dicas não executam essa ação.'}
  ]}
}
