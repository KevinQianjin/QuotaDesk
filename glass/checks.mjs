import {desktopChecks} from './desktop-checks.mjs'
import {centerChecks} from "./center-checks.mjs"
import {inspectorChecks} from "./inspector-checks.mjs"
import {workflowChecks} from './workflow-checks.mjs'
// Browser-side contract tests only. Fixture data never ships inside QuotaDesk.exe.
import {chromium} from 'playwright-core'
import {readFile,mkdir,writeFile} from 'node:fs/promises'
import {join} from 'node:path'
import assert from 'node:assert/strict'
import {panelChecks} from './panel-checks.mjs'
const root=process.env.SCREEN_PATH||'.cache/screens'
await mkdir(root,{recursive:true})
const browser=await chromium.launch({headless:true,executablePath:process.env.CHROMIUM||'/usr/bin/chromium',args:['--no-sandbox','--enable-unsafe-swiftshader','--ignore-gpu-blocklist']})
const csp=(await readFile('host/GlassBrowser.cs','utf8')).match(/Content-Security-Policy: ([^\\]+)/)[1]
const errors=[]
const ctx=await browser.newContext({deviceScaleFactor:process.env.REGRESSION_ONLY?2:1})
const origin='https://quotadesk.invalid/'
await ctx.route('**/*',async route=>{
  const path=route.request().url().slice(origin.length)
  if(!route.request().url().startsWith(origin)){errors.push('Attempted external request');return route.abort()}
  const file=path.startsWith('Actor.')?'../assets/actors/'+path.slice(6):path.endsWith('.png')?'../assets/brands/'+path:'dist/'+path
  return route.fulfill({path:file,headers:{'Content-Security-Policy':csp}})
})
const state={
  pref:{theme:'',glass:process.env.RENDER?'liquid':'lite',motion:true,lang:'en',font:'',usd:false,low:20,actors:false,floating:true,placement:'',floatTheme:'',actor:'',opacity:88,blur:true,size:1,vertical:false,hover:true,hide:false,through:false},
  dark:false,folder:'C:/Users/Example/AppData/Local/QuotaDesk',busy:false,working:false,expanded:false,idle:false,writable:true,
  cards:['Codex','DeepSeek','Antigravity','Kimi','Gemini','AntigravityOther'].map((id,i)=>{
    const amount=[82.43,168.75,64.23,45.38,0,0][i],pct=[82.43,73,64.23,43,0,0][i],unit=i%2?'CNY':'%'
    const label=['Weekly','Available balance','Gemini Pro','API balance','Chat','Other'][i]
    return {id,title:id==='AntigravityOther'?'Antigravity · Other models':id,visible:i<4,state:'Ready',pct,
      detail:'Last successful update · 09:41',frequency:'Updates automatically',condition:'Uses the local quota report.',value:amount+(i%2?' CNY':'%'),
      dials:[{label,unit,pct,amount,low:false,reset:i%2?null:Date.now()+(i?195:3225)*60000}]}
  }),
  work:{project:'1',name:'Product research',projects:['Product research','Design review','Technical roadmap','Launch notes'].map((name,i)=>({id:String(i+1),name})),
    turns:[{id:'1',at:new Date().setHours(9,41),author:'Codex',model:'',message:'What should we test before launch?',reply:'## Launch checklist\n\nStart with **three workflows** that people use every day.\n\n| Workflow | What to verify |\n|---|---|\n| Account sync | Check that quota rings match the latest report. |\n| Project handoff | Confirm the recipient and shared files. |\n| Local documents | Open the saved copy and verify its contents. |\n\nOnce those checks pass, repeat them with a narrow window and a larger system font.'}],
    draft:'',service:'Codex',status:'',busy:false,paused:false,canPause:false,canSend:true,send:'Send',folder:'C:/Users/Example/Documents/Research',files:[{name:'QA checklist.docx',path:'C:/Users/Example/Documents/Research/QA checklist.docx'}]}}
