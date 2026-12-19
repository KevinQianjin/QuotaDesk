import { useLayoutEffect, useEffect, useRef, useState, type ReactNode, type CSSProperties } from 'react'
import { X, Check, ChevronDown } from 'lucide-react'
import { GlassButton, GlassCard, GlassTabs, setGlassTempo } from './vendor/liquid-glass'
import { Switch } from './vendor/liquid-glass/controls/Switch'
import { send,isDark,minimal,t,useStateData } from './bridge'
setGlassTempo('quick')

export const brands:Record<string,string>={Codex:'#7766ed',DeepSeek:'#3079f5',Antigravity:'#0bafa6',Kimi:'#f48a42',Gemini:'#578cf7',AntigravityOther:'#2a94e8'}
export const brand=(id:string)=>id==='AntigravityOther'?'Antigravity':id
export function Logo({id}:{id:string}){
  return <img draggable={false} className={"logo logo-"+id} alt="" src={'./'+brand(id)+'.png'}/>
}
export function Actor({name}:{name:string}){
  return <span className="actor" title={name} style={{backgroundImage:'url("./Actor.'+name+'.png")'}}/>
}
export function Surface({className='',children}:{className?:string,children:ReactNode}){
  const pref=useStateData()!.pref
  const cls='surface '+className
  if(minimal())return <div className={cls}>{children}</div>
  const vivid=pref.glass==='liquid'
  if(className.startsWith('pill '))return <GlassCard className={cls} tint={pref.blur?.14:.035} blur={pref.blur?2.7:.25}
    optics={{bendMode:'radial',bendDepth:.76,bendCurve:5,refraction:1.95,dispersion:.12,light:.72,cursorLight:true,
      borderAlpha:.72,borderWidth:1.05,borderColor:'#ffffff',outlineAlpha:.15,outlineWidth:.8,outlineColor:'#1c3558',
      dark:{tintColor:'#182132',tint:.16,borderColor:'#ffffff',borderAlpha:.55}}}>{children}</GlassCard>
  const modal=className.includes('modal')
  return <GlassCard className={cls} tint={modal?(isDark()?.87:.89):isDark()?(vivid?.52:.74):(vivid?.48:.72)} blur={modal?12:vivid?3:6}
    optics={{borderAlpha:.68,borderColor:'#ffffff',borderWidth:1.15,refraction:vivid?1.5:1}}>{children}</GlassCard>
}
export function Btn({children,click,label,primary=false,disabled=false,cls=''}:{children:ReactNode,click:()=>void,label?:string,primary?:boolean,disabled?:boolean,cls?:string}){
  const props={className:'btn '+(primary?'primary ':'')+cls,title:label,'aria-label':label,disabled,onClick:click}
  if(minimal())return <button {...props}>{children}</button>
  return <GlassButton material={primary?'tinted':'clear'} size="md" pull={false} {...props}><span className="line">{children}</span></GlassButton>
}
export type Choice=[string,string,ReactNode?]
export function Tabs({value,items,select,label,cls=''}:{value:string,items:Choice[],select:(key:string)=>void,label:string,cls?:string}){
  if(minimal()||!items.some(([key])=>key===value))return <div className={'tabs fallback '+cls} aria-label={label}>{items.map(([key,text,icon])=>
    <button key={key} aria-label={text} aria-pressed={key===value} onClick={()=>select(key)}>{icon}<span>{text}</span></button>)}</div>
  return <GlassTabs size="lg" className={'tabs '+cls} highlightClassName="active-tab" aria-label={label} options={items.map(([value,text,icon])=>({value,label:<span>{text}</span>,icon,'aria-label':text}))} value={value} onValueChange={select}/>
}
export function Select({value,items,select,label,disabled=false}:{value:string,items:Choice[],select:(key:string)=>void,label:string,disabled?:boolean}){
  const popup=useRef<HTMLDialogElement>(null),anchor=useRef<HTMLButtonElement>(null)
  const [open,show]=useState(false)
  const text=items.find(item=>item[0]===value)?.[1]||value||t('Choose…','請選擇…')
  useLayoutEffect(()=>{
    if(!open)return
    const el=popup.current!
    function position(){
      const box=anchor.current!.getBoundingClientRect()
      const w=Math.min(innerWidth-20,Math.max(box.width,210))
      const spaceBelow=innerHeight-box.bottom-14,spaceAbove=box.top-14
      const below=spaceBelow>=Math.min(300,items.length*42+16)||spaceBelow>=spaceAbove
      const h=Math.min(330,Math.max(105,below?spaceBelow:spaceAbove),innerHeight-20)
      Object.assign(el.style,{width:w+'px',maxHeight:h+'px',left:Math.max(10,Math.min(innerWidth-w-10,box.left))+'px',
        top:below?Math.min(innerHeight-h-10,box.bottom+5)+'px':'auto',bottom:below?'auto':Math.min(innerHeight-h-10,innerHeight-box.top+5)+'px'})
    }
    position()
    el.showModal()
    const active=el.querySelector<HTMLButtonElement>('[aria-selected=true]')||el.querySelector('button')
    active?.focus({preventScroll:true});active?.scrollIntoView({block:'nearest'})
    window.addEventListener('resize',position)
    return ()=>{window.removeEventListener('resize',position);el.close()}
  },[open,items.length])
  return <div className="select">
    <button className="pick" aria-haspopup="listbox" aria-expanded={open} aria-label={label} title={text} ref={anchor}
      disabled={disabled||!items.length} onClick={()=>show(true)} onKeyDown={e=>{if(e.key==='ArrowDown'){e.preventDefault();show(true)}}}>
      <span>{text}</span><ChevronDown size={15}/></button>
    {open&&<dialog className="picker" ref={popup} onCancel={e=>{e.preventDefault();e.stopPropagation();show(false)}}
      onClick={e=>{e.stopPropagation();if(e.target===e.currentTarget)show(false)}} onKeyDown={e=>{
        const entries=Array.from(popup.current!.querySelectorAll('button'))
        const at=entries.indexOf(document.activeElement as HTMLButtonElement)
        if(['ArrowDown','ArrowUp','Home','End'].includes(e.key)){
          e.preventDefault()
          entries[e.key==='Home'?0:e.key==='End'?entries.length-1:(at+(e.key==='ArrowDown'?1:entries.length-1))%entries.length]?.focus()
        }
      }}>
      <Surface className="menu-lens modal"><div role="listbox" aria-label={label} className="scroll">
        {items.map(([id,name,icon])=><button role="option" aria-selected={value===id} key={id}
          onClick={()=>{show(false);select(id)}}>{icon}<span>{name}</span>{value===id&&<Check/>}</button>)}
      </div></Surface>
    </dialog>}
  </div>
}
export function Toggle({value,label,change}:{value:boolean,label:string,change:(v:boolean)=>void}){
  if(minimal())return <button role="switch" aria-checked={value} className="toggle" aria-label={label} onClick={()=>change(!value)}>{value&&<Check size={15}/>}</button>
  return <div className="switcher"><Switch size="sm" checked={value} onChange={change} label={label} color="#316cef"/></div>
}
export function Modal({title,close,children,actions,icon,back}:{title:string,close:()=>void,children:ReactNode,actions?:ReactNode,icon?:ReactNode,back?:()=>void}){
  const ref=useRef<HTMLDialogElement>(null)
  const area=useRef<HTMLDivElement>(null)
  const [more,showMore]=useState(false)
  useLayoutEffect(()=>{
    const el=ref.current!
    el.showModal();send('overlay','true')
    return ()=>{el.close();send('overlay',String(!!document.querySelector('dialog[open] .modal')))}
  },[])
  useLayoutEffect(()=>{
    const el=area.current!
    el.scrollTop=0
    const update=()=>showMore(el.scrollTop+el.clientHeight<el.scrollHeight-3)
    const observer=new ResizeObserver(update)
    observer.observe(el);observer.observe(el.firstElementChild!)
    el.addEventListener('scroll',update)
    update()
    return ()=>{observer.disconnect();el.removeEventListener('scroll',update)}
  },[title])
  return <dialog ref={ref} aria-label={title} onCancel={e=>{e.preventDefault();(back||close)()}} onClick={e=>{if(e.target===e.currentTarget)close()}}>
    <Surface className="modal">
      <header className="modal-head">
        <div className="line">{back&&<button className="icon" aria-label={t('Back','返回')} onClick={back}><ChevronDown style={{transform:'rotate(90deg)'}}/></button>}{icon}<h2>{title}</h2></div>
        <button className="icon" aria-label={t('Close','關閉')} onClick={close}><X/></button>
      </header>
      <div className="modal-body" ref={area} tabIndex={0}><div className="modal-inner">{children}</div></div>
      {more&&<button className="scroll-hint" aria-label={t('Show more','顯示更多')} onClick={()=>area.current?.scrollBy({top:Math.max(30,area.current.clientHeight*.8),behavior:minimal()?'instant':'smooth'})}><ChevronDown/></button>}
      {actions&&<div className="modal-actions">{actions}</div>}
    </Surface>
  </dialog>
}
export function Ring({id,pct,low,actor,balance=false}:{id:string,pct:number|null,low:boolean,actor?:string,balance?:boolean}){
  const degrees=Math.max(0,Math.min(100,pct??0))
  return <div className="quota-meter" style={{'--tone':low?'#e65857':brands[id]} as CSSProperties}>
    <svg viewBox="0 0 120 120" aria-hidden="true"><circle className="track" cx="60" cy="60" r="54" pathLength="100" strokeDasharray={pct==null&&!balance?'0.3 4.7':undefined}/>
      {pct!=null&&degrees>0&&<circle className="fill" cx="60" cy="60" r="54" pathLength="100" strokeDasharray={degrees+' 100'}/>}
    </svg>
    <span className="centre">{actor?<Actor name={actor}/>:<Logo id={id}/>}</span>
    {low&&balance&&<b aria-hidden="true" className="balance-warning">!</b>}
  </div>
}
