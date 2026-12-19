import {useLayoutEffect,useState,useRef,type ReactNode} from 'react'
import {Search,Users,ArrowUp,ArrowDown,Plus,Trash2,Check,LockKeyhole,RefreshCw,UserRound,Layers3,Sparkles,ArrowRight,SlidersHorizontal,Lightbulb,ChevronRight,Save,ShieldCheck,PenLine,Boxes} from 'lucide-react'
import {Btn,Logo,Select,Surface,Tabs,Toggle,type Choice} from './common'
import {send,t} from './bridge'
import {WorkTool,type WorkToolData} from './WorkTool'
import {FormFields,type FieldPanel} from './FormFields'

type Role={role:string,task:string,writes:boolean,review:boolean}
type Person=Role&{service:string,model:string,locked:boolean,avatar:string}
type TeamData={kind:'team',seat:number,goal:string,planning:boolean,summary:string,
  people:Person[],roles:Role[],services:string[],templates:string[],personal:string[],
  rounds:number,continuous:boolean,accept:boolean,parallel:boolean,autoReview:boolean,
  criteria:string,share:boolean,extend:boolean,carry:boolean,restart:boolean,clear:boolean}
type ModelData={kind:'models',service:string,manual:boolean,typed:string,loading:boolean,
  models:{id:string,label:string}[],choice:number,levels:string[],effort:number,source:string,
  recommendation:string,reason:string,price:string,suggested:boolean}
