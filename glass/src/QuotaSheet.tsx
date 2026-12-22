import {useEffect,useState} from 'react'
import {Check,ExternalLink,FolderOpen,Plus,Trash2} from 'lucide-react'
import {go as navigate,send,sheet,t,type Card} from './bridge'
import {Btn,Logo,Modal,Select} from './common'

export const manual=(id:string)=>['Gemini','AntigravityOther'].includes(id)
type View='summary'|'details'|'connection'|'edit'
export type Selection={id:string,view:View}
type Info={diagnostic?:string[],replay:boolean,connected:boolean,location:string,international:boolean,repair:boolean}
type Row={name:string,amount:string,unit:string,reset:string}
type RecordData={version:string,hint:string,rows:Row[]}
type Point={time:number,amount:number}
const when=(ms:number)=>new Date(ms).toLocaleString(t('en-US','zh-TW'),{dateStyle:'medium',timeStyle:'short'})
const empty=(name=''):Row=>({name,amount:'',unit:'%',reset:''})
const units=()=>[['%','%'],['次',t('Uses','次')],['tokens','tokens'],['點',t('Points','點')]] as [string,string][]
const unitName=(unit:string)=>units().find(x=>x[0]===unit)?.[1]||unit

function Readings({card}:{card:Card}){
  return <div className="readings">
    {card.dials.map((d,i)=><div className="row" key={i}>
      <div>{d.label||unitName(d.unit)||t('Remaining','可用額度')}
        {!!d.reset&&<small>{t('Reset · ','重設時間 · ')}{when(d.reset)}</small>}
        {d.paid!=null&&['USD','CNY'].includes(d.unit)&&<small>{card.id==='Kimi'?t('Cash ','現金 '):t('Paid ','儲值 ')}{d.paid.toFixed(2)}{d.gift!=null&&<> · {card.id==='Kimi'?t('Vouchers ','代金券 '):t('Bonus ','贈送 ')}{d.gift.toFixed(2)}</>}</small>}
        {!!d.reference&&<small>{t('Reference ','參考金額 ')}{d.reference.toFixed(2)} {d.unit}</small>}
      </div>
      <strong>{d.amount==null?'—':d.amount.toFixed(2)+(d.unit==='%'?'%':' '+unitName(d.unit))}</strong>
    </div>)}
    {card.detail&&<p>{card.detail}</p>}
  </div>
}

function History({card}:{card:Card}){
  const [index,select]=useState(0)
  const [values,fill]=useState<Point[]>()
  useEffect(()=>{
    let live=true
    fill(undefined)
    sheet<{points:Point[]}>(card.id,'history',{index}).then(r=>{if(live)fill(r.points)},()=>{if(live)fill([])})
    return ()=>{live=false}
  },[card.id,index])
  const amounts=values?.map(v=>v.amount)||[]
  const min=Math.min(...amounts),range=Math.max(...amounts)-min
  return <div className="history">
    <header><h3>{t('Past 7 days','過去 7 天')}</h3>
      {card.dials.length>1&&<Select label={t('Reading','額度項目')} value={String(index)}
        items={card.dials.map((d,i)=>[String(i),d.label||d.unit])} select={s=>select(+s)}/>}</header>
    {values&&values.length>0?<>
      <svg viewBox="0 0 500 60" preserveAspectRatio="none" role="img" aria-label={t('Latest readings','最近的額度記錄')}>
        <polyline fill="none" stroke="currentColor" strokeWidth="3" strokeLinejoin="round"
          points={values.map((v,i)=>[4+492*i/Math.max(values.length-1,1),range?55-50*(v.amount-min)/range:30].join(',')).join(' ')}/>
        {values.map((v,i)=><circle key={i} cx={4+492*i/Math.max(values.length-1,1)} cy={range?55-50*(v.amount-min)/range:30} r="3" fill="currentColor"><title>{when(v.time)+' · '+v.amount.toFixed(2)}</title></circle>)}
      </svg>
      <header><small>{when(values[0].time)}</small><small>{when(values[values.length-1].time)}</small></header>
    </>:<small>{values?t('No readings yet','尚無歷史記錄'):t('Loading…','載入中…')}</small>}
  </div>
}

