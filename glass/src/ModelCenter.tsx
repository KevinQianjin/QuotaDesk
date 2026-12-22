import {useEffect,useState} from 'react'
import {Activity,ArrowDown,ArrowUp,ArrowUpRight,Bell,Check,ChevronRight,Clock3,Filter,Layers3,Maximize2,Minimize2,Pin,Settings2,TriangleAlert} from 'lucide-react'
import {Btn,Logo,Modal,Surface,Toggle} from './common'
import {t} from './bridge'
import {Inspector} from './Inspector'
import {marker,parameterName} from './conversations'
import {age,runtime,alertNames,command,model,save,source,strength,useStartSignal,type MonitorState,type Platform,type Observation} from './inspectorLogic'
import './center.css'

const platforms:Platform[]=['Codex','Antigravity','DeepSeek']
type Page='all'|Platform
type Layout={order:Platform[],opacity:number}
export type CenterData=Record<Platform,MonitorState>&{layout:Layout,embedded:boolean,compact:boolean,provider:Page,open:number,detail?:string}
const title=()=>t('Model Monitor','監測中心')
const disabled=(d:MonitorState)=>d.paused?t('Paused','已暫停'):!source(d)?t('Connect','連接來源'):d.error?t('Check sources','檢查來源'):null
const evidence=(name:Platform)=>name==='DeepSeek'?t('QuotaDesk API calls','QuotaDesk API 請求'):name==='Codex'?t('Requests & effort','請求與思考強度'):t('Local model activity','本機模型活動')
const change=(next:Layout)=>command('layout',JSON.stringify(next))
type Open=(p:Page,id?:string)=>void
function Sources({layout,close}:{layout:Layout,close:()=>void}){
  const [order,sort]=useState(layout.order),[opacity,set]=useState(layout.opacity)
  function move(i:number,n:number){const copy=[...order];copy.splice(n,0,...copy.splice(i,1));sort(copy)}
  return <Modal title={t('Display','顯示設定')} icon={<Settings2/>} close={close}>
    <div className="mc-display">
      <p>{t('Choose the platforms to show in All and in the compact window. Hiding a platform keeps its monitoring settings.','設定「全部」與精簡視窗的顯示順序。隱藏平台不影響監測設定。')}</p>
      {[...order,...platforms.filter(k=>!order.includes(k))].map((k,i)=>{
        const on=order.includes(k)
        return <div className="line" key={k}><Logo id={k}/><b>{k}</b>
          {on&&<><Btn cls="square" disabled={!i} label={k+t(' up',' 上移')} click={()=>move(i,i-1)}><ArrowUp/></Btn>
          <Btn cls="square" disabled={i===order.length-1} label={k+t(' down',' 下移')} click={()=>move(i,i+1)}><ArrowDown/></Btn></>}
          <Toggle value={on} label={k} change={v=>sort(v?[...order,k]:order.length>1?order.filter(x=>x!==k):order)}/>
        </div>
      })}
      <label>{t('Separate window opacity','獨立視窗不透明度')} · {opacity}%
        <input type="range" min={55} max={100} step={5} value={opacity} onChange={e=>set(+e.currentTarget.value)}/></label>
      <Btn primary click={()=>{change({order,opacity});close()}}>{t('Apply','套用')}</Btn>
    </div>
  </Modal>
}
function Mark({r}:{r?:Observation}){
  const kind=r?marker(r):'empty'
  return <i className="mc-dot" data-status={kind}>{kind==='match'?<Check/>:kind==='conflict'||kind==='warning'?<TriangleAlert/>:<Activity/>}</i>
}
function Summary({d,name,now,select,mini=false}:{d:MonitorState,name:Platform,now:number,select:Open,mini?:boolean}){
  const r=d.rows[0],signal=useStartSignal(d.signal),hint=disabled(d),newest=signal||r
  const power=newest?.effort
  const value=hint||signal?.model||(r?model(r):t('Waiting for activity','等待新請求'))
  const label=hint?evidence(name):d.alert?alertNames()[d.alert]:signal?t('New request','收到新請求'):r?parameterName(r):evidence(name)
  if(mini)return <button className="mc-strip" title={name+' · '+label} onClick={()=>select(name,d.alertId||undefined)}>
    <Logo id={name}/><b>{value}</b><small>{!hint&&strength(power||null)}</small>{d.alert?<Bell/>:<Mark r={hint||signal?undefined:r}/>}</button>
  return <Surface className={'mc-tile mc-'+name}>
    <button title={value+' · '+label} onClick={()=>select(name,d.alertId||undefined)} aria-label={name+' · '+value}>
      <span className="mc-name"><Logo id={name}/><b>{name}</b><ChevronRight/></span>
      <span className="mc-main"><strong>{value}</strong>
        {!hint&&newest&&<small>{power?strength(power):t('Effort unavailable','未取得強度')}</small>}</span>
      <span className="mc-description" data-alert={!!d.alert}>{d.alert?<Bell/>:<Mark r={hint||signal?undefined:r}/>}<span>{label}</span></span>
      <span className="mc-time">{hint?'':signal?t('New request','收到新請求'):runtime(r?.activity)||t('Idle','閒置')}{!hint&&newest?' · '+age(newest.at,now):''}</span>
    </button>
  </Surface>
}
function Log({d,open,now}:{d:CenterData,open:Open,now:number}){
  const [warnings,filter]=useState(false)
  const feed=d.layout.order.flatMap(name=>d[name].rows.map(r=>({name,r}))).filter(x=>!warnings||x.r.flags.some(f=>f!=='child')).sort((a,b)=>b.r.at-a.r.at).slice(0,32)
  return <Surface className="mc-feed">
    <header><Clock3/><b>{t('Recent activity','最近動態')}</b><button aria-pressed={warnings} onClick={()=>filter(!warnings)}>
      <Filter/>{t('Changes only','只看變化')}</button></header>
    <div className="scroll">{feed.length?feed.map(({name,r})=>
      <button key={name+r.id} className="mc-log" onClick={()=>open(name,r.id)}>
        <Logo id={name}/><strong>{model(r)}</strong><span>{strength(r.effort)}</span>
        <small data-alert={r.flags.length>0}>{r.flags.length?alertNames()[r.flags[0]]:parameterName(r)}</small>
        <time>{age(r.at,now)}</time><ChevronRight/>
      </button>):<div className="mc-empty"><Layers3/>{warnings?t('No changes recorded','暫無變化'):t('Choose a platform above to connect it.','選取上方平台即可連接來源。')}</div>}</div>
  </Surface>
}
export function ModelCenter({data:d}:{data:CenterData}){
  const [current,select]=useState<Page>(d.provider),[detail,show]=useState<string|undefined>(d.detail),[settings,configure]=useState(false)
  const [now,setTime]=useState(Date.now)
  useEffect(()=>{const id=setInterval(()=>setTime(Date.now()),3000);return ()=>clearInterval(id)},[])
  useEffect(()=>{select(d.provider);show(d.detail)},[d.open])
  useEffect(()=>{
    if(!d.compact)return
    function key(e:KeyboardEvent){if(e.key==='Escape')command('compact')}
    addEventListener('keydown',key);return ()=>removeEventListener('keydown',key)
  },[d.compact])
  const open:Open=(name,id)=>{show(id);select(name);if(d.compact)command('compact')}
  const pin=<Btn cls={'square '+(d.Codex.prefs.pin?'mc-pin':'')} label={d.Codex.prefs.pin?t('Unpin window','取消置頂'):t('Keep on top','視窗置頂')} click={()=>save(d.Codex,{pin:!d.Codex.prefs.pin})}><Pin/></Btn>
  if(d.compact)return <div className="mc-compact"><Surface className="mc-box">
    <header><Activity/><b>{title()}</b>{pin}<Btn cls="square" label={t('Expand window','展開視窗')} click={()=>command('compact')}><Maximize2/></Btn></header>
    {d.layout.order.map(k=><Summary key={k} name={k} d={d[k]} select={open} now={now} mini/>)}
  </Surface></div>
  return <section className={'mc cm-screen '+(d.embedded?'mc-embedded':'mc-standalone')}>
    <header className="mc-title"><h1>{title()}</h1>
      <Btn cls="square" label={t('Display','顯示設定')} click={()=>configure(true)}><Settings2/></Btn>
      {d.embedded?<Btn cls="mc-pop" label={t('Open separate window','獨立開啟')} click={()=>command('pop',current)}><ArrowUpRight/><span>{t('Open window','獨立開啟')}</span></Btn>:
        <>{pin}<Btn cls="square" label={t('Compact window','精簡視窗')} click={()=>command('compact')}><Minimize2/></Btn></>}
    </header>
    <div className="mc-platforms">{(['all',...platforms] as Page[]).map(k=>
      <button key={k} aria-label={k==='all'?t('All platforms','全部平台'):k} aria-pressed={current===k} onClick={()=>open(k)}>
        {k==='all'?<Activity/>:<Logo id={k}/>}<span>{k==='all'?t('All','全部'):k}</span>{k!=='all'&&d[k].alert&&<i/>}
      </button>)}</div>
    {current==='all'?<div className="mc-overall">
      <div className="mc-tiles">{d.layout.order.map(k=><Summary key={k} name={k} d={d[k]} select={open} now={now}/>)}</div>
      <Log d={d} open={open} now={now}/>
    </div>:<Inspector key={current+':'+(detail||'')+d.open} data={d[current]} nested focus={detail}/>}
    {settings&&<Sources layout={d.layout} close={()=>configure(false)}/>}
  </section>
}
