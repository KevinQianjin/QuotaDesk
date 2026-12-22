import {useEffect,useState} from 'react'
import {KeyRound,Plus,RefreshCw,ChevronDown} from 'lucide-react'
import {Btn} from './common'
import {t} from './bridge'
import {dispatch,type MonitorState,type KeyResult} from './inspectorLogic'

const message=(s?:string)=>({
  ok:t('Connected','已連線'),auth:t('Check key or permissions','請檢查金鑰或權限'),
  timeout:t('Timed out','連線逾時'),network:t('Network unavailable','無法連線'),
  limit:t('Rate limited','平台限流'),skipped:t('Skipped','暫緩查詢'),http:t('Service error','服務錯誤'),
  format:t('Unexpected response','無法辨識回覆'),vault:t('Check Windows Credential Manager','請檢查 Windows 認證管理員'),
  full:t('Remove a lookup key before adding another.','請先移除一把查詢金鑰。'),
  duplicate:t('This key is already connected.','這把金鑰已連接。')
} as Record<string,string>)[s||'']||t('Not checked','尚未查詢')

function Entry({d,r,now}:{d:MonitorState,r:KeyResult,now:number}){
  const title=r.slot===0?t('Overview key','總覽金鑰'):r.label||t('Lookup key','查詢金鑰')
  const name=title+(r.slot?' #'+r.slot:'')
  const ok=[r.balanceState,r.modelsState].filter(x=>x==='ok').length
  const delay=r.retry>now
  const [open,expand]=useState(false)
  return <article className="cm-key">
    <header>
      <button className="cm-key-summary" aria-expanded={open} aria-label={name} onClick={()=>expand(!open)}>
        <strong>{name}</strong>
        <span data-state={!r.at?'new':ok===2?'ok':'warn'}>{!r.at?message():ok===2?message('ok'):ok?t('Partial','部分可用'):message(r.balanceState)}</span>
        <ChevronDown/>
        {r.at>0&&<b>{r.balances?.join('  ·  ')||message(r.balanceState)}</b>}
        {!r.at&&<small>{t('Check balance and models','查詢餘額及型號')}</small>}
      </button>
      <Btn cls="square" disabled={d.keys?.busy||delay} label={t('Check ','查詢 ')+name} click={()=>dispatch(d,'keyCheck',String(r.slot))}><RefreshCw/></Btn>
    </header>
    {open&&<div className="cm-key-info">
    {r.at>0&&<>
      {r.available===false&&<small>{t('Insufficient balance for API calls','帳戶餘額不足以呼叫模型')}</small>}
      <div><small>{t('Available models','可用型號')}</small>
        <div className="cm-model-tags">{r.models?.length?r.models.map(m=><span key={m}>{m}</span>):r.models?t('None listed','清單為空'):message(r.modelsState)}</div>
      </div>
      <small>{delay?t('Retry after ','可重試於 '):t('Checked ','查詢於 ')}{new Date(delay?r.retry:r.at).toLocaleString()}</small>
    </>}
      {!r.at&&<small>{t('Use the refresh button to query this key.','點重新整理即可查詢這把金鑰。')}</small>}
      {r.slot>0&&<button className="cm-link cm-danger" aria-label={t('Remove ','移除 ')+name} disabled={d.keys?.busy} onClick={()=>dispatch(d,'keyRemove',String(r.slot))}>{t('Remove','移除')}</button>}
    </div>}
  </article>
}
export function ApiKeys({d}:{d:MonitorState}){
  const data=d.keys
  const [now,update]=useState(Date.now)
  useEffect(()=>{dispatch(d,'keys')},[d.platform])
  useEffect(()=>{
    const timer=setInterval(()=>update(Date.now()),5000)
    return ()=>clearInterval(timer)
  },[])
  const items=data?.items||[]
  return <section className="cm-keys">
    <div className="cm-actions">
      <Btn primary disabled={!data||data.busy||items.filter(x=>x.slot>0).length>=data.limit} click={()=>dispatch(d,'keyAdd')}><Plus/>{t('Add key','新增金鑰')}</Btn>
      {items.length>0&&<Btn disabled={data?.busy||items.every(r=>r.retry>now)} click={()=>dispatch(d,'keyCheck','all')}><RefreshCw/>{t('Check all','全部查詢')}</Btn>}
    </div>
    <p>{t('Select a key for available models. Keys on the same account share a balance.','點選金鑰查看型號。同一帳戶的金鑰共用餘額。')}</p>
    {data?.busy&&<p role="status">{t('Checking DeepSeek…','正在查詢 DeepSeek…')}</p>}
    {data?.error&&<p role="alert">{message(data.error)}</p>}
    {!items.length&&!data?.busy&&<div className="cm-keys-empty"><KeyRound/>{t('Add a key to check balance and available models.','新增金鑰即可查詢餘額及可用型號。')}</div>}
    {items.map(r=><Entry key={r.slot} d={d} r={r} now={now}/>)}
    <p>{t('Lookup keys never change your workspace key. Keys stay in Windows Credential Manager. Add or check sends read-only requests to DeepSeek. No chat is sent.','查詢金鑰不會改變工作台連線。金鑰保存在 Windows 認證管理員。新增或查詢時只向 DeepSeek 發出唯讀請求，不傳送對話。')}</p>
  </section>
}
