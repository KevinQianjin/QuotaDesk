import {useState} from 'react'
import {ChevronRight,FolderOpen,RefreshCw} from 'lucide-react'
import {Btn,Logo,Surface} from './common'
import {t} from './bridge'
import {call} from './Panels'

type Entry={id:string,at:number,model:string,service:string,status:string,cost:number,reserved:number,
  currency:string,reason:string,pending:boolean,failed:boolean}
export type WorkToolData={kind:'workTool',route:'WorkLedger'|'WorkBudget'|'WorkImport',job:string,
  project:string,busy:boolean,draft:boolean,budget:number,currency:string,limit:number,info:string,entries:Entry[]|null}

export function WorkTool({data:d,title}:{data:WorkToolData,title:string}){
  const [budget,amount]=useState(d.budget.toFixed(2)),[limit,tokens]=useState(String(d.limit))
  const [history,showAll]=useState(false)
  const rows=d.entries||[],pending=rows.filter(r=>r.pending)
  const submit=(op:string,params:object={})=>call(op,{name:d.job,...params})
  const valid=/^\d+(\.\d{1,2})?$/.test(budget)&&+budget<=1000000&&/^\d+$/.test(limit)&&+limit>0&&+limit<=131072
  const handoff=d.route==='WorkImport'
  const review=d.route==='WorkLedger'
  return <>
    <div className="panel-body scroll">
      <header>
        <div><h2>{title}</h2><p>{d.project||t('No project selected','尚未選擇專案')}</p></div>
        <div className="line wrap">
          {review&&<Btn cls="square" label={t('Refresh usage','重新整理用量')} click={()=>submit('refresh')}><RefreshCw/></Btn>}
          <Btn disabled={d.busy} click={()=>submit('projects')}><FolderOpen/>{t('Projects','工作專案')}</Btn>
        </div>
      </header>
      {handoff?<Surface className="panel-card">
        <h3>{t('Where would you like to pick up?','從哪裡接續工作？')}</h3>
        <p>{t('Choose a source, then review the files, summary and recipient before sending.','選擇來源後，再確認檔案、摘要和接手模型。確認前不會傳送。')}</p>
        {(['Codex','Antigravity'] as const).map(id=><button className="menu-item" key={id} disabled={d.busy} onClick={()=>submit(id.toLowerCase())}>
          <span className="line"><Logo id={id}/>{id==='Codex'?t('Choose a Codex conversation','選擇 Codex 對話'):t('Open an Antigravity folder','選擇 Antigravity 專案資料夾')}</span><ChevronRight/></button>)}
        {d.job&&<Btn primary disabled={d.busy} click={()=>submit('resume')}>{d.draft?t('Review draft','查看修訂草稿'):t('Continue this handoff','繼續這項交接')}</Btn>}
        {d.info&&<p role="status">{d.info}</p>}
      </Surface>:!d.job?<Surface className="panel-card">
        <h3>{review?t('Choose a project to review usage','選擇專案後即可核對用量'):t('Choose a project to set limits','選擇專案後即可設定上限')}</h3>
        <p>{t('Choose an existing project above or create one from a local folder.','可從上方選擇已有專案，或用本機資料夾建立專案。')}</p>
        <Btn click={()=>submit('newProject')}>{t('Create project','新增專案')}</Btn>
      </Surface>:review?<Surface className="panel-card">
        <header><h3>{pending.length?t('Pending review','待核對用量')+' · '+pending.length:t('No usage to review','目前沒有待核對用量')}</h3>
          <button className="link" aria-pressed={history} onClick={()=>showAll(!history)}>{history?t('Pending only','只看待核對'):t('View history','查看歷史紀錄')}</button></header>
        {history&&<small>{t('Up to 500 entries, pending items first.','最多顯示 500 筆，待核對項目優先。')}</small>}
        {history&&!rows.length&&<p>{t('No requests recorded for this task.','這項工作尚無請求紀錄。')}</p>}
        {(history?rows:pending).map(r=><article key={r.id} className="usage-entry">
          <header><b>{r.service} · {r.model}</b><strong>{r.cost.toFixed(2)} {r.currency}</strong></header>
          <small>{new Date(r.at).toLocaleString(t('en-US','zh-TW'))} · {r.status} · {t('Reserved ','預留 ')}{r.reserved.toFixed(2)} {r.currency}</small>
          {r.reason&&<p>{r.reason}</p>}
          <div className="line wrap">
            <button className="link" onClick={()=>submit('details',{id:r.id})}>{t('Usage & reason','原因與用量')}</button>
            {r.pending&&<Btn primary click={()=>submit('review',{id:r.id})}>{t('Check charge','核對費用')}</Btn>}
            {r.failed&&<Btn click={()=>submit('handled',{id:r.id})}>{t('Mark handled','標記已處理')}</Btn>}
          </div>
        </article>)}
      </Surface>:<Surface className="panel-card">
        <label className="row">{t('Budget reminder','預算提醒額')} ({d.currency})
          <input type="number" min="0" max="1000000" step="0.01" value={budget} onChange={e=>amount(e.target.value)}/></label>
        <p>{t('This amount triggers an alert. Work continues.','達到提醒額時會發出通知，工作仍會繼續。')}</p>
        <label className="row">{t('Output limit per request','每次請求的輸出上限')} (tokens)
          <input type="number" min="1" max="131072" step="1" value={limit} onChange={e=>tokens(e.target.value)}/></label>
        <p>{t('1–131,072 tokens. Provider limits still apply.','可設定 1 至 131,072 tokens。平台限制仍然適用。')}</p>
        {!valid&&<small role="alert">{t('Use a reminder between 0 and 1,000,000 with up to two decimals, and a whole token count.','提醒額為 0 至 1,000,000，最多兩位小數。輸出上限請用整數。')}</small>}
      </Surface>}
    </div>
    <div className="panel-bar">
      {d.job&&<button className="link" disabled={d.busy} onClick={()=>submit('advanced')}>{t('More options','進階選項')}</button>}
      <Btn click={()=>call('cancel')}>{t('Close','關閉')}</Btn>
      {d.job&&d.route==='WorkBudget'&&<Btn primary disabled={d.busy||!valid} click={()=>submit('limits',{text:budget,index:+limit})}>{t('Save','儲存')}</Btn>}
    </div>
  </>
}