type CastData={kind:'cast',seat:number,canChange:boolean,people:string[],selected:number,portraits:{label:string,image:string}[]}
type ActionData={kind:'actions',entries:{index:number,command?:string,label:string,section:string,hint:string,tick:boolean,disabled:boolean}[]}
export type PanelState={title:string,revision:number,error:string,data:TeamData|ModelData|CastData|ActionData|FieldPanel|WorkToolData}
export const call=(op:string,body:object={})=>send('panel',op,JSON.stringify(body))
const cancel=()=>call('cancel')
export const items=(rows:string[]):Choice[]=>rows.map((v,i)=>[String(i),v])
export function Bar({children}:{children:ReactNode}){
  return <div className="panel-bar"><Btn click={cancel}>{t('Cancel','取消')}</Btn>{children}</div>
}
function Flag({label,on,change,hint}:{label:string,on:boolean,change:(v:boolean)=>void,hint?:string}){
  return <div className="panel-flag"><div>{label}{hint&&<small>{hint}</small>}</div><Toggle label={label} value={on} change={change}/></div>
}
function Models({data:d}:{data:ModelData}){
  const [id,edit]=useState(d.typed)
  const prior=useRef(d.typed)
  const changed=id!==d.typed
  useLayoutEffect(()=>{
    if(prior.current!==d.typed){if(id===prior.current)edit(d.typed);prior.current=d.typed}
  },[d.typed])
  const choose=(value:string)=>{edit('');call('choose',{id:value})}
  return <>
    <div className="panel-body scroll">
      <Surface className="panel-card model-main">
        <header><div className="line"><Logo id={d.service}/><h2>{d.service}</h2></div>
          <button className="link" disabled={d.loading} onClick={()=>call('reload')}><RefreshCw className={d.loading?'spin':''}/>{t('Reload','重讀清單')}</button></header>
        <div className="model-fields">
          <div className="form-field"><span>{t('Model','型號')}</span>
            <Select label={t('Model','型號')} value={d.models[d.choice]?.id??''} items={d.models.map(m=>[m.id,m.label])} select={choose}/></div>
          <div className="form-field"><span>{t('Reasoning','推理強度')}</span>
            <Select label={t('Reasoning','推理強度')} value={String(d.effort)} items={items(d.levels)}
              select={v=>call('level',{index:+v})} disabled={changed||d.levels.length<2}/></div>
        </div>
        {d.manual&&<label className="form-field"><span>{t('Custom CLI model ID','自訂 CLI 型號')}</span>
          <input maxLength={128} placeholder={t('Optional · takes priority over the list','選填，優先於清單選項')} value={id}
            onBlur={()=>{if(changed)call('custom',{text:id})}} onChange={e=>edit(e.target.value)}/></label>}
        <small className="source" aria-live="polite">{d.source}</small>
      </Surface>
      {(d.recommendation||d.reason||d.price)&&<Surface className="panel-card recommendation">
        {d.recommendation&&<header><div className="line"><Lightbulb/><strong>{d.recommendation}</strong></div>
          {d.suggested&&<button className="link" onClick={()=>{edit('');call('suggest')}}>{t('Use suggestion','採用建議')}<ArrowRight/></button>}</header>}
        {d.reason&&<p>{d.reason}</p>}{d.price&&<small>{d.price}</small>}
      </Surface>}
    </div>
    <Bar><Btn primary click={()=>call('apply',{text:id})}><Check/>{t('Use model','使用此型號')}</Btn></Bar>
  </>
}
function Cast({data:d}:{data:CastData}){
  return <>
    <div className="panel-body scroll">
      <header><h2>{t('Characters','選擇人物')}</h2>
        {d.canChange?<Select label={t('Member','成員')} items={items(d.people)} value={String(d.seat)} select={v=>call('seat',{index:+v})}/>:<b>{d.people[d.seat]}</b>}</header>
      <div className="cast-grid">
        {d.portraits.map((p,i)=><button className="cast-tile" aria-pressed={d.selected===i||(d.selected<0&&d.seat===i)} key={p.label} onClick={()=>call('avatar',{index:i})}>
          <img src={p.image} alt=""/><span>{p.label}</span></button>)}
      </div>
      <button className="link" onClick={()=>call('avatar',{index:-1})}>{t('Use seat default','使用席位預設')}</button>
    </div>
    <Bar><Btn primary click={()=>call('apply')}>{t('Apply','套用人物')}</Btn></Bar>
  </>
}
function Team({data:d,revision}:{data:TeamData,revision:number}){
  const [page,tab]=useState('members')
  const [item,edit]=useState(d.people[d.seat])
  const [goal,write]=useState(d.goal)
  const [setup,options]=useState(d)
  const [custom,customize]=useState(!d.roles.some(r=>r.role===item.role))
  const [taskHint,suggestTask]=useState('')
  const [pending,wait]=useState(false)
  const body=useRef<HTMLDivElement>(null)
  useLayoutEffect(()=>{
    edit(d.people[d.seat]);write(d.goal);options(d);wait(false);suggestTask('')
    customize(!d.roles.some(r=>r.role===d.people[d.seat].role))
  },[revision,d.planning])
  useLayoutEffect(()=>{body.current?.scrollTo(0,0)},[page])
  const {people,services,roles,seat}=d
  const act=(op:string,index=-1,actor=item)=>{
    if(pending||d.planning)return
    wait(true)
    const {rounds,continuous,accept,parallel,autoReview,criteria,share,extend,carry,restart,clear}=setup
    call(op,{goal,seat,role:actor.role,service:actor.service,task:actor.task,writes:actor.writes,
      review:actor.review,locked:actor.locked,index,rounds,continuous,accept,parallel,autoReview,criteria,share,extend,carry,restart,clear})
  }
  function changeRole(key:string){
    const role=roles.find(r=>r.role===key)
    customize(!role)
    if(!role){edit({...item,role:'',review:false,writes:false});suggestTask('');return}
    const keep=item.task.trim()!==''&&!roles.some(r=>r.task===item.task)
    edit({...item,...role,task:keep?item.task:role.task})
    suggestTask(keep?role.task:'')
  }
  const pages:Choice[]=[['members',t('Members','成員分工'),<Users/>],['workflow',t('Workflow','執行與驗收'),<SlidersHorizontal/>],['templates',t('Templates','團隊模板'),<Layers3/>]]
  const switches:[keyof TeamData,string,string?][]=[
    ['parallel',t('Research in parallel','並行研究')],
    ['autoReview',t('Automatically apply verified drafts','自動套用通過檢查的草稿'),t('Check saved output before applying.','套用前核對已儲存的檔案。')],
    ['share',t('Share new CLI document contents with writers and reviewers','允許執行者與驗核者讀取本次 CLI 產出的文件正文')],
    ['extend',t('Allow up to two paid DeepSeek continuations','DeepSeek 遇長度限制可再付費續寫兩次')],
    ['carry',t('Keep the conversation and memory when changing goals','更換目標後沿用原對話與專案記憶')],
    ['restart',t('Restart from round one and keep files','從第一輪重新開始，保留檔案')],
    ['clear',t('Clear prior and pending guidance','清除先前的主管指導與待傳達指示')]]
  const move=(op:string,title:string,disabled:boolean,node:ReactNode)=><button className="icon" title={title} aria-label={title}
      disabled={disabled} onClick={()=>act(op)}>{node}</button>
  const task=t('Task','任務'),goalLabel=t('Project goal','專案目標')
  return <>
    <div className="panel-navigation"><Tabs label={t('Team settings','團隊設定')} items={pages} value={page} select={tab}/></div>
    <div className="panel-body scroll" ref={body} inert={pending||d.planning}>
      {page==='members'&&<>
        <Surface className="panel-card brief">
          <header><h3>{goalLabel}</h3><div className="line wrap">
            <button className="link" onClick={()=>act('suggest')}><Lightbulb/>{t('Suggest team','建議分工')}</button>
            <button className="link" onClick={()=>act('plan')}><Sparkles/>{t('AI planning','AI 拆解')}</button>
          </div></header>
          <textarea aria-label={goalLabel} value={goal} maxLength={1400} rows={2} onChange={e=>write(e.target.value)}
              placeholder={t('What should the team deliver?','希望團隊完成什麼？')}/>
        </Surface>
        <div className="team-split">
          <Surface className="panel-card roster">
            <header><h3>{t('Order','執行順序')}</h3><small>{people.length} / 6</small></header>
            <div className="roster-items">
              {people.map((m,i)=>{
                const row=seat===i?item:m
                return <button className="person" aria-pressed={seat===i} key={i} onClick={()=>{if(i!==seat)act('seat',i)}}>
                  <Logo id={row.service}/><span><b>{i+1} · {row.role||t('Custom','自訂')}</b>
                    <small>{row.service} · {row.writes?t('Write','可寫入'):row.review?t('Review','驗核'):t('Read','唯讀')}</small></span>
                    {row.locked&&<LockKeyhole/>}</button>
              })}
            </div>
            <div className="roster-controls">
              {move('add',t('Add member','新增成員'),people.length>=6,<Plus/>)}
              {move('remove',t('Remove member','移除成員'),people.length<=2,<Trash2/>)}
              {move('up',t('Move up','向上移動'),seat===0,<ArrowUp/>)}
              {move('down',t('Move down','向下移動'),seat===people.length-1,<ArrowDown/>)}
            </div>
          </Surface>
          <Surface className="panel-card member-sheet">
            <div className="member-actions">
              <Select label={t('Provider','模型平台')} value={item.service} items={services.map(s=>[s,s,<Logo id={s}/>])}
                select={service=>act('service',-1,{...item,service})}/>
              <button className="link" onClick={()=>act('models')}><SlidersHorizontal/>{t('Model & reasoning','型號與推理')}</button>
              <button className="link" onClick={()=>act('cast')}><UserRound/>{t('Character','人物')}</button>
            </div>
            <small>{item.model}{item.avatar?' · '+item.avatar:''}</small>
            <div className="form-field"><span>{t('Role','角色')}</span><Select label={t('Role','角色')} value={custom?'':item.role}
                items={[...roles.map(r=>[r.role,r.role] as Choice),['',t('Custom role','自訂角色')]]} select={changeRole}/></div>
            {custom&&<input aria-label={t('Custom role','自訂角色')} maxLength={32} value={item.role} onChange={e=>edit({...item,role:e.target.value})}/>}
            <label className="form-field"><span>{task}</span><textarea value={item.task} maxLength={420} rows={3} onChange={e=>edit({...item,task:e.target.value})}/></label>
            {taskHint&&<button className="link" onClick={()=>{edit({...item,task:taskHint});suggestTask('')}}>{t('Use suggested task','套用角色建議的任務')}</button>}
            <div className="permission-row">
              <button aria-pressed={item.writes} onClick={()=>edit({...item,writes:!item.writes,review:false})}><PenLine/>{t('Write files','可寫入')}</button>
              <button aria-pressed={item.review} onClick={()=>edit({...item,review:!item.review,writes:false})}><ShieldCheck/>{t('Reviewer','驗核者')}</button>
              <button aria-pressed={item.locked} onClick={()=>edit({...item,locked:!item.locked})}><LockKeyhole/>{t('Locked','鎖定分工')}</button>
            </div>
            {!people.some((m,i)=>(i===seat?item:m).writes)&&<button className="link" onClick={()=>{const r=roles.find(v=>v.writes);if(r)changeRole(r.role)}}>{t('Make this member the writer','指定此成員為執行者')}</button>}
          </Surface>
        </div>
      </>}
      {page==='workflow'&&<>
        <Surface className="panel-card">
          <h3>{t('Stopping rule','結束條件')}</h3>
          <Select label={t('Stopping rule','結束條件')} items={[[ 'rounds',t('Fixed rounds','固定輪數')],['accept',t('Stop on acceptance','驗收通過即結束')],['continuous',t('Until I stop it','持續討論，直到我停止')]]}
            value={setup.continuous?'continuous':setup.accept?'accept':'rounds'} select={v=>options({...setup,continuous:v==='continuous',accept:v==='accept'})}/>
          {!setup.continuous&&<label className="panel-flag">{setup.accept?t('Revision limit','修訂上限'):t('Rounds','執行輪數')}
            <input type="number" min="1" max="100" value={setup.rounds||''} onChange={e=>options({...setup,rounds:Math.min(100,Math.floor(+e.target.value))})} onBlur={()=>options({...setup,rounds:Math.max(1,setup.rounds)})}/></label>}
          <label className="form-field"><span>{t('Acceptance criteria','驗收條件')}</span>
            <textarea value={setup.criteria} maxLength={560} rows={3} placeholder={t('What must be checked before delivery?','交付前需要逐項核對什麼？')} onChange={e=>options({...setup,criteria:e.target.value})}/></label>
        </Surface>
        <Surface className="panel-card flags">{switches.map(([k,label,hint])=><Flag key={k} label={label} hint={hint} on={!!setup[k]} change={v=>options({...setup,[k]:v})}/>)}</Surface>
      </>}
      {page==='templates'&&<Surface className="panel-card templates">
        <header><h3>{t('Team templates','團隊模板')}</h3><button className="link" onClick={()=>act('save-template')}><Save/>{t('Save as template','另存模板')}</button></header>
        <p>{t('Applying a template keeps locked members. Review all permissions before saving.','套用時會保留鎖定的成員。儲存前請核對各席權限。')}</p>
        {d.templates.map((name,i)=><button className="menu-item" key={i} onClick={()=>{act('template',i);tab('members')}}><span className="line"><Boxes/>{name}</span><ChevronRight/></button>)}
        {d.personal.map((name,i)=><div className="line" key={name}><button className="menu-item" onClick={()=>{act('personal',i);tab('members')}}>{name}<ChevronRight/></button>
          <button className="icon" aria-label={t('Delete template','刪除模板')} onClick={()=>act('delete-template',i)}><Trash2/></button></div>)}
      </Surface>}
      {d.summary&&<small>{d.summary}</small>}
    </div>
    <Bar><Btn primary click={()=>act('save')} disabled={pending||d.planning||!setup.rounds}>{d.planning?t('Planning…','規劃中…'):t('Save team','儲存分工')}</Btn></Bar>
  </>
}

