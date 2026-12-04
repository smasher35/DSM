using System.IO;

namespace LeiriaDISIA.Services.Dashboard;

/// <summary>
/// Modelo HTML do Dashboard moderno, mostrado num WebView2 dentro do <see cref="Views.DashboardView"/>.
/// Três disposições, escolhidas pela largura disponível ou fixadas em Administração → Aparência:
///  - Centro de Controlo (ecrãs de 2560 px): tudo num só ecrã, sem deslocar;
///  - Normal (Full HD): três colunas, com deslocamento vertical;
///  - Compacta (portáteis / ecrãs pequenos): duas colunas.
/// As vistas Normal e Compacta mantêm também a informação das disposições clássicas (pendentes
/// escola vs. DISIA, escola e agrupamento mais intervencionados, áreas por agrupamento). Recebe os dados em JSON
/// (<see cref="CentroControloService"/>) e o tema (claro/escuro). Toda a página — estilos, gráficos
/// e mapa — é gerada aqui, sem bibliotecas nem ligações externas. Comunicação com a aplicação:
///  - a aplicação chama <c>window.atualizar(dados)</c> para refrescar sem recarregar a página;
///  - a página envia "classica" (botão "Vista clássica") e "tema:claro"/"tema:escuro".
/// </summary>
internal static class CentroControloHtml
{
    /// <param name="modo">"auto" (escolhe pela largura disponível: Centro de Controlo, Normal ou
    /// Compacta), "larga", "normal" ou "compacta".</param>
    public static string Construir(string json, bool escuro, string modo = "auto") =>
        Modelo.Replace("__DADOS__", json).Replace("__TEMA__", escuro ? "escuro" : "claro").Replace("__MODO__", modo);

