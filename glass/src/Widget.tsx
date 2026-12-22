import {useLayoutEffect,useState,useRef,type CSSProperties} from 'react'
import {count,runtime,strength,age,alertNames,useStartSignal,type Badge} from "./inspectorLogic"
import {Check,AlertCircle,Pause,ChevronLeft,ChevronRight,GripVertical,Settings2} from 'lucide-react'
import {send,t,useStateData} from './bridge'
import {Actor,Ring,Surface} from './common'

function useWidgetViewport(){
  const [size,resize]=useState([innerWidth,innerHeight])
  useLayoutEffect(()=>{
    let monitor:MediaQueryList
    function readSize(){resize([innerWidth,innerHeight])}
    function measure(){
      monitor?.removeEventListener('change',measure)
      monitor=matchMedia('(resolution: '+devicePixelRatio+'dppx)')
      monitor.addEventListener('change',measure)
      send('scale',String(Math.round(devicePixelRatio*1000)))
      readSize()
    }
    measure()
    window.addEventListener('resize',readSize)
    return ()=>{window.removeEventListener('resize',readSize);monitor.removeEventListener('change',measure)}
  },[])
  return size
}

function useReading(badge?:Badge){
  const start=useStartSignal(badge?.signal)
  if(!badge||!start||badge.state==='paused'||badge.state==='offline')return badge
  return {...badge,state:'recent',at:start.at,model:start.model,effort:start.effort,
    parameters:badge.startParameters,context:undefined,link:undefined,kind:null}
}

function hoverDetails(m:Badge){
  const c=m.context
  if(!c||m.state==='offline'||m.state==='paused')return []
  return [c.title,
    [c.turns?t(c.turns+' recent turns',c.turns+' 個近期輪次'):null,c.calls?t(c.calls+' requests this turn', '本輪 '+c.calls+' 次請求'):null,
      c.step!=null?t('Step ','步驟 ')+c.step:null,c.invocation!=null?t('Invocation ','呼叫 ')+c.invocation:null].filter(Boolean).join(' · '),
    c.window?t('Context capacity ','上下文容量 ')+count(c.window):runtime(c.activity)]
}
function badgeState(m:Badge){
  if(m.state==='paused'||m.state==='offline')return m.state
  if(m.state==='conflict'||m.parameters==='conflict'||m.parameters==='expected')return 'conflict'
  if(m.parameters==='match'&&m.model&&m.effort)return 'match'
  if(m.state==='recent')return 'recent'
  if(m.kind&&m.kind!=='online')return 'alert'
  return m.state==='incomplete'?'incomplete':'unknown'
}

function badgeLabel(m:Badge){
  const state=badgeState(m)
  const label=state==='match'?t('Parameters match','參數符合'):
    state==='conflict'?(m.parameters==='expected'?t('Outside expected settings','與預期設定不同'):t('Source conflict','來源衝突')):
    state==='paused'?t('Paused','已暫停'):state==='offline'?t('Check sources','檢查來源'):t('Parameters not yet verified','參數待核對')
  const status=m.state==='recent'?t('New request','收到新請求'):m.link==='provisional'?t('Provisional link','暫時關聯'):
    m.state==='incomplete'?t('Incomplete response','回覆未完成'):m.state==='single'?t('One source','單一來源'):null
  return [label,status,m.kind&&alertNames()[m.kind]].filter(Boolean).join(' · ')
}