function Actions({data,title}:{data:ActionData,title:string}){
  const [query,set]=useState('')
  const list=useRef<HTMLDivElement>(null)
  const words=query.toLocaleLowerCase().trim().split(/\s+/)
  const aliases:Record<string,string>={
    WorkImport:'交接 接手 移交 匯入 handoff transfer import',
    WorkBudget:'預算 上限 budget output limit tokens',
    WorkLedger:'核對 用量 帳目 ledger usage charges'
  }
  const entries=data.entries.filter(e=>{
    const alias=aliases[e.command||'']||(/接手|交接|handoff/i.test(e.label)?aliases.WorkImport:'')
    const search=[e.label,e.section,e.hint,alias].join(' ').toLocaleLowerCase()
    return words.every(term=>search.includes(term))
  })
  return <>
    <header className="action-head"><h2>{title}</h2>
      {data.entries.length>8&&<label className="search"><Search/><input type="search" value={query} autoFocus
        placeholder={t('Find an action','搜尋功能')} onChange={e=>{set(e.target.value);list.current?.scrollTo(0,0)}}
        onKeyDown={e=>{
          if(e.nativeEvent.isComposing||e.keyCode===229)return
          const rows=list.current?.querySelectorAll<HTMLButtonElement>('button:enabled')
          if(e.key==='Enter'){e.preventDefault();rows?.[0]?.click()}
          if(e.key==='ArrowDown'||e.key==='ArrowUp'){e.preventDefault();if(rows?.length)rows[e.key==='ArrowDown'?0:rows.length-1].focus()}
        }}/></label>}
    </header>
    <div ref={list} className="panel-body scroll" onKeyDown={e=>{
      if(e.key!=='ArrowDown'&&e.key!=='ArrowUp')return
      e.preventDefault()
      const rows=Array.from(list.current!.querySelectorAll<HTMLButtonElement>('button:enabled'))
      const i=rows.indexOf(document.activeElement as HTMLButtonElement)
      rows[(i+rows.length+(e.key==='ArrowDown'?1:-1))%rows.length]?.focus()
    }}>
      <Surface className="panel-card quick-menu">
        {!entries.length&&<p>{t('No matching commands.','找不到符合的功能。')}</p>}
        {entries.map(e=><button key={e.index} className="menu-item" disabled={e.disabled} title={e.hint}
          onClick={()=>call('pick',{index:e.index})}><span>{e.section&&<small>{e.section}</small>}{e.label}</span>
          {e.tick?<Check/>:<ChevronRight/>}</button>)}
      </Surface>
    </div>
    <Bar><></></Bar>
  </>
}

