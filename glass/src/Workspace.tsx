import { useEffect,useLayoutEffect,useRef,useState,memo } from 'react'
import Markdown from 'react-markdown'
import remarkGfm from 'remark-gfm'
import { Users,PanelLeft,Plus,ArrowUp,Settings2,Search,Paperclip,FolderOpen,FileText,MoreHorizontal,ExternalLink,Trash2,PencilLine,FolderSearch,ArrowLeftRight,Copy,Pause,Play,FilePlus2,Boxes,Camera,Brain,BookOpen,ArrowDown,Maximize2,Minimize2,X } from 'lucide-react'
import { send,t,type Desk,type Page } from './bridge'
import { Btn,Surface,Select,Modal,Logo,brands,type Choice } from './common'

const formats=[remarkGfm]
const PlainMarkdown=memo(function PlainMarkdown({text}:{text:string}){
  return <div className="prose"><Markdown remarkPlugins={formats} skipHtml components={{
    a:({children})=><span>{children}</span>,img:({alt})=><i>{alt}</i>,
    table:({children})=><div className="table-wrap"><table>{children}</table></div>
  }}>{text}</Markdown></div>
})
function Sidebar({w,close}:{w:Desk,close:()=>void}){
  const [q,set]=useState('')
  return <aside className="projects"><header><h2>{t('Projects','專案')}</h2>
    <button className="icon" aria-label={t('Hide sidebar','收起側欄')} onClick={close}><X/></button></header>
    <label className="search"><Search/><input type="search" placeholder={t('Find a project','搜尋專案')} value={q} onChange={e=>set(e.target.value)}/></label>
    <div className="scroll list">
      {w.projects.filter(p=>p.name.toLowerCase().includes(q.toLowerCase())).map(p=>
        <button key={p.id} className="nav-item" aria-pressed={p.id===w.project} title={p.name} onClick={()=>{send('choose',p.id);if(innerWidth<=820)close()}}>{p.name}</button>)}
    </div>
    <button className="nav-item" onClick={()=>send('command','WorkImport')}><ArrowLeftRight/>{t('Import work','匯入工作')}</button>
    <button className="nav-item" onClick={()=>send('command','WorkspaceMemory')}><Brain/>{t('Memory','記憶中心')}</button>
  </aside>
}
function Menu({w,close}:{w:Desk,close:()=>void}){
  const actions:Choice[]=[['WorkRename',t('Rename project','重新命名專案'),<PencilLine/>],['WorkFolder',t('Choose work folder','選擇工作資料夾'),<FolderOpen/>],['WorkDetails',t('Project details','專案詳情'),<FileText/>],['CrewConfigure',t('Team and roles','團隊分工'),<Users/>],['SuggestTeam',t('Recommend a team','推薦團隊'),<Boxes/>],['WorkEdit',t('Edit a local document','編輯本機文件'),<PencilLine/>],['FileLocations',t('Local storage','本機儲存空間'),<FolderSearch/>],['WorkLedger',t('Review usage','核對用量'),<BookOpen/>],['WorkBudget',t('Budget & output limit','預算與輸出上限'),<Settings2/>],['WorkDelete',t('Delete project','刪除專案'),<Trash2/>]]
  return <Modal title={w.name||t('New project','新增專案')} close={close}>
    {actions.filter(([v])=>w.project||!['WorkRename','WorkDelete','WorkDetails'].includes(v)).map(([key,name,icon])=>
      <button key={key} className="menu-item" onClick={()=>{close();send('command',key)}}>{name}{icon}</button>)}
    <button className="menu-item" onClick={()=>{close();send('advanced')}}>{t('All controls','完整工作台控制項')}<ExternalLink/></button>
  </Modal>
}
function Chat({w}:{w:Desk}){
  const history=useRef<HTMLDivElement>(null)
  const bottom=useRef(true)
  const [behind,show]=useState(false)
  const oldHeight=useRef(0)
  useLayoutEffect(()=>{
    const el=history.current!
    if(oldHeight.current){el.scrollTop+=el.scrollHeight-oldHeight.current;oldHeight.current=0}
    else if(bottom.current){
      const last=el.querySelector('article:last-of-type') as HTMLElement|null
      el.scrollTop=w.live||!last?el.scrollHeight:Math.min(el.scrollHeight-el.clientHeight,Math.max(0,last.offsetTop-20))
    }
  },[w.turns.length,w.turns.at(-1)?.reply,w.live,w.busy])
  return <><div ref={history} className="scroll messages" onScroll={e=>{const el=e.currentTarget;bottom.current=el.scrollHeight-el.scrollTop-el.clientHeight<85;show(!bottom.current)}}>
    <div className="column">
      {!w.turns.length&&!w.live&&<div className="welcome"><div className="team">
        {(w.service==='Team'?['Antigravity','Codex','DeepSeek']:[w.service]).map(s=><Logo id={s} key={s}/>)}
      </div><h1>{t('What are we working on?','今天要一起完成什麼？')}</h1>
        <div className="line wrap">
          <Btn click={()=>send('blank')}><FilePlus2/>{t('New document','建立文件')}</Btn>
          <Btn click={()=>send('command','CrewConfigure')}><Users/>{t('Assign roles','指派角色')}</Btn>
        </div></div>}
      {w.older&&<button className="link older" onClick={()=>{oldHeight.current=history.current!.scrollHeight;send('older')}}>{t('Load earlier messages','載入較早對話')}</button>}
      {w.turns.map(turn=><article key={turn.id}>
        {turn.message&&<div className="query">{turn.message}</div>}
        <div className="line byline">{brands[turn.author]&&<Logo id={turn.author}/>}<b>{turn.author}</b><small>{[turn.model,turn.effort,new Date(turn.at).toLocaleTimeString([],{hour:'2-digit',minute:'2-digit'})].filter(Boolean).join('  ·  ')}</small></div>
        {turn.reply&&<PlainMarkdown text={turn.reply}/>}
        {turn.note&&<div className={turn.error?'problem':'note'}>{turn.note}</div>}
        <div className="line wrap actions">
          {turn.error&&<button className="link" onClick={()=>send('fix',turn.id)}>{t('Resolve','處理問題')}</button>}
          {(turn.sealedReply||turn.reply)&&<button className="link" onClick={()=>send('read',turn.id)}><BookOpen/>{t('Read & save','閱讀與儲存')}</button>}
          {turn.reply&&<button className="icon" aria-label={t('Copy','複製')} onClick={()=>send('copy',turn.id)}><Copy/></button>}
        </div>
      </article>)}
      {w.live?<PlainMarkdown text={w.live}/>:w.busy&&<div className="line"><i className="dot pulse"/>{t('Working…','處理中…')}</div>}
    </div>
  </div>
  <Compose w={w} behind={behind} latest={()=>{
    const el=history.current!
    bottom.current=true;el.scrollTop=el.scrollHeight;show(false)
  }}/></>
}
function Compose({w,behind,latest}:{w:Desk,behind:boolean,latest:()=>void}){
  const [draft,edit]=useState(w.draft)
  const pending=useRef<string|null>(null)
  const sending=useRef(false)
  useEffect(()=>{
    if(w.draft===pending.current||sending.current){pending.current=null;sending.current=false}
    if(pending.current===null)edit(w.draft)
  },[w.draft,w.busy,w.status])
  const submit=()=>{
    if(!w.canSend||sending.current)return
    sending.current=true;send('send',draft)
    window.setTimeout(()=>{sending.current=false},500)
  }
  const providers:Choice[]=[['Team',t('Team','團隊')],...['Codex','DeepSeek','Antigravity'].map(s=>[s,s] as Choice)]
  return <div className="compose-area">
    {w.resolve&&<button className="link" onClick={()=>send('resolve')}>{w.resolve}</button>}
    {w.status&&<details className="status"><summary title={w.status}>{w.status}</summary><div>{w.status}</div></details>}
    <Surface className="composer">
      <textarea value={draft} rows={2} maxLength={6000} aria-label={t('Message','訊息')} placeholder={w.busy?t('Guide the next step…','補充下一步指示…'):t('Ask, plan, or create a local file…','提出問題、規劃工作或建立本機文件…')}
        onChange={e=>{edit(e.target.value);pending.current=e.target.value;send('draft',e.target.value)}}
        onKeyDown={e=>{if(e.ctrlKey&&e.key==='Enter'&&!e.nativeEvent.isComposing){e.preventDefault();submit()}}}/>
      <div className="tools line wrap">
        <button className={'icon '+(w.shared?'attached':'')} aria-label={t('Attachments','附加檔案')} title={t('Attachments','附加檔案')} onClick={()=>send('command','WorkAttachments')}><Paperclip/>{w.shared&&w.attachmentCount||null}</button>
        <Select label={t('Model','模型')} value={w.service} items={providers} select={v=>send('provider',v)}/>
        <button className="line subtle" title={t('Model and reasoning','型號與推理')} onClick={()=>send('configure')}><Settings2/><span>{w.service==='Team'?t('Roles','分工'):[w.model,w.effort].filter(Boolean).join(' · ')||t('Model','型號')}</span></button>
        <div className="spacer"/>
        {behind&&<button className="jump icon" onClick={latest} aria-label={t('Latest','最新訊息')} title={t('Latest','最新訊息')}><ArrowDown/></button>}
        {w.canPause&&<button className="icon" onClick={()=>send('pause')} aria-label={w.paused?t('Continue','繼續'):t('Pause','暫停')}>{w.paused?<Play/>:<Pause/>}</button>}
        <Btn primary cls="submit" disabled={!w.canSend} click={submit} label={w.send+' · Ctrl+Enter'}><span>{w.send||t('Send','送出')}</span><ArrowUp/></Btn>
      </div>
    </Surface>
  </div>
}
function Files({w}:{w:Desk}){
  return <div className="scroll files">
    <header><h1>{t('Project files','專案文件')}</h1><Btn primary click={()=>send('blank')}><FilePlus2/>{t('New document','新增文件')}</Btn></header>
    <button className="path" onClick={()=>send('command',w.folder?'WorkOpenFolder':'WorkFolder')}><FolderOpen/>{w.folder||t('Choose a local folder','選擇本機資料夾')}</button>
    {!w.files.length&&<p>{t('Documents created for this project will appear here.','此專案建立的文件會顯示在這裡。')}</p>}
    {w.files.map(f=><div className="row" key={f.path}>
      <button className="file-name" onClick={()=>send('file',f.path,'read')}><FileText/><div>{f.name}<small>{f.path}</small></div></button>
      <div className="line">{([['open',t('Open','開啟'),<ExternalLink/>],['show',t('Show in folder','檔案位置'),<FolderSearch/>],['rename',t('Rename','重新命名'),<PencilLine/>],['delete',t('Delete','刪除'),<Trash2/>]] as Choice[]).map(([v,name,icon])=>
        <button key={v} className="icon" title={name} aria-label={name} onClick={()=>send('file',f.path,v)}>{icon}</button>)}</div>
    </div>)}
  </div>
}
function Studio(){
  const [full,expand]=useState(false)
  useEffect(()=>{
    const back=(event:KeyboardEvent)=>{if(event.key==='Escape'&&!document.querySelector('dialog[open]'))expand(false)}
    window.addEventListener('keydown',back);return ()=>window.removeEventListener('keydown',back)
  },[])
  const ref=useRef<HTMLDivElement>(null)
  useLayoutEffect(()=>{
    const el=ref.current!
    const place=()=>{const r=el.getBoundingClientRect();send('studio',[r.left,r.top,r.width,r.height].map(n=>Math.round(n*devicePixelRatio)).join(','))}
    const observer=new ResizeObserver(place)
    observer.observe(el);window.addEventListener('resize',place);place()
    return ()=>{observer.disconnect();window.removeEventListener('resize',place)}
  },[])
  return <Surface className={'studio'+(full?' maximized':'')}>
    <header><h2>{t('Team studio','團隊會議室')}</h2><div className="line wrap">
      <Btn click={()=>send('command','CrewConfigure')}><Users/>{t('Roles','角色')}</Btn>
      <Btn click={()=>send('command','CrewAppearance')}><Boxes/>{t('Characters','人物')}</Btn>
      <Btn click={()=>send('command','SceneView')}><Camera/>{t('Camera','鏡頭')}</Btn>
      <Btn click={()=>send('commands')} label={t('All controls','完整控制項')}><Settings2/></Btn>
      <Btn click={()=>expand(!full)} label={full?t('Restore size','還原視窗'):t('Expand room','放大會議室')}>{full?<Minimize2/>:<Maximize2/>}</Btn>
    </div></header>
    <div className="scene" ref={ref}>{t('Opening the 3D room…','正在載入 3D 會議室…')}</div>
  </Surface>
}
export function Workspace({desk:w,page}:{desk?:Desk,page:Page}){
  const [side,toggle]=useState(innerWidth>820)
  const [menu,show]=useState(false)
  if(!w||w.loading)return <div className="centre-screen">{w?.status||t('Opening workspace…','正在開啟工作台…')}</div>
  const preview=w.preview
  if(page==='studio'&&!preview)return <Studio/>
  return <Surface className="workspace layout">
    {side&&<Sidebar w={w} close={()=>toggle(false)}/>}
    <div className="chat">
      <header><div className="line"><button className="icon" aria-label={t('Projects','專案')} onClick={()=>toggle(!side)}><PanelLeft/></button>
        <h2>{w.name||t('New project','新專案')}</h2></div>
        <div className="line"><button className="icon" title={t('New project','新增專案')} aria-label={t('New project','新增專案')} onClick={()=>send('new')}><Plus/></button>
          <button className="icon" aria-label={t('Project actions','專案操作')} onClick={()=>show(true)}><MoreHorizontal/></button></div>
      </header>
      {page==='files'?<Files w={w}/>:<Chat key={'history'+w.project} w={w}/>}
    </div>
    {menu&&<Menu w={w} close={()=>show(false)}/>}
    {preview&&<Modal title={t('Review shared content','核對交接內容')} close={()=>send('cancel',preview.key)} actions={<>
        <Btn click={()=>send('cancel',preview.key)}>{t('Back','返回')}</Btn>
        {!preview.inspect&&<Btn primary click={()=>send('confirm',preview.key)}>{preview.title}</Btn>}
      </>}><div className="packet">{preview.text}</div></Modal>}
  </Surface>
}
