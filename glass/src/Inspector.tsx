import {useState,useEffect,useRef,type ReactNode} from 'react'
import {Activity,Bell,Check,ChevronRight,CircleDot,History,Inbox,Infinity as Loop,Layers,Maximize2,Minimize2,Pause,Pin,Play,RefreshCw,Settings2,TriangleAlert,X} from 'lucide-react'
import {Btn,Logo,Modal,Surface} from './common'
import {t} from './bridge'
import {MonitorSettings,type SettingsPage} from './MonitorSettings'
import {age,alertNames,command,dispatch,count,efforts,model,save,source,state,status,strength,useStartSignal,type MonitorState,type Observation} from './inspectorLogic'
import './inspector.css'

type Tab='overview'|'history'|SettingsPage
const clock=(at:number)=>new Date(at).toLocaleTimeString([],{hour:'2-digit',minute:'2-digit',hour12:false})
const dateTime=(at:number)=>new Date(at).toLocaleString([],{month:'short',day:'numeric',hour:'2-digit',minute:'2-digit',hour12:false})
const provider=(r:Observation)=>r.result?({'ag-hook':'Antigravity Hooks','ag-cli':'Antigravity CLI','ag-status':'CLI Status Line',api:'DeepSeek API','antigravity':'Antigravity App','antigravity-cli':'Antigravity CLI','antigravity-ide':'Antigravity IDE'} as Record<string,string>)[r.origin]:r.origin==='desktop'?'Codex Desktop':r.origin==='cli'?'Codex CLI':r.origin==='hook'?'Codex Hooks':t('Codex · local','Codex · 本機')
const duration=(ms:number|null)=>ms==null?'—':(ms/1000).toFixed(2)+t(' s',' 秒')
function Fact({name,children}:{name:string,children:ReactNode}){
  return <div className="cm-fact"><span>{name}</span><b>{children}</b></div>
}
function Detail({r,prev,close,advanced}:{r:Observation,prev?:Observation,close:()=>void,advanced:boolean}){
  return <Modal title={t('Request details','請求詳情')} icon={<Activity/>} close={close}>
    <div className="cm-details">
      <header><small>{dateTime(r.at)}</small><small>{provider(r)}</small></header>
      <h2>{model(r)}</h2><p>{status(r)}</p>
      {r.flags.length>0&&<div className="cm-changes">{r.flags.map(x=><div key={x}>{alertNames()[x]}
        {prev&&x==='model'&&<b>{model(prev)} → {model(r)}</b>}
        {prev&&['down','up','change'].includes(x)&&<b>{strength(prev.effort)} → {strength(r.effort)}</b>}
        {prev&&x==='context'&&<b>{count(prev.window)} → {count(r.window)}</b>}
      </div>)}</div>}
      {r.result?<PartnerFacts r={r} advanced={advanced}/>:<>
      <Fact name="Hooks">{r.hook?.model||'—'}</Fact>
      <Fact name={t('Local record','本機記錄')}>{r.local?.model||'—'}</Fact>
      <Fact name={t('Turn model','本輪型號')}>{r.turnModel||'—'}</Fact>
      {!r.request&&r.settingModel&&<Fact name={t('Thread setting','對話設定')}>{r.settingModel}</Fact>}
      <Fact name={t('Turn effort','本輪思考強度')}>{strength(r.effort)}</Fact>
      {!r.effort&&<small>{t('Effort needs an unambiguous local turn setting.','思考強度須來自同一輪且明確的本機設定。')}</small>}
      <Fact name={t('Context window','上下文容量')}>{count(r.window)}</Fact>
      <Fact name={t('Thread','對話')}>{r.thread.slice(0,8)}</Fact>
      {advanced&&<>
        <Fact name={t('Turn','輪次')}>{r.turn.slice(0,8)}</Fact>
        <Fact name={t('Attempt','嘗試次數')}>{r.attempt||'—'}</Fact>
        <Fact name={t('Input / output','輸入／輸出')}>{count(r.input)} / {count(r.output)}</Fact>
        <Fact name={t('Reasoning tokens','推理 Token')}>{r.reasoning===0?t('0 or missing','0 或未提供'):count(r.reasoning)}</Fact>
        <Fact name={t('Request time','請求耗時')}>{duration(r.ms)}</Fact>
        <Fact name={t('Turn duration','本輪耗時')}>{duration(r.turnMs)}</Fact>
        {r.usageConflict&&<p>{t('Usage fields disagree. Conflicting counts are excluded.','用量有差異，已略過衝突數值。')}</p>}
      </>}
      <p>{t('This compares request labels. Effort is the local turn setting. Neither confirms how the server executed a request.','比對範圍為請求型號標籤，強度取自本機的本輪設定。兩者均無法確認伺服器的執行情況。')}</p></>}
    </div>
  </Modal>
}