function Editor({data,change}:{data:RecordData,change:(d:RecordData)=>void}){
  const rows=data.rows
  const patch=(i:number,v:Partial<Row>)=>change({...data,rows:rows.map((r,j)=>j===i?{...r,...v}:r)})
  return <>
    <p>{data.hint}</p>
    {rows.map((r,i)=><div className="record-grid" key={i}>
      <label>{t('Model or period','模型或時段')}<input value={r.name} maxLength={80} onChange={e=>patch(i,{name:e.target.value})}/></label>
      <label>{t('Remaining','剩餘額度')}<input inputMode="decimal" value={r.amount} maxLength={32} placeholder="0.00" onChange={e=>patch(i,{amount:e.target.value})}/></label>
      <label>{t('Unit','單位')}<Select label={t('Unit','單位')} value={r.unit} items={units()} select={unit=>patch(i,{unit})}/></label>
      <label>{t('Reset time · optional','重設時間 · 選填')}<input type="datetime-local" step="1" value={r.reset} onChange={e=>patch(i,{reset:e.target.value})}/></label>
      <button className="icon" aria-label={t('Remove row','移除這筆')} onClick={()=>change({...data,rows:rows.filter((_,j)=>i!==j)})}><Trash2/></button>
    </div>)}
    {!rows.length&&<p>{t('Save to remove the manual readings for this card. Synced data stays intact.','儲存後會清除此卡的手動記錄，保留同步資料。')}</p>}
    <button className="link" disabled={rows.length>=200} onClick={()=>change({...data,rows:[...rows,empty()]})}><Plus/>{t('Add reading','新增一筆')}</button>
  </>
}

