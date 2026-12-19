import assert from 'node:assert/strict'
import {readFile} from 'node:fs/promises'

// Use the release bundle, a local WebView port and no account or project data.
export async function workflowChecks(p,size,shot){
  const frame=()=>p.evaluate(()=>new Promise(done=>requestAnimationFrame(()=>requestAnimationFrame(done))))
  const btn=name=>p.getByRole('button',{name,exact:true})
  const reset=async()=>{
    await p.reload()
    await p.waitForSelector('.quota')
    await frame()
  }
  const panel=async(title,data)=>{
    await p.evaluate(([title,data])=>{
      window.model.panel={title,data,error:'',revision:0}
      window.emit()
    },[title,data])
    await p.waitForSelector('.'+data.kind+'-page')
    await frame()
    if(data.kind==='workTool')await p.waitForFunction(route=>window.events.some(e=>e.action==='painted'&&e.value===route&&Number(e.extra)>0),data.route)
  }
  await size(788,510)
  await p.evaluate(()=>{
    window.model.pref.lang='zh-TW'
    window.model.cards[2].dials[0].label='5 小時'
    window.model.cards[2].dials.push({label:'每週',key:'weekly',unit:'%',amount:84.17,pct:84.17,low:false})
    Object.assign(window.model.cards[1].dials[0],{amount:4.85,low:true,paid:4.85,gift:0,pct:null})
    window.model.cards[1].state='Low'
    window.emit()
  })
  for(const lang of ['zh-TW','en']){
    for(const [width,height] of [[788,510],[800,550],[1024,640],[1260,784]]){
      await size(width,height)
      for(const n of [3,4,5,6]){
        await p.evaluate(([n,lang])=>{
          window.model.pref.lang=lang
          window.model.cards.forEach((c,i)=>c.visible=i<n)
          window.emit()
        },[n,lang])
        await frame()
        const issues=await p.evaluate(()=>{
          const bounds=document.querySelector('.overview')
          const bad=[...document.querySelectorAll('.heading,.quota header,.visual,.caption,.amount,.quota footer,.dash-foot,.paging')].filter(el=>{
            const r=el.getBoundingClientRect()
            return r.top<bounds.getBoundingClientRect().top-1 || r.bottom>innerHeight+1 || r.left<0 || r.right>innerWidth+1
          }).map(el=>el.className)
          if(bounds.scrollHeight>bounds.clientHeight+1)bad.push('overflow '+(bounds.scrollHeight-bounds.clientHeight))
          return bad
        })
        assert.deepEqual(issues,[],[lang,width,height,n,issues].join(' '))
        assert.equal(await p.locator('.quota').count(),n,[lang,width,height,n].join(' '))
        if(lang==='zh-TW'&&n===6&&width===788)await shot('Overview-Compact')
      }
    }
  }
  const deep=p.locator('.quota').nth(1)
  assert.equal(await deep.locator('.fill').count(),0)
  assert.equal(await deep.locator('.balance-warning').count(),1)
  await deep.locator('.visual').click()
  assert.match(await p.locator('dialog').innerText(),/Bonus 0.00/)
  await p.keyboard.press('Escape')
  await p.evaluate(()=>{window.model.pref.lang='zh-TW';window.emit()})
  await btn('下一項').click()
  const ag=p.locator('.quota').nth(2)
  assert.equal(await ag.locator('.amount').textContent(),'84.17%')
  await btn('設定').click()
  await p.locator('.settings').waitFor()
  assert.equal(await p.locator('.settings-key').getAttribute('aria-current'),'page')
  await btn('進階設定').click()
  const {version}=JSON.parse(await readFile(new URL('./package.json',import.meta.url),'utf8'))
  assert.equal(await p.locator('.sheet p').last().textContent(),'QuotaDesk '+version)
  await btn('額度卡片').click()
  await p.locator('.sheet .row button').first().focus()
  await p.keyboard.press('ArrowDown')
  assert.equal(await p.locator('.sheet h1').textContent(),'額度卡片')
  await btn('懸浮窗').click()
  await btn('人物').click()
  assert.ok(await p.getByRole('option',{name:'愛因斯坦'}).count())
  await p.keyboard.press('Escape')
  await p.waitForSelector('dialog',{state:'detached'})
  assert.equal(await p.locator('.settings').count(),1)
  await p.keyboard.press('Escape')
  await p.waitForSelector('.quota')
  assert.equal(await ag.locator('.amount').textContent(),'84.17%')
  await p.evaluate(()=>{window.model.cards[2].dials.reverse();window.emit()})
  await frame()
  assert.equal(await ag.locator('.amount').textContent(),'84.17%')
  await p.evaluate(()=>{window.model.work.turns[0].reply='long text\n\n'.repeat(70);window.emit({page:'work'})})
  await p.waitForSelector('.messages')
  await p.locator('.messages').evaluate(el=>{el.scrollTop=100;el.dispatchEvent(new Event('scroll'))})
  await p.locator('.composer .jump').waitFor()
  assert.equal(await p.locator('.messages .jump').count(),0)
  await p.evaluate(()=>{window.model.work.live='more text';window.emit()})
  await frame()
  assert.equal(await p.locator('.messages').evaluate(el=>el.scrollTop),100)
  await btn('最新訊息').click()
  await p.locator('.jump').waitFor({state:'detached'})
  await size(560,560)
  await panel('工作台功能',{kind:'actions',entries:Array.from({length:10},(_,index)=>({index,section:'工作',label:index===1?'從對話或其他專案接手…':'功能 '+index,command:index===1?'WorkImport':'other',hint:'',disabled:false}))})
  const rows=await p.evaluate(()=>{
    const r=document.querySelector('.panel-body').getBoundingClientRect()
    return [...document.querySelectorAll('.quick-menu .menu-item')].filter(el=>{
      const box=el.getBoundingClientRect();return box.top>=r.top&&box.bottom<=r.bottom
    }).length
  })
  assert.ok(rows>=5,'visible commands '+rows)
  for(const alias of ['交接','接手','移交','HANDOFF']){
    await p.locator('input[type=search]').fill(alias)
    assert.equal(await p.locator('.quick-menu .menu-item').count(),1)
  }
  await p.keyboard.press('ArrowDown');await p.keyboard.press('Enter')
  assert.ok(await p.evaluate(()=>window.events.some(e=>e.value==='pick'&&JSON.parse(e.extra).index===1)))
  await size(680,470)
  const tool={kind:'workTool',project:'測試專案',job:'job',busy:false,info:'',draft:false,limit:4096,budget:5,currency:'CNY'}
  await panel('工作交接',{...tool,route:'WorkImport'})
  assert.ok(await btn('選擇 Codex 對話').isVisible())
  await shot('Workspace-Handoff')
  await panel('核對用量',{...tool,route:'WorkLedger',entries:[]})
  assert.match(await p.locator('.workTool-page').innerText(),/目前沒有待核對用量/)
  await panel('核對用量',{...tool,route:'WorkLedger',entries:[{id:'example',at:100,model:'demo',service:'DeepSeek',cost:.1,reserved:.12,currency:'CNY',pending:true,status:'待核對',reason:'測試'}]})
  await btn('核對費用').click()
  assert.ok(await p.evaluate(()=>window.events.some(e=>e.value==='review'&&JSON.parse(e.extra).id==='example')))
  await panel('預算與輸出上限',{...tool,route:'WorkBudget'})
  await p.locator('input[type=number]').last().fill('0')
  assert.ok(await btn('儲存').isDisabled())
  await p.locator('input[type=number]').last().fill('8192')
  await btn('儲存').click()
  assert.ok(await p.evaluate(()=>window.events.some(e=>e.value==='limits'&&JSON.parse(e.extra).index===8192)))
  assert.ok(await p.evaluate(()=>window.events.every(e=>e.action!=='send'&&e.action!=='confirm')))
  await reset()
  console.log('PASS 32 overview layouts, settings, cycles, payment display, chat scroll, command aliases and work panels')
}
