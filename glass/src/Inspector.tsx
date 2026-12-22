import {useState,useEffect,useRef} from 'react'
import {Activity,Bell,Check,ChevronRight,CircleDot,History,Infinity as Loop,Layers,Maximize2,Minimize2,Pause,Pin,Play,RefreshCw,Settings2,TriangleAlert,X} from 'lucide-react'
import {Btn,Logo,Modal,Surface} from './common'
import {t} from './bridge'
import {MonitorSettings,type SettingsPage} from './MonitorSettings'
import {age,runtime,alertNames,command,dispatch,count,efforts,model,save,source,state,status,strength,useStartSignal,type MonitorState,type Observation} from './inspectorLogic'
import {Detail,Metrics,dateTime,provider} from './RequestDetail'
import {Item,Timeline} from './ConversationHistory'
import {codexLink,marker,parameterName,partition,sumRows} from './conversations'
import './inspector.css'

type Tab='overview'|'history'|SettingsPage
function Power({effort,derived}:{effort:string|null,derived?:boolean}){
  if(effort==='persistent')return <div className="cm-power"><Loop/>{strength(effort)}</div>
  const steps=efforts.indexOf(effort||'')
  return <div className="cm-power"><span aria-hidden="true">{efforts.slice(1,-1).map((v,i)=><i key={v} data-on={i<steps}/>)}</span>
    {effort?strength(effort):t('Effort unavailable','未取得強度')}{derived&&<small>{t('Model tier','型號分級')}</small>}</div>
}
function useCompact(){
  const [h,resize]=useState(innerHeight)
  useEffect(()=>{const change=()=>resize(innerHeight);window.addEventListener('resize',change);return ()=>window.removeEventListener('resize',change)},[])
  return h
}
function useNow(){
  const [now,set]=useState(Date.now)
  useEffect(()=>{const timer=window.setInterval(()=>set(Date.now()),3000);return ()=>clearInterval(timer)},[])
  return now
}
function WatchState({recent,agy,activity}:{recent:boolean,agy?:boolean,activity?:string}){
  if(agy&&!recent&&activity)return <span className="cm-watch" data-recent={activity==='busy'} title={t('Latest conversation · local summary','最近對話 · 本機摘要')}>
    {runtime(activity)||t('Idle','閒置')}</span>
  return <span className="cm-watch" data-recent={recent} role="status"
    title={t('A start event is shown for five seconds. A long task may still be running while the monitor is idle.','開始事件只顯示五秒。監測閒置時，較長的任務仍可能執行中。')}>
    {recent?t('New request','收到新請求'):t('Idle','閒置')}
  </span>
}
function PinButton({d}:{d:MonitorState}){
  return <Btn cls={'square '+(d.prefs.pin?'cm-pinned':'')} label={d.prefs.pin?t('Unpin window','取消置頂'):t('Keep on top','視窗置頂')} click={()=>save(d,{pin:!d.prefs.pin})}><Pin/></Btn>
}
function Compact({d}:{d:MonitorState}){
  const signal=useStartSignal(d.signal),now=useNow(),r=d.rows[0]
  const enabled=!!source(d)&&!d.paused
  const name=!source(d)?t('Connect sources','連接資料來源'):d.paused?t('Monitoring paused','監測已暫停'):
    signal?.model||(r?model(r):t('Waiting for activity','等待新請求'))
  const info=d.alert?alertNames()[d.alert]:d.error?t('Check sources','檢查來源'):!enabled?t('Open monitor','開啟監測'):
    signal?'Codex Hooks':r?status(r):t('No recent records','尚無近期記錄')
  const stamp=signal?.at||r?.at
  const expand=()=>command('compact')
  return <section className="cm-pocket"><Surface className="cm-mini">
    <header className="cm-head">
      <div className="line"><Logo id="Codex"/>{enabled?<WatchState recent={!!signal}/>:<strong>Codex</strong>}
        {enabled&&stamp&&<time>{age(stamp,now)}</time>}</div>
      <div className="line"><PinButton d={d}/><Btn cls="square" label={t('Expand window','展開視窗')} click={expand}><Maximize2/></Btn></div>
    </header>
    <button className="cm-summary" title={name} onClick={expand}>
      <strong>{name}</strong>
      {enabled&&(signal||r)&&<b>{strength(signal?signal.effort:r.effort)}</b>}
      <span data-alert={!!d.alert||!!d.error}>{info}<ChevronRight/></span>
    </button>
  </Surface></section>
}
function Overview({d,go,show}:{d:MonitorState,go:(p:Tab)=>void,show:(r:Observation)=>void}){
  const r=d.rows[0],h=useCompact(),now=useNow(),signal=useStartSignal(d.signal)
  const api=d.platform==='DeepSeek',agy=d.platform==='Antigravity'
  const enabled=!!source(d),paused=d.paused,check=enabled||!!d.error
  if(!enabled||paused||(!r&&!signal))return <Surface className="cm-onboard">
    <div className="cm-orb">{paused?<Pause/>:<Layers/>}</div>
    <h2>{d.error&&!paused?t('Check data sources','請檢查資料來源'):paused?t('Monitoring paused','監測已暫停'):!enabled?t('See your requests','查看你的請求'):t('Idle · Waiting for activity','閒置 · 等待新請求')}</h2>
    <p>{paused?t('Resume to check new requests and receive alerts.','恢復後會繼續讀取新請求並發送提醒。'):!enabled?
      api?t('Check the model sent and the model returned on future DeepSeek API requests through QuotaDesk.','核對之後經 QuotaDesk 發出的 DeepSeek API 請求與回傳型號。'):agy?t('Compare Antigravity Hooks and local activity for the app, CLI and IDE.','比對 Antigravity Hooks 和桌面版、CLI、IDE 的本機活動。'):t('Compare Codex Hooks with local records. See your request model and the effort set for each turn.','比對 Codex Hooks 和本機記錄，查看請求型號與本輪設定的思考強度。'):
      api?t('Waiting for the next DeepSeek API call made by QuotaDesk.','等待 QuotaDesk 下一次 DeepSeek API 呼叫。'):agy?t('Complete a local turn or review your Antigravity sources.','請完成一次本機對話，或檢查 Antigravity 來源。'):t('Complete a local Codex turn. Check the connection if no records appear.','請在本機 Codex 完成一輪工作。若仍無資料，請檢查來源連線。')}</p>
    <Btn primary click={()=>paused?dispatch(d,'pause','false'):check?go('sources'):dispatch(d,'source',api?'local':'both')}>
      {paused?t('Resume','恢復監測'):check?t('Check sources','檢查來源'):api?t('Enable API monitoring','啟用 API 監測'):t('Connect both sources','連接雙來源')}
    </Btn>
    {!enabled&&!paused&&<button className="cm-link" onClick={()=>go('sources')}>{t('Source settings','來源設定')} <ChevronRight/></button>}
  </Surface>
  const limit=h>=670?5:h>=580?3:h>=490?2:1
  const setup=d.hooks&&(!d.received||['changed','blocked'].includes(d.setup))&&['absent','existing','upgrade','changed','blocked'].includes(d.setup)
  const name=signal?signal.model:model(r)
  const shownAt=signal?signal.at:r.at
  const latest=signal?undefined:r
  const summary=latest?[latest.projectName,latest.title].filter(Boolean).join(' / '):''
  const rows=latest?d.rows.filter(x=>x.thread===latest.thread):[]
  const calls=rows.filter(x=>x.turn===latest?.turn)
  const n=sumRows(calls)
  const note=api?[t('API model','API 回傳型號'),latest?.reported||'—']:agy?
    [t('Step / call','步驟／呼叫'),(latest?.step??'—')+' / '+(latest?.invocation??'—')]:
    [t('Context capacity','上下文容量'),count(signal?signal.window:r.window)]
  const link=latest&&(latest.result?status(latest):codexLink(latest))
  return <div className="cm-overview">
    <Surface className="cm-hero">
      <div className="cm-status-line">
        {d.error?<span className="cm-watch">{t('Check sources','檢查連線')}</span>:<WatchState recent={!!signal} agy={agy} activity={latest?.activity}/>}
        {signal?<small>{api?'DeepSeek API':agy?'Antigravity Hooks':'Codex Hooks'}</small>:<button className="cm-state" data-state={r.parameters?marker(r):state(r)} onClick={()=>show(r)}>
          {marker(r)==='match'?<Check/>:marker(r)==='conflict'?<TriangleAlert/>:<CircleDot/>}{parameterName(r)}<ChevronRight/>
        </button>}
      </div>
      <button className="cm-model" onClick={()=>signal?go('sources'):show(r)} title={[name,summary].filter(Boolean).join(' · ')}>
        <small>{signal?t('Request model','請求型號'):summary||provider(r)}</small>
        <strong className={name.length>18?'long':''}>{name}</strong>
      </button>
      <Power effort={signal?signal.effort:r.effort} derived={!signal&&r.effortSource==='model-tier'}/>
      {latest&&<div className="cm-unit">
        {link!==parameterName(latest)&&<span>{link}</span>}
        {!api&&!agy&&!r.legacy&&<span>{t(partition(rows,x=>x.turn).length+' recent turns',partition(rows,x=>x.turn).length+' 個近期輪次')}
          {' · '}{n.partial?t(calls.length+' records this turn','本輪 '+calls.length+' 筆記錄'):t(n.size+' requests this turn','本輪 '+n.size+' 次請求')}</span>}
      </div>}
      <Metrics d={d} r={latest}/>
      <div className="cm-facts">
        <div><small>{note[0]}</small><b title={note[1]}>{note[1]}</b></div>
        <div title={dateTime(shownAt)}><small>{t('Last activity','上次活動')}</small><b>{age(shownAt,now)}</b></div>
      </div>
    </Surface>
    <Surface className="cm-recent">
      <button className="cm-more" onClick={()=>go(setup?'sources':'history')}>
        {setup?t('Review Hooks setup','檢查 Hooks 設定'):t('Recent activity','最近動態')}<ChevronRight/>
      </button>
      {d.rows.slice(0,limit).map(item=><Item key={item.id} r={item} open={()=>show(item)}/>)}
    </Surface>
  </div>
}
export function Inspector({data:d,nested=false,focus}:{data:MonitorState,nested?:boolean,focus?:string}){
  const [tab,go]=useState<Tab>(focus==='keys'&&d.platform==='DeepSeek'?'keys':'overview'),[selected,show]=useState<Observation|null>(d.rows.find(r=>r.id===focus)||null)
  const child=!['overview','history','settings'].includes(tab)
  const active=source(d)&&!d.paused
  const wasConnected=useRef(!!source(d))
  useEffect(()=>{
    // Opening the setup view is safe. Installing a receiver still needs a separate review.
    if(d.busy)return
    if(!wasConnected.current&&d.hooks&&d.setup!=='installed')go('sources')
    wasConnected.current=!!source(d)
  },[d.hooks,d.local,d.busy,d.setup])
  const alert=d.alertId?d.rows.find(r=>r.id===d.alertId):undefined
  const problem=d.error||''
  const [dismissed,dismiss]=useState('')
  const warn=!d.alert&&problem&&dismissed!==problem&&tab==='overview'
  const closeNotice=()=>{if(warn)dismiss(problem);else dispatch(d,'dismiss')}
  useEffect(()=>{dismiss('')},[problem])
  useEffect(()=>{show(d.rows.find(r=>r.id===focus)||null)},[d.paused,d.local,d.hooks,d.days,d.folder,d.summaries,focus])
  useEffect(()=>{if(selected&&!d.rows.some(r=>r.id===selected.id))show(null)},[d.rows,selected])
  useEffect(()=>{
    const key=(e:KeyboardEvent)=>{if(e.key==='Escape'&&!document.querySelector('dialog[open]')){
      if(d.compact)command('compact')
      else go(child?'settings':'overview')
    }}
    addEventListener('keydown',key);return ()=>removeEventListener('keydown',key)
  },[child,d.compact])
  if(d.compact)return <Compact d={d}/>
  return <section className="cm">
    {warn||d.alert?<div className="cm-notice" role="status">
      <button onClick={()=>{if(alert)show(alert);else go(warn||d.alert==='offline'||d.alert==='online'?'sources':'alerts');closeNotice()}}>
        <Bell/>{warn?t('Check data sources','請檢查資料來源'):alertNames()[d.alert!]}</button>
      {!nested&&<button aria-label={t('Compact window','精簡視窗')} title={t('Compact window','精簡視窗')} onClick={()=>command('compact')}><Minimize2/></button>}
      <button aria-label={t('Dismiss','關閉提示')} onClick={closeNotice}><X/></button>
    </div>:<header className="cm-head"><div className="line"><Logo id={d.platform||'Codex'}/><h1>{nested?d.platform:t('Codex Monitor','Codex 監測')}</h1></div>
      <div className="line">
        {d.platform==='DeepSeek'&&tab!=='keys'&&<button className="cm-link" onClick={()=>go('keys')}>{t('API keys','API 金鑰')}</button>}
        <Btn cls="square" label={t('Refresh','重新整理')} disabled={d.busy||!active} click={()=>dispatch(d,'refresh')}><RefreshCw/></Btn>
        {source(d)&&<Btn cls="square" label={d.paused?t('Resume','恢復監測'):t('Pause','暫停監測')} click={()=>dispatch(d,'pause',String(!d.paused))}>{d.paused?<Play/>:<Pause/>}</Btn>}
        {!nested&&<><PinButton d={d}/>
        <Btn cls="square" label={t('Compact window','精簡視窗')} click={()=>command('compact')}><Minimize2/></Btn></>}
      </div>
    </header>}
    <div className="cm-body">
      {tab==='overview'?<Overview d={d} go={go} show={show}/>:tab==='history'?<Timeline d={d} show={show}/>:<MonitorSettings d={d} tab={tab} go={go}/>}
    </div>
    <div className="cm-nav">
      {([['overview',t('Overview','總覽'),<Activity/>],['history',t('History','歷史'),<History/>],['settings',t('Settings','設定'),<Settings2/>]] as const).map(([key,label,icon])=>
        <button key={key} aria-current={tab===key||key==='settings'&&child?'page':undefined} onClick={()=>go(key)}>{icon}{label}</button>)}
    </div>
    {selected&&<Detail r={d.rows.find(r=>r.id===selected.id)||selected} d={d} close={()=>show(null)} prev={d.rows.slice(d.rows.findIndex(x=>x.id===selected.id)+1).find(x=>x.thread===selected.thread&&(!selected.result||(x.origin===selected.origin&&x.work===selected.work)))}/>}
  </section>
}
