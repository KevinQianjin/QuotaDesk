import {useEffect,useState} from 'react'
import {send,t} from './bridge'
type Source={model:string|null,input:number|null,output:number|null,reasoning:number|null,ambiguous:boolean}
export type Platform='Codex'|'Antigravity'|'DeepSeek'
export type ParameterState='match'|'conflict'|'expected'|'unknown'
export type Observation={
  requestCode?:string,responseCode?:string,parameters?:ParameterState,turnState?:"complete"|"aborted",
  epoch?:number,nextInvocation?:number,nextInitial?:number,pairReason?:string,finalized?:boolean,
  link?:'ids'|'range'|'anchor'|'provisional',steps?:Observation[],initial?:number,untilStep?:number,effortSource?:string,tier?:string,
  title?:string,projectName?:string,parent?:string,depth?:number,agent?:string,activity?:string,lastUserStep?:number,
  thinkingChars?:number,toolCount?:number,
  result?:string,reported?:string,child?:boolean,hasThinking?:boolean,project?:string,step?:number,invocation?:number,cached?:number,
  id:string,thread:string,turn:string,origin:string,at:number,work:string,
  request:string|null,effort:string|null,turnModel:string|null,settingModel:string|null,settingEffort:string|null,
  input:number|null,output:number|null,reasoning:number|null,ms:number|null,turnMs:number|null,firstMs:number|null,
  window:number|null,attempt:number,duplicates:number,exact:boolean,legacy:boolean,lastInTurn:boolean,
  modelConflict:boolean,effortConflict:boolean,usageConflict:boolean,
  hook:Source|null,local:Source|null,flags:string[]
}
export type MonitorPrefs={
  widgetTitle?:boolean,minimum?:boolean,targets?:{scope:string,model:string|null,effort:string|null}[],notifyChildren?:boolean,widget:boolean,pin:boolean,level:number,tone:number,volume:number,delay:number,cooldown:number,fullscreen:boolean,
  quiet:boolean,start:number,end:number,alerts:string[],model:string|null,effort:string|null,thread:string|null
}
type StartSignal={at:number,until:number,model:string,effort:string|null,window:number|null}
// Do not wait for a native refresh to retire an observation, including
// after a window has been minimized and WebView2 resumes an old snapshot.
export function useStartSignal(signal?:StartSignal|null){
  const [,tick]=useState(0)
  useEffect(()=>{
    if(!signal)return
    const refresh=()=>tick(n=>n+1)
    const timer=window.setTimeout(refresh,Math.min(5000,Math.max(0,signal.until-Date.now()))+1)
    document.addEventListener('visibilitychange',refresh)
    return ()=>{clearTimeout(timer);document.removeEventListener('visibilitychange',refresh)}
  },[signal?.at,signal?.until])
  const now=Date.now()
  return signal&&signal.at<=now&&now<signal.until&&signal.until<=signal.at+5000?signal:null
}
export type KeyResult={slot:number,label?:string,at:number,retry:number,available?:boolean,balances?:string[],balanceState?:string,models?:string[],modelsState?:string}
export type MonitorState={
  summaries?:boolean,summaryInfo?:{index:string,database:string,titles:number,projects:number,children:number},keys?:{busy:boolean,error?:string,limit:number,items:KeyResult[]},
  platform?:Platform,statusLine?:boolean,stats?:{provisional?:number,unpaired?:number,resetLinks?:number,finalized?:number,cacheError?:boolean,pending?:number,bytes?:number,remaining?:number,incomplete?:number,resumed?:number,summaries?:string,steps:number,pre:number,post:number,noAnchor:number,exact:number,linked:number,files:number,found:number,skipped:number,invalid:number,missing:number,limited:number},
  signal:StartSignal|null,compact:boolean,
  local:boolean,hooks:boolean,behavior:boolean,paused:boolean,busy:boolean,received:boolean,gap:boolean,days:number,
  folder:string,cache:string,file:string,setup:string,snippet:string|null,last:number,error:string|null,rows:Observation[],
  alert:string|null,alertId:string|null,version:number,prefs:MonitorPrefs
}
export type Badge={context?:{title?:string,activity?:string,window?:number,step?:number,invocation?:number,turns:number,calls:number},parameters?:ParameterState,startParameters?:ParameterState,link?:Observation['link'],signal?:StartSignal|null,model:string|null,effort:string|null,at:number,state:string,kind:string|null,level:number}
export const command=(name:string,value='')=>send('inspect',name,value)
export const dispatch=(d:MonitorState,action:string,value='')=>command(d.platform&&d.platform!=='Codex'?d.platform+'|'+action:action,value)
export const save=(d:MonitorState,changes:Partial<MonitorPrefs>)=>dispatch(d,'preferences',JSON.stringify({...d.prefs,...changes}))
export const efforts=['none','minimal','low','medium','high','xhigh','max','ultra','persistent']
export function strength(v:string|null){
  const names:Record<string,string>={none:t('None','無'),minimal:t('Minimal','最低'),low:t('Low','低'),medium:t('Medium','中'),high:t('High','高'),xhigh:t('Extra high','極高'),max:t('Max','最大'),ultra:t('Ultra','超高'),persistent:t('Persistent','持續')}
  return v?names[v]||v:'—'
}
export const model=(r:Observation)=>r.modelConflict&&!r.result?t('Source conflict','來源有差異'):r.request||r.turnModel||r.settingModel||'—'
export const count=(n:number|null)=>n==null?'—':n.toLocaleString()
export const source=(d:MonitorState)=>d.hooks&&d.local?'both':d.hooks?'hooks':d.local?'local':''
export const state=(r:Observation)=>r.modelConflict||r.effortConflict?'conflict':
  r.turnState==='aborted'||r.result&&['failed','cancelled','incomplete'].includes(r.result)?'incomplete':
  r.link==='provisional'?'provisional':r.link==='range'||r.link==='anchor'?'linked':
  r.origin==='api'&&r.exact&&r.reported===r.request&&r.request?'match':
  r.exact&&r.hook?.model&&r.hook.model===r.local?.model?'match':r.request?'single':'setting'
