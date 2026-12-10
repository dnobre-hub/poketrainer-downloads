import {Component} from 'react'

export default class AppErrorBoundary extends Component {
  state={failed:false}
  static getDerivedStateFromError(){return {failed:true}}
  render(){
    if(!this.state.failed)return this.props.children
    return <main style={{minHeight:'100vh',display:'grid',placeItems:'center',background:'#221a14',color:'#ede2da',fontFamily:'Montserrat, sans-serif',padding:24}}>
      <section style={{maxWidth:480,border:'1px solid #926443',borderRadius:12,padding:24,background:'#30251c'}}>
        <h1 style={{fontSize:20,color:'#ffc177'}}>Vamos recuperar o painel</h1>
        <p>Ocorreu uma falha na interface. Recarregue o painel para tentar novamente. Suas configurações salvas serão mantidas.</p>
        <button onClick={()=>window.location.reload()} style={{background:'#fb923c',color:'#241906',border:0,borderRadius:6,padding:'12px 18px',cursor:'pointer',fontWeight:700}}>Recarregar painel</button>
      </section>
    </main>
  }
}
