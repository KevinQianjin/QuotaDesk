import {useLayoutEffect,useState,useRef,type CSSProperties} from 'react'
import {strength,age,alertNames,useStartSignal,type Badge} from "./inspectorLogic"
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

export function Widget(){
  const {pref,expanded,cards,working,idle,monitor,partners}=useStateData()!
  const signal=useStartSignal(monitor?.signal)
  const reading=monitor&&signal?{...monitor,state:'recent',at:signal.at,model:signal.model,effort:signal.effort}:monitor
  const ds=partners?.DeepSeek,dsStart=useStartSignal(ds?.signal)
  const dsReading=ds&&dsStart?{...ds,state:'recent',at:dsStart.at,model:dsStart.model,effort:dsStart.effort}:ds
  const ag=partners?.Antigravity,agStart=useStartSignal(ag?.signal)
  const agReading=ag&&agStart?{...ag,state:'recent',at:agStart.at,model:agStart.model,effort:agStart.effort}:ag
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
        if(m&&expanded){
          const detail=m.state==='paused'?t('Paused','已暫停'):m.state==='offline'?t('Check sources','檢查來源'):
            m.state==='incomplete'?t('Incomplete','未完成'):m.state==='conflict'?t('Source conflict','來源有差異'):m.model?(m.state==='setting'?t('Turn · ','本輪 · '):'')+[m.model,strength(m.effort)].join(' · '):t('Waiting for activity','等待新請求')
          return <div className="mini mini-codex" key={c.id+i}>
            <button className="mini-home" onClick={()=>send('open','home')} title={title} aria-label={c.title}>
              <span className="mini-symbol">{ring}</span><span className="mini-name">{c.id}</span><b>{c.value||'—'}</b>
            </button>
            <button className="mini-monitor" aria-label={c.id+t(' Monitor',' 監測')} title={detail+(m.at?' · '+new Date(m.at).toLocaleString():'')} onClick={()=>send('open',c.id==='Codex'?'inspector':c.id)}>
              <span>{detail}</span>{m.at>0&&<time>{age(m.at,Date.now())}</time>}<ChevronRight/>
            </button>
          </div>
        }
        return <button className="mini" key={c.id+i} onClick={()=>send('open','home')} aria-label={c.title} title={expanded?title:undefined}>
          {ring}
          {expanded&&<><span className="mini-name">{c.id==='Antigravity'?'Antigravity':c.id==='Kimi'?'Kimi':c.title}</span><b>{c.value||'—'}</b></>}
        </button>
      })}
    </Surface>
  </div>
}

function Indicator({info:m}:{info:Badge}){
  const kind=m.kind?(m.kind==='conflict'?'conflict':m.kind==='online'?'match':'alert'):m.state
  const warning=['offline','conflict','alert','incomplete'].includes(kind)
  const label=m.kind?alertNames()[m.kind]:({incomplete:t('Incomplete','未完成'),match:t('Matching model labels','型號標籤一致'),recent:t('New request observed','收到新請求'),offline:t('Check sources','檢查來源'),single:t('One source','單一來源'),setting:t('Turn settings only','僅本輪設定'),conflict:t('Source conflict','來源衝突'),paused:t('Paused','已暫停')} as Record<string,string>)[kind]||t('Waiting for both sources','待雙來源資料')
  return <span className="mini-badge" role="img" aria-label={label} data-kind={kind} data-pulse={!!m.kind&&m.level===3}>
    {kind==='match'?<Check/>:warning?<AlertCircle/>:kind==='paused'?<Pause/>:null}
  </span>
}