await ctx.addInitScript(initial=>{
  const listener=[]
  const emit=(payload={})=>listener.forEach(cb=>cb({data:{state:structuredClone(initial),...payload}}))
  window.model=initial;window.emit=emit;window.events=[]
  Object.defineProperty(window.chrome,'webview',{value:{addEventListener:(_,cb)=>listener.push(cb),postMessage:m=>{
    window.events.push(m)
    if(m.action==='panel')return
    if(m.action==='sheet'){
      const {op,token}=JSON.parse(m.extra)
      const result=op==='edit'?{version:'1234567',rows:[],hint:'Add a manual quota'}:
        op==='history'?{points:[{time:Date.now()-3600000,amount:88},{time:Date.now(),amount:82.43}]}:
        op==='info'?{connected:true,location:'C:/Users/Example/.codex/sessions',diagnostic:['Now','09:41','Local reports','In 10 seconds','Enabled'],replay:true}:{ok:true}
      setTimeout(()=>emit({sheet:{token,result}}),5)
      return
    }
    if(m.action==='pref'){
      initial.pref[m.value]=m.extra==='false'?false:m.extra==='true'?true:m.extra
    }
    if(m.action==='draft')initial.work.draft=m.value
    if(m.action==='provider')initial.work.service=m.value
    setTimeout(()=>emit(m.action==='page'?{page:m.value}:{}),5)
  }}})
},state)
const p=await ctx.newPage()
p.setDefaultTimeout(60000)
p.on('pageerror',e=>errors.push(e.stack))
p.on('console',m=>{if(m.type()==='error')errors.push(m.text().slice(0,240))})
const size=async(width,height)=>{await p.setViewportSize({width,height});await p.waitForTimeout(180)}
const shot=async name=>{await p.waitForTimeout(550);await p.screenshot({path:join(root,name+'.png'),omitBackground:true})}
async function layout(name) {
  const bad=await p.evaluate(()=>{
    const nodes=document.querySelectorAll('main,nav,.cards,.chat,.tools,.row,.quota,.workspace,.overview,.sheet,.composer,.visual,.btn,aside,.mini')
    return [...nodes].filter(el=>{
      if(!el.clientWidth||el.matches('.settings aside'))return false
      if(el.matches('.btn[data-glass-ready],.quota[data-glass-ready]')){
        // Chromium includes the optical canvas overscan in scrollWidth even
        // for overflow:clip. Check the clipping boundary and all actual content.
        const box=el.getBoundingClientRect()
        if(getComputedStyle(el).overflowX!=='clip')return true
        return [...el.children].filter(c=>c.nodeName!=='CANVAS').some(c=>{
          const r=c.getBoundingClientRect()
          return r.width>0&&(r.left<box.left-1||Math.max(r.right,r.left+c.scrollWidth)>box.right+1||r.top<box.top-1||Math.max(r.bottom,r.top+c.scrollHeight)>box.bottom+1)
        })
      }
      return el.scrollWidth-el.clientWidth>3
    }).map(el=>[el.className,el.clientWidth,el.scrollWidth])
  })
  if(bad.length)errors.push({name,bad})
}
async function navigate(label){await p.getByLabel(label,{exact:true}).first().click({timeout:30000});await p.waitForTimeout(180)}
const press=label=>p.getByRole('button',{name:label,exact:true}).click()
try{
  if(!process.env.WIDGET_ONLY){
  await size(1260,784)
  await p.goto(origin+'index.html')
  await p.waitForSelector('.quota',{timeout:25000})
  if(process.env.DESKTOP_ONLY){await desktopChecks(p,size,shot,layout)}else if(process.env.CENTER_ONLY){await centerChecks(p,size,shot,layout)}else if(process.env.INSPECTOR_ONLY){await inspectorChecks(p,size,shot)}else if(process.env.REGRESSION_ONLY){await workflowChecks(p,size,shot)}else if(process.env.PANEL_ONLY){await panelChecks(p,size,shot)}else{
  await shot(process.env.RENDER?'Liquid':'Overview')
  if(process.env.RENDER) {
    assert.ok(await p.locator('[data-glass-ready]').count()>0)

  }
  if (process.env.RENDER) console.log('PASS WebGL2 glass surfaces')
  await layout('overview')
  await p.locator('.visual').first().click()
  await p.locator('dialog').waitFor()
  await size(595,467)
  await shot('Details')
  if(process.env.RENDER)assert.equal(await p.locator('.modal[data-glass-ready]').count(),1)
  const checkSheet=async()=>{
    const pos=await p.evaluate(()=>{
      const el=document.querySelector('dialog'),area=el.querySelector('.modal-body'),foot=el.querySelector('.modal-actions')
      return {clip:el.scrollWidth>el.clientWidth+1||el.scrollHeight>el.clientHeight+1||area.scrollWidth>area.clientWidth+1,
        native:getComputedStyle(area).scrollbarWidth!=='none',bottom:foot.getBoundingClientRect().bottom>innerHeight}
    })
    assert.deepEqual(pos,{clip:false,native:false,bottom:false})
  }
  await checkSheet()
  if(process.env.RENDER){
    await p.evaluate(()=>{window.model.pref.motion=false;window.emit()})
    await p.waitForTimeout(500)
  }
  await press('All details')
  await p.waitForSelector('.history polyline')
  await checkSheet()
  await p.keyboard.press('Escape')
  await press('Connection')
  await p.waitForSelector('.connection-path')
  await checkSheet()
  await p.keyboard.press('Escape')
  await press('Record quota')
  await p.locator('input[inputmode=decimal]').fill('42.50')
  await checkSheet()
  await press('Save')
  await p.waitForSelector('.readings')
  assert.ok(await p.evaluate(()=>window.events.some(m=>m.action==='sheet'&&JSON.parse(m.extra).rows?.[0].amount==='42.50')))
  await p.evaluate(()=>{window.model.pref.lang='zh-TW';window.emit()})
  await size(461,345)
  await checkSheet()
  await p.keyboard.press('Escape')
  await p.evaluate(()=>{window.model.pref.lang='en';window.emit()})
  await size(1260,784)
  await navigate('Workspace')
  await p.waitForSelector('.composer',{timeout:30000})
  await shot('Workspace')
  assert.equal(await p.locator('table').count(),1)
  await p.locator('textarea').fill('精細測試💡')
  await p.waitForTimeout(180)
  assert.equal(await p.locator('textarea').inputValue(),'精細測試💡')
  await p.getByRole('button',{name:'Model',exact:true}).first().click()
  await p.getByRole('option',{name:'DeepSeek',exact:true}).click()
  await p.waitForTimeout(100)
  await p.evaluate(()=>{window.model.work.preview={title:'Confirm transfer',key:'a1',text:'Your notes\n文件一\n接收人',inspect:false};window.emit()})
  await p.locator('dialog .primary').click()
  assert.ok(await p.evaluate(()=>window.events.some(m=>m.action==='confirm'&&m.value==='a1')))
  await p.evaluate(()=>{delete window.model.work.preview;window.emit()})
  await navigate('Files')
  await p.waitForSelector('.file-name')
  await navigate('Studio')
  await p.waitForSelector('.scene')
  assert.ok(await p.evaluate(()=>window.events.some(m=>m.action==='studio')))
  await p.getByRole('button',{name:'Expand room'}).click()
  await p.waitForSelector('.studio.maximized')
  await p.keyboard.press('Escape')
  await p.waitForSelector('.studio.maximized',{state:'hidden'})
  await navigate('Settings')
  await p.locator('.settings aside button').nth(2).click()
  await p.getByRole('switch',{name:'Frosted glass'}).click()
  await p.waitForFunction(()=>window.events.some(m=>m.action==='pref'&&m.value==='blur'&&m.extra==='false'))
  await shot('Settings')
  await layout('widget controls')
  await p.evaluate(()=>{window.model.pref.theme='dark';window.model.pref.lang='zh-TW';window.emit({page:'home'})})
  await shot('Dark')
  await p.evaluate(()=>{window.model.pref.motion=false;window.model.cards[2].dials[0].label='Gemini Advanced · 超長模型名稱與推理 · 測試項目';window.emit()})
  for(const [width,height] of [[1040,728],[941,768],[820,628],[650,535],[480,398]]){
    await size(width,height)
    for(const page of ['home','work','files','settings']){
      await p.evaluate(page=>window.emit({page}),page);await p.waitForTimeout(60);await layout(page+' '+width)
    }
  }
  if(!process.env.RENDER)await panelChecks(p,size,shot)
  }
  }
  if(!process.env.DESKTOP_ONLY&&!process.env.CENTER_ONLY&&!process.env.PANEL_ONLY&&!process.env.REGRESSION_ONLY){
  await size(166,40)
  await p.goto(origin+'index.html#float')
  await p.reload()
  await p.locator('.mini').first().waitFor()
  if(process.env.RENDER)await p.locator('.pill[data-glass-ready]').waitFor({timeout:12000})
  await shot('Widget')
  assert.ok(await p.evaluate(()=>!document.querySelector('.wall,.widget-glow') &&
    ['html','body','#root','.widget-frame','.pill'].every(selector=>{
      const style=getComputedStyle(document.querySelector(selector))
      return style.backgroundImage==='none'&&style.backgroundColor==='rgba(0, 0, 0, 0)'
    })),'widget must leave the desktop visible')
  console.log('PASS transparent widget host')
  await layout('widget')
  if(process.env.RENDER)assert.ok(await p.locator('.pill[data-glass-ready]').count()>0,'WebGL widget')
  assert.equal(await p.locator('.mini').first().textContent(),'')
  assert.equal(await p.locator('.mini').count(),4)
  await p.evaluate(()=>{window.model.expanded=true;window.emit()})
  await size(292,236)
  await shot('Expanded')
  await p.evaluate(()=>{window.model.monitor={context:{title:'Workspace review',turns:3,calls:2,window:475000},model:'gpt-6.3-astra',effort:'max',state:'match',parameters:'match',at:Date.now()-9000,level:2};window.emit()})
  await p.locator('.mini-monitor').waitFor()
  await shot('Monitor-Widget')
  await p.evaluate(()=>{
    const base={level:2,at:Date.now()-6000,parameters:'match',kind:null}
    window.model.partners={
      Antigravity:{...base,context:{step:220,invocation:0,activity:'idle'},model:'gemini-4-neon-medium',effort:'medium',state:'provisional',link:'provisional'},
      DeepSeek:{...base,model:'deepseek-flash',effort:'high',state:'single'}
    };window.emit()
  })
  await p.locator('.mini-badge[data-kind=match]').nth(2).waitFor()
  assert.ok((await p.locator('.mini-monitor').nth(2).getAttribute('aria-description')).includes('Provisional link'))
  await shot('Parameters')
  const hint=p.locator('.mini-context').first()
  await p.locator('.mini-monitor').first().hover()
  await hint.waitFor()
  await shot('WidgetInfo')
  assert.match(await hint.innerText(),/Workspace review/)
  assert.match(await hint.innerText(),/3 recent turns.*2 requests this turn/)
  assert.match(await hint.innerText(),/475,000/)
  await p.evaluate(()=>{delete model.monitor.context.title;emit()})
  await p.waitForFunction(()=>!document.querySelector('.widget-frame').innerHTML.includes('Workspace review'))
  await p.locator('.mini-monitor').nth(2).hover()
  await p.locator('.mini-context').last().waitFor()
  assert.match(await p.locator('.mini-context').last().innerText(),/Step 220.*Invocation 0/)
  await p.mouse.move(2,2)
  await p.evaluate(()=>{
    window.model.partners.Antigravity.kind='cache'
    Object.assign(window.model.partners.DeepSeek,{parameters:'expected',kind:'online'})
    Object.assign(window.model.monitor,{effort:null,parameters:'unknown',kind:'online'})
    window.emit()
  })
  await p.locator('.mini-badge[data-kind=conflict]').waitFor()
  assert.equal(await p.locator('.mini-badge[data-kind=match]').count(),1)
  assert.equal(await p.locator('.mini-badge[data-kind=unknown]').count(),1)
  await p.evaluate(()=>{
    const m=window.model.partners.Antigravity,at=Date.now()
    Object.assign(m,{startParameters:'match',signal:{model:m.model,effort:'medium',at,until:at+5000}})
    window.emit()
  })
  await p.locator('.mini-badge[data-kind=match][data-active=true]').waitFor()
  assert.doesNotMatch(await p.locator('.mini-monitor').nth(2).getAttribute('aria-description'),/Step 220/)
  await p.evaluate(()=>{
    delete window.model.partners
    Object.assign(window.model.monitor,{effort:'max',parameters:'match',kind:null})
    window.emit()
  })
  await p.evaluate(()=>{
    const at=Date.now()
    window.model.monitor.signal={model:'gpt-recent',effort:'low',at,until:at+1600}
    window.emit()
  })
  await p.locator('.mini-badge[data-kind=recent]').waitFor({timeout:6000})
  await p.locator('.mini-badge[data-kind=match]').waitFor({timeout:6000})
  assert.ok((await p.locator('.mini-monitor').innerText()).includes('gpt-6.3-astra'))
  await p.locator('.mini-home').click()
  await p.locator('.mini-monitor').click()
  assert.deepEqual(await p.evaluate(()=>events.filter(e=>e.action==='open').slice(-2).map(e=>e.value)),['home','inspector'])
  await p.evaluate(()=>{window.model.expanded=false;window.emit()})
  await size(166,40)
  await shot('Monitor-Compact')
  assert.equal(await p.locator('.mini-badge').count(),1)
  await p.evaluate(()=>{window.model.expanded=true;window.emit()})
  await size(292,236)
  await layout('expanded widget')
  await p.evaluate(()=>{window.model.pref.vertical=true;window.model.expanded=false;window.emit()})
  await size(40,166);await layout('vertical widget')
  await shot('Vertical')
  await p.evaluate(()=>{window.model.pref.actor='Turing';window.model.pref.floatTheme='dark';window.model.pref.vertical=false;window.emit()})
  await size(202,40);await shot('WidgetDark')
  assert.equal(await p.locator('.pill .actor').count(),1)
  await p.evaluate(()=>{window.model.pref.motion=false;window.model.pref.actor='';window.model.expanded=true;window.emit()})
  await size(166,104)
  assert.equal(await p.locator('.mini').count(),1)
  await press('Next')
  assert.equal(await p.locator('.mini-name').textContent(),'DeepSeek')
  const dev=await ctx.newCDPSession(p)
  const metrics=async(width,height,deviceScaleFactor)=>{
    await dev.send('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor,mobile:false})
    await p.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(()=>resolve()))))
  }
  await metrics(190,46,2)
  await p.evaluate(()=>{
    window.model.expanded=false;window.model.pref.motion=true;window.model.pref.actor='Einstein'
    window.model.pref.floatTheme='light';window.model.cards[3].visible=false;window.emit()
  })
  if(process.env.RENDER)await p.waitForSelector('.pill[data-glass-ready]')
  // CDP keeps the same DPR when taking the snapshot. A normal viewport
  // screenshot restores the original Playwright dimensions before painting.
  const snapLens=async name=>{
    await dev.send('Emulation.setDefaultBackgroundColorOverride',{color:{r:0,g:0,b:0,a:0}})
    await p.waitForTimeout(550)
    const image=await dev.send('Page.captureScreenshot',{format:'png',fromSurface:true})
    const png=Buffer.from(image.data,'base64')
    assert.equal(png.readUInt32BE(16),380)
    assert.equal(png.readUInt32BE(20),92)
    await writeFile(join(root,name+'.png'),png)
  }
  await snapLens('Compact')
  assert.equal(await p.locator('.mini').count(),3)
  await p.evaluate(()=>{window.model.pref.blur=false;window.emit()})
  await snapLens('Clear')
  await p.evaluate(()=>{window.model.pref.actor='';window.model.pref.motion=false;window.emit()})
  for(const dpr of [1,1.25,1.5,1.75,2]){
    for(const count of [3,4,6]){
      await p.evaluate(n=>{window.model.expanded=false;window.model.cards.forEach((c,i)=>c.visible=i<n);window.emit()},count)
      for(const side of [32,40,46,54]){
        await metrics(22+count*(side-4),side,dpr)
        const ok=await p.evaluate(()=>[...document.querySelectorAll('.mini .quota-meter')].every(el=>{
          const r=el.getBoundingClientRect()
          return r.width>=24&&r.left>=0&&r.top>=0&&r.right<=innerWidth&&r.bottom<=innerHeight
        }))
        assert.ok(ok,'ring bounds '+[count,side,dpr].join(' '))
      }
      await p.evaluate(()=>{window.model.expanded=true;window.emit()})
      await metrics(292,52+count*46,dpr)
      assert.equal(await p.locator('.mini').count(),count)
      const fit=await p.evaluate(()=>[...document.querySelectorAll('.mini,.mini b,.mini-name')].every(el=>{
        const r=el.getBoundingClientRect()
        return r.left>=0&&r.right<=innerWidth&&r.top>=0&&r.bottom<=innerHeight&&el.scrollHeight<=el.clientHeight+1
          &&(!el.matches('.mini-name')||getComputedStyle(el).whiteSpace==='nowrap')
      }))
      assert.ok(fit,'expanded bounds '+[count,dpr].join(' '))
    }
    assert.ok(await p.evaluate(dpr=>window.events.some(e=>e.action==='scale'&&Number(e.value)===dpr*1000),dpr))
  }
  console.log('PASS widget 100–200% scaling, 3/4/6 services, S–XL, expanded and constrained layouts')
  }
}finally{
  await browser.close()
  if(errors.length)console.log(errors.slice(0,12))
}
assert.deepEqual(errors,[])
console.log('PASS Glass navigation, GFM, preview, draft, responsive layout and widget')