export function Widget(){
  const {pref,expanded,cards,working,idle,monitor,partners}=useStateData()!
  const reading=useReading(monitor),dsReading=useReading(partners?.DeepSeek),agReading=useReading(partners?.Antigravity)
  const shown=cards.filter(c=>c.visible)
  const [width,height]=useWidgetViewport()
  const [start,page]=useState(0)
  const vertical=pref.vertical&&!expanded
  const cells=shown.length+Number(!!pref.actor)
  const length=vertical?height:width,side=vertical?width:height
  // Derive the icon size from both axes, including during a monitor change.
  const diameter=Math.max(1,Math.floor(Math.min(side*.80,(length-22)/Math.max(cells,1)-2)))
  const small=width<260
  const capacity=Math.max(1,Math.floor((height-(small?42:48))/(small?50:46)))
  const offset=expanded&&start<shown.length?Math.floor(start/capacity)*capacity:0
  const paged=expanded&&capacity<shown.length
  const visible=expanded?shown.slice(offset,offset+capacity):shown
  const drag=useRef<{x:number,y:number}|null>(null)
  const style={'--slots':cells,'--dial':diameter+'px','--shade':pref.opacity/100} as CSSProperties
  const settings=t('Widget settings','懸浮窗設定')
  return <div className={'widget-frame '+(pref.blur?'frosted ':'')+(expanded?'expanded ':'')+(idle?'idle':'')} style={style}
    onPointerDown={e=>{drag.current={x:e.screenX,y:e.screenY}}}
    onPointerMove={e=>{
      if(pref.motion&&!matchMedia('(prefers-reduced-motion:reduce)').matches){
        e.currentTarget.style.setProperty('--spot-x',e.clientX+'px')
        e.currentTarget.style.setProperty('--spot-y',e.clientY+'px')
      }
      if(drag.current&&e.buttons===1&&Math.hypot(e.screenX-drag.current.x,e.screenY-drag.current.y)>4){drag.current=null;send('drag')}}}
    onPointerUp={()=>{drag.current=null}} onContextMenu={e=>{e.preventDefault();send('open','settings')}}>
    <div className="lens-light" aria-hidden="true"/>
    <Surface className={'pill '+(vertical?'vertical ':'')+(working?'working':'')}>
      {!expanded&&<GripVertical className="grip"/>}
      {pref.actor&&!expanded&&<Actor name={pref.actor}/>}
      {expanded&&<header className="mini-head">
        {!small&&<strong>QuotaDesk</strong>}
        {paged&&<div className="line">
          <button className="icon" disabled={!offset} aria-label={t('Previous','上一頁')} onClick={()=>page(offset-capacity)}><ChevronLeft/></button>
          <span>{Math.floor(offset/capacity)+1} / {Math.ceil(shown.length/capacity)}</span>
          <button className="icon" disabled={offset+capacity>=shown.length} aria-label={t('Next','下一頁')} onClick={()=>page(offset+capacity)}><ChevronRight/></button>
        </div>}
        <button className="icon" aria-label={settings} title={settings} onClick={()=>send('open','settings')}><Settings2/></button>
      </header>}
      {visible.map((c,i)=>{
        const m=c.id==='Codex'?reading:c.id==='Antigravity'?agReading:c.id==='DeepSeek'?dsReading:undefined
        const ring=<><Ring id={c.id} pct={c.pct} balance={['DeepSeek','Kimi'].includes(c.id)&&c.state!=='Waiting'} low={['Low','Empty'].includes(c.state)}/>
          {m&&<Indicator info={m}/>}</>
        const title=c.title+' · '+(c.value||'—')
        const parameters=m&&m.model?[m.model,strength(m.effort)].join(' · '):''
        const hint=m?[parameters,badgeLabel(m),...hoverDetails(m),m.at?new Date(m.at).toLocaleString():''].filter(Boolean).join('\n'):title
        if(m&&expanded){
          const label=m.model&&m.effort&&m.model.toLowerCase().endsWith('-'+m.effort.toLowerCase())?m.model:parameters
          const below=height-48-(i+1)*(height-48)/visible.length>=90
          const extra=hoverDetails(m).filter(Boolean)
          const popup=width>=252&&extra.length>0&&(below||40+i*(height-48)/visible.length>=90)
          const detail=m.state==='paused'?t('Paused','已暫停'):m.state==='offline'?t('Check sources','檢查來源'):
            badgeState(m)==='conflict'?badgeLabel(m):m.model?(m.state==='setting'?t('Turn · ','本輪 · '):'')+label:t('Waiting for activity','等待新請求')
          return <div className="mini mini-codex" key={c.id+i}>
            <button className="mini-home" onClick={()=>send('open','home')} title={title+"\n"+hint} aria-label={c.title}>
              <span className="mini-symbol">{ring}</span><span className="mini-name">{c.id}</span><b>{c.value||'—'}</b>
            </button>
            <button className="mini-monitor" aria-label={c.id+t(' Monitor',' 監測')} title={popup?undefined:hint} aria-description={hint} onClick={()=>send('open',c.id==='Codex'?'inspector':c.id)}>
              <span>{detail}</span>{m.link==='provisional'?<small>{t('Pending','暫時關聯')}</small>:m.at>0&&<time>{age(m.at,Date.now())}</time>}<ChevronRight/>
            </button>
            {popup&&<div className="mini-context" role="tooltip" data-below={below}>
              <strong>{badgeLabel(m)}</strong>
              {extra.map((text,j)=><span key={j}>{text}</span>)}
            </div>}
          </div>
        }
        return <button className="mini" key={c.id+i} onClick={()=>send('open','home')} aria-label={c.title} title={expanded?title:m?hint:undefined}>
          {ring}
          {expanded&&<><span className="mini-name">{c.id==='Antigravity'?'Antigravity':c.id==='Kimi'?'Kimi':c.title}</span><b>{c.value||'—'}</b></>}
        </button>
      })}
    </Surface>
  </div>
}

function Indicator({info:m}:{info:Badge}){
  const kind=badgeState(m)
  const warning=['offline','conflict','alert','incomplete'].includes(kind)
  return <span className="mini-badge" role="img" aria-label={badgeLabel(m)} data-kind={kind}
    data-active={m.state==='recent'} data-advisory={kind==='match'&&!!m.kind&&m.kind!=='online'} data-pulse={!!m.kind&&m.level===3}>
    {kind==='match'?<Check/>:warning?<AlertCircle/>:kind==='paused'?<Pause/>:null}
  </span>
}
