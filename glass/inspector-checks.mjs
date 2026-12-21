import assert from 'node:assert/strict'

export async function inspectorChecks(p,size,shot){
  const press=name=>p.getByRole('button',{name,exact:true}).click({timeout:9500})
  const set=async changes=>p.evaluate(changes=>{Object.assign(model.inspector,changes);emit()},changes)
  const nav=async n=>p.locator('.cm-nav button').nth(n).click()
  const bounds=async name=>{
    const overflow=await p.evaluate(()=>{
      const inside=document.querySelector('.cm-body').getBoundingClientRect()
      const failures=[]
      for(const el of document.querySelectorAll('.cm-head,.cm-nav,.cm-model,.cm-facts,.cm-status-line,.cm-state,.cm-choice,.cm-field,.cm-item,.cm-category,.cm-more,.cm-hero,.cm-recent,.cm-onboard,.cm-power')){
        if(!el.clientWidth)continue
        const box=el.getBoundingClientRect()
        if(box.left<-1||box.right>innerWidth+1||el.scrollWidth>el.clientWidth+3&&!el.hasAttribute('data-glass-ready'))failures.push(el.className+' width')
        if(el.closest('.cm-overview,.cm-onboard')&&(box.top<inside.top-1||box.bottom>inside.bottom+1))failures.push([el.className,box.top,box.bottom])
      }
      return failures
    })
    assert.deepEqual(overflow,[],name)
  }
  assert.ok(await p.evaluate(()=>{
    const a=document.querySelector('.inspect-entry'),b=a.querySelector('svg')
    return a.getBoundingClientRect().height<35&&b.getBoundingClientRect().left>a.getBoundingClientRect().left+25
  }),'monitor waveform beside Codex')
  await p.getByRole('button',{name:'Codex Monitor',exact:true}).click()
  await p.waitForFunction(()=>events.some(x=>x.action==='page'&&x.value==='inspector'))
  await size(460,540)
  await setFixture()
  async function setFixture(){
    await p.evaluate(()=>{
      delete model.work
      delete model.cards
      model.inspector={hooks:false,local:false,behavior:true,folder:'C:/Example/.codex/sessions',cache:'C:/Example/QuotaDesk/Inspector',
        file:'C:/Example/.codex/hooks.json',setup:'absent',days:7,paused:false,rows:[],prefs:{
          level:2,widget:true,tone:1,volume:45,delay:5,cooldown:10,fullscreen:true,quiet:false,start:1320,end:480,
          alerts:['conflict','expected','down','model','slow','context','offline']}}
      emit()
    })
  }
  await p.locator('.cm-onboard').waitFor()
  await shot('Monitor-Connect')
  await press('Connect both sources')
  assert.ok(await p.evaluate(()=>events.some(x=>x.action==='inspect'&&x.value==='source'&&x.extra==='both')))
  const now=Date.now()
  const sample={model:'gpt-6.3-astra',input:3400,output:820,reasoning:442}
  const rows=Array.from({length:15},(_,i)=>({id:String(i),thread:'1fd09264b0a45247e123456712345678',turn:'45feacb1',at:now-8500-i*90000,
    exact:true,request:sample.model,turnModel:sample.model,effort:i>1?'high':'max',window:475000,origin:'desktop',hook:sample,local:sample,flags:[],
    input:3400,output:820,ms:9500,reasoning:442}))
  await set({local:true,hooks:true,setup:'absent'})
  await p.locator('.cm-back').waitFor()
  await press('Install Hooks')
  assert.ok(await p.evaluate(()=>events.some(e=>e.value==='install'&&e.action==='inspect')))
  await set({received:true,rows,setup:'installed'})
  await nav(0)
  await p.locator('.cm-hero').waitFor()
  assert.equal(await p.locator('.cm-watch').innerText(),'Idle')
  await shot('Monitor-Overview')
  await bounds('default')
  await set({error:'missing'})
  await p.locator('.cm-notice').waitFor()
  assert.ok(await p.evaluate(()=>document.querySelector('.cm-notice').getBoundingClientRect().bottom<=document.querySelector('.cm-body').getBoundingClientRect().top))
  assert.equal(await p.locator('.cm-notice').getByRole('button',{name:'Compact window'}).count(),1)
  await press('Dismiss')
  await p.locator('.cm-head').waitFor()
  await set({error:null})
  assert.ok(await p.locator('.cm-state').innerText().then(x=>x.includes('match')))
  await p.locator('.cm-model').click()
  await p.getByRole('dialog').waitFor()
  assert.ok(!(await p.getByRole('dialog').innerText()).includes('Reply model'))
  await p.keyboard.press('Escape')
  await nav(1);await pressFilter()
  async function pressFilter(){
    await p.locator('.cm-filter input').fill('max')
    assert.equal(await p.locator('.cm-list .cm-item').count(),2)
    await p.locator('.cm-filter input').fill('')
    await shot('Monitor-History')
  }
  await nav(2)
  await shot('Monitor-Settings')
  await p.locator('.cm-category').nth(0).click()
  await p.locator('.cm-choice').nth(2).click()
  assert.ok(await p.evaluate(()=>events.some(e=>e.value==='source'&&e.extra==='local')))
  await p.locator('.cm-back').click()
  await p.locator('.cm-category').nth(1).click()
  await press('Intensity')
  await p.getByRole('option',{name:'Strong'}).click()
  assert.ok(await p.evaluate(()=>events.some(e=>e.value==='preferences'&&JSON.parse(e.extra).level===3)))
  await press('Test notification')
  await set({alert:'test'})
  await p.locator('.cm-notice').waitFor()
  await press('Dismiss')
  await set({alert:null})
  assert.ok(await p.evaluate(()=>events.some(e=>e.value==='test')&&events.some(e=>e.value==='dismiss')))
  await shot('Monitor-Alerts')
  await p.locator('.cm-back').click()
  await p.locator('.cm-category').nth(2).click()
  await press('Use latest request')
  await press('Save')
  assert.ok(await p.evaluate(()=>events.some(e=>e.value==='preferences'&&JSON.parse(e.extra).model==='gpt-6.3-astra')))
  await nav(0)
  await set({alert:'down',alertId:'0',rows:[{...rows[0],effort:'low',flags:['down']},...rows.slice(1)]})
  await shot('Monitor-Notice')
  await press('Lower effort')
  await set({alert:null,alertId:null})
  await p.getByRole('dialog').waitFor()
  await shot('Monitor-Detail')
  await p.keyboard.press('Escape')
  await set({rows:[{...rows[0],request:null,modelConflict:true,flags:['conflict']},...rows.slice(1)]})
  assert.equal(await p.locator('.cm-state').getAttribute('data-state'),'conflict')
  await set({rows:[{...rows[0],hook:null,effort:'persistent',flags:['change']},...rows.slice(1)]})
  assert.equal(await p.locator('.cm-state').getAttribute('data-state'),'single')
  await p.evaluate(()=>{model.pref.theme='dark';model.pref.lang='zh-TW';emit()})
  await shot('Monitor-Dark')
  await set({rows:[{...rows[0],effort:'high'},...rows.slice(1)]})
  await shot('Monitor-Chinese')
  // A delayed PreModelRequest with no Post must not take over the dashboard.
  const activeAt=Date.now()
  const signal={at:activeAt,until:activeAt+5000,model:'gpt-6.2-sol',effort:null,window:null}
  const last={...rows[0],request:'gpt-6.2-sol',turnModel:'gpt-6.2-sol',effort:'medium',at:activeAt-9000,
    hook:{...sample,model:'gpt-6.2-sol'},local:{...sample,model:'gpt-6.2-sol'}}
  await set({signal,rows:[last,...rows.slice(1)]})
  await p.locator('.cm-watch[data-recent=true]').waitFor({timeout:8000})
  assert.equal(await p.locator('.cm-watch').innerText(),'收到新請求')
  assert.ok((await p.locator('.cm-power').innerText()).includes('未取得強度'))
  // Let the web timer expire on its own, with no host refresh.
  await p.locator('.cm-watch[data-recent=false]').waitFor({timeout:12000})
  assert.equal(await p.locator('.cm-watch').innerText(),'閒置')
  assert.equal(await p.locator('.cm-power').innerText(),'中')
  assert.equal(await p.locator('.cm-model strong').innerText(),'gpt-6.2-sol')
  assert.equal(await p.getByText('正在請求').count(),0)
  await p.evaluate(()=>{model.pref.theme='light';emit()})
  await shot('Monitor-Idle')
  await press('精簡視窗')
  assert.ok(await p.evaluate(()=>events.some(x=>x.action==='inspect'&&x.value==='compact')))
  await set({compact:true})
  await size(324,134)
  await p.locator('.cm-mini').waitFor()
  assert.equal(await p.locator('.cm-mini .cm-watch').innerText(),'閒置')
  assert.equal(await p.locator('.cm-summary b').innerText(),'中')
  await shot('Monitor-Mini')
  await press('視窗置頂')
  assert.ok(await p.evaluate(()=>events.some(e=>e.value==='preferences'&&JSON.parse(e.extra).pin===true)))
  if(!process.env.RENDER){
    for(const [w,h] of [[292,116],[324,134],[460,220]]){
      await size(w,h)
      const ok=await p.evaluate(()=>[...document.querySelectorAll('.cm-head,.cm-summary,.cm-summary span,.cm-watch')].every(el=>{
        const r=el.getBoundingClientRect()
        return r.left>=0&&r.top>=0&&r.bottom<=innerHeight&&r.right<=innerWidth&&el.scrollHeight<=el.clientHeight+2
      }))
      assert.ok(ok,'compact window dimensions '+[w,h])
    }
  }
  await press('展開視窗')
  await set({compact:false,signal:null})
  await size(460,540)
  await p.locator('.cm-hero').waitFor()
  assert.equal(await p.evaluate(()=>events.filter(x=>x.action==='inspect'&&x.value==='compact').length),2)
  console.log('PASS start event expiration, last effort, compact window, expand and pin')
  await set({rows:[{...rows[0],request:'gpt-long-model-identifier-'.repeat(3),effort:'ultra'},...rows.slice(1)]})
  if(!process.env.RENDER){
    for(const lang of ['zh-TW','en']){
      await p.evaluate(l=>{model.pref.lang=l;emit()},lang)
      for(const [width,height] of [[338,420],[360,456],[380,490],[460,540],[660,690],[820,760]]){
        await size(width,height)
        for(const n of [1,2,0]){await nav(n);await bounds([width,height,lang,n].join('/'))}
      }
    }
  }
  console.log('PASS monitor request state, settings, history, preferences, consent and layout')
}
