(() => {
 if(window.top!==window||!['pokeidle.io','www.pokeidle.io','app.gpokefarm.test'].includes(location.hostname)||window.__spkGridLayout)return;
 let enabled=false;
 const id='spk-grid-menu-layout';
 const css=`
 html.spk-hub-grid:not(.modo-ultra):not(.modo-imersivo) main.col.centro{gap:8px!important;height:calc(100dvh - 20px)!important;min-height:0!important;}
 html.spk-hub-grid:not(.modo-ultra):not(.modo-imersivo) main.col.centro>.palco-moldura{order:0!important;flex:1 1 0!important;height:auto!important;min-height:120px!important;}
 html.spk-hub-grid:not(.modo-ultra):not(.modo-imersivo) main.col.centro>.menu-topo{
  order:1!important;display:grid!important;grid-template-columns:repeat(7,minmax(0,1fr));gap:4px!important;
  padding:7px!important;margin:0!important;flex:0 0 auto!important;min-width:0!important;
 }
 html.spk-hub-grid:not(.modo-ultra):not(.modo-imersivo) main.col.centro>.menu-topo>button{
  display:flex!important;flex-direction:row!important;align-items:center;justify-content:center;
  min-width:0!important;max-width:none!important;width:100%!important;height:30px!important;
  gap:5px!important;padding:0 6px!important;font-size:10px!important;line-height:1.1!important;
  text-shadow:-1px -1px 0 var(--rx-esc),1px 1px 0 var(--rx-esc)!important;
  background:linear-gradient(180deg,var(--rx-luz) 0 3px,var(--rx) 3px calc(100% - 5px),var(--rx-clr) calc(100% - 5px) 100%)!important;
  box-shadow:inset 0 0 0 1px var(--mad-linha),inset 0 0 0 3px var(--mad-luz2),0 2px 0 var(--mad-base)!important;
 }
 html.spk-hub-grid:not(.modo-ultra):not(.modo-imersivo) main.col.centro>.menu-topo>button>span{overflow:hidden;text-overflow:ellipsis;white-space:nowrap;min-width:0;}
 html.spk-hub-grid:not(.modo-ultra):not(.modo-imersivo) main.col.centro>.menu-topo>button>span[data-i18n]{width:auto!important;height:auto!important;box-shadow:none!important;background:transparent!important;flex:0 1 auto!important;}
 html.spk-hub-grid:not(.modo-ultra):not(.modo-imersivo) main.col.centro>.menu-topo>button>:first-child:not(span){width:16px!important;height:16px!important;box-shadow:none!important;border-radius:3px;}
 @media(max-width:520px){
  html.spk-hub-grid:not(.modo-ultra):not(.modo-imersivo) main.col.centro>.menu-topo>button{height:28px!important;font-size:9px!important;padding:0 4px!important;gap:3px!important;}
 }
 `;
 function apply(){
  if(!document.documentElement)return;
  document.documentElement.classList.toggle('spk-hub-grid',enabled);
  if(enabled&&!document.getElementById(id)){
   const style=document.createElement('style');style.id=id;style.textContent=css;(document.head||document.documentElement).appendChild(style);
  }
  requestAnimationFrame(()=>window.dispatchEvent(new Event('resize')));
 }
 Object.defineProperty(window,'__spkGridLayout',{value:Object.freeze({setEnabled(value){const next=value===true;if(next===enabled&&document.documentElement?.classList.contains('spk-hub-grid')===next)return;enabled=next;apply();}})});
 if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',apply,{once:true});
})();