function PartnerFacts({r,advanced}:{r:Observation,advanced:boolean}){
  const api=r.origin==='api'
  return <>
    {api?<><Fact name={t('Sent model','送出型號')}>{r.request||'—'}</Fact>
      <Fact name={t('API model','API 回傳型號')}>{r.reported||'—'}</Fact></>:<>
      {r.origin==='ag-hook'&&r.request&&r.request!==r.hook?.model&&<Fact name="PreInvocation">{r.request}</Fact>}
      {r.hook&&<Fact name="PostInvocation">{r.hook.model||'—'}</Fact>}
      {r.local&&<Fact name={t('Transcript model','步驟記錄型號')}>{r.local.model||'—'}</Fact>}
      {r.origin==='ag-cli'&&<Fact name="CLI --model">{r.request||t('Default','預設')}</Fact>}
      {r.invocation!=null&&<Fact name={t('Invocation','呼叫序號')}>{r.invocation}</Fact>}
      {r.step!=null&&<Fact name={t('Step','步驟')}>{r.step}</Fact>}
      {r.child&&<Fact name={t('Agent','代理')}>{t('Subagent','子代理')}</Fact>}
    </>}
    <Fact name={api?t('Sent effort','送出思考強度'):t('Recorded effort','記錄的思考設定')}>{strength(r.effort)}</Fact>
    <Fact name={r.project?t('Project','專案'):t('Conversation','對話')}>{(r.project||r.thread).slice(0,8)}</Fact>
    <Fact name={t('Input / output','輸入／輸出')}>{count(r.input)} / {count(r.output)}</Fact>
    {advanced&&<>
      <Fact name={t('Reasoning tokens','推理 Token')}>{count(r.reasoning)}</Fact>
      {r.local&&<Fact name={t('Thinking field with data','思考欄位有資料')}>{r.hasThinking?t('Present','有'):t('Unknown','未知')}</Fact>}
      <Fact name={t('Cache hits','快取命中')}>{count(r.cached??null)}{r.input&&r.cached!=null&&r.cached<=r.input?' · '+(100*r.cached/r.input).toFixed(2)+'%':''}</Fact>
      {api&&<Fact name={t('First output','首次輸出')}>{duration(r.firstMs)}</Fact>}
      <Fact name={t('Elapsed','耗時')}>{duration(r.ms)}</Fact>
    </>}
    <p>{api?t('The API reports a model ID. The effort shown is the setting sent by QuotaDesk.','型號由 API 回報，思考強度為 QuotaDesk 送出的設定。'):
      t('These are local labels. We compare only explicitly linked invocations. CLI selections are shown separately.','這些是本機型號標籤，僅核對可明確配對的呼叫。CLI 選擇另列顯示。')}</p>
  </>
}
function Item({r,open,full=false}:{r:Observation,open:()=>void,full?:boolean}){
  const warning=r.flags.length>0
  return <button className="cm-item" onClick={open} title={status(r)}>
    <i className="cm-marker" data-kind={warning?'warning':state(r)}>{warning?<TriangleAlert/>:state(r)==='match'?<Check/>:<CircleDot/>}</i>
    <span><b>{model(r)}</b>{full&&<small>{r.flags.map(x=>alertNames()[x]).join(' · ')||status(r)} · {r.thread.slice(0,6)}</small>}</span>
    <small>{strength(r.effort)}</small><time>{full?dateTime(r.at):clock(r.at)}</time><ChevronRight/>
  </button>
}
function Timeline({d,show}:{d:MonitorState,show:(r:Observation)=>void}){
  const [filter,choose]=useState('all'),[q,search]=useState('')
  const list=d.rows.filter(r=>(filter==='all'||(filter==='flags'?r.flags.length>0:state(r)===filter))&&
    [r.thread,r.project||'',model(r),r.reported||'',r.turnModel||'',r.hook?.model||'',r.effort||'',strength(r.effort)].some(v=>v.toLowerCase().includes(q.trim().toLowerCase())))
  return <Surface className="cm-history">
    <div className="cm-filter">
      <input aria-label={t('Search requests','搜尋請求')} value={q} onChange={e=>search(e.target.value)} placeholder={t('Model, effort or thread','型號、強度、對話')}/>
      <select aria-label={t('Filter history','篩選記錄')} value={filter} onChange={e=>choose(e.target.value)}>
        <option value="all">{t('All','全部')}</option><option value="flags">{t('Changes','變化')}</option>
        <option value="match">{t('Matched','型號相符')}</option><option value="incomplete">{t('Incomplete','未完成')}</option><option value="conflict">{t('Conflicts','來源衝突')}</option>
        <option value="single">{d.platform==='DeepSeek'?t('Model not reported','未取得回傳型號'):t('One source','單來源')}</option>
        {d.platform!=='DeepSeek'&&<option value="setting">{d.platform==='Antigravity'?t('Local label','本機標籤'):t('Turn only','本輪設定')}</option>}
      </select>
    </div>
    <div className="cm-list scroll" tabIndex={0}>
      {!list.length&&<div className="cm-empty"><Inbox/>{t('No matching records','尚無符合的記錄')}</div>}
      {list.map(r=><Item key={r.id} r={r} open={()=>show(r)} full/>)}
    </div>
    <small>{list.length} {t('records','筆記錄')} · {d.days} {t('day window','天範圍')}</small>
  </Surface>
}

