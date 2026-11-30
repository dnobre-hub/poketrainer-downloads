import {simulateHunts} from './simulation.mjs'
self.onmessage=({data})=>{
  try{self.postMessage({id:data.id,results:simulateHunts(data.snapshot,data.pokemon)})}
  catch{self.postMessage({id:data.id,error:'Não foi possível estimar os combates desta leitura.'})}
}
