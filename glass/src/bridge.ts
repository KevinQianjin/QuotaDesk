import { useSyncExternalStore } from 'react'

export type Page = 'home' | 'work' | 'studio' | 'monitor' | 'inspector' | 'files' | 'settings'
export type Dial = {key?:string,gift?:number|null,reference?:number,paid?:number|null, label:string, unit:string, amount:number|null, pct:number|null, low:boolean, reset?:number, actor?:string}
export type Card = {connected?:boolean, id:string, title:string, visible:boolean, detail:string, frequency:string, condition:string, dials:Dial[], pct:number|null, value:string, state:string}
type Turn = {id:string, at:number, author:string, model:string, effort:string, message:string, reply:string, note:string, revision:string, sealedReply:boolean, error:boolean}
type Project = {id:string, name:string}
export type Desk = {
  project:string, name:string, projects:Project[], turns:Turn[], older:boolean, draft:string, service:string, model:string,
  effort:string, status:string, resolve?:string, busy:boolean, paused:boolean, canPause:boolean, canSend:boolean, send:string, live:string,
  attachmentCount:number, shared:boolean, folder:string, files:{path:string,name:string}[], loading:boolean,
  preview?:{key:string,title:string,text:string,inspect:boolean}
}
export type Pref = {
  referenceCny?:number,referenceUsd?:number,theme:string, glass:string, motion:boolean, lang:string, font:string, usd:boolean, low:number, actors:boolean,
  floating:boolean, placement:string, floatTheme:string, actor:string, opacity:number, size:number, blur:boolean, vertical:boolean,
  hover:boolean, hide:boolean, through:boolean
}
export type State = {desktop?:import('./Desktop').DesktopData,center?:import('./ModelCenter').CenterData,partners?:Record<string,import('./inspectorLogic').Badge>,monitor?:import('./inspectorLogic').Badge,inspector?:import('./inspectorLogic').MonitorState,panel?:import('./Panels').PanelState,pref:Pref, cards:Card[], dark:boolean, busy:boolean, folder:string, work?:Desk, working:boolean, expanded:boolean, idle:boolean, writable:boolean}
type Event = {sheet?:{token:number,result:unknown,error?:string},category?:string,state?:State, page?:Page, message?:string, accepted?:boolean, focus?:boolean}
interface Port {
  postMessage(data:Record<string,string>):void
  addEventListener(name:'message', callback:(e:{data:Event})=>void):void
}
declare global { interface Window {chrome?:{webview?:Port}} }
export const floating = location.hash==='#float'
const port=window.chrome?.webview
let current:State|undefined
let page:Page='home'
let previous:Page='home'
let settingsFocus:HTMLElement|null=null
export function leaveSettings(){if(page==='settings')go(previous)}
let notice=''
let timer=0
const subs=new Set<()=>void>()
const update=()=>subs.forEach(fn=>fn())
const subscribe=(fn:()=>void)=>{subs.add(fn);return ()=>{subs.delete(fn)}}
export const useStateData=()=>useSyncExternalStore(subscribe,()=>current)
export const usePage=()=>useSyncExternalStore(subscribe,()=>page)
export const useNotice=()=>useSyncExternalStore(subscribe,()=>notice)
export const t=(en:string,zh:string)=>current?.pref.lang==='zh-TW'?zh:en
export const isDark=()=>document.documentElement.classList.contains('dark')
// Avoid software WebGL on laptops with acceleration disabled. The explicit
// Liquid option still lets users try the full engine on that device.
let accelerated:boolean|undefined
function hardware(){
  if(accelerated===undefined){
    try{
      const context=document.createElement('canvas').getContext('webgl2',{failIfMajorPerformanceCaveat:true})
      accelerated=!!context
      context?.getExtension('WEBGL_lose_context')?.loseContext()
    }catch{accelerated=false}
  }
  return accelerated
}
export const minimal=()=> (current?.pref.glass==='balanced'&&!hardware())||current?.pref.glass==='lite'||current?.pref.motion===false||matchMedia('(prefers-reduced-motion:reduce)').matches
export function notify(msg:string) {
  notice=msg; update(); clearTimeout(timer)
  timer=window.setTimeout(()=>{notice='';update()},6500)
}
export function send(action:string,value='',extra=''){
  port?.postMessage({action,value,extra,project:current?.work?.project||''})
}
let sequence=0
const waiting=new Map<number,(response:NonNullable<Event['sheet']>)=>void>()
export function sheet<T>(id:string,op:string,body:Record<string,unknown>={}):Promise<T>{
  return new Promise((resolve,reject)=>{
    const token=++sequence
    const timer=window.setTimeout(()=>{
      waiting.delete(token)
      reject(new Error(t('No reply. Check the latest reading before trying again.','尚未收到回應。請先確認最新記錄，再重試。')))
    },180000)
    waiting.set(token,response=>{
      clearTimeout(timer)
      waiting.delete(token)
      if(response.error)reject(new Error(response.error))
      else resolve(response.result as T)
    })
    send('sheet',id,JSON.stringify({...body,op,token}))
  })
}
export function set(key:keyof Pref,value:string|boolean|number){send('pref',key,String(value))}
export function go(next:Page){send('page',next)}
export function start(){
  if(!port){notify('Open QuotaDesk.exe to connect to your local workspace.');return}
  port.addEventListener('message',({data})=>{
    if(data.sheet){waiting.get(data.sheet.token)?.(data.sheet);return}
    if(data.category)sessionStorage.setItem('category',data.category)
    if(data.page&&data.page!==page){
      const leaving=page==='settings'
      if(data.page==='settings'){
        previous=page
        settingsFocus=document.activeElement as HTMLElement|null
      }
      page=data.page
      if(leaving||page==='settings')requestAnimationFrame(()=>{
        const gear=document.querySelector<HTMLElement>('.settings-key button, button.settings-key')
        const target=leaving&&settingsFocus?.isConnected&&settingsFocus!==document.body?settingsFocus:gear
        target?.focus({preventScroll:true})
      })
    }
    if(data.state){
      current=data.state
      const pref=current.pref, root=document.documentElement
      const theme=floating?pref.floatTheme:pref.theme
      root.classList.toggle('dark',theme==='dark'||(!theme&&current.dark))
      root.classList.toggle('still',minimal())
      root.classList.toggle('widget',floating)
      root.dataset.material=pref.glass
      root.lang=pref.lang
      root.style.setProperty('--face',pref.font||'Segoe UI Variable')
    }
    if(data.message)notify(data.message)
    update()
    if(data.focus)document.querySelector('textarea')?.focus()
  })
  send('ready')
}
