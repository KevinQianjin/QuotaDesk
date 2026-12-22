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
      Antigravity:{...data,platform:'Antigravity',stats:{files:1,found:1,invalid:0,missing:0,limited:0,skipped:0,steps:9,pre:10,post:9,linked:8,exact:1,noAnchor:0},rows:[1,4,9].map(i=>row(i,'A',{window:null,request:'gemini-3.6-flash',effort:'high',
        result:'done',origin:'ag-hook',invocation:7,step:19,hook:{model:'gemini-3.6-flash'},local:{model:'gemini-3.6-flash'}}))},
      DeepSeek:{...data,platform:'DeepSeek',hooks:false,rows:[2,5,7].map(i=>row(i,'D',{request:'deepseek-v4-pro',reported:i===5?'deepseek-flash':'deepseek-v4-pro',
        result:'done',modelConflict:i===5,parameters:i===5?'conflict':'match',flags:i===5?['conflict']:[],cached:2740,firstMs:975,window:null,origin:'api',effort:'max',local:null,hook:null,project:r.thread}))}}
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
  assert.ok((await p.locator('.cm-coverage').innerText()).includes('10 / 9'))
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
  await conversationChecks(p,size,shot,click)
  await p.evaluate(()=>{
    const a=model.center.Antigravity
    const name='gemini-4-neon-medium'
    a.summaries=true
    Object.assign(a.rows[0],{request:name,turnModel:name,activity:'busy',agent:'Planner',title:'比較設計提案',project:'f3ce8b2a182b14223b5e23e7bd5850ad',projectName:'Studio',
      link:'range',parameters:'match',epoch:10,exact:false,step:10,initial:10,untilStep:14,invocation:5,ms:16495,effort:'medium',effortSource:'model-tier',cached:1250,
      thinkingChars:280,toolCount:1,hook:{model:name},local:{model:name},steps:[{...a.rows[0],step:10,origin:'antigravity',request:null,turnModel:name,cached:1250,toolCount:1}]})
    model.center.DeepSeek.keys={busy:false,limit:16,items:[
      {slot:0,at:Date.now(),balances:['CNY 48.25'],available:true,models:['deepseek-v4-flash','deepseek-v4-pro'],modelsState:'ok',balanceState:'ok'},
      {slot:1,label:'Studio',at:Date.now(),balances:['CNY 21.10'],balanceState:'ok',modelsState:'auth'},
      {slot:2,label:'Lab',at:0}]}
    emit()
  })
  await click('Antigravity');await shot('Antigravity')
  assert.ok((await p.locator('.cm-hero').innerText()).includes('步驟範圍關聯'))
  assert.equal(await p.locator('.cm-watch').innerText(),'執行中')
  await p.locator('.cm-nav button').nth(1).click()
  await click('按對話')
  await p.locator('.cm-thread-head').first().click()
  assert.match(await p.locator('.cm-run summary').first().innerText(),/執行起點 10/)
  await click('按請求')
  await p.locator('.cm-filter input').fill('比較設計')
  assert.equal(await p.locator('.cm-list .cm-item').count(),1)
  await p.locator('.cm-list .cm-item').first().click()
  const modal=p.getByRole('dialog')
  await modal.waitFor()
  const txt=await modal.innerText()
  assert.ok(['model-tier','Studio','16.50','步驟範圍'].every(t=>txt.includes(t)),txt)
  await modal.locator('.cm-parts summary').click()
  assert.ok((await modal.innerText()).includes('Antigravity App'))
  await shot('StepDetails')
  await p.keyboard.press('Escape')
  await p.locator('.cm-filter input').fill('')
  await p.evaluate(()=>{
    const a=model.center.Antigravity
    const inv=[0,1,2,3,0,1,2,0,1,2,3,4,0]
    const src=a.rows[0]
    a.rows=inv.map((num,i)=>{
      const step=191+2*i, next=inv[i+1]
      const epoch=191+2*inv.lastIndexOf(0,i)
      return {...src,id:'check'+i,at:src.at-(12-i)*82000,step,initial:step,nextInitial:next==null?null:step+2,
        invocation:num,nextInvocation:next,epoch,finalized:true,link:next?'range':'anchor',untilStep:next?step+2:null,
        steps:[{...src.steps[0],id:'step'+i,step}]}
    }).reverse()
    Object.assign(a.stats,{pre:13,post:13,steps:13,linked:13,exact:0,finalized:13,unpaired:0,resetLinks:3})
    emit()
  })
  await p.locator('.cm-pair-bar').getByText('已配對 13 / 13').waitFor()
  assert.ok((await p.locator('.cm-pair-bar').innerText()).includes('跨重置 3'))
  await shot('History')
  await p.evaluate(()=>{
    const a=model.center.Antigravity,src=a.rows[0]
    const sample={...src,id:'provisional219',at:Date.now()-10400,initial:219,step:220,epoch:219,invocation:0,
      nextInvocation:null,nextInitial:null,link:'provisional',finalized:false,parameters:'match',ms:10040,
      input:239689,output:75,reasoning:null,cached:0,thinkingChars:null,toolCount:null,projectName:null,agent:null,title:null}
    sample.steps=[{...src.steps[0],step:220,input:239689,output:75,cached:0}]
    a.rows=[sample,...a.rows]
    a.stats.provisional=1
    emit()
  })
  await p.locator('.cm-pair-bar').getByText('暫時關聯 1').waitFor()
  await p.locator('.cm-filter select').selectOption('provisional')
  assert.equal(await p.locator('.cm-list .cm-item').count(),1)
  await shot('Candidate')
  await p.locator('.cm-list .cm-item').click()
  await modal.waitFor()
  const proposal=await modal.innerText()
  assert.ok(['參數符合','暫時關聯','219','220','239,689','10.04'].every(x=>proposal.includes(x))&&!proposal.includes('已定案'),proposal)
  await shot('Provisional')
  await p.evaluate(()=>{
    const r=model.center.Antigravity.rows[0]
    Object.assign(r,{link:'range',nextInitial:221,untilStep:221,finalized:true,nextInvocation:0})
    emit()
  })
  await modal.getByText('本機配對已定案').waitFor()
  assert.ok(!(await modal.innerText()).includes('暫時關聯'))
  await p.keyboard.press('Escape')
  await p.locator('.cm-filter select').selectOption('all')
  await p.evaluate(()=>{const a=model.center.Antigravity;a.rows.shift();a.stats.provisional=0;emit()})
  await p.locator('.cm-pair-bar').getByText('已配對 13 / 13').waitFor()
  await p.locator('.cm-list .cm-item').nth(1).click()
  await modal.waitFor()
  assert.ok((await modal.innerText()).includes('下一次呼叫從 0 開始'))
  await shot('Reset')
  await p.keyboard.press('Escape')
  await p.evaluate(()=>{
    const a=model.center.Antigravity
    a.rows=[...a.rows,{...a.rows[0],id:'incompleteX',link:null,steps:null,pairReason:'duplicate',finalized:false,step:null,local:null}]
    emit()
  })
  await click('未合併 1')
  assert.equal(await p.locator('.cm-list .cm-item').count(),1)
  await p.locator('.cm-list .cm-item').first().click()
  await modal.waitFor()
  assert.ok((await modal.innerText()).includes('無法唯一配對'))
  await shot('Unpaired')
  await p.keyboard.press('Escape')
  await click('顯示全部')
  await p.evaluate(()=>{model.center.Antigravity.rows.pop();emit()})
  await p.locator('.cm-nav button').nth(2).click()
  await p.locator('.cm-category').first().click()
  await p.locator('.cm-pair-report').scrollIntoViewIfNeeded()
  assert.ok((await p.locator('.cm-pair-report').innerText()).includes('跨重置保留'))
  await shot('Diagnosis')
  await p.locator('.cm-nav button').nth(1).click()
  for(const [w,h] of [[360,450],[490,612]]){
    await size(w,h)
    await layout('link history '+w)
    const overflow=await p.locator('.cm-history').evaluate(panel=>{
      // Chromium counts the decorative glass canvas in scrollWidth even when clipped.
      const box=panel.getBoundingClientRect()
      if(panel.scrollWidth>panel.clientWidth+2 && (!panel.querySelector(':scope > canvas')||getComputedStyle(panel).overflowX!=='clip'))
        return ['history',panel.clientWidth,panel.scrollWidth]
      if(panel.querySelector('.cm-list').clientHeight<60)return ['list too short']
      return [...panel.children].filter(el=>el.nodeName!=='CANVAS'&&el.getClientRects().length).filter(el=>{
        const r=el.getBoundingClientRect()
        return r.left<box.left-1||r.right>box.right+1||el.scrollWidth>el.clientWidth+2
      }).map(el=>[el.className,el.clientWidth,el.scrollWidth])
    })
    assert.deepEqual(overflow,[],'history content at '+w+'px '+JSON.stringify(overflow))
    if(w===360)await shot('NarrowHistory')
  }
  await click('DeepSeek')
  await p.locator('.cm-nav button').nth(1).click()
  await click('按專案')
  await p.locator('.cm-thread-head').first().click()
  assert.equal(await p.locator('.cm-thread .cm-item').count(),3)
  assert.equal(await p.locator('.cm-run').count(),0)
  await p.locator('.cm-nav button').first().click()
  await click('API 金鑰')
  assert.ok(await p.evaluate(()=>events.some(e=>e.value==='DeepSeek|keys')))
  await shot('Keys')
  await click('全部查詢')
  await click('查詢 Studio #1')
  await click('新增金鑰')
  await click('Studio #1')
  assert.ok((await p.locator('.cm-key-info').innerText()).includes('請檢查金鑰或權限'))
  await click('移除 Studio #1')
  assert.ok(await p.evaluate(()=>['keyCheck:all','keyCheck:1','keyAdd:','keyRemove:1'].every(x=>events.some(e=>e.value+':'+e.extra==='DeepSeek|'+x))))
  for(const [w,h] of [[376,478],[490,612]]){
    await size(w,h)
    await layout('api keys '+w)
    assert.ok(await p.evaluate(()=>[...document.querySelectorAll('.cm-key,.cm-keys,.cm-head,.cm-actions,.cm-key footer')].every(el=>el.scrollWidth<=el.clientWidth+2)))
  }
  await click('Antigravity')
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

