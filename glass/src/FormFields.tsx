import {useLayoutEffect,useRef,useState} from 'react'
import {Check,ChevronRight} from 'lucide-react'
import {Surface,Select,Btn,Toggle} from './common'
import {call,items} from './Panels'
import {t} from './bridge'
type Field={id:string,type:string,text:string,label:string,disabled:boolean,primary:boolean,on:boolean,index:number,
  max:number,items:string[],selected:number[],checks:number[]|null,children:Field[]}
export type FieldPanel={kind:'fields',fields:Field[]}
function NativeSlot({field:f}:{field:Field}){
  const holder=useRef<HTMLDivElement>(null)
  useLayoutEffect(()=>{
    const el=holder.current!,parent=el.closest('.panel-body')!
    let frame=0,last=''
    const place=()=>{
      const r=el.getBoundingClientRect(),clip=parent.getBoundingClientRect()
      const px=(v:number)=>Math.round(v*devicePixelRatio)
      const payload={id:f.id,x:px(r.left+4),y:px(r.top+4),w:px(r.width-8),h:px(r.height-8),top:px(clip.top),bottom:px(clip.bottom)}
      const key=JSON.stringify(payload)
      if(key!==last){last=key;call('place',payload)}
    }
    const queue=()=>{cancelAnimationFrame(frame);frame=requestAnimationFrame(place)}
    const observer=new ResizeObserver(queue)
    observer.observe(el);observer.observe(parent);observer.observe(parent.firstElementChild!)
    parent.addEventListener('scroll',queue);window.addEventListener('resize',queue)
    place()
    return ()=>{observer.disconnect();cancelAnimationFrame(frame);parent.removeEventListener('scroll',queue);window.removeEventListener('resize',queue)}
  },[f.id])
  return <div className="native-slot" ref={holder} style={{height:f.max}}/>
}
function Input({field:f}:{field:Field}){
  const [value,edit]=useState(f.text||'')
  const focused=useRef(false)
  useLayoutEffect(()=>{if(!focused.current)edit(f.text||'')},[f.text])
  const attrs={value,disabled:f.disabled,'aria-label':f.label||t('Edit','編輯'),
    onFocus:()=>{focused.current=true},onBlur:()=>{focused.current=false;if(value!==f.text)call('edit',{id:f.id,text:value})},
    onChange:(e:React.ChangeEvent<HTMLInputElement|HTMLTextAreaElement>)=>{
      const v=e.target.value;edit(v)
      if(f.type!=='number'&&f.type!=='date')call('edit',{id:f.id,text:v})
    }}
  if(f.type==='area')return <textarea {...attrs} rows={4} maxLength={f.max||undefined}/>
  if(f.type==='range'||f.type==='number')return <div className="line"><input {...attrs} type={f.type}
    min={f.items[0]} max={f.items[1]} step={f.items[2]}/>{f.type==='range'&&<b>{value}</b>}</div>
  return <input {...attrs} type={f.type==='date'?'datetime-local':'text'} maxLength={f.max||undefined}/>
}
function Fields({fields}:{fields:Field[]}){
  return <>{fields.map(f=><Entry field={f} key={f.id}/>)}</>
}
function Entry({field:f}:{field:Field}){
  const dispatch=(op:string,data:object={})=>call(op,{id:f.id,...data})
  const label=f.text||f.label
  if(f.type==='native')return <NativeSlot field={f}/>
  if(f.type==='button')return <Btn disabled={f.disabled} primary={f.primary} click={()=>dispatch('click')}>{label}</Btn>
  if(f.type==='option')return <button className="soft-choice" aria-pressed={f.on} disabled={f.disabled} onClick={()=>dispatch('toggle')}>{label}</button>
  if(f.type==='switch')return <div className="panel-flag" inert={f.disabled}><div>{label}</div><Toggle label={label} value={f.on} change={on=>dispatch('toggle',{on})}/></div>
  if(f.type==='heading')return <h3>{label}</h3>
  if(f.type==='label')return <p>{label}</p>
  if(f.type==='read')return <div className="reading-text">{f.text}</div>
  if(f.type==='tabs')return <>
    <div className="field-line">{f.items.map((v,index)=><button key={index} disabled={f.disabled}
      className="soft-choice" aria-pressed={index===f.index} onClick={()=>dispatch('pick',{index})}>{v}</button>)}</div>
    <Fields fields={f.children}/></>
  if(f.type==='choice'||f.type==='combo')return <div className="field-options">
    <Select label={f.label||t('Options','選項')} disabled={f.disabled} items={items(f.items)} value={f.index<0?'':String(f.index)}
      select={v=>dispatch('pick',{index:+v})}/>{f.type==='combo'&&<Input field={f}/>}</div>
  if(f.type==='list'||f.type==='commands')return <div className="field-list" inert={f.disabled}>
    {f.items.map((v,index)=><div className="line" key={index}>
      {f.checks&&<button role="checkbox" className="soft-choice" aria-checked={f.checks.includes(index)}
        aria-label={v} onClick={()=>dispatch('check',{index,on:!f.checks?.includes(index)})}><Check/></button>}
      <button aria-pressed={f.selected.includes(index)} className="menu-item"
        onDoubleClick={()=>{if(f.type!=='commands')dispatch('activate',{index})}}
        onClick={e=>dispatch(f.type==='commands'?'activate':'select',{index,on:e.ctrlKey||e.metaKey})}>
        {v}{f.type==='commands'&&<ChevronRight/>}</button>
    </div>)}
  </div>
  if(f.children)return <div className={'field-'+f.type}><Fields fields={f.children}/></div>
  return <Input field={f}/>
}
export function FormFields({data,title}:{data:FieldPanel,title:string}){
  const nodes=data.fields.length===1&&data.fields[0].type==='group'?data.fields[0].children:data.fields
  const last=nodes[nodes.length-1]
  const fixed=last&&(last.type==='button'||(last.type==='line'&&last.children.length<=4&&last.children.every(c=>c.type==='button')))
  return <>
    <div className="panel-body scroll">
      <Surface className="panel-card fields-card">
        {nodes[0]?.type!=='heading'&&<h2>{title}</h2>}
        <Fields fields={fixed?nodes.slice(0,-1):nodes}/>
      </Surface>
    </div>
    {fixed&&<div className="panel-bar"><Entry field={last}/></div>}
  </>
}
