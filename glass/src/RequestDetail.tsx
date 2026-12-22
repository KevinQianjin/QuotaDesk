import {Activity,Check,Clock3,Link2,TriangleAlert} from 'lucide-react'
import type {ReactNode} from 'react'
import {Modal} from './common'
import {t} from './bridge'
import {alertNames,count,model,runtime,strength,type MonitorState,type Observation as Row} from './inspectorLogic'
import {PairEvidence} from './PairEvidence'
import {codexLink,duration,linkReason,marker,parameterName,ratio} from './conversations'

export const dateTime=(at:number)=>new Date(at).toLocaleString([],{month:'short',day:'numeric',hour:'2-digit',minute:'2-digit',hour12:false})
export const provider=(r:Row)=>r.result?({'ag-hook':'Antigravity Hooks','ag-cli':'Antigravity CLI','ag-status':'CLI Status Line',api:'DeepSeek API','antigravity':'Antigravity App','antigravity-cli':'Antigravity CLI','antigravity-ide':'Antigravity IDE'} as Record<string,string>)[r.origin]:r.origin==='desktop'?'Codex Desktop':r.origin==='cli'?'Codex CLI':r.origin==='hook'?'Codex Hooks':t('Codex · local','Codex · 本機')
function Fact({name,children}:{name:string,children:ReactNode}){
  return <div className="cm-fact"><span>{name}</span><b>{children??'—'}</b></div>
}
function rate(d:MonitorState){
  const known=d.rows.filter(r=>['done','failed','incomplete'].includes(r.result||'')&&r.link!=='provisional')
  return known.length?(100*known.filter(r=>r.result!=='done').length/known.length).toFixed(1)+'%':'—'
}
export function Metrics({r,d,detail=false}:{r?:Row,d:MonitorState,detail?:boolean}){
  const codex=!d.platform||d.platform==='Codex'
  const lastLabel=detail?(codex?t('First output in turn','本輪首次輸出'):t('First output','首次輸出')):
    codex?t('Turn duration','本輪耗時'):t('Error rate','記錄錯誤率')
  const labels=[t('Input tokens','輸入 Token'),t('Output tokens','輸出 Token'),t('Elapsed','耗時'),t('Cache hit','快取命中率'),t('Reasoning','推理 Token'),lastLabel]
  const values=[count(r?.input??null),count(r?.output??null),duration(r?.ms),ratio(r),count(r?.reasoning??null),detail?duration(r?.firstMs):codex?duration(r?.turnMs):rate(d)]
  return <section className="cm-metrics">
    {labels.slice(0,d.behavior?6:2).map((label,i)=><div key={label} title={label+' · '+values[i]}>
      <small>{label}</small><b>{values[i]}</b></div>)}
  </section>
}
function CodexEvidence({r}:{r:Row}){
  const Icon=r.link==='ids'?Link2:Clock3
  return <section className="cm-evidence">
    <header><strong><Icon size={16}/>{codexLink(r)}</strong><small>{t('Local evidence','本機證據')}</small></header>
    <p>{linkReason(r)}</p>
    <div className="cm-evidence-grid">
      <div><small>{t('Turn','輪次')}</small><b>{r.turn.slice(0,8)}</b></div>
      <div><small>{t('Attempt','嘗試次數')}</small><b>{r.attempt||'—'}</b></div>
      <div><small>{t('Status','狀態')}</small><b>{r.turnState==='complete'?t('Completed','已完成'):r.turnState==='aborted'?t('Interrupted','已中斷'):'—'}</b></div>
    </div>
  </section>
}
function AgFacts({r,advanced}:{r:Row,advanced:boolean}){
  return <>
    {r.link&&r.link!=='provisional'&&<Fact name={t('Link evidence','關聯依據')}>{r.link==='ids'?t('Shared invocation IDs','共用呼叫識別碼'):r.link==='range'?t('Step range','步驟範圍')+' '+r.initial+' – '+(r.untilStep!-1):t('First step','起始步驟')+' '+r.initial}</Fact>}
    {r.origin==='ag-hook'&&r.request&&r.request!==r.hook?.model&&<Fact name="PreInvocation">{r.request}</Fact>}
    {r.hook&&<Fact name="PostInvocation">{r.hook.model}</Fact>}
    {r.local&&<Fact name={t('Transcript model','步驟記錄型號')}>{r.local.model}</Fact>}
    {r.origin==='ag-cli'&&<Fact name="CLI --model">{r.request||t('Default','預設')}</Fact>}
    {r.effortSource&&<Fact name={t('Effort source','強度來源')}>{r.effortSource==='model-tier'?t('Model suffix','型號後綴')+' · model-tier':t('Explicit field','明確欄位')}</Fact>}
    {r.effortConflict&&r.tier&&<Fact name={t('Model suffix','型號後綴')}>{strength(r.tier)}</Fact>}
    {r.steps&&<details className="cm-parts"><summary>{t('Local steps','本機步驟')} · {r.steps.length}</summary>{r.steps.map(s=>
      <div key={s.id}><strong>#{s.step} · {provider(s)} · {model(s)}</strong>
        <small>{dateTime(s.at)} · {t('Input / output','輸入／輸出')} {count(s.input)} / {count(s.output)}</small>
        {advanced&&<small>{t('Cache hits','快取命中')} {count(s.cached??null)} · {t('Tool calls','工具呼叫')} {count(s.toolCount??null)}</small>}
      </div>)}</details>}
  </>
}
export function Detail({r,prev,close,d}:{r:Row,prev?:Row,close:()=>void,d:MonitorState}){
  const api=r.origin==='api',agy=!!r.result&&!api,codex=!r.result,advanced=d.behavior
  const target=d.prefs.targets?.find(x=>x.scope===r.thread)??d.prefs.targets?.find(x=>x.scope===r.project)??
    (!d.prefs.thread||d.prefs.thread===r.thread?d.prefs:null)
  const kind=marker(r)
  return <Modal title={t('Request details','請求詳情')} icon={<Activity/>} close={close}>
    <div className="cm-details">
      <header><small>{dateTime(r.at)}</small><small>{provider(r)}</small></header>
      <h2>{model(r)}</h2>
      <div className="cm-verdict" data-kind={kind}>
        <strong>{kind==='match'?<Check size={15}/>:kind==='conflict'?<TriangleAlert size={15}/>:<Clock3 size={15}/>}{parameterName(r)}</strong>
        <span>{t('Effort','推理強度')} · {strength(r.effort)}</span>
      </div>
      {r.title&&<div className="cm-subtitle">{r.title}</div>}
      <Metrics r={r} d={d} detail/>
      {r.flags.length>0&&<div className="cm-changes">{r.flags.map(x=><div key={x}>{r.effortSource==='model-tier'&&['down','up','change'].includes(x)?t('Model tier changed','模型檔位變化'):alertNames()[x]}
        {prev&&x==='model'&&<b>{model(prev)} → {model(r)}</b>}
        {prev&&['down','up','change'].includes(x)&&<b>{strength(prev.effort)} → {strength(r.effort)}</b>}
        {prev&&x==='context'&&<b>{count(prev.window)} → {count(r.window)}</b>}
      </div>)}</div>}
      {codex?<CodexEvidence r={r}/>:r.origin==='ag-hook'?<PairEvidence r={r}/>:null}
      {target&&(target.model||target.effort)&&<Fact name={t('Expected','預期設定')}>{[target.model,target.effort&&(d.prefs.minimum?'≥ ':'')+strength(target.effort)].filter(Boolean).join(' · ')}</Fact>}
      {codex?<><Fact name="Hooks">{r.hook?.model}</Fact>
        <Fact name={t('Local record','本機記錄')}>{r.local?.model}</Fact>
        <Fact name={t('Turn model','本輪型號')}>{r.turnModel}</Fact>
        {!r.request&&r.settingModel&&<Fact name={t('Thread setting','對話設定')}>{r.settingModel}</Fact>}
        <Fact name={t('Context capacity','上下文容量')}>{count(r.window)}</Fact>
        {r.usageConflict&&<p>{t('Usage fields disagree. Conflicting counts are excluded.','用量有差異，已略過衝突數值。')}</p>}</>
        :api?<><Fact name={t('Sent model','送出型號')}>{r.request}</Fact><Fact name={t('API model','API 回傳型號')}>{r.reported}</Fact></>
        :<AgFacts r={r} advanced={advanced}/>}
      {r.project&&<Fact name={t('Project','專案')}>{r.projectName||r.project.slice(0,8)}</Fact>}
      {r.child&&<Fact name={t('Subagent','子代理')}>{r.agent||r.thread.slice(0,8)}</Fact>}
      {r.parent&&<Fact name={t('Parent conversation','父對話')}>{d.rows.find(x=>x.thread===r.parent)?.title||r.parent.slice(0,8)}</Fact>}
      <details className="cm-diagnostics"><summary>{t('Advanced details','進階診斷')}</summary>
        {!api&&<Fact name={t('Conversation ID','對話短碼')}>{r.thread.slice(0,8)}</Fact>}
        {r.depth!=null&&<Fact name={t('Nesting depth','代理層級')}>{r.depth}</Fact>}
        {r.activity&&<Fact name={t('Local status','目前本機狀態')}>{runtime(r.activity)}</Fact>}
        {r.lastUserStep!=null&&<Fact name={t('Latest user input step','最近輸入步驟')}>{r.lastUserStep}</Fact>}
        {codex&&<Fact name={t('Request ID · short hash','請求短碼')}>{r.requestCode}</Fact>}
        {codex&&<Fact name={t('Response ID · short hash','回覆短碼')}>{r.responseCode}</Fact>}
        {codex&&<Fact name={t('Duplicate observations','重複記錄')}>{r.duplicates??0}</Fact>}
        {advanced&&codex&&<Fact name={t('Turn duration','本輪耗時')}>{duration(r.turnMs)}</Fact>}
        {r.epoch!=null&&<Fact name={t('Run start','世代起點')}>{r.epoch}</Fact>}
        {r.invocation!=null&&<Fact name={t('Invocation','呼叫序號')}>{r.invocation}</Fact>}
        {r.step!=null&&<Fact name={t('Step','步驟')}>{r.steps?.map(x=>x.step).join(', ')||r.step}</Fact>}
        {advanced&&<Fact name={t('Cached tokens','快取 Token')}>{count(r.cached??null)}</Fact>}
        {advanced&&agy&&r.local&&<>
          <Fact name={t('Thinking field · characters','思考欄位字數')}>{r.thinkingChars==null?(r.hasThinking?t('Present','有'):'—'):count(r.thinkingChars)}</Fact>
          <Fact name={t('Tool calls','工具呼叫')}>{count(r.toolCount??null)}</Fact>
        </>}
      </details>
      <p>{api?t('Model ID from the API. Effort is the setting sent by QuotaDesk.','型號由 API 回報，推理強度為 QuotaDesk 送出的設定。'):
        codex?t('Local request labels and turn settings cannot verify how the server ran the request.','型號取自本機請求記錄，推理強度取自本輪設定。無法確認伺服器的實際執行情況。'):
        t('Local labels and steps cannot verify server model or effort.','本機標籤和步驟無法驗證伺服器實際模型或推理強度。')}</p>
    </div>
  </Modal>
}
