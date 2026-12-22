import {useState} from 'react'
import {AlertCircle,Check,ChevronRight,CircleDot,Folder,Inbox,TriangleAlert,Waypoints} from 'lucide-react'
import {Surface} from './common'
import {t} from './bridge'
import {alertNames,model,state,status,strength,type MonitorState,type Observation as Row} from './inspectorLogic'
import {codexLink,duration,groupTitle,isUnpaired,marker,parameterName,partition,runKey,runLabel,sourceTitle,sumRows,turnOnly} from './conversations'
import {PairBar} from './PairEvidence'

type Open=(r:Row)=>void
const fmt=(stamp:number,full=false)=>new Date(stamp).toLocaleString([],{...(full?{month:'short',day:'numeric'} as const:{}),hour:'2-digit',minute:'2-digit',hour12:false})
const alerts=(r:Row)=>r.flags.map(x=>alertNames()[x]).filter(Boolean)
export function Item({r,open,full=false}:{r:Row,open:()=>void,full?:boolean}){
  const kind=marker(r)
  const description=[r.result?status(r):codexLink(r),...alerts(r),r.origin==='api'?r.project?.slice(0,6):sourceTitle(r)].filter(Boolean).join(' · ')
  return <button className="cm-item" onClick={open} title={[model(r),parameterName(r),description].join(' · ')}>
    <i className="cm-marker" data-kind={kind} aria-label={parameterName(r)}>{kind==='match'?<Check/>:kind==='conflict'?<AlertCircle/>:kind==='warning'?<TriangleAlert/>:<CircleDot/>}</i>
    <span><b>{model(r)}</b><small className={full?undefined:"cm-item-sub"}>{description}</small></span>
    <small>{strength(r.effort)}</small><time>{fmt(r.at,full)}</time><ChevronRight/>
  </button>
}

function Conversation({rows,all,show,search}:{rows:Row[],all:Row[],show:Open,search:(q:string)=>void}){
  const r=rows[0],codex=!r.result,api=r.origin==='api'
  const units=partition(rows,runKey)
  const totals=sumRows(rows)
  const [open,expand]=useState(false)
  const thread=all.filter(x=>x.thread===r.thread)
  const allRuns=partition(thread,runKey).reverse()
  const flags=rows.filter(x=>x.flags.some(k=>k!=='child')).length
  const children=partition(all.filter(x=>x.parent===r.thread),x=>x.thread).map(x=>x[0])
  const parent=all.find(x=>x.thread===r.parent)
  return <section className="cm-thread">
    <button className="cm-thread-head" aria-expanded={open} onClick={()=>expand(!open)}>
      <ChevronRight/><span><strong>{groupTitle(rows)}</strong>
        <small>{[r.child?r.agent||t('Subagent','子代理'):null,r.projectName&&r.title?r.projectName:null,
          codex?t(units.length+' turns',units.length+' 輪'):null,
          t(rows.length+' records',rows.length+' 筆記錄'),fmt(r.at,true)].filter(Boolean).join(' · ')}</small>
      </span>{flags>0&&<b><TriangleAlert size={13}/>{flags}</b>}
    </button>
    {open&&<div className="cm-thread-body">
      <div className="cm-thread-usage">
        <div><small>{t('Input tokens','輸入 Token')}</small><b>{totals.input}</b></div>
        <div><small>{t('Output tokens','輸出 Token')}</small><b>{totals.output}</b></div>
        <div><small>{t('Changes','變化')}</small><b>{flags}</b></div>
      </div>
      {totals.partial&&<small>{t('Partial usage. Overlapping and missing counts are excluded.','顯示部分用量，已略過可能重複或缺漏的數值。')}</small>}
      {(r.parent||children.length>0)&&<div className="cm-relations">
        {r.parent&&<button onClick={()=>search(r.parent!)} disabled={!parent}><Waypoints/>{t('Parent','父對話')} · {parent?groupTitle([parent]):r.parent.slice(0,8)}</button>}
        {children.map(c=><button key={c.thread} onClick={()=>search(c.thread)}><Waypoints/>{t('Subagent','子代理')} · {c.agent||groupTitle([c])}</button>)}
      </div>}
      {units.map(unit=>{
        const last=unit[0],n=allRuns.findIndex(x=>runKey(x[0])===runKey(last))+1
        const elapsed=unit.find(x=>x.turnMs!=null)?.turnMs??(unit.length===1?last.ms:null)
        const info=sumRows(unit)
        if(api||(!codex&&last.epoch==null))return <Item key={last.id} r={last} open={()=>show(last)} full/>
        return <details key={runKey(last)} className="cm-run">
          <summary><b>{runLabel(last,n)}</b> · {info.partial?t(unit.length+' records',unit.length+' 筆記錄'):t(info.size+' requests',info.size+' 次請求')}
            {elapsed!=null&&' · '+duration(elapsed)}
            {last.turnState==='aborted'&&' · '+t('Interrupted','已中斷')}
            <small>{model(last)} · {strength(last.effort)}</small>
          </summary>
          {unit.map(item=><Item key={item.id} r={item} open={()=>show(item)} full/>)}
        </details>
      })}
    </div>}
  </section>
}

