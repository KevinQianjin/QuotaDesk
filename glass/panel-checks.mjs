import assert from 'node:assert/strict'
export async function panelChecks(p,size,shot){
  const open=async(data,title='成員與分工',lang='zh-TW')=>{
    await p.evaluate(({data,title,lang})=>{
      window.model.pref.lang=lang
      window.model.panel={data,title,error:'',revision:0}
      window.emit()
    },{data,title,lang})
    await p.waitForSelector('.'+data.kind+'-page',{timeout:30000})
  }
  const layout=async()=>{
    const broken=await p.evaluate(()=>[...document.querySelectorAll('.panel-body,.panel-card,.panel-bar,.person,.permission-row,.panel-page .pick,.panel-page .btn,.member-actions,.team-split,.panel-navigation')].filter(el=>{
      const r=el.getBoundingClientRect()
      if(el.matches('.panel-bar'))return r.bottom>innerHeight+1||r.top<0
      if(el.matches('.btn,.panel-card')&&el.hasAttribute('data-glass-ready'))
        return [...el.children].some(ch=>ch.nodeName!=='CANVAS'&&ch.getBoundingClientRect().right>r.right+2)
      return el.scrollWidth>el.clientWidth+3||r.left<-1||r.right>innerWidth+1
    }).map(el=>[el.className.slice(-35),el.clientWidth,el.scrollWidth]))
    assert.deepEqual(broken,[])
  }
  const members=[
    {role:'觀點提出者',task:'提出不同方案，交代依據、限制及取捨。',service:'Codex',writes:false,review:false,avatar:'',locked:false,model:'沿用預設'},
    {role:'執行者',task:'整合建議，建立並核對要求的交付文件。',service:'Antigravity',writes:true,review:false,avatar:'',locked:false,model:'gemini-4-neon-low'},
    {role:'驗核者',task:'確認內容和格式。',service:'DeepSeek',writes:false,review:true,avatar:'',locked:false,model:'deepseek-flash'}]
  const team={kind:'team',seat:0,people:members.slice(0,2),roles:members,services:members.map(x=>x.service),planning:false,summary:'',goal:'',
    rounds:1,continuous:false,accept:false,parallel:false,autoReview:false,criteria:'',share:false,extend:false,carry:false,restart:false,clear:false,
    templates:['文件製作','軟體開發','研究與分析'],personal:['我的團隊']}
  await size(675,535)
  await open(team)
  if(process.env.RENDER)await p.waitForSelector('.team-page [data-glass-ready]')
  await shot('TeamSmall')
  await layout()
  if(process.env.RENDER)assert.ok(await p.locator('.team-page [data-glass-ready]').count()>0)
  await size(958,690);await shot('Team')
  if(process.env.RENDER)await p.evaluate(()=>{window.model.pref.motion=false;window.emit()})
  await p.getByLabel('專案目標').fill('測試目標')
  await p.getByRole('button',{name:'角色',exact:true}).click()
  await p.getByRole('option',{name:'驗核者',exact:true}).click()
  assert.equal(await p.locator('.member-sheet textarea').inputValue(),members[2].task)
  await p.getByRole('button',{name:'儲存分工'}).click()
  const sent=await p.evaluate(()=>window.events.find(m=>m.action==='panel'&&m.value==='save'))
  assert.ok(sent)
  assert.equal(JSON.parse(sent.extra).review,true)
  assert.equal(JSON.parse(sent.extra).writes,false)
  assert.equal(JSON.parse(sent.extra).goal,'測試目標')
  await p.evaluate(()=>{window.model.panel.revision++;window.model.pref.motion=false;window.emit()})
  await p.waitForTimeout(180)
  for(const [w,h] of [[530,427],[365,325],[712,515]]){
    await size(w,h);await layout()
    await p.getByText('執行與驗收',{exact:true}).first().click()
    await layout()
    await p.getByText('團隊模板',{exact:true}).first().click()
    await layout()
    await p.getByText('成員分工',{exact:true}).first().click()
  }
  const model={kind:'models',service:'Antigravity',manual:true,typed:'gemini-4-neon-low',loading:false,models:[{id:'',label:'沿用預設'},
    {id:'gemini-4-neon-low',label:'Gemini 4 Neon · Low'},{id:'gemini-4-neon-high',label:'Gemini 4 Neon · High'}],
    choice:0,levels:['平台預設','低','高'],effort:0,source:'Antigravity CLI · agy models · 2 個型號',
    recommendation:'建議型號 · Gemini 4 Neon',reason:'適合日常問答及一般規劃。',price:'本輪使用 Antigravity 的 CLI 帳戶額度。',suggested:true}
  await size(565,444)
  if(process.env.RENDER)await p.evaluate(()=>{window.model.pref.motion=true})
  await open(model,'Antigravity 型號')
  if(process.env.RENDER)await p.waitForSelector('.models-page [data-glass-ready]')
  await shot('Model')
  if(process.env.RENDER)assert.ok(await p.locator('.models-page [data-glass-ready]').count()>0)
  await layout()
  if(process.env.RENDER)await p.evaluate(()=>{window.model.pref.motion=false;window.emit()})
  await p.getByRole('button',{name:'型號',exact:true}).click()
  await p.getByRole('option',{name:'Gemini 4 Neon · High'}).click()
  assert.ok(await p.evaluate(()=>window.events.some(m=>m.action==='panel'&&m.value==='choose'&&JSON.parse(m.extra).id==='gemini-4-neon-high')))
  await p.evaluate(()=>{window.model.pref.motion=false;window.emit()})
  await size(320,290);await layout()
  await p.getByRole('button',{name:'使用此型號'}).click()
  assert.ok(await p.evaluate(()=>window.events.some(m=>m.value==='apply')))
  await size(555,431)
  await open({kind:'cast',seat:0,canChange:true,selected:-1,people:['Codex','Antigravity'],portraits:members.map(m=>({label:m.role,image:'./'+m.service+'.png'}))})
  await p.locator('.cast-tile').nth(1).click()
  await layout()
  await open({kind:'fields',fields:[{type:'heading',id:'1',text:'偏好設定'},{type:'input',id:'2',text:'檔案名稱',max:180},
    {type:'switch',id:'3',text:'通知',on:true},{type:'button',id:'4',primary:true,text:'確認儲存'}]})
  await p.locator('.fields-card input').fill('用戶記錄')
  await p.getByRole('button',{name:'確認儲存'}).click()
  await layout()
  assert.ok(await p.evaluate(()=>window.events.some(m=>m.value==='edit'&&JSON.parse(m.extra).text==='用戶記錄')))
  await open({kind:'actions',entries:Array.from({length:12},(_,index)=>({
    index,label:index===9?'核對用量':'其他命令 '+index,section:'專案',hint:'',tick:false,disabled:index===1
  }))},'工作台功能')
  await p.getByPlaceholder('搜尋功能').fill('核對')
  await p.keyboard.press('Enter')
  assert.ok(await p.evaluate(()=>window.events.some(m=>m.value==='pick'&&JSON.parse(m.extra).index===9)))
  await layout()
  await p.evaluate(()=>{delete window.model.panel;window.model.pref.lang='en';window.emit({page:'home'})})
  console.log('PASS team draft, role and task, workflow, templates, model choices, characters and fields')
}
