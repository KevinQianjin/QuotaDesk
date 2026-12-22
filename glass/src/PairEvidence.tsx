import {CheckCircle2, CircleDashed, Clock3, Link2} from 'lucide-react'
import {t} from './bridge'
import type {MonitorState,Observation} from './inspectorLogic'

function explanation(code?:string){
  const descriptions:Record<string,string>={
    duplicate:t('Several events use the same step or invocation. They are kept separate.','多筆事件共用起點或步號，無法唯一配對。'),
    missingNumber:t('The completion has no invocation number.','結束事件缺少呼叫序號。'),
    missingStart:t('The start hook did not supply a usable step count.','開始事件缺少可用的起始步數。'),
    missingPre:t('No matching start hook was found in the retained history.','保留期間內沒有對應的開始事件。'),
    differentStart:t('The step or invocation identifiers disagree.','前後事件或本機步驟的識別欄位不同。'),
    root:t('The parent conversations differ.','兩個來源指向不同的父對話。'),
    order:t('The recorded end precedes the start.','結束時間早於開始時間，已略過耗時。'),
    boundary:t('Overlapping boundaries or multiple replies span a reset. No steps were attributed.','起點重疊，或序號重置前有多筆可能的回覆，已保留分列。'),
    gap:t('A call is missing between these step numbers. The end is uncertain.','呼叫序號跳號，缺少可確認的結束範圍。'),
    clients:t('More than one Antigravity client recorded this range.','此範圍出現多個 Antigravity 用戶端的步驟。'),
    models:t('Several local models appear in this range.','同一範圍有多個本機型號，已分開顯示。'),
    claimed:t('A different invocation already accounts for this step.','這個步驟已歸屬另一筆呼叫，避免重複計入。'),
    type:t('The recorded steps do not identify a planner response.','範圍內有步驟，但沒有可辨認的規劃回覆。'),
    noLocal:t('No local steps for this conversation were available in the current scan.','本次掃描未讀到這段對話的本機步驟。'),
    tail:t('Waiting for the local reply. QuotaDesk will check again automatically.','正在等候本機回覆，記錄更新後會自動核對。'),
    scanning:t('Waiting for the transcript to finish writing or indexing.','正在等待檔案寫完或完成補讀。'),
    multiple:t('Several replies follow this start. Waiting for a reliable boundary.','起點後有多筆候選回覆，等待明確的呼叫範圍。'),
    crossTurn:t('Another input or an unrecognized step interrupts this range.','中間出現新提問或無法辨識的步驟，已保留分列。'),
    gapSteps:t('The intervening steps are missing. The last call is still open.','中間的步驟記錄不全，暫時無法判斷回覆歸屬。'),
    parameters:t('The possible reply has different model or effort settings.','候選回覆的型號或推理設定有差異，暫不合併。'),
    emptyRange:t('No planner response falls within the step range.','此步驟範圍內沒有可配對的規劃回覆。')
  }
  return code?descriptions[code]:undefined
}

export function PairEvidence({r}:{r:Observation}){
  const temporary=r.link==='provisional',waiting=!r.link&&['tail','noLocal','scanning'].includes(r.pairReason||'')
  const linked=!!r.link,reset=r.nextInvocation===0,Icon=temporary||waiting?Clock3:linked?CheckCircle2:CircleDashed
  const detail=temporary?t('One local reply fits this call. New evidence can confirm or separate it.','目前只有一筆符合的本機回覆。新記錄到達後會自動確認或拆分。'):linked?reset?t('The next call starts at 0. This link is preserved.','下一次呼叫從 0 開始，這筆關聯已保留。'):null:explanation(r.pairReason)
  return <section className="cm-evidence" data-open={!linked&&!waiting}>
    <header><strong><Icon size={16}/>{temporary?t('Provisional link','暫時關聯'):waiting?t('Waiting for data','等待資料'):linked?(r.finalized?t('Local link saved','本機配對已定案'):t('Local link','本機關聯')):t('Kept separate','未合併')}</strong>
      <small>{t('Local evidence only','未取得服務端證據')}</small></header>
    {detail&&<p>{detail}</p>}
    <div className="cm-evidence-grid">
      <div><small>{t('Start step','起始步數')}</small><b>{r.initial??'—'}</b></div>
      {temporary?<div><small>{t('Reply step','回覆步驟')}</small><b>{r.step}</b></div>:
        <div><small>{t('Call → next','本次 → 下次')}</small><b>{r.invocation??'—'} → {r.nextInvocation??'—'}</b></div>}
      <div><small>{t('Next start','下一起點')}</small><b>{r.nextInitial??'—'}</b></div>
    </div>
  </section>
}

export function PairBar({d,only,select}:{d:MonitorState,only:boolean,select:()=>void}){
  const agy=d.platform==='Antigravity'
  const calls=agy?d.rows.filter(r=>r.origin==='ag-hook'):d.rows
  if(!calls.length)return null
  const n=calls.filter(r=>!r.link).length, provisional=calls.filter(r=>r.link==='provisional').length
  return <div className="cm-pair-bar">
    <Link2 size={15}/><b>{t('Linked','已配對')} {calls.length-n-provisional} / {calls.length}</b>
    {!!d.stats?.pending?<small>{t('Indexing…','補讀中…')}</small>:
      provisional?<span className="cm-provisional">{t('Provisional','暫時關聯')} {provisional}</span>:
      agy?<small>{t('After reset','跨重置')} {calls.filter(r=>r.nextInvocation===0&&r.link).length}</small>:
      <small>{t('Turn only','輪次關聯')} {calls.filter(r=>r.pairReason==='turn').length}</small>}
    <button disabled={!n&&!only} aria-pressed={only} onClick={select}>{only?t('View all','顯示全部'):t('Unlinked','未合併')+' '+n}</button>
  </div>
}