export const status=(r:Observation)=>r.result?partnerStatus(r):({
  provisional:t('Provisional link','暫時關聯'),linked:t('Step link','步驟關聯'),incomplete:t('Incomplete','不完整'),conflict:t('Check source differences','查看來源差異'),
  match:t('Request models match','雙來源請求型號一致'),single:r.hook?t('Hooks only','僅 Hooks'):t('Local only','僅本機'),
  setting:t('Turn settings only','僅有本輪設定')
})[state(r)]
function partnerStatus(r:Observation){
  const s=state(r)
  if(s==='conflict')return r.origin==='api'?t('API model conflict','API 型號有差異'):t('Local labels disagree','本機標籤有差異')
  if(s==='incomplete')return r.result==='cancelled'?t('Cancelled','已取消'):r.result==='failed'?t('Request failed','請求失敗'):t('Incomplete response','回覆不完整')
  if(r.origin==='api')return s==='match'?t('API model matches','API 回傳型號一致'):t('Model not reported','未取得回傳型號')
  if(r.origin==='ag-status')return t('CLI selection only','僅 CLI 選擇')
  if(r.origin==='ag-cli')return t('CLI request','CLI 請求')
  if(s==='provisional')return t('Provisional link','暫時關聯')
  if(s==='linked')return r.link==='anchor'?t('Linked by first step','起始步驟關聯'):t('Linked by step range','步驟範圍關聯')
  if(s==='match')return t('Local sources match','本機雙來源一致')
  return r.hook?t('Hooks only','僅 Hooks'):t('Local step only','僅本機步驟')
}
export const alertNames=():Record<string,string>=>({
  error:t('Failed or incomplete','失敗或中斷'),retry:t('Retry','重試'),child:t('Subagent activity','子代理活動'),
  thinking:t('Shorter thinking field','思考欄位字數持續減少'),cache:t('Fewer cache hits','快取命中率下降'),errors:t('Higher error rate','錯誤率升高'),first:t('Slower first response','首次回應變慢'),
  conflict:t('Conflicting sources','來源資料衝突'),expected:t('Outside expected settings','與預期設定不同'),
  model:t('Model changed','請求型號變更'),down:t('Lower effort','思考強度降低'),up:t('Higher effort','思考強度提高'),
  change:t('Effort mode changed','思考模式切換'),context:t('Context shrank over 20%','上下文縮小超過 20%'),
  reason:t('Fewer reasoning tokens','推理 Token 持續減少'),slow:t('Longer response time','回覆持續變慢'),
  offline:t('Source interrupted','來源中斷'),online:t('Source restored','來源恢復'),test:t('Test notification','測試通知')
})
export const runtime=(s?:string)=>s==='busy'?t('Active','執行中'):s==='idle'?t('Idle','閒置'):s==='stopped'?t('Stopped','已停止'):null
export const age=(stamp:number,now:number)=>{
  if(!stamp)return '—'
  const s=Math.max(0,Math.floor((now-stamp)/1000))
  return s<5?t('Just now','剛剛'):s<60?s+t('s ago',' 秒前'):s<3600?Math.floor(s/60)+t('m ago',' 分前'):s<86400?Math.floor(s/3600)+t('h ago',' 小時前'):Math.floor(s/86400)+t('d ago',' 天前')
}
