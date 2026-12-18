import { useState, useEffect } from 'react'
import { ArrowDown,ArrowUp,ArrowUpRight,ChevronLeft,ChevronRight,Clock3,Ellipsis,RefreshCw,SlidersHorizontal,Plug,Settings2,PanelTop,PanelsTopLeft,Bell,Palette,FolderOpen,Eye,EyeOff,Monitor,Sun,Moon,ExternalLink,Plus } from 'lucide-react'
import { useStateData, send, set, go, t, type Pref,type Dial,type Card } from './bridge'
import { Surface,Btn,Tabs,Toggle,Logo,Actor,Select,Ring,type Choice } from './common'

import {QuotaSheet,manual,type Selection} from './QuotaSheet'
const amount=(dial:Dial)=>dial.amount==null?'—':dial.amount.toFixed(2)+(dial.unit==='%'?'%':'')
function remaining(reset:number) {
  const mins=Math.ceil((reset-Date.now())/60000)
  if(mins<=0)return t('Awaiting update','等待更新')
  const d=Math.floor(mins/1440),h=Math.floor(mins%1440/60)
  return t('Resets in ','重設倒數 ')+(d?d+t('d ',' 天 '):'')+(h?h+t('h ',' 小時 '):'')+(!d?mins%60+t('m',' 分鐘'):'')
}
function Quota({card,details,manage}:{card:Card,details:()=>void,manage:()=>void}){
  const [index,select]=useState(0)
  const {id,dials,title}=card
  const dial=dials[index]||dials[0]
  const low=dial?.low||card.state==='Low'||card.state==='Empty'
  const known=dial?.amount!=null
  return <Surface className={'quota '+(low?'low':'')}>
    <header><h2 title={title}>{id==='Antigravity'?'Antigravity':id==='Kimi'?'Kimi':title}</h2>
      <button className="icon" aria-label={title+' '+t('details','詳情')} onClick={details}><Ellipsis/></button></header>
    <button className="visual" onClick={details} aria-label={title}>
      <Ring id={id} pct={dial?.pct??card.pct} low={low}/>
      {dial?.actor&&<Actor name={dial.actor}/>}
    </button>
    <div className="amount">{known?amount(dial):'—'}</div>
    <div className="caption">
      {dials.length>1&&<button className="icon" onClick={()=>select((dials.length+index-1)%dials.length)} aria-label={t('Previous','上一項')}><ChevronLeft/></button>}
      <span>{known?(['USD','CNY'].includes(dial.unit)?dial.unit+t(' available',' 可用餘額'):dial.label||t('Remaining','剩餘額度')):t('No reading','尚無資料')}</span>
      {dials.length>1&&<button className="icon" onClick={()=>select((index+1)%dials.length)} aria-label={t('Next','下一項')}><ChevronRight/></button>}
    </div>
    <footer>{known?<button onClick={details} title={card.detail}>{dial.reset?<><Clock3/>{remaining(dial.reset)}</>:<><i className="dot"/>{low?t('Low balance','餘額偏低'):t('Balance details','餘額明細')}<ArrowUpRight/></>}</button>:
    <button className="link" onClick={manage}>{manual(id)?t('Add reading','記錄額度'):t('Set up sync','設定同步')}<Plus/></button>}</footer>
  </Surface>
}
export function Overview(){
  const state=useStateData()!
  const cards=state.cards.filter(c=>c.visible)
  const [detail,show]=useState<Selection>()
  const current=cards.find(c=>c.id===detail?.id)
  const [,tick]=useState(0)
  useEffect(()=>{const timer=setInterval(()=>tick(x=>x+1),30000);return ()=>clearInterval(timer)},[])
  return <section className="overview scroll">
    <div className="dash">
      <header className="heading"><div><h1>{t('Quota overview','額度總覽')}</h1>
        <p>{t('Your models and available balances','模型額度與可用餘額')}</p></div>
        <div className="line"><Btn cls="square" label={t('Manage cards','管理卡片')} click={()=>{sessionStorage.setItem('category','cards');go('settings')}}><SlidersHorizontal/></Btn>
          <Btn disabled={state.busy} click={()=>send('refresh')}><RefreshCw className={state.busy?'spin':''}/>{state.busy?t('Refreshing','更新中'):t('Refresh','重新整理')}</Btn></div>
      </header>
      <div className="cards" data-count={cards.length}>{cards.map(c=><Quota key={c.id} card={c} details={()=>show({id:c.id,view:"summary"})} manage={()=>show({id:c.id,view:manual(c.id)?"edit":"connection"})}/>)}</div>
      <div className="dash-foot"><span>{t('Select a ring for details and sync conditions','點擊額度環查看明細和更新條件')}</span>
      <button onClick={()=>{sessionStorage.setItem('category','widget');go('settings')}}><PanelTop/>{t('Floating widget','懸浮窗')}<ArrowUpRight/></button></div>
    </div>
    {current&&detail&&<QuotaSheet card={current} initial={detail.view} close={()=>show(undefined)}/>}
  </section>
}
const themes=():Choice[]=>[['',t('System','跟隨系統'),<Monitor/>],['light',t('Light','淺色'),<Sun/>],['dark',t('Dark','深色'),<Moon/>]]
function Row({name,hint,children}:{name:string,hint?:string,children:React.ReactNode}){
  return <div className="row"><div>{name}{hint&&<small>{hint}</small>}</div>{children}</div>
}
function Flag({id,name,hint}:{id:keyof Pref,name:string,hint?:string}){
  const p=useStateData()!.pref
  return <Row name={name} hint={hint}><Toggle label={name} value={!!p[id]} change={v=>set(id,v)}/></Row>
}
function Opacity({value}:{value:number}){
  const [level,change]=useState(value)
  useEffect(()=>change(value),[value])
  return <Row name={t('Opacity','不透明度')}><div className="line"><input type="range" title={t('Opacity','不透明度')} min="20" max="100" value={level}
    onChange={e=>change(+e.target.value)} onPointerUp={e=>set('opacity',+e.currentTarget.value)} onKeyUp={()=>set('opacity',level)} onBlur={()=>{if(level!==value)set('opacity',level)}}/>{level}%</div></Row>
}
export function Settings(){
  const {pref:p,cards,folder}=useStateData()!
  const [detail,show]=useState<Selection>()
  const current=cards.find(c=>c.id===detail?.id)
  const [cat,select]=useState(()=>sessionStorage.getItem('category')||'look')
  useEffect(()=>{const jump=sessionStorage.getItem('category');if(jump){select(jump);sessionStorage.removeItem('category')}})
  const cats:Choice[]=[['look',t('Appearance','外觀'),<Palette/>],['cards',t('Quota cards','額度卡片'),<PanelsTopLeft/>],['widget',t('Floating widget','懸浮窗'),<PanelTop/>],['sync',t('Connections','連線與同步'),<Plug/>],['tools',t('Alerts & tools','提醒與工具'),<Bell/>],['extra',t('Advanced','進階設定'),<Settings2/>]]
  const more=(name:string,id:string)=><button className="menu-item" onClick={()=>send('options',id)}>{name}<ExternalLink/></button>
  return <Surface className="settings layout">
    <aside><h2>{t('Settings','設定')}</h2>{cats.map(([key,name,icon])=><button className="nav-item" key={key} aria-pressed={key===cat} onClick={()=>select(key)}>{icon}{name}</button>)}</aside>
    <div className="scroll sheet" key={cat}>
      <h1>{cats.find(c=>c[0]===cat)?.[1]}</h1>
      {cat==='look'&&<>
        <Row name={t('Theme','主題')}><Tabs label="Theme" value={p.theme} items={themes()} select={v=>set('theme',v)}/></Row>
        <Row name={t('Glass effect','玻璃效果')} hint={t('Lite uses a static surface and reduces motion.','輕量模式採用靜態背景並減少動態效果。')}><Select label="Material" value={p.glass} items={[[ 'balanced',t('Balanced','平衡')],['liquid','Liquid Glass'],['lite',t('Lite','輕量')]]} select={v=>set('glass',v)}/></Row>
        <Flag id="motion" name={t('Motion','動態效果')}/>
        <Row name={t('Language','語言')}><Select label="Language" value={p.lang} items={[[ 'en','English'],['zh-TW','繁體中文']]} select={v=>set('lang',v)}/></Row>
        <Row name={t('Interface font','介面字體')}><Select label="Font" value={p.font} items={[['',t('Default','預設')],...['Segoe UI','Arial','Microsoft JhengHei','Noto Sans TC','Noto Serif TC','PMingLiU','DFKai-SB','system'].map(x=>[x,x] as Choice)]} select={v=>set('font',v)}/></Row>
        <Flag id="actors" name={t('Quota characters','額度人物')}/>{more(t('Characters and interactions','人物與互動設定'),'3')}</>}
      {cat==='cards'&&<>
        {cards.map((c,i)=><div className="row" key={c.id}><span className="line"><Logo id={c.id}/>{c.title}</span><span className="line">
          <button className="icon" disabled={!i} aria-label={t('Move up','向上移動')} onClick={()=>send('move',c.id,'up')}><ArrowUp/></button>
          <button className="icon" disabled={i===cards.length-1} aria-label={t('Move down','向下移動')} onClick={()=>send('move',c.id,'down')}><ArrowDown/></button>
          <button className="icon" aria-label={c.title} aria-pressed={c.visible} onClick={()=>send('visible',c.id)}>{c.visible?<Eye/>:<EyeOff/>}</button>
        </span></div>)}
        <Flag id="usd" name={t('Show DeepSeek USD balance','顯示 DeepSeek 美元餘額')}/>{more(t('Card settings','卡片設定'),'0')}</>}
      {cat==='widget'&&<>
        <Flag id="floating" name={t('Show widget','顯示懸浮窗')}/>
        <Row name={t('Placement','位置')}><Select label="Position" value={p.placement} items={[['',t('Free','自由拖曳')],['dock',t('Above taskbar','貼齊工作列')],['clock',t('Notification area','系統匣')]]} select={v=>set('placement',v)}/></Row>
        {p.placement!=='clock'?<>
          <Row name={t('Theme','主題')}><Tabs label="Widget theme" items={themes()} value={p.floatTheme} select={v=>set('floatTheme',v)}/></Row>
          <Row name={t('Size','大小')}><Tabs label="Size" items={[['0','S'],['1','M'],['2','L'],['3','XL']]} value={String(p.size)} select={v=>set('size',+v)}/></Row>
          <Flag id="blur" name={t('Frosted glass','霧面玻璃')} hint={t('Softens the lens and adds contrast. Turn off for clearer glass.','加強玻璃的霧面質感和對比。關閉後可以更清楚看到下方的桌面。')}/>
          <Opacity value={p.opacity}/>
          <Row name={t('Character','人物')}><Select label="Character" value={p.actor} items={[['',t('None','關閉')],...['Einstein','Newton','Gauss','Bean','Oppenheimer','Turing'].map(n=>[n,n] as Choice)]} select={v=>set('actor',v)}/></Row>
          <Flag id="vertical" name={t('Vertical layout','垂直排列')}/>
          <Flag id="hover" name={t('Show details on hover','滑過時展開數值')}/>
          <Flag id="hide" name={t('Fade when idle','閒置時淡出')}/>
          <Flag id="through" name={t('Click through','滑鼠穿透')} hint={t('Turn this off here to move the widget again.','回到此處關閉穿透即可再次拖曳。')}/>
        </>:<p>{t('Windows manages the icons and their background.','圖示背景由 Windows 系統管理。')}</p>}
        {more(t('Notification icons and character options','系統匣圖示與人物設定'),'2')}</>}
      {cat==='sync'&&cards.map(c=><Row key={c.id} name={c.title} hint={c.frequency}><Btn click={()=>show({id:c.id,view:manual(c.id)?"edit":"connection"})}>{manual(c.id)?t('Record','記錄'):t('Manage','管理')}</Btn></Row>)}
      {cat==='tools'&&<>
        <Row name={t('Low quota alert','低額度提醒')} hint={t('Percentage remaining','剩餘百分比')}><b>{p.low}%</b></Row>
        {more(t('Thresholds and balances','門檻與餘額'),'1')}{more(t('Work mode, reminders and replay','工作模式、提醒與回放'),'4')}</>}
      {cat==='extra'&&<>
        <Row name={t('Local data','本機資料')} hint={folder}><Btn click={()=>send('location')}><FolderOpen/>{t('Show','查看')}</Btn></Row>
        {more(t('All dashboard commands','所有總覽功能'),'all')}
        <button className="menu-item" onClick={()=>send('advanced')}>{t('Full workspace controls','完整工作台控制項')}<ExternalLink/></button>
        <p>QuotaDesk 4.0 · Beta 3</p></>}
    </div>
    {current&&detail&&<QuotaSheet card={current} initial={detail.view} close={()=>show(undefined)}/>}
  </Surface>
}
