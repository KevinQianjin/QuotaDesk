import { createRoot } from 'react-dom/client'
import { Activity,LayoutGrid,MessagesSquare,Boxes,Folder,Settings,Sun,Moon,Monitor } from 'lucide-react'
import { Overview,Settings as Preferences } from './Overview'
import { Workspace } from './Workspace'
import { start,useStateData,usePage,useNotice,t,go,set,floating,send,leaveSettings,type Page } from './bridge'
import { Tabs,Btn,type Choice } from './common'
import { Widget } from './Widget'
import {Panel} from './Panels'
import './style.css'
import './desktop.css'
import {Welcome} from './Desktop'
import {Inspector} from './Inspector'
import {ModelCenter} from './ModelCenter'

function Background(){
  const dark=document.documentElement.classList.contains('dark')
  return <svg key={String(dark)} className="wall" viewBox="0 0 1500 940" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
    <defs>
      <linearGradient id="sky" x2=".72" y2="1"><stop stopColor={dark?'#0d1730':'#dce5ff'}/><stop offset=".6" stopColor={dark?'#132753':'#e5f4ff'}/><stop offset="1" stopColor={dark?'#180f35':'#acd9ff'}/></linearGradient>
      <linearGradient id="fold" x2=".95" y2=".38"><stop stopColor="#7b94fc"/><stop offset=".33" stopColor="#aeccff"/><stop offset=".64" stopColor="#8ee0ff"/><stop offset=".84" stopColor="#c1c1ff"/><stop offset="1" stopColor="#ffceed"/></linearGradient>
      <linearGradient id="snow" x2=".4" y2="1"><stop stopColor="#fff" stopOpacity=".95"/><stop offset=".54" stopColor="#dee7ff" stopOpacity=".15"/><stop offset="1" stopColor="#8baff6" stopOpacity=".02"/></linearGradient>
      <radialGradient id="light"><stop stopColor="#fff"/><stop offset="1" stopColor="#fff" stopOpacity="0"/></radialGradient>
    </defs>
    <path fill="url(#sky)" d="M0 0H1500V940H0z"/>
    <g opacity={dark?.21:.95}>
      <ellipse fill="url(#light)" cx="465" cy="126" rx="960" ry="585"/>
      <path fill="url(#fold)" opacity=".58" d="M-200 495 Q330 1040 924 424 T1800 -24 V1070 H-200z"/>
      <path fill="url(#snow)" d="M-200 497 Q330 1042 924 426 T1800 -22 V1070 H-200z"/>
      <path fill="url(#fold)" opacity=".82" d="M-260 238 C250 462 180 897 825 708 S1370 128 1700 82 V1090 H-260z"/>
      <path fill="url(#snow)" d="M-260 241 C250 465 180 900 825 711 S1370 131 1700 85 V1090 H-260z"/>
      <path fill="url(#fold)" opacity=".55" d="M-100 872 C328 1050 678 486 1200 536 S1500 712 1700 692 V1090 H-100z"/>
      <path fill="url(#snow)" d="M-100 875 C328 1053 678 489 1200 539 S1500 715 1700 695 V1090 H-100z"/>
    </g>
  </svg>
}
function App(){
  const state=useStateData(),page=usePage(),notice=useNotice()
  if(!state)return <div className="centre-screen">{notice}</div>
  if(floating)return <Widget/>
  if(state.center&&!state.center.embedded)return <main className="cm-screen"><Background/><ModelCenter data={state.center}/></main>
  if(state.inspector)return <main className="cm-screen"><Background/><Inspector data={state.inspector}/></main>
  if(state.panel)return <main className="panel-screen"><Background/><Panel panel={state.panel}/></main>
  if(state.desktop?.welcome)return <main className="intro-screen"><Background/><Welcome data={state.desktop}/>{notice&&<div role="status" className="notice">{notice}</div>}</main>
  const tabs:Choice[]=[['home',t('Overview','總覽'),<LayoutGrid/>],['work',t('Workspace','工作台'),<MessagesSquare/>],['studio',t('Studio','會議室'),<Boxes/>],['files',t('Files','文件'),<Folder/>],['monitor',t('Monitor','監測中心'),<Activity/>]]
  const theme=state.pref.theme
  return <main>
    <Background/>
    <nav><button className="mark" onClick={()=>go('home')} aria-label="QuotaDesk">
      <svg viewBox="0 0 44 44" fill="none"><defs><linearGradient id="ink" x2=".6" y2="1"><stop stopColor="#64b8ff"/><stop offset="1" stopColor="#4c47e8"/></linearGradient></defs>
        <rect x="1" y="1" width="42" height="42" rx="14" fill="url(#ink)"/>
        <circle cx="21" cy="21" r="11" stroke="#fff" strokeWidth="4" strokeLinecap="round" strokeDasharray="53 20" transform="rotate(-138 21 21)"/>
        <path stroke="white" strokeWidth="4" strokeLinecap="round" d="m23 23 9 9"/>
      </svg><span>QuotaDesk</span></button>
      <Tabs cls="main-tabs" label={t('Navigation','導覽')} items={state.writable?tabs:tabs.slice(0,1)} value={page} select={p=>go(p as Page)}/>
      <div className="line right">
        <Btn cls="square theme" click={()=>set('theme',theme==='light'?'dark':theme==='dark'?'':'light')} label={t('Change theme','切換主題')}>{theme==='dark'?<Moon/>:theme==='light'?<Sun/>:<Monitor/>}</Btn>
        <button className="btn square settings-key" aria-current={page==='settings'?'page':undefined} onClick={()=>page==='settings'?leaveSettings():go('settings')} aria-label={t('Settings','設定')} title={t('Settings','設定')}><Settings/></button>
      </div>
    </nav>
    {page==='monitor'?(state.center?<ModelCenter data={state.center}/>:<div className="centre-screen">{t('Opening monitor…','正在開啟監測中心…')}</div>):page==='home'?<Overview/>:page==='settings'?<Preferences/>:<Workspace desk={state.work} page={page}/>}
    {!!notice&&<button role="status" className="notice" onClick={()=>send('options','all')}>{notice}</button>}
  </main>
}
window.addEventListener('keydown',e=>{
  if(e.isComposing||e.defaultPrevented||floating||document.querySelector('.panel-screen,main.cm-screen,main.intro-screen')||document.querySelector('dialog[open]'))return
  if(e.key==='Escape'&&document.querySelector('.settings')){e.preventDefault();leaveSettings();return}
  if(e.ctrlKey&&e.key.toLowerCase()==='k'){e.preventDefault();send('commands')}
  if(e.ctrlKey&&e.key===','){e.preventDefault();go('settings')}
})
createRoot(document.getElementById('root')!,{onUncaughtError:()=>send('frontendError')}).render(<App/>)
start()