export function QuotaSheet({card,initial,close}:{card:Card,initial:View,close:()=>void}){
  const {id,title}=card
  const [view,go]=useState(initial)
  const [info,setInfo]=useState<Info>()
  const [record,change]=useState<RecordData>()
  const [busy,wait]=useState(false)
  const [error,fail]=useState('')
  const [note,tell]=useState('')
  const [confirm,ask]=useState(false)
  const api=id==='Kimi'||id==='DeepSeek'
  const codex=id==='Codex'
  const captions={summary:title,details:t('All details','完整詳情'),edit:t('Record quota','記錄額度'),connection:t('Connection','連線設定')}
  const back=()=>go('summary')
  const condition=codex?t('Local reports update the overview and widget as they arrive. A backup check runs every 10 seconds.','收到本機額度回報後，總覽和懸浮窗會立即更新。每 10 秒另做一次備用檢查。'):card.condition
  useEffect(()=>{
    let live=true
    fail('');tell('');ask(false);setInfo(undefined);change(undefined)
    if(view==='summary')return
    wait(true)
    const load=async()=>{
      if(view==='edit'){
        const data=await sheet<RecordData>(id,'edit')
        if(!data.rows.length)data.rows=[empty(codex?t('Weekly','每週'):id==='Antigravity'?'Gemini':'')]
        if(live)change(data)
      }else{
        const data=await sheet<Info>(id,'info')
        if(live)setInfo(data)
      }
    }
    load().catch(e=>{if(live)fail(e.message)}).finally(()=>{if(live)wait(false)})
    return ()=>{live=false}
  },[view,id])
  const act=async(op:string)=>{
    if(busy)return
    if(op==='save'&&!record?.rows.length&&!confirm){ask(true);return}
    wait(true);fail('');tell('')
    try{
      const result=await sheet<{ok:boolean,cancelled?:boolean}|null>(id,op,op==='save'&&record?{version:record.version,rows:record.rows,clear:!record.rows.length}:{})
      if(op==='save'){back();return}
      if(!result||result.cancelled)return
      if(result.ok===false){fail(t('The CLI receiver is unavailable. Try Repair, then reopen the CLI.','無法連接 CLI 接收器。請修復後重新開啟 CLI。'));return}
      setInfo(await sheet<Info>(id,'info'))
      tell(op==='ag-check'?t('Receiver is ready.','接收器已就緒。'):t('Updated','已更新'))
    }catch(e){fail((e as Error).message)}finally{wait(false)}
  }
  const actions=view==='summary'?<>
    <Btn click={()=>go('details')}>{captions.details}</Btn>
    {!api&&<Btn primary={manual(id)} click={()=>go('edit')}>{captions.edit}</Btn>}
    {!manual(id)&&<Btn primary click={()=>go('connection')}>{captions.connection}</Btn>}
  </>:view==='edit'?<>
    <Btn disabled={busy} click={back}>{t('Cancel','取消')}</Btn>
    <Btn disabled={busy||!record} primary click={()=>act('save')}>{confirm&&!record?.rows.length?t('Confirm removal','確認清除'):t('Save','儲存')}</Btn>
  </>:view==='details'?<>
    <Btn disabled={busy} click={()=>act('official')}><ExternalLink/>{t('Official site','官方網站')}</Btn>
    {codex&&<Btn primary click={()=>{close();send('account',id)}}>{t('Check account now','立即查詢帳戶額度')}</Btn>}
  </>:api?<>
    {id==='DeepSeek'&&<Btn click={()=>{close();send('popMonitor',id,'keys')}}>{t('Check other keys','多金鑰查詢')}</Btn>}
    <Btn primary click={()=>{close();send('connect',id)}}>{t('Manage API key','管理 API 金鑰')}</Btn>
  </>:info&&<>
    {codex&&<Btn disabled={busy} click={()=>act('codex-browse')}><FolderOpen/>{t('Choose folder','選擇資料夾')}</Btn>}
    <Btn disabled={busy} primary={!info.connected} click={()=>act(codex?info.connected?'codex-stop':'codex-default':info.connected?'ag-stop':'ag-start')}>
      {info.connected?t('Disconnect','停止同步'):t('Enable sync','啟用同步')}</Btn>
  </>
  return <Modal title={view==='summary'?title:title+' · '+captions[view]} icon={<Logo id={id}/>} close={close}
    back={view==='summary'?undefined:back} actions={actions}>
    {(view==='summary'||view==='details')&&<Readings card={card}/>}
    {view==='summary'&&codex&&<Btn click={()=>{close();navigate('inspector')}}>{t('Codex Monitor','Codex 監測')}</Btn>}
    {view==='summary'&&<div className="refresh-rule"><h3>{t('When it refreshes','更新條件')}</h3><p>{condition||card.frequency}</p></div>}
    {view==='details'&&info&&<>
      {info.replay&&<History card={card}/>}
      {info.diagnostic?.length?<div>{info.diagnostic.map((text,i)=><div className="row" key={i}>
        <small>{[t('Last check','最近檢查'),t('Last report','最近回報'),t('Source','資料來源'),t('Next check','下次檢查'),t('Sync notes','同步說明')][i]}</small>
        <div>{i===4&&text===card.condition?condition:text}</div></div>)}</div>:<p>{condition||card.frequency}</p>}
    </>}
    {view==='edit'&&record&&<Editor data={record} change={d=>{ask(false);fail('');change(d)}}/>}
    {view==='connection'&&info&&<>
      <header><strong>{info.connected?t('Connected','已連線'):t('Not connected','尚未連線')}</strong>
        <button className="link" disabled={busy} onClick={()=>act('official')}>{t('Official site','官方網站')}<ExternalLink/></button></header>
      <p>{condition||card.frequency}</p>
      {info.location&&<div className="connection-path">{info.location}</div>}
      {api?<p>{t('Windows opens the local credential editor. Your key stays outside the web interface.','金鑰會在本機安全視窗中編輯，網頁介面無法讀取金鑰。')}</p>:codex?
        <p>{t('Use your Codex sessions folder. Disconnecting keeps your original files.','請選擇 Codex 的 sessions 資料夾。停止同步會保留原始檔案。')}</p>:<>
          <p>{t('Enabling changes your CLI status line. Disconnecting restores the previous setting. Reopen the CLI and run /usage, then press Esc.','啟用時會替換 CLI 狀態列，停用時還原原設定。請重新啟動 CLI，輸入 /usage 後按 Esc。')}</p>
          {info.connected&&<div className="line wrap">
            <Btn disabled={busy} click={()=>act('ag-check')}>{t('Test receiver','測試接收器')}</Btn>
            <Btn disabled={busy} click={()=>act('ag-repair')}>{t('Repair','修復')}</Btn></div>}
        </>}
    </>}
    {busy&&<small role="status">{t('Working…','處理中…')}</small>}
    {note&&<div className="line" role="status"><Check/>{note}</div>}
    {error&&<div role="alert">{error}</div>}
  </Modal>
}