export function Panel({panel:p}:{panel:PanelState}){
  const d=p.data
  const route=d.kind==='workTool'?d.route:d.kind
  useLayoutEffect(()=>{
    let frame=requestAnimationFrame(()=>{frame=requestAnimationFrame(()=>{
      // Only acknowledge a work screen that mounted both its content and its actions.
      // Pass a route and control count, never labels, input values or receipt data.
      const page=document.querySelector('.workTool-page')
      const controls=page?.querySelector('.panel-bar button')?
        page.querySelectorAll('.panel-body .panel-card :is(button,input)').length:0
      send('painted',route,String(controls))
    })})
    const escape=(e:KeyboardEvent)=>{if(e.key==='Escape'&&!e.isComposing&&!e.defaultPrevented&&!document.querySelector('dialog[open]')){e.preventDefault();cancel()}}
    window.addEventListener('keydown',escape);return ()=>{cancelAnimationFrame(frame);window.removeEventListener('keydown',escape)}
  },[route])
  return <div className={'panel-page '+d.kind+'-page'}>
    {p.error&&<div role="alert" className="panel-error">{p.error}</div>}
    {d.kind==='workTool'?<WorkTool key={d.job} data={d} title={p.title}/>:d.kind==='actions'?<Actions data={d} title={p.title}/>:d.kind==='team'?<Team data={d} revision={p.revision}/>:d.kind==='models'?<Models data={d}/>:d.kind==='cast'?<Cast data={d}/>:<FormFields data={d} title={p.title}/>}
  </div>
}