export function Timeline({d,show}:{d:MonitorState,show:Open}){
  const [filter,choose]=useState('all'),[q,search]=useState(''),[grouped,group]=useState(false),[project,pick]=useState('')
  const api=d.platform==='DeepSeek',agy=d.platform==='Antigravity',codex=!api&&!agy
  const projects=partition(d.rows.filter(r=>!!r.project),r=>r.project!)
  const match=(r:Row)=>{
    switch(filter){
      case 'all':return true
      case 'flags':return r.flags.some(x=>x!=='child')
      case 'child':return !!r.child
      case 'single':return api?state(r)==='single':!!r.hook!==!!r.local
      case 'unpaired':return isUnpaired(r)
      case 'provisional':return r.link==='provisional'
      case 'exact':return r.link==='ids'
      case 'turn':return turnOnly(r)
      case 'match':return r.parameters==='match'||(!r.parameters&&state(r)==='match')
      case 'conflict':return marker(r)==='conflict'
      default:return state(r)===filter
    }
  }
  const list=d.rows.filter(r=>(!project||r.project===project)&&match(r)&&
    [r.thread,r.turn,r.requestCode||'',r.responseCode||'',r.project||'',r.projectName||'',r.title||'',r.agent||'',model(r),r.reported||'',r.turnModel||'',r.hook?.model||'',r.effort||'',strength(r.effort)].some(v=>v.toLowerCase().includes(q.trim().toLowerCase())))
  const jump=(thread:string)=>{pick('');choose('all');search(thread)}
  return <Surface className="cm-history">
    <div className="cm-view">
      <div className="cm-segments">{[t('Requests','按請求'),api?t('Projects','按專案'):t('Conversations','按對話')].map((label,i)=>
        <button key={i} aria-pressed={grouped===!!i} onClick={()=>group(!!i)}>{label}</button>)}</div>
      {!api&&projects.length>0&&<label className="cm-project"><Folder size={15}/>
        <select aria-label={t('Project','專案')} value={project} onChange={e=>pick(e.target.value)}>
          <option value="">{t('All projects','所有專案')}</option>
          {projects.map(([r])=><option key={r.project} value={r.project}>{r.projectName||r.project!.slice(0,8)}</option>)}
        </select>
      </label>}
    </div>
    {!api&&!grouped&&d.hooks&&d.local&&<PairBar d={d} only={filter==='unpaired'} select={()=>{pick('');search('');choose(filter==='unpaired'?'all':'unpaired')}}/>}
    <div className="cm-filter">
      <input type="search" aria-label={t('Search requests','搜尋請求')} value={q} onChange={e=>search(e.target.value)} placeholder={t('Model, project or title','型號、專案或標題')}/>
      <select aria-label={t('Filter history','篩選記錄')} value={filter} onChange={e=>choose(e.target.value)}>
        <option value="all">{t('All','全部')}</option><option value="flags">{t('Changes','變化')}</option>
        {!api&&d.summaries&&<option value="child">{t('Subagents','子代理')}</option>}
        {!api&&<option value="exact">{t('Exact links','精確關聯')}</option>}
        {agy&&<option value="linked">{t('Step links','步驟關聯')}</option>}
        {!api&&<option value="provisional">{t('Provisional','暫時關聯')}</option>}
        {codex&&<option value="turn">{t('Turn only','輪次關聯')}</option>}
        {!api&&<option value="unpaired">{t('Unlinked calls','未合併呼叫')}</option>}
        <option value="match">{t('Parameters match','參數符合')}</option><option value="incomplete">{t('Incomplete','未完成')}</option><option value="conflict">{t('Conflicts','來源衝突')}</option>
        <option value="single">{api?t('Model not reported','未取得回傳型號'):t('One source','單來源')}</option>
        {!api&&<option value="setting">{agy?t('Local label','本機標籤'):t('Turn settings','本輪設定')}</option>}
      </select>
    </div>
    <div className="cm-list scroll" tabIndex={0} key={[filter,q,project,grouped].join('|')}>
      {!list.length&&<div className="cm-empty"><Inbox/>{t('No matching records','尚無符合的記錄')}</div>}
      {grouped?partition(list,r=>api?r.project||r.thread:r.thread).map(rows=>
        <Conversation key={rows[0].thread} rows={rows} all={d.rows} show={show} search={jump}/>)
        :list.map(r=><Item key={r.id} r={r} open={()=>show(r)} full/>)}
    </div>
    <small>{list.length} {t('records','筆記錄')} · {d.days} {t('day window','天範圍')}{grouped&&' · '+t('Totals for visible records','僅統計畫面記錄')}</small>
  </Surface>
}
