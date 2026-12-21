import {useState,type ReactNode} from 'react'
import {ArrowLeft,Bell,Check,ChevronRight,Database,Link2,Settings2,Target} from 'lucide-react'
import {Btn,Select,Surface,Toggle,type Choice} from './common'
import {t} from './bridge'
import {alertNames,dispatch,efforts,save,source,strength,type MonitorState} from './inspectorLogic'

export type SettingsPage='settings'|'sources'|'alerts'|'expected'|'storage'
const sourceNames=():Record<string,string>=>({both:t('Compare both','雙來源比對'),local:t('Local records','本機記錄'),hooks:t('Official Hooks','官方 Hooks')})
const levels=()=>[t('Off','關閉'),t('Gentle','輕柔'),t('Standard','標準'),t('Strong','強烈')]
function Field({label,children}:{label:string,children:ReactNode}){
  return <div className="cm-field"><span>{label}</span>{children}</div>
}
function Switch({label,value,change}:{label:string,value:boolean,change:(v:boolean)=>void}){
  return <Field label={label}><Toggle label={label} value={value} change={change}/></Field>
}
function Pick({label,items,value,on}:{label:string,items:Choice[],value:string|number,on:(v:string)=>void}){
  return <Field label={label}><Select items={items} value={String(value)} select={on} label={label}/></Field>
}
function PartnerSources({d}:{d:MonitorState}){
  const api=d.platform==='DeepSeek'
  const names=sourceNames()
  return <>
    <h3>{d.platform}</h3>
    <p>{api?t('Checks future API calls through QuotaDesk, including project handoffs and approved scripts. The DeepSeek website, mobile app and balance checks are excluded.','只核對日後經 QuotaDesk 發出的 API 請求，包含交接及已授權腳本。不涵蓋官網、手機 App 或查詢餘額。'):
      t('Compare local invocation labels. A step number alone cannot pair a call. Only labels with unique shared identifiers are compared.','只在呼叫識別碼可唯一配對時比對本機標籤。步驟序號不能用來推定是同一次呼叫。')}</p>
    {d.error&&<p role="alert">{d.error==='install'?t('Could not change the hook setup. Check the existing file and permissions.','無法變更 Hooks，請檢查現有設定及權限。'):t('Check the local folder and permissions.','請檢查本機資料夾與權限。')}</p>}
    {(api?['local']:['both','local','hooks']).map(k=><button className="cm-choice" key={k} aria-pressed={source(d)===k} onClick={()=>dispatch(d,'source',k)}>
      <strong>{api?t('Monitor QuotaDesk API calls','監測 QuotaDesk API 呼叫'):names[k]}</strong>{source(d)===k&&<Check/>}
    </button>)}
    {!api&&d.local&&<>
      <code>{d.folder} · antigravity / antigravity-cli / antigravity-ide</code>
      {d.stats&&<p>{t('Recent files','近期檔案')} {d.stats.files} / {d.stats.found} · {t('Unreadable or missing model','未辨識或缺型號')} {d.stats.invalid+d.stats.missing} · {t('Skipped paths','略過路徑')} {d.stats.skipped}{d.stats.limited>0&&t(' · Scan limited',' · 已達掃描上限')}</p>}
    </>}
    {!api&&(d.hooks||d.setup==='installed')&&<>
      <h3>Hooks · {d.received?t('Observed','已收到事件'):t('Unverified','尚未驗證')}</h3>
      <code>{d.file}</code>
      {d.hooks&&<>
        <p>{d.setup==='existing'||d.setup==='custom'?t('Your hooks file is preserved. Merge the QuotaDeskMonitor entry at the top level.','保留現有 Hooks 檔案。請將 QuotaDeskMonitor 項目合併到最外層。'):d.setup==='blocked'||d.setup==='changed'?t('Check the folder or modified receiver. Files are preserved.','請檢查路徑或被修改的接收程式，已保留原檔。'):t('Review PreInvocation and PostInvocation. Reopen Antigravity if needed and complete a new turn to verify both hooks.','請審閱 PreInvocation 和 PostInvocation。必要時重啟 Antigravity，完成新一輪工作以驗證連線。')}</p>
        {['absent','existing'].includes(d.setup)&&<Btn primary disabled={d.paused||d.busy} click={()=>dispatch(d,'install')}>{d.setup==='existing'?t('Install receiver only','僅安裝接收程式'):t('Install Hooks','安裝 Hooks')}</Btn>}
        <details><summary>{t('Review hook configuration','檢視 Hooks 設定')}</summary><pre>{d.snippet}</pre></details>
      </>}
      {d.setup==='installed'&&<button className="cm-link" onClick={()=>dispatch(d,'remove')}>{t('Remove QuotaDesk hooks','移除 QuotaDesk Hooks')}</button>}
    </>}
    {!api&&source(d)&&<>
      <Switch label={t('Read CLI Status Line selection','讀取 CLI 狀態列的型號與強度')} value={!!d.statusLine} change={v=>dispatch(d,'statusLine',String(v))}/>
      {d.statusLine&&<p>{t('Requires the updated QuotaDesk quota receiver. Reconnect Antigravity from Overview if upgrading. Stored separately from model calls.','需使用新版額度接收程式。升級後可從總覽重新連接 Antigravity。CLI 選擇與模型呼叫分開記錄。')}</p>}
    </>}
    <p>{t('The monitor never stores messages, reasoning text or API keys.','監測器不保存對話、推理原文或金鑰。')}</p>
    {source(d)&&<button className="cm-choice cm-danger" onClick={()=>dispatch(d,'source','disconnect')}>{t('Disconnect sources','中斷來源連線')}</button>}
  </>
}
function Sources({d}:{d:MonitorState}){
  if(d.platform&&d.platform!=='Codex')return <PartnerSources d={d}/>
  const names=sourceNames()
  const errors:Record<string,string>={
    folder:t('Unable to open the local folder. Choose it again.','本機資料夾無法讀取，請重新選取。'),
    missing:t('Sessions folder missing. Check its location.','找不到工作階段資料夾，請檢查位置。'),
    samples:t('Check access to the hook cache.','請檢查 Hooks 快取權限。'),
    settings:t('Unable to read or save the monitor settings. Check folder permissions.','無法讀取或儲存監測設定，請檢查權限。'),
    install:t('Check the existing hooks file and receiver before continuing.','請先檢查既有 Hooks 設定和接收程式。')
  }
  return <>
    {d.error&&<p role="alert">{errors[d.error]||t('Unable to refresh. Try again.','無法更新，請重試。')}</p>}
    {d.error==='settings'&&<Btn click={()=>dispatch(d,'refresh')}>{t('Retry','重試')}</Btn>}
    {d.gap&&<p>{t('Only one source recorded the last three requests. Check permissions and the selected Codex home.','最近三次請求只有單一來源，請核對權限和 Codex 資料夾。')}</p>}
    {['both','hooks','local'].map(key=><button className="cm-choice" key={key} aria-pressed={source(d)===key} onClick={()=>dispatch(d,'source',key)}>
      <strong>{names[key]}</strong>{key==='both'&&<small>{t('Default','預設')}</small>}{source(d)===key&&<Check/>}
    </button>)}
    <p>{t('Only requests with matching thread, turn and response IDs are compared. Effort comes from the local turn.','只比對對話、輪次及回覆識別碼均相符的請求。思考強度取自本機的本輪設定。')}</p>
    {(d.hooks||d.setup==='installed')&&<>
      <h3>Hooks · {d.received?t('Records received','已收到記錄'):t('No recent records','尚無近期記錄')}</h3>
      <code>{d.file}</code>
      {d.hooks&&<>
        <p>{({
          existing:t('Existing hooks found. Install the receiver, then merge the two entries. Keep your existing handlers.','已有 Hooks 設定，請先安裝接收程式，再合併兩個項目並保留原有設定。'),
          absent:t('Install the receiver, then review and approve both commands in Codex Settings → Hooks.','安裝接收程式後，在 Codex 設定 → Hooks 審閱及允許兩個指令。'),
          changed:t('The receiver differs from the bundled version. It will not be overwritten.','接收程式版本不相符，已保留原檔。'),
          blocked:t('Check the Codex folder and permissions. Linked or network paths are skipped.','請檢查 Codex 目錄與權限。會略過連結或網路路徑。'),
          upgrade:t('A previous receiver is installed. Update it to see requests in progress with behavior analysis off.','已安裝舊版接收程式。更新後關閉行為分析仍可看到請求進度。'),
          custom:t('Custom hooks file. Confirm both entries are present and approved in Codex.','使用自訂 Hooks 設定。請確認兩項指令已加入並在 Codex 核准。'),
          installed:t('Installed. Approve both commands in Codex Settings → Hooks. Complete a new turn.','已安裝。請在 Codex 設定 → Hooks 核准兩個指令，再完成一輪工作。')
        } as Record<string,string>)[d.setup]}</p>
        {['absent','existing','upgrade'].includes(d.setup)&&<Btn primary disabled={d.paused||d.busy} click={()=>dispatch(d,d.setup==='upgrade'?'upgrade':'install')}>
          {d.setup==='upgrade'?t('Update receiver','更新接收程式'):d.setup==='existing'?t('Install receiver only','僅安裝接收程式'):t('Install Hooks','安裝 Hooks')}
        </Btn>}
        <details><summary>{t('Review hook configuration','檢視 Hooks 設定')}</summary><pre>{d.snippet}</pre></details>
      </>}
      {d.setup==='installed'&&<button className="cm-link" onClick={()=>dispatch(d,'remove')}>{t('Remove QuotaDesk hooks','移除 QuotaDesk Hooks')}</button>}
    </>}
    {d.local&&<>
      <h3>{t('Local sessions','本機工作階段')}</h3><code>{d.folder}</code>
      <Btn click={()=>dispatch(d,'source','browse')}>{t('Choose folder','選擇資料夾')}</Btn>
    </>}
    {source(d)&&<button className="cm-choice cm-danger" onClick={()=>dispatch(d,'source','disconnect')}>{t('Disconnect sources','中斷來源連線')}</button>}
  </>
}
function Expected({d}:{d:MonitorState}){
  const p=d.prefs,latest=d.rows[0]
  const [name,model]=useState(p.model||''),[power,effort]=useState(p.effort||''),[scope,thread]=useState(p.thread||'')
  const known=Array.from(new Set([...d.rows.map(r=>r.project||r.thread),...(p.targets||[]).map(v=>v.scope),...(scope?[scope]:[])]))
  const [minimum,min]=useState(!!p.minimum)
  function choose(scope:string){
    thread(scope);note(false)
    const target=p.targets?.find(x=>x.scope===scope)
    model(target?.model||(!scope?p.model:'')||'');effort(target?.effort||(!scope?p.effort:'')||'')
  }
  function apply(clear=false){
    const m=clear?null:name.trim()||null,e=clear?null:power||null
    if(!scope)save(d,{thread:null,model:m,effort:e,minimum})
    else{
      const targets=(p.targets||[]).filter(x=>x.scope!==scope)
      if(m||e)targets.push({scope,model:m,effort:e})
      save(d,{targets,minimum,...(p.thread===scope?{thread:null,model:null,effort:null}:{})})
    }
    if(clear){model('');effort('')}
    note(true)
  }
  const allowed=d.platform==='DeepSeek'?['none','low','high','max']:d.platform==='Antigravity'?['low','medium','high','xhigh','max']:efforts
  const valid=!name.trim()||(/^[a-zA-Z0-9][a-zA-Z0-9._:/-]{0,95}$/.test(name.trim())&&!/^sk-/i.test(name.trim()))
  const [applied,note]=useState(false)
  return <>
    <p>{t('Get an alert when a request differs from this preference. A blank field is ignored. The provider settings stay unchanged.','若請求與預期不同會發出提醒，留空的欄位不比對。此功能不會變更平台設定。')}</p>
    <Pick label={t('Scope','套用範圍')} value={scope} on={choose} items={[[ '',t('All projects and threads','所有專案與對話')],...known.map(v=>[v,(d.rows.some(r=>r.project===v)?t('Project ','專案 '):'')+v.slice(0,8)+(p.targets?.some(x=>x.scope===v)?' ✓':'')+((latest?.project||latest?.thread)===v?t(' · latest',' · 最近'):'')] as Choice)]}/>
    <Btn disabled={!latest||!(latest.request||latest.turnModel)} click={()=>{model(latest.request||latest.turnModel||'');effort(latest.effort||'');note(false)}}>{t('Use latest request','使用最近請求的設定')}</Btn>
    <label className="cm-form">{t('Expected model','預期型號')}<input placeholder={t('Any model','任何型號')} maxLength={96} value={name} onChange={e=>{model(e.target.value);note(false)}}/></label>
    {!valid&&<p role="alert">{t('Enter a model ID only.','請只填寫型號識別碼。')}</p>}
    <Pick label={t('Expected effort','預期思考強度')} value={power} on={v=>{effort(v);note(false)}} items={[[ '',t('Any effort','任何強度')],...allowed.map(v=>[v,strength(v)] as Choice)]}/>
    <Switch label={t('Use effort as a minimum for this platform','此平台以指定強度為最低要求')} value={minimum} change={v=>{min(v);note(false)}}/>
    <div className="cm-actions">
      <Btn primary disabled={!valid||!!scope&&(p.targets?.length||0)>=24&&!p.targets?.some(x=>x.scope===scope)} click={()=>apply()}>{t('Save','儲存')}</Btn>
      <Btn click={()=>apply(true)}>{t('Clear','清除')}</Btn>
      {applied&&!d.error&&<small>{t('Saved','已儲存')}</small>}
    </div>
  </>
}
const asTime=(mins:number)=>[Math.floor(mins/60),mins%60].map(v=>String(v).padStart(2,'0')).join(':')
function Alerts({d}:{d:MonitorState}){
  const p=d.prefs, change=(field:'level'|'delay'|'cooldown'|'volume'|'tone'|'start'|'end')=>(value:string)=>save(d,{[field]:+value})
  const unit=(list:number[],suffix:string)=>list.map(x=>[String(x),x+suffix] as Choice)
  return <>
    <Pick label={t('Intensity','提醒強度')} value={p.level} on={change('level')} items={levels().map((v,i)=>[String(i),v])}/>
    <p>{[t('Record changes in history only.','僅在歷史中記錄變化。'),t('Show an indicator in the widget and monitor.','懸浮窗與監測視窗顯示提示。'),t('Add a Windows notification.','另加 Windows 通知。'),t('Add a Windows notification, a chime and a pulse.','Windows 通知、提示音與脈衝動態。')][p.level]}</p>
    {p.level===3&&<>
      <Pick label={t('Chime','提示音')} value={p.tone} on={change('tone')} items={['Off','Soft','Double'].map((v,i)=>[String(i),t(v,['關閉','柔和','雙音'][i])])}/>
      <Field label={t('Volume','音量')}><input aria-label={t('Volume','音量')} type="range" min="0" max="100" step="5" value={p.volume} onChange={e=>change('volume')(e.target.value)}/></Field>
    </>}
    <Btn disabled={!p.level} click={()=>dispatch(d,'test')}><Bell/>{t('Test notification','測試提醒')}</Btn>
    <h3>{t('Notify me about','提醒項目')}</h3>
    {d.platform==='Antigravity'&&<Switch label={t('Allow alerts for subagents','允許子代理提醒')} value={!!p.notifyChildren} change={v=>save(d,{notifyChildren:v})}/>}
    {Object.entries(alertNames()).filter(([k])=>k!=='test'&&(d.behavior||!['context','reason','slow','cache','errors','first'].includes(k))&&
      (d.platform==='Antigravity'?!['first','context','retry'].includes(k):d.platform==='DeepSeek'?!['child','context','retry'].includes(k):!['error','child','first','cache','errors'].includes(k))).map(([k,label])=>
      <Switch key={k} label={label} value={p.alerts.includes(k)} change={on=>save(d,{alerts:on?[...p.alerts,k]:p.alerts.filter(v=>v!==k)})}/>)}
    <h3>{t('Timing','提醒時機')}</h3>
    <Pick label={t('Wait before alert','延遲提醒')} value={p.delay} on={change('delay')} items={unit([0,5,15,30,60,120,300],t(' s',' 秒'))}/>
    <Pick label={t('Repeat cooldown','重複提醒間隔')} value={p.cooldown} on={change('cooldown')} items={unit([0,1,5,10,15,30,60,120],t(' min',' 分'))}/>
    <Switch label={t('Mute in full screen','全螢幕靜音')} value={p.fullscreen} change={v=>save(d,{fullscreen:v})}/>
    <Switch label={t('Quiet hours','勿擾時段')} value={p.quiet} change={v=>save(d,{quiet:v})}/>
    {p.quiet&&(['start','end'] as const).map(k=>{
      const label=k==='start'?t('Start','開始'):t('End','結束')
      return <Field key={k} label={label}><input type="time" aria-label={label} value={asTime(p[k])} onChange={e=>{
        if(e.target.value){const [h,m]=e.target.value.split(':').map(Number);save(d,{[k]:h*60+m})}
      }}/></Field>
    })}
  </>
}
export function MonitorSettings({d,tab,go}:{d:MonitorState,tab:SettingsPage,go:(p:SettingsPage)=>void}){
  const p=d.prefs
  const sections:[SettingsPage,ReactNode,string,string][]=[
    ['sources',<Link2/>,t('Data sources','資料來源'),d.platform==='DeepSeek'&&d.local?'API':sourceNames()[source(d)]||t('Not connected','未連接')],
    ['alerts',<Bell/>,t('Notifications','異常提醒'),levels()[p.level]],
    ['expected',<Target/>,t('Expected settings','預期設定'),[p.model,strength(p.effort)].filter(x=>x&&x!=='—').join(' · ')||t('Any','不限')],
    ['storage',<Database/>,t('Local history','本機記錄'),d.days+t(' days',' 天')]
  ]
  return <Surface className="cm-settings">
    {tab!=='settings'&&<button className="cm-back" onClick={()=>go('settings')}><ArrowLeft/>{sections.find(x=>x[0]===tab)?.[2]}</button>}
    <div className="cm-settings-body scroll" key={tab}>
      {tab==='settings'?<>
        {sections.map(([key,icon,label,detail])=><button key={key} className="cm-category" onClick={()=>go(key)}>
          {icon}<b>{label}</b><small>{detail}</small><ChevronRight/></button>)}
        <Switch label={t('Show in floating widget','在懸浮窗顯示')} value={p.widget} change={widget=>save(d,{widget})}/>
        {!!source(d)&&<Switch label={t('Behavior analysis','行為分析')} value={d.behavior} change={v=>dispatch(d,'behavior',String(v))}/>}
        <p>{t('Local requests only. Monitoring continues in the tray until paused or disconnected.','只監測本機請求。關閉視窗後仍在系統匣運作，可隨時暫停或中斷。')}</p>
      </>:tab==='sources'?<Sources d={d}/>:tab==='expected'?<Expected d={d}/>:tab==='alerts'?<Alerts d={d}/>:<>
        <Pick label={t('History window','記錄範圍')} value={d.days} on={v=>dispatch(d,'days',v)} items={[1,3,7,14,30].map(n=>[String(n),n+t(n===1?' day':' days',' 天')])}/>
        {d.platform&&d.platform!=='Codex'?<p>{t('Up to 180 records and 512 cached events. Original files stay intact.','最多顯示 180 筆記錄，快取 512 筆事件。保留原始檔案。')}</p>:<p>{t('Up to 180 recent records and 512 cached hook events. Shortening the period trims the hook cache. Original Codex files remain untouched.','最多顯示 180 筆近期記錄，保留 512 筆 Hooks 事件。縮短天數會清理超期快取，Codex 原始檔案保持不變。')}</p>}
        <code>{d.cache}</code>
        <Btn click={()=>dispatch(d,'clear')}>{d.platform&&d.platform!=='Codex'?t('Clear cache','清除快取'):t('Clear Hooks cache','清除 Hooks 快取')}</Btn>
        <h3>{t('Behavior signals','行為觀察')}</h3>
        <p>{t('We compare the last three counts or durations to the median of 20 earlier samples for the same client, request model, effort and work mode. A zero reasoning count may mean missing data. These observations never establish which model ran.','同一用戶端、型號、強度和工作模式下，比較最近三次與前 20 筆的中位數。零推理 Token 可能代表缺值。行為資料無法判定實際執行的模型。')}</p>
      </>}
    </div>
  </Surface>
}
