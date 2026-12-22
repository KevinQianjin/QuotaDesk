import {t} from './bridge'
import {count,model,status,type Observation as Row} from './inspectorLogic'

export const parameterName=(r:Row)=>r.parameters==='match'?t('Parameters match','參數符合'):
  r.parameters==='expected'?t('Outside target','與預期不符'):
  r.parameters==='conflict'?t('Source conflict','來源衝突'):r.parameters==='unknown'?t('Awaiting data','資料不足'):status(r)
export const marker=(r:Row)=>r.parameters==='match'?'match':r.parameters==='conflict'||r.parameters==='expected'||r.modelConflict||r.effortConflict?'conflict':
  r.flags.length?'warning':'unknown'
export const duration=(n?:number|null)=>n==null?'—':(n/1000).toFixed(2)+t(' s',' 秒')
export function ratio(r?:Row){
  return r?.input&&r.cached!=null&&r.cached<=r.input?(100*r.cached/r.input).toFixed(1)+'%':'—'
}
export const turnOnly=(r:Row)=>!r.result&&(r.legacy||r.pairReason==='turn')
export const isUnpaired=(r:Row)=>r.result?r.origin==='ag-hook'&&!r.link:!r.link
export function partition(rows:Row[],key:(r:Row)=>string){
  const groups=new Map<string,Row[]>()
  for(const row of rows){
    const k=key(row)
    if(!groups.has(k))groups.set(k,[])
    groups.get(k)!.push(row)
  }
  return [...groups.values()]
}
export const runKey=(r:Row)=>!r.result?r.turn:r.epoch!=null?'epoch'+r.epoch:r.id
export const displayTitle=(r:Row)=>r.title||r.projectName||t('Conversation ','對話 ')+r.thread.slice(0,8)
export const sourceTitle=(r:Row)=>[r.projectName!==r.title?r.projectName:null,r.title||r.thread.slice(0,8)].filter(Boolean).join(' / ')
export const groupTitle=(rows:Row[])=>rows[0].origin==='api'?
  t('Project ','專案 ')+(rows[0].projectName||(rows[0].project||rows[0].thread).slice(0,8)):displayTitle(rows[0])
export function sumRows(rows:Row[]){
  // Do not add possibly overlapping sources. For ambiguous turns prefer
  // transcript usage to unmatched hook usage. Settings have no request cost.
  const localTurns=new Set(rows.filter(r=>!r.result&&r.local&&!r.link&&!r.legacy).map(r=>r.turn))
  const knownTurns=new Set(rows.filter(r=>!r.result&&r.exact).map(r=>r.turn))
  const localSteps=rows.some(r=>!!r.result&&r.local&&!r.link)
  const use=rows.filter(r=>{
    if(r.legacy||r.origin==='ag-status')return false
    if(r.link)return true
    if(r.result)return !(r.hook&&localSteps)
    // A late ID can repeat a previous ID-less sample. Keep both observations
    // visible but only tally identified requests when that happens.
    if(knownTurns.has(r.turn))return r.exact
    return !(r.hook&&localTurns.has(r.turn))&&r.pairReason!=='multiple'
  })
  const sum=(key:'input'|'output')=>{
    const values=use.map(r=>r[key]).filter(v=>v!=null)
    return values.length?count(values.reduce((n,v)=>n+v,0)):'—'
  }
  return {input:sum('input'),output:sum('output'),size:use.length,
    partial:rows.length!==use.length||use.some(r=>r.usageConflict||r.input==null||r.output==null||
      (!r.result&&r.pairReason&&!['turn','single'].includes(r.pairReason)))}
}
export function runLabel(r:Row,index:number){
  if(!r.result)return t('Turn '+index,'第 '+index+' 輪')
  if(r.origin==='api')return t('Request '+index,'請求 '+index)
  if(r.epoch!=null)return t('Run from step ','執行起點 ')+r.epoch
  if(r.step!=null)return t('Step ','步驟 ')+r.step
  return model(r)
}
export function codexLink(r:Row){
  if(r.link==='ids')return t('Exact link','精確關聯')
  if(r.link==='provisional')return t('Provisional link','暫時關聯')
  if(turnOnly(r))return t('Turn only','輪次關聯')
  if(r.pairReason==='single')return t('Single source','單一來源')
  return t('Unlinked','未合併')
}
export const linkReason=(r:Row)=>({
  multiple:t('Several requests or replies occur in this turn. Unmatched records stay separate.','同一輪有多個請求或回覆，缺少共同識別碼的記錄保留分列。'),
  different:t('The response IDs differ.','兩個來源的回覆 ID 不同。'),
  retry:t('A retry or another start makes the request ambiguous.','同一輪有重試或其他開始事件，無法唯一配對。'),
  partial:t('The turn was interrupted or a record is incomplete.','本輪已中斷或仍有記錄未完整讀取。'),
  weak:t('The hook lacks a response ID and a unique matching start.','Hooks 缺少回覆 ID，也沒有可核對的唯一開始事件。'),
  disagree:t('The model, effort or usage fields disagree.','型號、強度或用量有差異，保留兩筆記錄。'),
  turn:t('Settings are shared by this turn. Individual requests remain separate.','只關聯本輪設定，不合併個別請求用量。'),
  single:t('Only one source is available. New records are checked automatically.','目前只有一個來源，收到新記錄後會自動重新核對。'),
  provisional:t('A response ID is missing. Only one pair fits this turn. Later records can confirm or split the link.','缺少回覆 ID，本輪只有一組合格候選。新資料到達後會自動確認或拆分。'),
  ids:t('The conversation, turn and response IDs match across both sources.','兩個來源的對話、輪次及回覆 ID 均相同。')
} as Record<string,string>)[r.link||r.pairReason||'single']
