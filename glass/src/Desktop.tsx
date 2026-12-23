import {useState} from 'react'
import {Activity,ArrowRight,ArrowUpRight,BookOpen,Check,ChevronLeft,ChevronRight,CircleHelp,Download,FileText,FolderOpen,HardDrive,Monitor,Moon,RefreshCw,ScanLine,ShieldCheck,Sun,TriangleAlert,AppWindow, type LucideIcon} from 'lucide-react'
import {send,t,useStateData} from './bridge'
import {Btn,Logo,Surface,Toggle} from './common'

export type DesktopData={
  version:string,welcome:number,readOnly:boolean,autoCheck:boolean,previews:boolean,folder:string,
  busy:boolean,signed:boolean,status:'idle'|'checking'|'current'|'available'|'downloading'|'ready'|'failed'|'invalid',
  next?:string,bytes:number,digest?:string
}
const command=(action:string,value='')=>send('desktop',action,value)
const providers=['Codex','Antigravity','DeepSeek','Kimi']

function AppIcon(){
  return <svg className="desk-icon" viewBox="0 0 64 64" fill="none" aria-hidden="true">
    <defs><linearGradient id="brand" x1="0" y1="0" x2="1" y2="1"><stop stopColor="#6acfff"/><stop offset=".55" stopColor="#4977fa"/><stop offset="1" stopColor="#5541cd"/></linearGradient></defs>
    <rect width="64" height="64" rx="19" fill="url(#brand)"/>
    <circle cx="30" cy="30" r="16" stroke="white" strokeWidth="6" strokeLinecap="round" strokeDasharray="77 24" transform="rotate(-138 30 30)"/>
    <path d="m33 33 13 13" stroke="white" strokeWidth="6" strokeLinecap="round"/>
  </svg>
}

export function Welcome({data}:{data:DesktopData}){
  const {cards,pref}=useStateData()!
  const [lang,language]=useState(pref.lang),[theme,choose]=useState(pref.theme),[widget,enable]=useState(pref.floating)
  const step=data.welcome,copy=(en:string,zh:string)=>lang==='zh-TW'?zh:en
  const title=step===1?copy('Welcome to QuotaDesk','歡迎使用 QuotaDesk'):step===2?copy('Connect your tools','連接常用工具'):copy('Keep quota in sight','隨時查看剩餘額度')
  const note=step===1?copy('Track your quota, bring models together and keep your work on this PC.','查看額度，讓模型一起工作，並把成果留在這台電腦。'):
    step===2?copy('Choose a service to set it up. You can also work with local documents without connecting an account.','選擇服務來設定連線。無須連接帳戶，也能建立本機文件。'):
    copy('The floating widget stays above other windows. Turn it on or off anytime in Settings.','懸浮窗會置頂顯示。隨時可在設定中開啟或關閉。')
  function advance(){
    if(step===1)command('appearance',lang+'/'+theme)
    if(step===2)command('stage','3')
    if(step===3)command('finish',String(widget))
  }
  const modes:[string,string,LucideIcon][]=[['',copy('System','跟隨系統'),Monitor],['light',copy('Light','淺色'),Sun],['dark',copy('Dark','深色'),Moon]]
  return <Surface className="intro-card">
    <div className="intro-rail">
      <div className="line"><AppIcon/><b>QuotaDesk</b></div>
      <div className="intro-steps">{[copy('Appearance','外觀'),copy('Connections','連線'),copy('Widget','懸浮窗')].map((s,i)=>
        <div key={i} aria-current={i===step-1?'step':undefined} className={i<step-1?'passed':''}><span>{i<step-1?<Check/>:i+1}</span>{s}</div>)}</div>
      <small>Windows · {data.version}</small>
    </div>
    <section className="intro-body">
      <div className="scroll" key={step}>
        <h1>{title}</h1><p>{note}</p>
        {step===1&&<>
          <h3>{copy('Language','語言')}</h3>
          <div className="intro-langs">{[['en','English'],['zh-TW','繁體中文']].map(([id,text])=>
            <button key={id} aria-pressed={lang===id} onClick={()=>language(id)}>{text}{lang===id?<Check/>:<span/>}</button>)}</div>
          <h3>{copy('Theme','顯示主題')}</h3>
          <div className="intro-modes">{modes.map(([id,label,Icon])=>
            <button key={id} aria-pressed={theme===id} onClick={()=>choose(id)}>
              <span className={'intro-sample '+(id||'system')}><i/><i/></span>
              <span className="line"><Icon/>{label}</span>
            </button>)}</div>
        </>}
        {step===2&&<div className="intro-connections">{providers.map(id=>{
          const linked=cards.find(c=>c.id===id)?.connected
          return <button onClick={()=>command('connect',id)} key={id}>
            <Logo id={id}/><b>{id}</b><small>{linked?copy('Manage','管理'):copy('Set up','設定')}</small><ChevronRight/>
          </button>
        })}</div>}
        {step===3&&<>
          <div className="intro-preview">
            <div aria-hidden="true">{providers.slice(0,3).map(id=><span key={id}><Logo id={id}/></span>)}</div>
            <small>{copy('Preview','外觀預覽')}</small>
          </div>
          <div className="row">{copy('Show floating widget','顯示懸浮窗')}<Toggle label={copy('Show floating widget','顯示懸浮窗')} value={widget} change={enable}/></div>
        </>}
      </div>
      <div className="intro-actions">
        {step>1&&<Btn cls="square" label={copy('Back','上一步')} click={()=>command('stage',String(step-1))}><ChevronLeft/></Btn>}
        <button className="intro-skip" onClick={()=>command('skip')}>{copy('Skip setup','略過設定')}</button>
        <Btn primary click={advance}>{step===3?copy('Open QuotaDesk','開始使用'):copy('Continue','繼續')}<ArrowRight/></Btn>
      </div>
    </section>
  </Surface>
}

