namespace G_Pokefarm;

internal static class UltraEconomyAgent
{
    internal const string Script = """
(async()=>{
 const desired=__DESIRED__;
 const active=()=>document.documentElement.classList.contains('modo-ultra');
 if(active()===desired)return {success:true,enabled:active(),unchanged:true};
 // Only official controls; no game-session manipulation or reload.
 if(!desired){const exit=document.getElementById('ultra-sair');if(exit){exit.click();return {success:!active(),enabled:active()};}}
 const modal=document.getElementById('modal');
 const alreadyOpen=modal&&!modal.classList.contains('hidden');
 if(alreadyOpen&&modal.querySelector('.modal-caixa')?.dataset.modal!=='configuracoes')return {success:false,enabled:active(),error:'Feche o painel aberto no jogo e tente novamente.'};
 const openedHere=!alreadyOpen;
 if(openedHere){const config=document.getElementById('btn-config');if(!config||config.disabled)return {success:false,enabled:active(),error:'Configurações do jogo indisponíveis. Aguarde o login.'};config.click();}
 try{
  const toggle=document.getElementById('cfg-ultra');
  if(!toggle||toggle.disabled)return {success:false,enabled:active(),error:'O controle Ultra do jogo não está disponível.'};
  const checked=toggle.getAttribute('aria-checked');
  if(checked!=='true'&&checked!=='false')return {success:false,enabled:active(),error:'Não foi possível verificar o controle Ultra.'};
  if((checked==='true')!==desired)toggle.click();
  await new Promise(resolve=>setTimeout(resolve,100));
  return {success:active()===desired,enabled:active(),error:active()===desired?null:'O jogo não aplicou o Ultra. Confira o login e o tutorial desta conta.'};
 }finally{if(openedHere&&modal&&!modal.classList.contains('hidden')&&modal.querySelector('.modal-caixa')?.dataset.modal==='configuracoes')document.getElementById('modal-fechar')?.click();}
})()
""";
}

