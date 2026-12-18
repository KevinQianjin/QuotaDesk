import {readdirSync,readFileSync,writeFileSync,mkdirSync} from 'node:fs'
const text=file=>readFileSync(file,'utf8')
const entries=[
  ['Liquid Glass · Bilal Abdullah Gürşen\nhttps://github.com/bilalgursen/liquid-glass/tree/eb79ea775ff7f099145a2731c4468dc756337fbf',text('src/vendor/liquid-glass/LICENSE')],
  ['Microsoft Edge WebView2 SDK 1.0.3537.50',text('.webview2/LICENSE.txt')+'\n'+text('.webview2/NOTICE.txt')],
  ['Product marks',text('../assets/brands/SOURCES.md')],
  ['Studio',text('../assets/studio/CREDITS.md')]
]
const packages=JSON.parse(text('package-lock.json')).packages
for(const [folder,info] of Object.entries(packages)){
  if(!folder || info.dev && folder!=='node_modules/tailwindcss')continue
  const files=readdirSync(folder).filter(p=>/^(licen[sc]e|notice|copying)([-.].*)?$/i.test(p))
  if(!files.length)throw new Error('License file missing for '+folder)
  const name=JSON.parse(text(folder+'/package.json')).name
  entries.push([name+' '+info.version+' · '+info.license,files.map(p=>text(folder+'/'+p)).join('\n')])
}
mkdirSync('.cache',{recursive:true})
writeFileSync('.cache/THIRD-PARTY.txt',entries.map(([name,license])=>name+'\n\n'+license).join('\n\n--------------------\n\n').replace(/\r?\n/g,'\r\n'))
console.log(entries.length+' bundled notices')