async function conversationChecks(p,size,shot,click){
  const nav=i=>p.locator('.cm-nav button').nth(i).click()
  await p.evaluate(()=>{
    const c=model.center.Codex
    const first=c.rows[0],project='903b6471668f5534'
    c.summaries=true
    c.summaryInfo={index:'ready',database:'ready',titles:2,projects:2,children:1}
    const entry=(i,values)=>({...first,id:'req'+i,at:Date.now()-21500-41000*i,turn:'b569a035ec0',
      project,projectName:'QuotaDesk',title:'重新設計監測中心',turnState:'complete',turnMs:28300,
      attempt:1,cached:1200,link:'ids',parameters:'match',...values})
    c.rows=[entry(0,{link:'provisional',exact:false,turn:'87ee523dba0',turnMs:9500}),
      entry(1,{}),entry(2,{flags:['up']}),entry(3,{thread:'da91025019883a',turn:'fe937bbec',
      parent:first.thread,agent:'Reviewer',child:true,link:null,exact:false,parameters:'unknown',
      hook:null,pairReason:'turn',title:'核對快取與用量',project:'11267850',projectName:'Studio'})]
    emit()
  })
  await size(960,700)
  await click('Codex')
  await shot('Codex')
  assert.match(await p.locator('.cm-hero').innerText(),/暫時關聯/)
  assert.match(await p.locator('.cm-hero').innerText(),/2 個近期輪次/)
  await p.locator('.cm-model').click()
  const evidence=p.locator('.cm-evidence')
  await evidence.waitFor()
  assert.match(await evidence.innerText(),/缺少回覆 ID/)
  await shot('CodexDetail')
  await p.evaluate(()=>{Object.assign(model.center.Codex.rows[0],{link:'ids',exact:true});emit()})
  await evidence.getByText('精確關聯',{exact:true}).waitFor()
  assert.doesNotMatch(await evidence.innerText(),/暫時關聯/)
  await p.keyboard.press('Escape')
  await p.evaluate(()=>{Object.assign(model.center.Codex.rows[0],{link:'provisional',exact:false});emit()})
  await nav(1)
  for(const [filter,n] of [['provisional',1],['exact',2],['turn',1],['all',4]]){
    await p.locator('.cm-filter select').selectOption(filter)
    assert.equal(await p.locator('.cm-list .cm-item').count(),n,filter)
  }
  await click('按對話')
  assert.equal(await p.locator('.cm-thread').count(),2)
  await p.locator('.cm-thread-head').first().click()
  assert.equal(await p.locator('.cm-run').count(),2)
  assert.match(await p.locator('.cm-thread-usage').innerText(),/10,200/)
  await p.locator('.cm-run summary').last().click()
  assert.equal(await p.locator('.cm-run[open] .cm-item').count(),2)
  await size(810,848)
  await shot('Conversations')
  await p.locator('.cm-relations button').click()
  assert.equal(await p.locator('.cm-thread').count(),1)
  await p.locator('.cm-thread-head').first().click()
  assert.match(await p.locator('.cm-relations').innerText(),/父對話/)
  await p.locator('.cm-filter input').fill('')
  await p.locator('.cm-project select').selectOption('903b6471668f5534')
  assert.equal(await p.locator('.cm-thread').count(),1)
  await p.locator('.cm-thread-head').first().click()
  await p.evaluate(()=>{
    for(const r of model.center.Codex.rows)r.title+=' · QuotaDesk Desktop Review'.repeat(4)
    model.pref.lang='en';model.pref.theme='dark';emit()
  })
  await size(360,490)
  for(const sel of ['.cm-thread-head','.cm-thread-usage','.cm-relations','.cm-view','.cm-filter']){
    assert.equal(await p.locator(sel).first().evaluate(el=>el.scrollWidth<=el.clientWidth+2),true,sel)
  }
  await nav(0)
  await shot('CodexNarrow')
  await p.evaluate(()=>{model.pref.lang='zh-TW';model.pref.theme='light';for(const r of model.center.Codex.rows)r.title=r.title.split(' · ')[0];emit()})
  await size(490,612)
  await nav(2)
  if(!process.env.RENDER){
    await p.getByLabel('懸浮窗顯示對話標題',{exact:true}).click()
    assert.ok(await p.evaluate(()=>events.some(e=>e.value==='preferences'&&JSON.parse(e.extra).widgetTitle)))
  }
  await p.locator('.cm-category').first().click()
  assert.match(await p.locator('.cm-pair-report[role=status]').innerText(),/2 \/ 2 \/ 1/)
  if(!process.env.RENDER){
    await p.getByLabel('本機對話摘要',{exact:true}).click()
    assert.ok(await p.evaluate(()=>events.some(e=>e.value==='summaries'&&e.extra==='false')))
  }
  await click('全部平台')
  console.log('PASS Codex conversations, linked requests, projects, subagents, privacy controls and live updates')
}