function UpdatePanel({data:d}:{data:DesktopData}){
  const pending=d.status==='checking'||d.status==='downloading'
  const messages={
    idle:t('Check GitHub for a newer Windows installer.','從 GitHub 檢查新版 Windows 安裝程式。'),
    checking:t('Checking releases…','正在檢查版本…'),
    current:t('You’re up to date.','目前已是最新版本。'),
    available:t('New version available','有新版本可下載'),
    downloading:t('Downloading and verifying…','正在下載和核對檔案…'),
    ready:d.signed?t('SHA-256 and Windows signature verified.','已核對 SHA-256 和 Windows 簽章。'):
      t('SHA-256 matches GitHub. Unsigned installer. Publisher unverified.','SHA-256 與 GitHub 相符。安裝檔未簽署，無法驗證發行者。'),
    failed:t('Could not check releases. Check your connection or visit GitHub.','暫時無法檢查更新，請檢查網路或前往 GitHub。'),
    invalid:t('Download or verification failed. No changes were made.','下載或驗證失敗，未更改目前的安裝。')
  }
  const button=d.status==='available'?'download':d.status==='ready'?'install':'check'
  const warning=d.status==='failed'||d.status==='invalid'||(d.status==='ready'&&!d.signed)
  return <>
    <div className="desk-version">
      <div className="line"><AppIcon/><div><b>QuotaDesk {d.version}</b><small>{d.previews?t('Stable & beta','正式版與測試版'):t('Stable channel','正式版')} · Windows x64</small></div></div>
      <div className={'desk-result'+(warning?' warn':'')} role="status">
        {warning?<TriangleAlert/>:d.status==='ready'?<ShieldCheck/>:null}
        <span>{messages[d.status]} {d.next&&d.status!=='invalid'&&<strong>{d.next} · {(d.bytes/1048576).toFixed(1)} MB</strong>}</span>
      </div>
      {d.status==='ready'&&<details><summary>SHA-256</summary><code>{d.digest}</code></details>}
      {d.busy&&d.status==='ready'&&<p>{t('Finish the current task before installing.','目前有工作進行中，完成後即可安裝。')}</p>}
      <div className="line wrap">
        <Btn primary click={()=>command(button)} disabled={pending||(d.busy&&button==='install')}>
          {button==='check'?<RefreshCw/>:<Download/>}
          {button==='install'?t('Install & restart','安裝並重新啟動'):button==='download'?t('Download','下載'):t('Check for updates','檢查更新')}
        </Btn>
        <button className="icon" onClick={()=>command('releases')}>{t('Release notes','版本資訊')}<ArrowUpRight/></button>
      </div>
    </div>
    {d.readOnly?<p>{t('Desktop preferences are unavailable. Other settings are unaffected.','無法讀取桌面偏好設定，其他設定不受影響。')}</p>:<>
      <div className="row"><div>{t('Check when the app opens','開啟時檢查更新')}<small>{t('Contacts GitHub. Downloads and installation always require your approval.','會連線到 GitHub。下載與安裝均需您的確認。')}</small></div>
        <Toggle label={t('Automatic checks','自動檢查')} value={d.autoCheck} change={v=>command('auto',String(v))}/></div>
      <div className="row"><div>{t('Include beta versions','包含測試版')}</div>
        <fieldset disabled={pending}><Toggle label={t('Include beta versions','包含測試版')} value={d.previews} change={v=>command('previews',String(v))}/></fieldset></div>
    </>}
  </>
}

export function DesktopSettings({data}:{data:DesktopData}){
  const {folder}=useStateData()!
  function link(icon:LucideIcon,name:string,id:string,extra='',disabled=false){
    const Icon=icon
    return <button className="menu-item desk-link" disabled={disabled} onClick={()=>command(id,extra)}><Icon/><span>{name}</span><ChevronRight/></button>
  }
  return <div className="desk-settings">
    <UpdatePanel data={data}/>
    <h3>{t('Local storage','本機儲存')}</h3>
    {[[t('Application','程式'),data.folder,'program'],[t('Personal data','個人資料'),folder,'location']].map(([name,path,key])=>
      <button key={key} className="menu-item desk-link" onClick={()=>key==='location'?send(key):command(key)}>
        <FolderOpen/><span>{name}<small>{path}</small></span><ChevronRight/>
      </button>)}
    {link(HardDrive,t('View files and manage storage','查看與清理程式檔案'),'storage')}
    <h3>{t('Help & tools','說明與工具')}</h3>
    {link(CircleHelp,t('Run setup guide again','重新執行首次引導'),'setup','',data.busy||data.readOnly||data.status==='downloading'||data.status==='checking')}
    {link(Activity,t('Open Codex Monitor','開啟 Codex 監測視窗'),'monitor','Codex')}
    {link(ScanLine,t('Antigravity diagnostics','Antigravity 本機診斷'),'diagnostics')}
    {link(AppWindow,t('Switch to classic view','切換至經典介面'),'classic','',data.busy)}
    {link(BookOpen,t('Quick start','快速上手'),'guide')}
    {link(FileText,t('Model Monitor guide','監測中心說明'),'manual')}
    {link(FileText,t('Third-party licenses','第三方授權'),'licenses')}
    <p>{t('To repair QuotaDesk, run Setup again. To remove it, use Windows Settings → Apps. Your documents are kept.','重跑安裝程式即可修復。若要移除，請至 Windows 設定 → 應用程式。工作文件會保留。')}</p>
  </div>
}