    private const string Modelo = """"
<!DOCTYPE html>
<html lang="pt-PT"><head><meta charset="utf-8"><title>Centro de Controlo</title>
<style>
*{box-sizing:border-box}
html,body{margin:0;height:100%;overflow:hidden;font-family:"Segoe UI",system-ui,Arial,sans-serif;-webkit-user-select:none;user-select:none}
body.claro{background:#EEF2F7;color:#334155}
body.escuro{background:#0A1222;color:#CBD5E1}
body.escuro #raiz{background:radial-gradient(1200px 700px at 85% -10%,#12305A55,transparent 60%),radial-gradient(900px 600px at -5% 110%,#0E8A9B22,transparent 60%)}
#raiz{padding:14px 20px 18px;display:flex;flex-direction:column;gap:14px}
.topo{display:flex;align-items:flex-end;gap:14px}
.topo h1{margin:0;font-size:32px;letter-spacing:-.5px}
.claro .topo h1{color:#0F2A44}.escuro .topo h1{color:#F1F5F9}
.topo .sit{font-size:16px;margin-bottom:5px;opacity:.75}
.topo .dir{margin-left:auto;display:flex;gap:8px;align-items:center}
.chip{padding:6px 14px;border-radius:8px;font-size:13px;border:1px solid;cursor:default}
.chip.btn{cursor:pointer}
.claro .chip{background:#fff;border-color:#E2E8F0;color:#64748B}.escuro .chip{background:#111C31;border-color:#22314D;color:#94A3B8}
.claro .chip.btn:hover{border-color:#2E75B6;color:#1F4E79}.escuro .chip.btn:hover{border-color:#2AB7CA;color:#E8EEF7}
.vivo{display:inline-block;width:9px;height:9px;border-radius:50%;background:#16A34A;margin-right:7px;box-shadow:0 0 0 4px #16A34A33}
.hero{height:188px;flex:none;border-radius:20px;position:relative;overflow:hidden;display:grid;grid-template-columns:repeat(7,1fr);padding:20px 8px 16px}
.claro .hero{background:linear-gradient(120deg,#0B1F33 0%,#0F2A44 45%,#1F4E79 100%);box-shadow:0 10px 30px #0F2A4433}
.escuro .hero{background:linear-gradient(120deg,#0E2142 0%,#123563 50%,#0E5C7A 100%);box-shadow:0 0 0 1px #2AB7CA33,0 14px 40px #00000066}
.hero:before{content:"";position:absolute;right:-120px;top:-160px;width:520px;height:520px;border-radius:50%;background:#ffffff08}
.hero:after{content:"";position:absolute;left:0;right:0;bottom:0;height:5px;background:linear-gradient(90deg,#2AB7CA,#2E75B6,#F59E0B)}
.hk{padding:0 20px;border-right:1px solid #ffffff1a;position:relative;display:flex;flex-direction:column;min-width:0}
.hk:last-child{border-right:none}
.hk .r{font-size:12.5px;color:#9FD3F0;letter-spacing:.06em;text-transform:uppercase;font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.hk .v{font-size:50px;font-weight:700;color:#fff;line-height:1.05;margin-top:6px;letter-spacing:-1px;white-space:nowrap}
.hk .v small{font-size:21px;font-weight:600;color:#C9DCEB;margin-left:4px}
.hk .d{font-size:13px;color:#C9DCEB;margin-top:2px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.up{color:#4ADE80;font-weight:700}.down{color:#FCA5A5;font-weight:700}.neutro{color:#C9DCEB;font-weight:700}
.hk svg.spark{position:absolute;left:20px;bottom:0;width:calc(100% - 40px);height:42px}
.hk .anel{position:absolute;right:14px;top:14px}
.faixa{display:flex;gap:10px;flex:none}
.faixa .m{flex:1;border:1px solid;border-radius:12px;padding:6px 14px;display:flex;align-items:baseline;gap:9px;white-space:nowrap;overflow:hidden}
.claro .faixa .m{background:#fff;border-color:#E2E8F0}.escuro .faixa .m{background:#101B2F;border-color:#1E2B44}
.faixa .m b{font-size:21px}.claro .faixa .m b{color:#0F2A44}.escuro .faixa .m b{color:#F1F5F9}
.faixa .m span{font-size:12.5px;opacity:.7}
.grelha{flex:1;display:grid;gap:14px;min-height:0}
#cMapa{grid-area:mapa}#cMeses{grid-area:meses}#cAreas{grid-area:areas}#cPedidos{grid-area:pedidos}#cAgr{grid-area:agr}#cMatriz{grid-area:matriz}#cParque{grid-area:parque}#cDisia{grid-area:disia}#cPend{grid-area:pend}#cCatAgr{grid-area:catagr}
/* Centro de Controlo (2560 px): ecrã inteiro, sem deslocar — v16.33: 5 colunas, para incluir
   também "Pendentes e destaques" e "Áreas por agrupamento" (antes só nas vistas com scroll) */
.larga .grelha{grid-template-columns:.95fr 1.3fr .95fr 1fr .95fr;grid-template-rows:1.08fr 1fr;grid-template-areas:"mapa meses areas pedidos pend" "agr matriz parque disia catagr"}
.larga .so-compacta,.normal .so-compacta{display:none}
/* Normal (Full HD): três colunas, com deslocamento vertical */
.normal .grelha{flex:none;grid-template-columns:1fr 1.05fr 1fr;grid-template-rows:540px 470px 400px 440px;grid-template-areas:"mapa meses meses" "areas pedidos agr" "matriz matriz pend" "catagr parque disia"}
.normal .hero{height:156px;padding:16px 4px 12px}.normal .hk{padding:0 14px}.normal .hk .v{font-size:36px}.normal .hk .v small{font-size:16px}.normal .hk .r{font-size:11px}.normal .hk .d{font-size:12px}.normal .hk svg.spark{height:34px;left:14px;width:calc(100% - 28px)}.normal .hk .anel{transform:scale(.8);transform-origin:top right;right:8px;top:8px}
.normal .faixa .m{padding:5px 10px}.normal .faixa .m b{font-size:18px}.normal .faixa .m span{font-size:11.5px}
/* Compacta (portátil / ecrã pequeno): duas colunas */
.compacta .grelha{flex:none;grid-template-columns:1fr 1fr;grid-template-rows:440px 520px 470px 450px 390px 440px;grid-template-areas:"meses meses" "mapa pedidos" "areas agr" "pend parque" "matriz matriz" "catagr disia"}
.compacta .hero{height:auto;grid-template-columns:repeat(4,1fr);row-gap:18px;padding:16px 4px 14px}.compacta .hk{height:132px;padding:0 14px}.compacta .hk:nth-child(4){border-right:none}.compacta .hk .v{font-size:36px}.compacta .hk .v small{font-size:16px}.compacta .hk .r{font-size:11px}.compacta .hk .d{font-size:12px}.compacta .hk svg.spark{height:34px;left:14px;width:calc(100% - 28px)}.compacta .hk .anel{transform:scale(.8);transform-origin:top right;right:8px;top:6px}
.compacta .faixa{display:grid;grid-template-columns:repeat(4,1fr);gap:8px}.compacta .faixa .m b{font-size:18px}
.normal #cMeses .corpo,.compacta #cMeses .corpo{flex-direction:row;gap:18px}.normal #meses,.compacta #meses{height:100%!important;flex:1.35!important;min-width:0}.normal #cal,.compacta #cal{margin-top:0!important}
.normal #cMatriz .corpo,.compacta #cMatriz .corpo{display:grid;grid-template-columns:1.5fr 1fr;gap:20px;align-content:start}
.modo-escuro{}
.card{border-radius:18px;border:1px solid;padding:16px 18px;display:flex;flex-direction:column;min-height:0;min-width:0;position:relative;overflow:hidden}
.claro .card{background:#fff;border-color:#E2E8F0;box-shadow:0 4px 18px #0F2A440d}
.escuro .card{background:linear-gradient(180deg,#111D33,#0F192C);border-color:#1E2B44;box-shadow:0 8px 24px #00000055}
.card h2{margin:0;font-size:17.5px;display:flex;align-items:center;gap:10px}
.claro .card h2{color:#0F2A44}.escuro .card h2{color:#F1F5F9}
.card h2 i{width:30px;height:30px;border-radius:9px;display:inline-flex;align-items:center;justify-content:center;font-style:normal;font-size:15px;color:#fff;flex:none}
.card .s{font-size:12.5px;margin:3px 0 8px 40px;opacity:.75}
.card .tabs{position:absolute;right:16px;top:14px;display:flex;gap:4px}
.card .tabs span{font-size:12px;padding:4px 10px;border-radius:6px;cursor:pointer}
.claro .card .tabs span{background:#F1F5F9;color:#64748B}.escuro .card .tabs span{background:#1A2740;color:#94A3B8}
.card .tabs span.on{background:#0F2A44;color:#fff}.escuro .card .tabs span.on{background:#2AB7CA;color:#04121C}
.corpo{flex:1;min-height:0;display:flex;flex-direction:column}
.lista .it{display:flex;gap:10px;align-items:flex-start;padding:6px 0;border-bottom:1px solid;font-size:13px}
.claro .lista .it{border-color:#F1F5F9}.escuro .lista .it{border-color:#1A2740}
.badge{font-size:11.5px;font-weight:700;padding:2px 8px;border-radius:5px;white-space:nowrap}
.mini{display:grid;grid-template-columns:repeat(4,1fr);gap:8px}
.mini div{border-radius:12px;padding:8px 10px;border-left:4px solid}
.claro .mini div{background:#F8FAFC}.escuro .mini div{background:#142036}
.mini b{display:block;font-size:23px}.claro .mini b{color:#0F2A44}.escuro .mini b{color:#F1F5F9}
.mini span{font-size:11.5px;opacity:.75}
.vazio{flex:1;display:flex;align-items:center;justify-content:center;font-size:13px;font-style:italic;opacity:.6;text-align:center}
.trunc{white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
</style></head>
<body class="claro"><div id="raiz">
 <div class="topo"><h1>Dashboard</h1><div class="sit" id="sit"></div>
  <div class="dir"><span class="chip" id="hora"></span><span class="chip btn" id="btnTema"></span><span class="chip btn" id="btnClassica">Vista clássica</span></div></div>
 <div class="hero" id="hero"></div>
 <div class="faixa" id="faixa"></div>
 <div class="grelha">
  <div class="card" id="cMapa"><h2><i style="background:#0E8A9B">&#9678;</i>Território apoiado</h2><div class="s" id="sMapa"></div><div class="tabs"><span id="tAno" class="on">Ano</span><span id="tMes">Mês</span></div><div class="corpo" id="mapa"></div></div>
  <div class="card" id="cMeses"><h2><i style="background:#2E75B6">&#9646;</i>Intervenções ao longo do ano</h2><div class="s">Mês a mês, com a média mensal · em baixo, o mês dia a dia</div><div class="corpo"><div id="meses" style="height:228px;flex:none"></div><div id="cal" style="flex:1;min-height:0;margin-top:6px"></div></div></div>
  <div class="card" id="cAreas"><h2><i style="background:#EF4444">&#9684;</i>Áreas de intervenção</h2><div class="s">Peso de cada área no ano e no mês corrente</div><div class="corpo" id="areas"></div></div>
  <div class="card" id="cPedidos"><h2><i style="background:#F59E0B">&#9993;</i>Pedidos de intervenção</h2><div class="s">Fluxo do mês e pedidos por resolver</div><div class="corpo" id="pedidos"></div></div>
  <div class="card" id="cAgr"><h2><i style="background:#1F4E79">&#9636;</i>Agrupamentos</h2><div class="s">Intervenções no ano (barra) e no mês corrente (marcador)</div><div class="corpo" id="agr"></div></div>
  <div class="card" id="cMatriz"><h2><i style="background:#0F2A44">&#9638;</i>O ano num relance</h2><div class="s">Agrupamento × mês · e as escolas mais apoiadas</div><div class="corpo" id="matriz"></div></div>
  <div class="card" id="cParque"><h2><i style="background:#16A34A">&#9635;</i>Parque de equipamento</h2><div class="s">Inventário, discos e obsolescência</div><div class="corpo" id="parque"></div></div>
  <div class="card" id="cDisia"><h2><i style="background:#7C3AED">&#10022;</i>DISIA e plataforma SIGA</h2><div class="s" id="sDisia"></div><div class="corpo" id="disia"></div></div>
  <div class="card" id="cPend"><h2><i style="background:#DC2626">&#9888;</i>Pendentes e destaques</h2><div class="s">O que aguarda resposta, da escola e da DISIA · os maiores de sempre</div><div class="corpo" id="pend"></div></div>
  <div class="card" id="cCatAgr"><h2><i style="background:#0E8A9B">&#9641;</i>Áreas por agrupamento</h2><div class="s" id="sCatAgr"></div><div class="tabs"><span id="tCaAno" class="on">Ano</span><span id="tCaMes">Mês</span></div><div class="corpo" id="catagr"></div></div>
 </div>
</div>
<script>
let D = __DADOS__;
let TEMA = '__TEMA__';
let MAPA = 'ano';
let CATAGR = 'ano';
const MODO_ESCOLHIDO = '__MODO__';
let MODO = 'larga';
function modoPelaLargura(){const w=innerWidth;return w>=2000?'larga':w>=1500?'normal':'compacta'}
const PAL = {
 claro:{forte:'#0F2A44',txt:'#334155',txt2:'#475569',suave:'#64748B',fraco:'#94A3B8',trilho:'#F1F5F9',trilho2:'#F8FAFC',borda:'#E2E8F0',
   mapaVazio:'#F1F5F9',mapaCor:'#0E8A9B',mapaOp:1,mapaTraco:'#FFFFFF',pontoAno:'#1F4E79',pontoVazio:'#64748B',barraA:'#2E75B6',barraB:'#1F4E79',
   matriz:'15,42,68',cal:'31,78,121',realce:'#0E8A9B',barraAgr:'#1F4E79,#2E75B6',inicio:'#0F2A44',sombra:'#0F2A44',
   bdg:[['#DCFCE7','#15803D'],['#FEF3C7','#B45309'],['#FFEDD5','#C2410C'],['#FEE2E2','#B91C1C'],['#F1F5F9','#475569']],gaugeFundo:'#EEF2F7',rotuloMapa:'#475569',top:'#2AB7CA'},
 escuro:{forte:'#EEF3FA',txt:'#CBD5E1',txt2:'#A8B3C4',suave:'#94A3B8',fraco:'#7B8BA3',trilho:'#1A2740',trilho2:'#142036',borda:'#22314D',
   mapaVazio:'#16233A',mapaCor:'#2AB7CA',mapaOp:.85,mapaTraco:'#0C1526',pontoAno:'#60A5FA',pontoVazio:'#94A3B8',barraA:'#60A5FA',barraB:'#2563EB',
   matriz:'59,130,246',cal:'42,183,202',realce:'#2AB7CA',barraAgr:'#2563EB,#60A5FA',inicio:'#E8EEF7',sombra:'#000000',
   bdg:[['#123D27','#86EFAC'],['#43360F','#FCD34D'],['#4A2C14','#FDBA74'],['#4A1F25','#FCA5A5'],['#1A2740','#A8B3C4']],gaugeFundo:'#1A2740',rotuloMapa:'#A8B3C4',top:'#2AB7CA'}
};
let P = PAL.claro;
const M=['Jan','Fev','Mar','Abr','Mai','Jun','Jul','Ago','Set','Out','Nov','Dez'];
const N=(v,c=0)=>v==null||isNaN(v)?'—':Number(v).toLocaleString('pt-PT',{minimumFractionDigits:c,maximumFractionDigits:c});
const esc=s=>String(s??'').replace(/[&<>"]/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
const soma=a=>(a||[]).reduce((s,x)=>s+(x||0),0);
const maxi=a=>Math.max(1,...(a||[]).map(x=>x||0));
const enviar=m=>{try{window.chrome.webview.postMessage(m)}catch(e){}};

function ajustar(){
 const novo=['larga','normal','compacta'].includes(MODO_ESCOLHIDO)?MODO_ESCOLHIDO:modoPelaLargura();
 const mudou=novo!==MODO;MODO=novo;
 const z=MODO==='larga'?Math.min(1,innerWidth/2400,innerHeight/1260):MODO==='normal'?Math.min(1,innerWidth/1600):Math.min(1,innerWidth/1180);
 document.body.style.zoom=z;const r=document.getElementById('raiz');r.style.width=(innerWidth/z)+'px';
 const rolar=MODO!=='larga';document.documentElement.style.overflowY=rolar?'auto':'hidden';document.body.style.overflow=rolar?'visible':'hidden';document.documentElement.style.overflowX='hidden';
 r.style.height=rolar?'auto':(innerHeight/z)+'px';r.style.minHeight=rolar?(innerHeight/z)+'px':'';
 document.body.className=TEMA+' '+MODO;
 if(mudou)render();
 else if(MODO!=='larga'){try{meses()}catch(e){}}
}
addEventListener('resize',ajustar);

function spark(v,cor){v=(v||[]).map(x=>x||0);if(v.length<2)return '';const w=300,h=42,mx=maxi(v);const pts=v.map((x,i)=>[i*(w/(v.length-1)),h-4-(h-10)*x/mx]);const l=pts.map(p=>p.join(',')).join(' ');
 return `<svg class="spark" viewBox="0 0 ${w} ${h}" preserveAspectRatio="none"><polygon points="0,${h} ${l} ${w},${h}" fill="${cor}" fill-opacity=".18"/><polyline points="${l}" fill="none" stroke="${cor}" stroke-width="2.4" vector-effect="non-scaling-stroke"/></svg>`}
function anel(p,cor,t=62,rot){p=Math.max(0,Math.min(100,p||0));const r=t/2-6,c=2*Math.PI*r;return `<svg class="anel" width="${t}" height="${t}"><circle cx="${t/2}" cy="${t/2}" r="${r}" stroke="#ffffff22" stroke-width="8" fill="none"/><circle cx="${t/2}" cy="${t/2}" r="${r}" stroke="${cor}" stroke-width="8" fill="none" stroke-linecap="round" stroke-dasharray="${c*p/100} ${c}" transform="rotate(-90 ${t/2} ${t/2})"/><text x="50%" y="${rot?'48%':'55%'}" text-anchor="middle" fill="#fff" font-size="14" font-weight="700">${N(p)}%</text>${rot?`<text x="50%" y="68%" text-anchor="middle" fill="#ffffffb0" font-size="8" font-weight="600">${rot}</text>`:''}</svg>`}
// Mês ainda em curso: compara com o mesmo período do mês anterior (dia 1 até hoje)
function variacao(a,b,bParcial,menorMelhor=false){const parcial=!D.mesCompleto&&bParcial!=null;const ref=parcial?bParcial:b;const alvo=parcial?`1–${D.diaHoje} de ${esc(D.mesAnteriorNome)}`:esc(D.mesAnteriorNome);
 if(!ref)return a?`<span class="neutro">sem registos</span> em ${alvo}`:`mês em curso (dia ${D.diaHoje})`;const pct=Math.round(100*(a-ref)/ref);if(pct===0)return `<span class="neutro">=</span> igual a ${alvo}`;const bom=menorMelhor?pct<0:pct>0;return `<span class="${bom?'up':'down'}">${pct>0?'▲':'▼'} ${Math.abs(pct)}%</span> face a ${alvo}`}
// meses completos para a média (o mês corrente só conta quando termina)
const mesesMedia=()=>{const m=D.mesesDecorridos||12;return D.mesCompleto||m===1?m:m-1};

function hero(){
 const m=D.mesesDecorridos||12, porMes=D.porMes.slice(0,m), acum=[];porMes.reduce((s,v)=>{acum.push(s+v);return s+v},0);
 const pe=D.ped||{};const dPed=(pe.inicio??0)-(pe.fim??0);
 // v16.46: taxa de conclusão do mês = concluídos / (em aberto no início + recebidos no mês)
 const aTratar=(pe.inicio??0)+(pe.rec??0);const taxa=aTratar>0?Math.min(100,100*(pe.concl??0)/aTratar):null;
 // v16.44: valor, mediana e anel sobre a MESMA população — pedidos concluídos neste mês
 const tm=pe.tmConcl!=null?N(pe.tmConcl,1)+'<small>dias</small>':'—';
 // linha 1: base do valor grande; linha 2: pedidos FEITOS no mês (rapidez com os novos) e média do ano
 let tmD='';if(pe.concl>0){tmD=`${N(pe.concl)} concluídos em ${esc(D.mesNome)}`+(pe.mediana!=null?` · mediana ${N(pe.mediana,1)} d`:'')}
 const tm2=[pe.tmMes!=null?`feitos em ${esc(D.mesNome)}: <b>${N(pe.tmMes,1)} d</b>`:'',pe.tmAno!=null?`ano ${N(pe.tmAno,1)} d`:''].filter(x=>x).join(' · ');
 if(tm2)tmD+=(tmD?'<br>':'')+tm2;
 const k=[
  {r:'Intervenções · '+D.mesNome,v:N(D.intervMes),d:variacao(D.intervMes,D.intervMesAnt,D.intervMesAntParcial),s:spark(porMes,'#2AB7CA')},
  {r:'Intervenções em '+D.ano,v:N(D.intervAno),d:`média de ${N(soma(D.porMes.slice(0,mesesMedia()))/mesesMedia(),1)} por mês${D.mesCompleto?'':' (meses completos)'}`,s:spark(acum,'#9FD3F0')},
  {r:'Escolas apoiadas no ano',v:N(D.escolasAno)+`<small>/ ${N(D.escolasAtivas)}</small>`,d:`${N(D.escolasMes)} escolas em ${esc(D.mesNome)}`,a:anel(D.escolasAtivas?100*D.escolasAno/D.escolasAtivas:0,'#2AB7CA')},
  {r:'Pedidos em aberto',v:N(pe.fim),d:dPed===0?`igual ao início do mês (${N(pe.inicio)})`:`<span class="${dPed>0?'up':'down'}">${dPed>0?'▼':'▲'} ${Math.abs(dPed)}</span> desde o início do mês (${N(pe.inicio)})`,s:spark((pe.abertoPorMes||[]).slice(0,m),'#F59E0B'),a:taxa!=null?`<span title="Pedidos concluídos em ${esc(D.mesNome)} (${N(pe.concl)}) sobre os pedidos a tratar no mês: em aberto no início (${N(pe.inicio)}) + recebidos (${N(pe.rec)})">${anel(taxa,'#FBBF24',62,'concluídos')}</span>`:''},
  {r:'Tempo médio de conclusão · '+D.mesNome,v:tm,d:tmD||'sem pedidos concluídos este mês',a:pe.pct7!=null?`<span title="Pedidos concluídos em ${esc(D.mesNome)} resolvidos em até 7 dias">${anel(pe.pct7,'#4ADE80',62,'≤ 7 dias')}</span>`:''},
  {r:'Atividades DISIA · mês',v:N(D.disiaMes),d:variacao(D.disiaMes,D.disiaAnt,D.disiaAntParcial),s:spark((D.disiaPorMes||[]).slice(0,m),'#C4B5FD')},
  {r:'Quilómetros no ano',v:N(D.kmAno),d:`${N(D.kmMes)} km em ${N(D.diasMes)} dias no terreno este mês`,s:spark((D.kmPorMes||[]).slice(0,m),'#9FD3F0')},
  {c:'so-compacta',r:'Equipamento obsoleto',v:N(D.obsoletos),d:`de ${N((D.parque||{}).total)} equipamentos em uso`,a:anel((D.parque||{}).total?100*D.obsoletos/D.parque.total:0,'#FCA5A5')}];
 document.getElementById('hero').innerHTML=k.map(x=>`<div class="hk ${x.c||''}"><div class="r">${x.r}</div><div class="v">${x.v}</div><div class="d">${x.d}</div>${x.s||''}${x.a||''}</div>`).join('');
 document.getElementById('faixa').innerHTML=[[D.agrupamentos,'agrupamentos'],[D.escolasAtivas,'escolas e JI ativos'],[D.edificios,'edifícios'],[D.jiIntegrados,'JI integrados'],[D.jiIsolados,'JI isolados'],[D.totalHistorico,'intervenções no histórico'+(D.historicoPorRever?` · <span title="Intervenções com data inválida (ex.: 1900) ou futura — não contadas; corrija a data no módulo Intervenções" style="color:#F59E0B">${N(D.historicoPorRever)} com data por rever</span>`:'')],[D.recolhidos,'computadores recolhidos'],[D.aguardam,'a aguardar entrega']]
  .map(x=>`<div class="m"><b>${N(x[0])}</b><span>${x[1]}</span></div>`).join('');
}

function dentro(c,x,y){let d=false;for(let i=0,j=c.length-2;i<c.length;j=i,i+=2){const xi=c[i],yi=c[i+1],xj=c[j],yj=c[j+1];if((yi>y)!=(yj>y)&&x<(xj-xi)*(y-yi)/(yj-yi)+xi)d=!d}return d}
function mapa(){
 const el=document.getElementById('mapa');const fr=D.freg||[];if(!fr.length){el.innerHTML='<div class="vazio">Mapa indisponível.</div>';return}
 const campo=MAPA==='ano'?'ano':'mes';
 document.getElementById('sMapa').textContent=MAPA==='ano'?`Intervenções por freguesia em ${D.ano} · cada círculo é uma escola`:`Intervenções por freguesia em ${D.mesNome} · cada círculo é uma escola`;
 document.getElementById('tAno').className=MAPA==='ano'?'on':'';document.getElementById('tMes').className=MAPA==='mes'?'on':'';
 const W=520,H=560;let xs=[],ys=[];fr.forEach(f=>{for(let i=0;i<f.c.length;i+=2){xs.push(f.c[i]);ys.push(f.c[i+1])}});
 const x0=Math.min(...xs),x1=Math.max(...xs),y0=Math.min(...ys),y1=Math.max(...ys);const k=Math.cos((y0+y1)/2*Math.PI/180);const e=Math.min((W-20)/((x1-x0)*k),(H-34)/(y1-y0));const ox=(W-(x1-x0)*k*e)/2,oy=8;
 const X=l=>ox+(l-x0)*k*e,Y=l=>oy+(y1-l)*e;
 const pts=D.pontos||[];const tot=fr.map(f=>pts.filter(p=>dentro(f.c,p.lon,p.lat)).reduce((s,p)=>s+(p[campo]||0),0));const mx=Math.max(1,...tot);
 let s=`<svg viewBox="0 0 ${W} ${H}" style="width:100%;height:100%"><defs><filter id="sh"><feDropShadow dx="2" dy="4" stdDeviation="4" flood-color="${P.sombra}" flood-opacity=".2"/></filter></defs><g filter="url(#sh)">`;
 fr.forEach((f,i)=>{let pp='';for(let j=0;j<f.c.length;j+=2)pp+=X(f.c[j])+','+Y(f.c[j+1])+' ';const a=tot[i]?(0.15+0.75*tot[i]/mx)*P.mapaOp:1;s+=`<polygon points="${pp}" fill="${tot[i]?P.mapaCor:P.mapaVazio}" fill-opacity="${a}" stroke="${P.mapaTraco}" stroke-width="1.6"/>`});s+='</g>';
 pts.filter(p=>!p[campo]).forEach(p=>s+=`<circle cx="${X(p.lon)}" cy="${Y(p.lat)}" r="2" fill="${P.pontoVazio}" opacity=".5"><title>${esc(p.n)}</title></circle>`);
 pts.filter(p=>p[campo]).sort((a,b)=>b[campo]-a[campo]).forEach(p=>{const r=3+1.6*Math.sqrt(p[campo]);const cor=MAPA==='ano'?(p.mes?'#F59E0B':P.pontoAno):'#F59E0B';s+=`<circle cx="${X(p.lon)}" cy="${Y(p.lat)}" r="${r}" fill="${cor}" fill-opacity=".9" stroke="${P.mapaTraco}" stroke-width="1"><title>${esc(p.n)}: ${p[campo]} intervenções</title></circle>`});
 fr.forEach((f,i)=>{let a=0,cx=0,cy=0;const Q=[];for(let j=0;j<f.c.length;j+=2)Q.push([X(f.c[j]),Y(f.c[j+1])]);for(let i2=0,j=Q.length-1;i2<Q.length;j=i2++){const cr=Q[j][0]*Q[i2][1]-Q[i2][0]*Q[j][1];a+=cr;cx+=(Q[j][0]+Q[i2][0])*cr;cy+=(Q[j][1]+Q[i2][1])*cr}if(Math.abs(a)<1e-6)return;cx/=3*a;cy/=3*a;const forte=tot[i]&&tot[i]/mx>.5;const nome=f.nome.length>18?f.nome.split(' ').slice(0,2).join(' '):f.nome;s+=`<text x="${cx}" y="${cy-8}" text-anchor="middle" font-size="8.5" font-weight="700" fill="${forte?'#fff':P.rotuloMapa}">${esc(nome)}</text>`});
 s+=`<g transform="translate(12,${H-24})" font-size="10.5" fill="${P.suave}"><rect width="12" height="8" fill="${P.mapaCor}" opacity=".25"/><rect x="12" width="12" height="8" fill="${P.mapaCor}" opacity=".55"/><rect x="24" width="12" height="8" fill="${P.mapaCor}" opacity=".9"/><text x="42" y="8">por freguesia</text><circle cx="130" cy="4" r="5" fill="#F59E0B"/><text x="139" y="8">apoiada em ${esc(D.mesNome)}</text>${MAPA==='ano'?`<circle cx="262" cy="4" r="5" fill="${P.pontoAno}"/><text x="271" y="8">só noutros meses</text>`:''}</g></svg>`;
 el.innerHTML=s}

function meses(){
 const m=D.mesesDecorridos||12;const v=D.porMes;const caixa=document.getElementById('meses');
 // nas vistas Normal/Compacta o gráfico ocupa toda a caixa (que tem outra proporção)
 const W=MODO==='larga'?760:Math.max(480,caixa.clientWidth||760),H=MODO==='larga'?228:Math.max(200,Math.min(560,caixa.clientHeight||228));const ml=36,mb=24,mt=24;const top=Math.max(10,Math.ceil(maxi(v.slice(0,m))/10)*10);const sl=(W-ml-10)/12;
 let s=`<svg viewBox="0 0 ${W} ${H}" style="width:100%;height:100%"><defs><linearGradient id="ga" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${P.barraA}"/><stop offset="1" stop-color="${P.barraB}"/></linearGradient><linearGradient id="gd" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#5EEAD4"/><stop offset="1" stop-color="#0E8A9B"/></linearGradient></defs>`;
 for(let i=0;i<=4;i++){const val=top*i/4,y=H-mb-(H-mb-mt)*i/4;s+=`<line x1="${ml}" x2="${W-10}" y1="${y}" y2="${y}" stroke="${P.borda}"/><text x="${ml-6}" y="${y+4}" font-size="11" fill="${P.fraco}" text-anchor="end">${N(val)}</text>`}
 for(let i=0;i<12;i++){const x=ml+i*sl+sl*.18,w=sl*.64;const atual=i===m-1;if(i<m&&v[i]>0){const h=(H-mb-mt)*v[i]/top;s+=`<rect x="${x}" y="${H-mb-h}" width="${w}" height="${h}" rx="6" fill="url(#${atual?'gd':'ga'})"/><text x="${x+w/2}" y="${H-mb-h-6}" font-size="12.5" font-weight="700" text-anchor="middle" fill="${atual?P.realce:P.txt}">${v[i]}</text>`}
  s+=`<text x="${x+w/2}" y="${H-6}" font-size="12" text-anchor="middle" fill="${atual?P.forte:P.fraco}" font-weight="${atual?700:400}">${M[i]}</text>`}
 const mm=mesesMedia();const med=soma(v.slice(0,mm))/mm;if(med>0){const ym=H-mb-(H-mb-mt)*med/top;s+=`<line x1="${ml}" x2="${W-10}" y1="${ym}" y2="${ym}" stroke="#F59E0B" stroke-width="2" stroke-dasharray="7 5"/><text x="${ml+6}" y="${mt-8}" font-size="12" font-weight="700" fill="#D97706">— média mensal ${N(med,1)}${D.mesCompleto?'':' (meses completos)'}</text>`}
 document.getElementById('meses').innerHTML=s+'</svg>';
 // calendário
 const ano=D.ano,mes=D.mesNum;const dias=new Date(ano,mes,0).getDate();const desl=(new Date(ano,mes-1,1).getDay()+6)%7;const sem=Math.ceil((desl+dias)/7);const hoje=D.diaHoje||dias;
 let c=`<div style="display:grid;grid-template-columns:repeat(7,1fr);gap:5px;height:100%;grid-template-rows:18px repeat(${sem},1fr)">`;
 ['Seg','Ter','Qua','Qui','Sex','Sáb','Dom'].forEach((n,i)=>c+=`<div style="font-size:11px;color:${i>4?P.fraco:P.suave};opacity:${i>4?.6:1};text-align:center;font-weight:700">${n}</div>`);
 const pd=D.porDia||[],qd=D.disiaPorDia||[];const mxd=maxi(pd);for(let i=0;i<desl;i++)c+='<div></div>';
 for(let d=1;d<=dias;d++){const v2=pd[d-1]||0,q=qd[d-1]||0,fs=((desl+d-1)%7)>4,fut=d>hoje;const a=v2?.25+.75*v2/mxd:0;
  c+=`<div style="border-radius:8px;position:relative;background:${v2?`rgba(${P.cal},${a})`:fs?P.trilho:P.trilho2};border:1px ${d===hoje?'solid '+P.realce:'solid '+(v2?'transparent':P.borda)};opacity:${fut?.45:1};display:flex;align-items:center;justify-content:center"><span style="position:absolute;left:6px;top:3px;font-size:10px;font-weight:700;color:${a>.55?'#fff':P.fraco}">${d}</span>${v2?`<b style="font-size:17px;color:${a>.55?'#fff':P.forte}">${v2}</b>`:''}${q?`<span style="position:absolute;right:4px;top:3px;background:#7C3AED;color:#fff;font-size:9.5px;font-weight:700;border-radius:8px;padding:0 5px">${q}</span>`:''}</div>`}
 document.getElementById('cal').innerHTML=c+'</div>'}

function areas(){
 const el=document.getElementById('areas');const ca=D.catAno||[],cm=D.catMes||[];if(!ca.length){el.innerHTML='<div class="vazio">Sem intervenções com áreas registadas este ano.</div>';return}
 const t=soma(ca.map(x=>x.v));const tam=226,r=tam/2-18,cc=2*Math.PI*r;let o=0,dn=`<svg width="${tam}" height="${tam}" style="flex:none">`;
 ca.forEach(x=>{const f=x.v/t;dn+=`<circle cx="${tam/2}" cy="${tam/2}" r="${r}" fill="none" stroke="${x.cor}" stroke-width="30" stroke-dasharray="${Math.max(0,cc*f-2)} ${cc}" stroke-dashoffset="${-cc*o}" transform="rotate(-90 ${tam/2} ${tam/2})"/>`;o+=f});
 dn+=`<text x="50%" y="48%" text-anchor="middle" font-size="34" font-weight="700" fill="${P.forte}">${N(t)}</text><text x="50%" y="61%" text-anchor="middle" font-size="12.5" fill="${P.suave}">áreas em ${D.ano}</text></svg>`;
 let h=`<div style="display:flex;gap:16px;align-items:center">${dn}<div style="flex:1;min-width:0">`;
 ca.forEach(x=>h+=`<div style="display:flex;font-size:13px;margin:7px 0"><span style="width:10px;height:10px;border-radius:3px;background:${x.cor};margin:4px 8px 0 0;flex:none"></span><b class="trunc" style="color:${P.forte}">${esc(x.n)}</b><span style="margin-left:auto;color:${P.suave};padding-left:6px">${N(100*x.v/t)}%</span></div>`);
 h+=`</div></div><div style="margin-top:12px;font-size:13px;font-weight:700;color:${P.forte}">Em ${esc(D.mesNome)} <span style="font-weight:400;color:${P.suave}">(${N(soma(cm.map(x=>x.v)))} áreas intervencionadas)</span></div>`;
 if(!cm.length)h+=`<div class="vazio" style="flex:none;margin-top:16px">Ainda sem intervenções este mês.</div>`;
 const mx=maxi(cm.map(x=>x.v));cm.forEach(x=>h+=`<div style="display:flex;align-items:center;gap:10px;margin-top:8px;font-size:12.5px"><span class="trunc" style="width:150px;color:${P.txt}">${esc(x.n)}</span><div style="flex:1;height:14px;background:${P.trilho};border-radius:7px;overflow:hidden"><div style="width:${100*x.v/mx}%;height:100%;background:${x.cor};border-radius:7px"></div></div><b style="width:28px;text-align:right;color:${P.forte}">${x.v}</b></div>`);
 el.innerHTML=h}

function pedidos(){
 const pe=D.ped||{};const el=document.getElementById('pedidos');const W=520,H=180,b=H-28;
 const st=[['Início do mês',pe.inicio||0,0,pe.inicio||0,P.inicio],['Recebidos',pe.rec||0,pe.inicio||0,(pe.inicio||0)+(pe.rec||0),'#2E75B6'],['Concluídos',pe.concl||0,(pe.inicio||0)+(pe.rec||0)-(pe.concl||0),(pe.inicio||0)+(pe.rec||0),'#16A34A'],['Em aberto',pe.fim||0,0,pe.fim||0,'#F59E0B']];
 const mx=Math.max(1,...st.map(x=>x[3]))*1.15;let s=`<svg viewBox="0 0 ${W} ${H}" style="width:100%;height:${H}px;flex:none">`;const sl=W/4;
 st.forEach((x,i)=>{const y1=b-(b-22)*x[3]/mx,y0=b-(b-22)*x[2]/mx;s+=`<rect x="${i*sl+sl*.2}" y="${y1}" width="${sl*.6}" height="${Math.max(2,y0-y1)}" rx="7" fill="${x[4]}"/><text x="${i*sl+sl/2}" y="${y1-8}" text-anchor="middle" font-size="17" font-weight="700" fill="${i===0?P.forte:x[4]}">${i===1&&x[1]?'+':i===2&&x[1]?'−':''}${x[1]}</text><text x="${i*sl+sl/2}" y="${H-8}" text-anchor="middle" font-size="12.5" fill="${P.suave}">${x[0]}</text>`;
  if(i<3){const yl=b-(b-22)*(i===0?x[3]:i===1?x[3]:st[2][2])/mx;s+=`<line x1="${i*sl+sl*.8}" x2="${(i+1)*sl+sl*.2}" y1="${yl}" y2="${yl}" stroke="${P.fraco}" stroke-dasharray="4 3"/>`}});
 let h=s+'</svg><div style="display:flex;gap:6px;margin:6px 0 6px;flex-wrap:wrap">'+(pe.idade||[]).map((x,i)=>`<span class="badge" style="background:${P.bdg[i][0]};color:${P.bdg[i][1]}">${esc(x.n)}: ${x.v}</span>`).join('')+'</div>';
 const ab=pe.abertos||[];if(!ab.length)h+='<div class="vazio">Não há pedidos por resolver.</div>';else{h+='<div class="lista" style="overflow:hidden;flex:1;min-height:0">';
 ab.forEach(p=>{const k=p.dias>21?3:p.dias>7?1:4;h+=`<div class="it"><span class="badge" style="background:${P.bdg[k][0]};color:${P.bdg[k][1]};min-width:46px;text-align:center">${p.dias} d</span><div style="flex:1;min-width:0"><b class="trunc" style="display:block;color:${P.forte}">${esc(p.e)}</b><div class="trunc" style="color:${P.suave};font-size:12px">${esc(p.r)}</div></div><span style="font-size:12px;font-weight:700;color:${p.cor};white-space:nowrap">${esc(p.est)}</span></div>`});h+='</div>'}
 el.innerHTML=h}

function agrupamentos(){
 const el=document.getElementById('agr');const a=D.agrAno||[];if(!a.length){el.innerHTML='<div class="vazio">Sem intervenções este ano.</div>';return}
 const mx=maxi(a.map(x=>x.v));const mes=D.mesNum-1;let h='<div style="display:flex;flex-direction:column;justify-content:space-around;flex:1">';
 a.forEach(x=>{const m=x.pm?x.pm[mes]||0:0;h+=`<div style="display:flex;align-items:center;gap:12px"><b style="width:44px;font-size:14px;color:${TEMA==='escuro'?'#7DD3FC':'#1F4E79'}">${esc(x.a)}</b><div style="flex:1;height:26px;background:${P.trilho};border-radius:8px;position:relative"><div style="width:${100*x.v/mx}%;height:100%;border-radius:8px;background:linear-gradient(90deg,${P.barraAgr})"></div>${m?`<div style="position:absolute;left:0;top:30%;height:40%;width:${Math.max(1.5,100*m/mx)}%;background:#F59E0B;border-radius:4px;box-shadow:0 0 0 2px ${TEMA==='escuro'?'#0F192C':'#fff'}"></div>`:''}</div><b style="width:36px;text-align:right;font-size:15px;color:${P.forte}">${x.v}</b><span style="width:56px;font-size:12px;color:${m?P.bdg[1][1]:P.fraco};font-weight:700">${m?'+'+m+' mês':'—'}</span></div>`});
 el.innerHTML=h+'</div>'}

function matriz(){
 const el=document.getElementById('matriz');const a=D.agrAno||[];const m=D.mesesDecorridos||12;
 let h='';if(a.length){const mx=maxi(a.flatMap(x=>(x.pm||[]).slice(0,m)));h+=`<div style="display:grid;grid-template-columns:48px repeat(${m},1fr) 40px;gap:3px;font-size:11px">`;
 h+='<div></div>'+M.slice(0,m).map((n,i)=>`<div style="text-align:center;color:${i===m-1?P.forte:P.fraco};font-weight:700">${n}</div>`).join('')+`<div style="text-align:center;color:${P.fraco};font-weight:700">Total</div>`;
 a.forEach(x=>{h+=`<div style="font-weight:700;color:${TEMA==='escuro'?'#7DD3FC':'#1F4E79'};align-self:center">${esc(x.a)}</div>`;(x.pm||[]).slice(0,m).forEach((v,i)=>{const op=v?.15+.85*v/mx:0;h+=`<div style="height:21px;border-radius:5px;display:flex;align-items:center;justify-content:center;background:${v?`rgba(${P.matriz},${op})`:P.trilho2};color:${op>.5?'#fff':P.txt};font-weight:600;${i===m-1?`outline:2px solid ${P.realce};outline-offset:-1px`:''}">${v||''}</div>`});h+=`<div style="text-align:center;font-weight:700;color:${P.forte};align-self:center">${x.v}</div>`});h+='</div>'}
 const lado=MODO!=='larga';if(lado)h=`<div>${h}</div><div>`;const te=D.topEscolas||[];if(te.length){h+=`<div style="margin-top:${lado?0:14}px;font-size:13px;font-weight:700;color:${P.forte}">Escolas mais apoiadas em ${D.ano}</div>`;const mt=maxi(te.map(x=>x.v));
 te.slice(0,5).forEach((e,i)=>h+=`<div style="display:flex;align-items:center;gap:10px;margin-top:6px;font-size:12.5px"><span style="width:22px;height:22px;flex:none;border-radius:50%;background:${i===0?'#F59E0B':P.borda};color:${i===0?'#fff':P.txt2};display:inline-flex;align-items:center;justify-content:center;font-weight:700;font-size:11px">${i+1}</span><span class="trunc" style="flex:1.6;color:${P.forte}">${esc(e.n)}</span><span style="width:34px;color:${TEMA==='escuro'?'#7DD3FC':'#1F4E79'};font-weight:700">${esc(e.a)}</span><div style="flex:1;height:10px;background:${P.trilho};border-radius:5px"><div style="width:${100*e.v/mt}%;height:100%;background:${P.top};border-radius:5px"></div></div><b style="width:22px;text-align:right;color:${P.forte}">${e.v}</b></div>`)}
 if(lado)h+='</div>';el.innerHTML=h||'<div class="vazio">Sem intervenções este ano.</div>'}

function parque(){
 const Q=D.parque||{};const tot=Q.total||1;
 function g(v,n,cor){const p=100*(v||0)/tot,r=34,c=2*Math.PI*r*.75;return `<div style="text-align:center"><svg width="92" height="80"><circle cx="46" cy="46" r="${r}" fill="none" stroke="${P.gaugeFundo}" stroke-width="10" stroke-dasharray="${c} 999" transform="rotate(135 46 46)" stroke-linecap="round"/><circle cx="46" cy="46" r="${r}" fill="none" stroke="${cor}" stroke-width="10" stroke-dasharray="${c*p/100} 999" transform="rotate(135 46 46)" stroke-linecap="round"/><text x="46" y="51" text-anchor="middle" font-size="18" font-weight="700" fill="${P.forte}">${N(v)}</text></svg><div style="font-size:11.5px;color:${P.suave};margin-top:-10px">${n}</div></div>`}
 let h=`<div style="display:grid;grid-template-columns:repeat(4,1fr);gap:2px">${g(Q.computadores,'computadores','#2E75B6')}${g(Q.secretaria,'secretária','#3B82F6')}${g(Q.portateis,'portáteis','#2AB7CA')}${g(Q.projetores,'projetores','#7C3AED')}${g(Q.monitores,'monitores','#0E8A9B')}${g(Q.impressoras,'impressoras','#F59E0B')}${g(Q.ap,'access points','#16A34A')}${g(Q.switches,'switches','#64748B')}</div>`;
 function seg(t,itens){const s=soma(itens.map(x=>x[1]));if(!s)return '';return `<div style="margin-top:10px;font-size:12.5px;font-weight:700;color:${P.forte}">${t}</div><div style="display:flex;height:22px;border-radius:7px;overflow:hidden;margin-top:5px">${itens.filter(x=>x[1]).map(x=>`<div style="width:${100*x[1]/s}%;background:${x[2]};color:#fff;font-size:11px;font-weight:700;display:flex;align-items:center;justify-content:center">${100*x[1]/s>8?Math.round(100*x[1]/s)+'%':''}</div>`).join('')}</div><div style="display:flex;gap:12px;margin-top:4px;font-size:11.5px;color:${P.suave};flex-wrap:wrap">${itens.map(x=>`<span><b style="color:${x[2]}">■</b> ${x[0]} ${N(x[1])}</span>`).join('')}</div>`}
 const di=D.discos||{},ob=D.obso||{};
 h+=seg('Discos dos computadores',[['HDD',di.hdd,'#DC2626'],['SSD',di.ssd,'#2E75B6'],['NVMe',di.nvme,'#0E8A9B']]);
 h+=seg('Obsolescência do parque',[['Atual',ob.atual,'#22C55E'],['A monitorizar',ob.monit,'#F59E0B'],['Obsoleto',ob.obsoleto,'#EF4444'],['Sem dados',ob.sem,'#94A3B8']]);
 document.getElementById('parque').innerHTML=h}

function disia(){
 const S=D.siga||{};document.getElementById('sDisia').textContent=`Operações de ${D.mesNome} e últimas atividades`;
 let h=`<div class="mini"><div style="border-color:#2E75B6"><b>${N(S.tip)}</b><span>tipificações</span></div><div style="border-color:#2AB7CA"><b>${N(S.est)}</b><span>estados corrigidos</span></div><div style="border-color:#F59E0B"><b>${N(S.pw)}</b><span>palavras-passe</span></div><div style="border-color:#7C3AED"><b>${N(S.ut)}</b><span>utilizadores</span></div></div>`;
 const dc=D.disiaCat||[];const tot=soma(dc.map(x=>x.v));h+=`<div style="margin-top:12px;font-size:12.5px;font-weight:700;color:${P.forte}">Atividades DISIA por categoria <span style="font-weight:400;color:${P.suave}">(${N(tot)} em ${esc(D.mesNome)})</span></div>`;
 if(tot)h+=`<div style="display:flex;height:16px;border-radius:6px;overflow:hidden;margin-top:6px">${dc.map(x=>`<div title="${esc(x.n)}" style="width:${100*x.v/tot}%;background:${x.cor}"></div>`).join('')}</div><div style="display:flex;flex-wrap:wrap;gap:3px 12px;margin-top:5px;font-size:11px;color:${P.suave}">${dc.map(x=>`<span><b style="color:${x.cor}">■</b> ${esc(x.n)} ${x.v}</span>`).join('')}</div>`;
 const rc=D.disiaRecentes||[];h+=`<div style="margin-top:10px;font-size:12.5px;font-weight:700;color:${P.forte}">Últimas atividades</div><div class="lista" style="overflow:hidden;flex:1;min-height:0">`;
 rc.forEach(a=>h+=`<div class="it"><span style="width:4px;align-self:stretch;border-radius:2px;background:${a.cor};flex:none"></span><div style="flex:1;min-width:0"><div class="trunc" style="font-size:11.5px;color:${P.suave}">${esc(a.d)} · ${esc(a.l)}</div><div class="trunc" style="color:${P.forte}">${esc(a.t)}</div></div></div>`);
 document.getElementById('disia').innerHTML=h+'</div>'}

function pendentes(){
 const el=document.getElementById('pend');const esc1=D.pendentesEscola||0,disi=(D.pendentesDisia||0)+(D.pendentesAtividadesDisia||0);
 let h=`<div class="mini" style="grid-template-columns:repeat(3,1fr)"><div style="border-color:#DC2626"><b>${N(D.pedidosNaoConcluidos)}</b><span>pedidos não concluídos</span></div><div style="border-color:#F59E0B"><b>${N(D.atividadesNaoConcluidas)}</b><span>atividades DISIA por concluir</span></div><div style="border-color:#2AB7CA"><b>${N(D.recolhidos)}</b><span>computadores fora da escola</span></div></div>`;
 const t=esc1+disi;h+=`<div style="margin-top:14px;font-size:12.5px;font-weight:700;color:${P.forte}">Pendentes — escola vs. DISIA</div>`;
 if(t){h+=`<div style="display:flex;height:26px;border-radius:8px;overflow:hidden;margin-top:6px">${esc1?`<div style="width:${100*esc1/t}%;background:#F59E0B;color:#fff;font-weight:700;font-size:12px;display:flex;align-items:center;justify-content:center">${esc1}</div>`:''}${disi?`<div style="width:${100*disi/t}%;background:#7C3AED;color:#fff;font-weight:700;font-size:12px;display:flex;align-items:center;justify-content:center">${disi}</div>`:''}</div>
  <div style="display:flex;gap:14px;margin-top:5px;font-size:11.5px;color:${P.suave}"><span><b style="color:#F59E0B">■</b> Escola: pedidos não concluídos</span><span><b style="color:#7C3AED">■</b> DISIA: atividades por concluir e equipamento por devolver (sem atividade em curso)</span></div>`}
 else h+=`<div style="margin-top:6px;font-size:12.5px;color:${P.suave}">Nada pendente.</div>`;
 function destaque(rot,o,cor){return `<div style="margin-top:12px;display:flex;align-items:center;gap:12px;padding:10px 12px;border-radius:12px;background:${P.trilho2}"><div style="width:44px;height:44px;border-radius:12px;background:${cor};color:#fff;font-size:18px;font-weight:700;display:flex;align-items:center;justify-content:center;flex:none">${N(o.v)}</div><div style="min-width:0"><div style="font-size:11.5px;color:${P.suave}">${rot}</div><div class="trunc" style="font-size:13.5px;font-weight:700;color:${P.forte}">${esc(o.n)}</div></div></div>`}
 const te=D.topEscolaSempre||{},ta=D.topAgrupamentoSempre||{};
 h+=destaque('Escola mais intervencionada (sempre)',te,'#7C3AED')+destaque('Agrupamento mais intervencionado (sempre)',ta,'#1F4E79');
 el.innerHTML=h}

function catagr(){
 const el=document.getElementById('catagr');const fonte=CATAGR==='ano'?D.catAgrAno:D.catAgrMes;
 document.getElementById('sCatAgr').textContent=CATAGR==='ano'?`Intervenções por área em cada agrupamento, em ${D.ano}`:`Intervenções por área em cada agrupamento, em ${D.mesNome}`;
 document.getElementById('tCaAno').className=CATAGR==='ano'?'on':'';document.getElementById('tCaMes').className=CATAGR==='mes'?'on':'';
 if(!fonte||!fonte.agr||!fonte.agr.length){el.innerHTML='<div class="vazio">Sem intervenções neste período.</div>';return}
 const tots=fonte.agr.map((_,i)=>soma(fonte.series.map(s=>s.v[i]||0)));const mx=maxi(tots);
 const ordem=fonte.agr.map((a,i)=>i).sort((a,b)=>tots[b]-tots[a]);
 let h='<div style="display:flex;flex-direction:column;justify-content:space-around;flex:1;min-height:0">';
 ordem.forEach(i=>{h+=`<div style="display:flex;align-items:center;gap:10px"><b style="width:44px;font-size:13px;color:${TEMA==='escuro'?'#7DD3FC':'#1F4E79'}">${esc(fonte.agr[i])}</b><div style="flex:1;height:20px;background:${P.trilho};border-radius:6px;overflow:hidden;display:flex"><div style="width:${100*tots[i]/mx}%;display:flex;height:100%">${fonte.series.map(s=>{const v=s.v[i]||0;return v?`<div title="${esc(s.n)}: ${v}" style="flex:${v};background:${s.cor}"></div>`:''}).join('')}</div></div><b style="width:30px;text-align:right;color:${P.forte}">${tots[i]}</b></div>`});
 h+=`</div><div style="display:flex;flex-wrap:wrap;gap:3px 12px;margin-top:8px;font-size:11px;color:${P.suave}">${fonte.series.map(s=>`<span><b style="color:${s.cor}">■</b> ${esc(s.n)}</span>`).join('')}</div>`;
 el.innerHTML=h}

function render(){
 P=PAL[TEMA]||PAL.claro;document.body.className=TEMA+' '+MODO;
 document.getElementById('sit').textContent='— '+(D.refTexto||'');
 document.getElementById('hora').innerHTML=`<span class="vivo"></span>atualizado às ${esc(D.hora||'')}`;
 document.getElementById('btnTema').textContent=TEMA==='escuro'?'Tema claro':'Tema escuro';
 const partes=[hero,mapa,meses,areas,pedidos,agrupamentos,matriz,parque,disia,pendentes,catagr];
 partes.forEach(f=>{try{f()}catch(e){console.error(f.name,e)}});
}
window.atualizar=d=>{D=d;render()};
window.definirTema=t=>{TEMA=t;render()};
document.getElementById('btnTema').onclick=()=>{TEMA=TEMA==='escuro'?'claro':'escuro';render();enviar('tema:'+TEMA)};
document.getElementById('btnClassica').onclick=()=>enviar('classica');
document.getElementById('tAno').onclick=()=>{MAPA='ano';mapa()};
document.getElementById('tMes').onclick=()=>{MAPA='mes';mapa()};
document.getElementById('tCaAno').onclick=()=>{CATAGR='ano';catagr()};
document.getElementById('tCaMes').onclick=()=>{CATAGR='mes';catagr()};
MODO=['larga','normal','compacta'].includes(MODO_ESCOLHIDO)?MODO_ESCOLHIDO:modoPelaLargura();
ajustar();render();
</script></body></html>

"""";
}

/// <summary>Preferências do Centro de Controlo: tema próprio (pode ser escuro com a aplicação em
/// claro — útil num monitor de parede) e escolha da vista clássica durante a sessão.</summary>
internal static class PreferenciasCentroControlo
{
    /// <summary>Escolhida no botão "Vista clássica": vale até fechar a aplicação.</summary>
    public static bool PreferirVistaClassica { get; set; }

    /// <summary>v16.22: o Dashboard moderno usa sempre o tema da aplicação. O botão de tema da
    /// página muda o tema da aplicação inteira (barra lateral, janelas, Administração...).</summary>
    public static bool TemaEscuro
    {
        get => ThemeService.TemaAtual == TemaAplicacao.Escuro;
        set => ThemeService.Aplicar(value ? TemaAplicacao.Escuro : TemaAplicacao.Claro);
    }
}
