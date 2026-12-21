import assert from 'node:assert/strict'
export async function centerChecks(p,size,shot,layout){
  const click=label=>p.getByRole('button',{name:label,exact:true}).click({timeout:process.env.RENDER?45000:7000})
  await p.getByLabel('Monitor',{exact:true}).click()
  await p.waitForFunction(()=>events.some(x=>x.action==='page'&&x.value==='monitor'))
  await p.evaluate(()=>{
    const pref={level:2,widget:true,tone:1,volume:45,delay:5,cooldown:10,fullscreen:true,quiet:false,start:1320,end:480,alerts:['conflict','expected','model','error']}
    const data={local:true,hooks:true,behavior:true,folder:'C:/Example/.gemini',cache:'C:/Example/QuotaDesk/Inspector',file:'C:/Example/.gemini/config/hooks.json',
      setup:'installed',received:true,days:7,paused:false,prefs:pref}
    const now=Date.now()
    const r={thread:'1fd09264b0a45247e123456712345678',turn:'1fd0926400',at:now-14500,exact:true,request:'gpt-6.2-sol',effort:'medium',window:475000,origin:'desktop',
        hook:{model:'gpt-6.2-sol'},local:{model:'gpt-6.2-sol'},flags:[],input:3400,output:820,ms:9500,reasoning:442}
    const row=(i,provider,params)=>({...r,at:r.at-52000*i,id:provider+i,...params})
    model.center={layout:{order:['Codex','Antigravity','DeepSeek'],opacity:100},embedded:true,compact:false,open:1,provider:'all',
      Codex:{...data,platform:'Codex',rows:[0,3,6,8].map(i=>row(i,'C',{}))},
      Antigravity:{...data,platform:'Antigravity',rows:[1,4,9].map(i=>row(i,'A',{window:null,request:'gemini-3.6-flash',effort:'high',
        result:'done',origin:'ag-hook',invocation:7,step:19,hook:{model:'gemini-3.6-flash'},local:{model:'gemini-3.6-flash'}}))},
      DeepSeek:{...data,platform:'DeepSeek',hooks:false,rows:[2,5,7].map(i=>row(i,'D',{request:'deepseek-v4-pro',reported:i===5?'deepseek-flash':'deepseek-v4-pro',
        result:'done',modelConflict:i===5,flags:i===5?['conflict']:[],cached:2740,firstMs:975,window:null,origin:'api',effort:'max',local:null,hook:null,project:r.thread}))}}
    model.pref.lang='zh-TW';emit({page:'monitor'})
  })
  await p.locator('.mc-tile').first().waitFor()
  await shot('Center')
  await layout('center')
  assert.equal(await p.locator('.mc-tile').count(),3)
  assert.equal(await p.locator('nav [aria-pressed=true],nav [aria-checked=true]').first().getAttribute('aria-label'),'監測中心')
  await click('只看變化')
  assert.equal(await p.locator('.mc-log').count(),1)
  await p.locator('.mc-log').first().click()
  await p.getByRole('dialog').waitFor()
  assert.ok((await p.getByRole('dialog').innerText()).includes('deepseek-flash'))
  await shot('Mismatch')
  await p.keyboard.press('Escape')
  await click('獨立開啟')
  assert.ok(await p.evaluate(()=>events.some(e=>e.value==='pop'&&e.extra==='DeepSeek')))
  await p.locator('.cm-nav button').nth(2).click()
  await p.locator('.cm-category').first().click()
  await p.locator('.cm-choice').first().click()
  assert.ok(await p.evaluate(()=>events.some(e=>e.value==='DeepSeek|source'&&e.extra==='local')))
  await click('Antigravity')
  await p.locator('.cm-nav button').nth(2).click()
  await p.locator('.cm-category').first().click()
  await p.locator('.cm-choice').nth(1).click()
  assert.ok(await p.evaluate(()=>events.some(e=>e.value==='Antigravity|source'&&e.extra==='local')))
  await click('全部平台')
  await click('顯示設定')
  await click('Antigravity 上移')
  await click('套用')
  assert.ok(await p.evaluate(()=>events.some(e=>e.value==='layout'&&JSON.parse(e.extra).order[0]==='Antigravity')))
  if(!process.env.RENDER){
    for(const [w,h] of [[1040,680],[945,655],[825,550],[680,460],[480,398]]){
      await size(w,h);await layout('center '+w)
      const fit=await p.evaluate(()=>[...document.querySelectorAll('.mc-tile button,.mc-platforms button,.mc-name,.mc-main,.mc-description')].every(el=>{
        const r=el.getBoundingClientRect();return r.x>=-1&&r.y>=-1&&r.right<=innerWidth+1&&r.bottom<=innerHeight+1&&el.scrollHeight<=el.clientHeight+3
      }))
      if(!fit)await shot('Fail'+w)
      assert.ok(fit,'center layout '+w)
    }
  }
  await size(490,612)
  await p.evaluate(()=>{model.center.embedded=false;emit()})
  await shot('Window')
  await click('Antigravity');await shot('Antigravity')
  await p.evaluate(()=>{model.pref.lang='en';model.pref.theme='dark';emit()})
  await click('DeepSeek');await shot('DeepSeek')
  await click('Compact window')
  await p.evaluate(()=>{model.center.compact=true;emit()})
  await size(342,208)
  await shot('Mini')
  assert.equal(await p.locator('.mc-strip').count(),3)
  await p.keyboard.press('Escape')
  await p.waitForFunction(()=>events.filter(e=>e.value==='compact').length>=2)
  await p.evaluate(()=>{model.center.embedded=true;model.center.compact=false;model.center.open++;model.pref.theme='light';emit()})
  await size(1160,720)
  await shot('Center-English')
  if(!process.env.RENDER){
    await p.evaluate(()=>{
      for(const name of ['Codex','DeepSeek','Antigravity'])Object.assign(model.center[name],{local:false,hooks:false,rows:[],received:false})
      model.center.open++;emit()
    })
    await shot('Connect')
    await p.locator('.mc-Antigravity button').click()
    await click('Connect both sources')
    assert.ok(await p.evaluate(()=>events.some(e=>e.value==='Antigravity|source'&&e.extra==='both')))
    await click('DeepSeek')
    await click('Enable API monitoring')
    assert.ok(await p.evaluate(()=>events.some(e=>e.value==='DeepSeek|source'&&e.extra==='local')))
    await p.getByLabel('Overview',{exact:true}).first().click()
    await p.waitForFunction(()=>events.some(x=>x.action==='page'&&x.value==='home'))
  }
  console.log('PASS top-level Monitor, three sources, details, commands, layout, compact mode')
}
