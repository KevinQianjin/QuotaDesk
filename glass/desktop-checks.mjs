import assert from 'node:assert/strict'

export async function desktopChecks(p,size,shot,layout){
  const desktop={version:'4.5.0',welcome:1,readOnly:false,autoCheck:false,previews:false,folder:'C:\\Users\\Example\\AppData\\Local\\Programs\\QuotaDesk',
    busy:false,signed:false,status:'idle',bytes:0}
  const update=async change=>{
    await p.evaluate(change=>{Object.assign(window.model.desktop,change);window.emit()},change)
    await p.waitForTimeout(120)
  }
  const sent=async(value,extra='')=>assert.ok(await p.evaluate(([value,extra])=>
    window.events.some(e=>e.action==='desktop'&&e.value===value&&e.extra===extra),[value,extra]),value)
  await p.evaluate(data=>{window.model.desktop=data;window.emit({page:'home'})},desktop)
  await p.locator('.intro-screen').waitFor()
  await shot('Welcome')
  await p.getByText('繁體中文',{exact:true}).click()
  await p.getByText('深色',{exact:true}).click()
  await p.locator('.intro-actions .primary').click()
  await sent('appearance','zh-TW/dark')
  await p.evaluate(()=>{window.model.pref.lang='zh-TW';window.model.pref.theme='dark'})
  await update({welcome:2})
  await p.getByText('Codex',{exact:true}).click()
  await sent('connect','Codex')
  await p.locator('.intro-actions .primary').click()
  await sent('stage','3')
  await shot('Welcome-Connections')
  await update({welcome:3})
  await p.locator('.intro-actions .primary').click()
  await sent('finish','true')
  for(const [w,h] of [[840,510],[680,460],[400,540]]){
    await size(w,h)
    for(const welcome of [1,2,3]){
      await update({welcome})
      await layout('welcome '+[w,h,welcome])
      assert.ok(await p.locator('.intro-actions').evaluate(el=>{
        const r=el.getBoundingClientRect()
        return r.bottom<=innerHeight+1 && r.left>=0 && r.right<=innerWidth+1 && el.scrollWidth<=el.clientWidth+2
      }))
    }
  }
  await p.locator('.intro-skip').click()
  await sent('skip')
  await size(1160,760)
  await p.evaluate(()=>{window.model.pref.lang='en';window.model.pref.theme='';window.model.desktop.welcome=0;window.emit({page:'settings'})})
  await p.getByText('App & updates',{exact:true}).click()
  await p.getByText('Check for updates',{exact:true}).click()
  await sent('check')
  await update({status:'available',next:'4.5.1',bytes:12000000})
  await p.getByText('Download',{exact:true}).click()
  await sent('download')
  await update({status:'ready',digest:'9'.repeat(64),busy:true})
  const install=p.locator('.desk-version .primary')
  assert.ok(await install.isDisabled())
  assert.match(await p.locator('.desk-result').innerText(),/Unsigned/)
  await update({signed:true,busy:false})
  assert.ok(await install.isEnabled())
  await install.click()
  await sent('install')
  await update({status:'idle',next:null})
  await shot('Updates')
  await p.getByText('Antigravity diagnostics',{exact:true}).click()
  await sent('diagnostics')
  await p.getByText('Open Codex Monitor',{exact:true}).click()
  await sent('monitor','Codex')
  await p.getByText('Run setup guide again',{exact:true}).click()
  await sent('setup')
  await size(680,460)
  await layout('settings small')
  console.log('PASS first launch, language, connections, widget, update checks, busy guard and tools')
}