function Power({effort}:{effort:string|null}){
  if(effort==='persistent')return <div className="cm-power"><Loop/>{strength(effort)}</div>
  const steps=efforts.indexOf(effort||'')
  return <div className="cm-power"><span aria-hidden="true">{efforts.slice(1,-1).map((v,i)=><i key={v} data-on={i<steps}/>)}</span>
    {effort?strength(effort):t('Effort unavailable','未取得強度')}</div>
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
function WatchState({recent}:{recent:boolean}){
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
  return <div className="cm-overview">
    <Surface className="cm-hero">
      <div className="cm-status-line">
        <WatchState recent={!!signal}/>
        {signal?<small>{api?'DeepSeek API':agy?'Antigravity Hooks':'Codex Hooks'}</small>:<button className="cm-state" data-state={state(r)} onClick={()=>show(r)}>
          {state(r)==='match'?<Check/>:state(r)==='conflict'?<TriangleAlert/>:<CircleDot/>}{status(r)}<ChevronRight/>
        </button>}
      </div>
      <button className="cm-model" onClick={()=>signal?go('sources'):show(r)} title={name}>
        <small>{signal?t('Start event · Request model','開始事件 · 請求型號'):
          (r.request?t('Latest request','最近請求'):agy?t('Local record','本機記錄'):t('Turn setting','本輪設定'))+' · '+provider(r)}</small>
        <strong className={name.length>20?'long':''}>{name}</strong>
      </button>
      <Power effort={signal?signal.effort:r.effort}/>
      <div className="cm-facts">
        {api?<div><small>{t('API model','API 回傳型號')}</small><b title={signal?'':r?.reported||''}>{signal?'—':r?.reported||'—'}</b></div>:
        agy?<div><small>{t('Step / invocation','步驟／呼叫')}</small><b>{signal?'—':(r.step??'—')+' / '+(r.invocation??'—')}</b></div>:
        <div><small>{t('Context window','上下文容量')}</small><b>{count(signal?signal.window:r.window)}</b></div>}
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
  const [tab,go]=useState<Tab>('overview'),[selected,show]=useState<Observation|null>(d.rows.find(r=>r.id===focus)||null)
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
  useEffect(()=>{show(d.rows.find(r=>r.id===focus)||null)},[d.paused,d.local,d.hooks,d.days,d.folder,focus])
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
    {selected&&<Detail r={d.rows.find(r=>r.id===selected.id)||selected} advanced={d.behavior} close={()=>show(null)} prev={d.rows.slice(d.rows.findIndex(x=>x.id===selected.id)+1).find(x=>x.thread===selected.thread&&(!selected.result||(x.origin===selected.origin&&x.work===selected.work)))}/>}
  </section>
}
